using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {
        internal async Task<Pad> MakeLateCue(int frames=7680){
            if(!simulated||!State.Armed)throw new InvalidOperationException("Simulation only");
            var p=media.Store(Enumerable.Repeat(.56f,2*frames).ToArray(),"Cue",Boards[0],"");
            p.FadeInMs=p.FadeOutMs=0;p.DuckUnderSpeech=false;p.Mode="Restart";p.SceneVoice=1;
            Append(new List<Pad>{p},Boards[0]);
            await Load(p,p.Id);
            return p;
        }
        internal bool LateCueIdle=>preloading==null;
        internal bool LateCueHeld=>voiceHolds.Count!=0;
        internal bool LateCueLoaded(Pad p)=>loaded.ContainsKey(p.Id);
        internal async Task EvictLateCue(Pad p){
            await loader.Send("UNLOAD",p.Id);
            loaded.Remove(p.Id);
        }
        internal CueReplyGate GateLateCue(){
            if(!simulated)throw new InvalidOperationException("Simulation only");
            var gate=new CueReplyGate(engine);
            engine=gate.Client;
            return gate;
        }
        internal void RestoreLateCue(CueReplyGate gate){engine=gate.Original;gate.Dispose();}
        internal Task HoldCueLoad()=>loading.WaitAsync();
        internal void ResumeCueLoad()=>loading.Release();
        internal Task<string[]> CueProbe(params object[] command)=>loader.Send(command);
    }

    // Hold a preceding HEALTH reply or the first real pending PLAYRESULT.
    // All answers come from the simulated engine. No synthetic receipts.
    internal sealed class CueReplyGate : IDisposable
    {
        internal readonly Link Original,Client;
        readonly NamedPipeServerStream server;
        readonly Thread thread;
        readonly ManualResetEventSlim resume=new ManualResetEventSlim(true);
        volatile bool holdNext;
        internal volatile bool Held;
        internal long LastPlay;
        internal int Plays,Voices;
        internal volatile Exception Fault;
        internal sealed class Receipt {
            internal bool Delay;
            internal string Ticket,First,Last;
            internal long Deadline,Sampled,Delivered;
            internal volatile int Queries;
        }
        internal volatile Receipt Sample;

        internal CueReplyGate(Link original){
            Original=original;
            string suffix="-test-"+Guid.NewGuid().ToString("N");
            var user=WindowsIdentity.GetCurrent().User;
            var acl=new PipeSecurity();
            acl.SetAccessRuleProtection(true,false);
            acl.AddAccessRule(new PipeAccessRule(user,PipeAccessRights.FullControl,AccessControlType.Allow));
            server=new NamedPipeServerStream("RelayB1-"+user.Value+suffix,PipeDirection.InOut,1,
                PipeTransmissionMode.Byte,PipeOptions.None,8192,8192,acl);
            thread=new Thread(Serve){Name="Relay test reply gate",IsBackground=true};
            thread.Start();
            Client=new Link(suffix,Process.GetCurrentProcess());
        }
        internal Task<string[]> Hold(){
            resume.Reset();Held=false;holdNext=true;
            return Client.Send("HEALTH");
        }
        internal void Release(){resume.Set();}
        internal Receipt Trace(bool delay){
            if(delay)resume.Reset();
            return Sample=new Receipt{Delay=delay};
        }
        void AlignAfterBlock(){
            // Give the real request and reply a full render period in which
            // to observe pending. Do not rely on an arbitrary sleep duration.
            string start=Original.Send("MIX","STATUS").GetAwaiter().GetResult()[2];
            var timeout=Stopwatch.StartNew();
            while(Original.Send("MIX","STATUS").GetAwaiter().GetResult()[2]==start)
                if(timeout.ElapsedMilliseconds>150)throw new TimeoutException("Synthetic mix did not advance");
        }
        internal bool PlayQueued(){
            // A non-destructive snapshot proves this case reached the writer
            // queue before expiry, independently of any later wire traffic.
            var field=typeof(Link).GetField("pending",BindingFlags.Instance|BindingFlags.NonPublic);
            foreach(var item in (IEnumerable)field.GetValue(Client)){
                var command=(string)item.GetType().GetField("Command").GetValue(item);
                if(command.StartsWith("PLAY\t",StringComparison.Ordinal))return true;
            }
            return false;
        }
        void Serve(){
            try{
                server.WaitForConnection();
                var utf=new UTF8Encoding(false);
                using(var input=new StreamReader(server,utf,false,8192,true))
                using(var output=new StreamWriter(server,utf,8192,true){NewLine="\n",AutoFlush=true}){
                    while(true){
                        string line=input.ReadLine();
                        if(line==null)return;
                        var sample=Sample;
                        bool play=line.StartsWith("PLAY\t",StringComparison.Ordinal);
                        if(play){
                            if(sample!=null){
                                sample.Deadline=long.Parse(line.Substring(line.LastIndexOf('\t')+1),CultureInfo.InvariantCulture);
                                if(sample.Delay)AlignAfterBlock();
                            }
                            Interlocked.Exchange(ref LastPlay,Stopwatch.GetTimestamp());
                            Interlocked.Increment(ref Plays);
                        }
                        if(line.StartsWith("VOICE\t1\t",StringComparison.Ordinal))Interlocked.Increment(ref Voices);
                        string[] reply;
                        try{reply=Original.Send(line.Split('\t')).GetAwaiter().GetResult();}
                        catch(InvalidOperationException e){reply=new[]{"ERR",e.Message};}
                        if(play&&sample!=null&&reply.Length==2&&reply[0]=="OK")sample.Ticket=reply[1];
                        if(sample!=null&&sample.Ticket!=null&&(line=="PLAYRESULT\t"+sample.Ticket||line=="PLAYRESULT\t"+sample.Ticket+"\tTIME")){
                            bool first=sample.Queries==0;
                            if(first){sample.Sampled=Stopwatch.GetTimestamp();sample.First=reply[1];}
                            sample.Last=reply[1];
                            sample.Queries++;
                            if(first&&sample.Delay&&sample.First=="0"){
                                if(!resume.Wait(2500))throw new TimeoutException("Pending result was never released");
                                sample.Delivered=Stopwatch.GetTimestamp();
                            }
                        }
                        if(line=="HEALTH"&&holdNext){
                            holdNext=false;Held=true;
                            if(!resume.Wait(2500))throw new TimeoutException("Test reply was never released");
                        }
                        output.WriteLine(String.Join("\t",reply));
                    }
                }
            }catch(Exception e){Fault=e;}
        }
        public void Dispose(){
            Release();Client.Dispose();
            if(thread.Join(1500))resume.Dispose();
            server.Dispose();
        }
    }

    internal static class LateCueTests
    {
        static Controller app;
        static CueReplyGate gate;
        static Pad pad;
        static Gesture gesture;
        static int result=1,notices;
        const string Expired="Clip loaded too late. Press again to play.";
        static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
        static async Task Wait(Func<bool> ready,int timeout,string reason){
            var watch=Stopwatch.StartNew();
            while(!ready()&&watch.ElapsedMilliseconds<timeout)await Task.Delay(2);
            Check(ready(),reason);
        }
        [STAThread] public static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();}catch(Exception e){Console.Error.WriteLine(e);}
                finally{
                    if(gate!=null)app.RestoreLateCue(gate);
                    app?.Shutdown();
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            }));
            Dispatcher.Run();return result;
        }
        static async Task Run(){
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();
            app.Notify+=s=>{if(s==Expired)notices++;};
            app.Initialize(root,true);Check(app.State.Simulated,"Isolated simulation required");
            app.Start();await Wait(()=>app.State.Phase=="ready",4500,"No synthetic engine");
            Check(await app.ConnectAsync(),"No synthetic connection");
            app.ConfirmInputChannel(1,false,true);app.ApplySettings();
            Check(await app.ArmAsync(true),"Could not arm simulation");
            await Wait(()=>app.State.Armed&&app.LateCueIdle,4500,"No stable synthetic route");
            pad=await app.MakeLateCue();
            gesture=new Gesture{Target="Play pad",Id=pad.Id,Key="Ctrl+F7",Mode="Press"};
            await Wait(()=>app.LateCueIdle,3500,"Cache work still active");
            gate=app.GateLateCue();
            await gate.Client.Send("STATUS");
            bool good=await Trial("fresh cold",true);
            good&=await Trial("short wait",true,65);
            good&=await Trial("expired cold",true,420);
            good&=await Trial("expired ready",false,420);
            good&=await Trial("slow load",true,0,true);
            good&=await Trial("intentional talk delay",true,0,false,350);
            good&=await Trial("fresh after expiry",true);
            good&=await ReceiptTrial(false);
            good&=await ReceiptTrial(true);
            Check(await app.ArmAsync(false),"Could not disarm simulation");
            Check(gate.Fault==null,"Test gate failed");
            result=good?0:2;
        }
        static async Task<bool> ReceiptTrial(bool tap){
            var clip=await app.MakeLateCue(tap?48:48000);
            await Wait(()=>app.LateCueIdle,3500,"Receipt test still loading");
            var press=new Gesture{Target="Play pad",Id=clip.Id,Key="Ctrl+F7",Mode="Press"};
            app.Settings.PadDelayMs=0;
            // A preempted process can miss the pending interval altogether.
            // Only retry a missed setup window. Never retry a held reply or
            // replace the engine's first answer with a fabricated zero.
            for(int attempt=0;attempt<(tap?1:3);attempt++){
                notices=0;
                int uses=clip.Uses,play=gate.Plays,voice=gate.Voices;
                long last=clip.LastUsed;
                bool active=false,held=false;
                Action observe=()=>{active|=app.IsPlaying(clip);held|=app.LateCueHeld;};
                var capture=app.CheckMix(ReviewTap.Mix,tap?1:2);
                await Task.Delay(75);
                var quiet=await app.CueProbe("STATUS");
                Check(quiet[11]=="0"&&quiet[12]=="0"&&!app.LateCueHeld&&!app.IsPlaying(clip),"Busy before receipt trial");
                int checkpoint=-1;
                var result=gate.Trace(!tap);
                app.Meters+=observe;
                try{
                    app.RunGesture(press);
                    await Wait(()=>result.Queries!=0,750,"Missing initial PLAYRESULT");
                    if(!tap&&result.First=="0"){
                        Check(result.Sampled<result.Deadline,"Initial pending answer already stale");
                        // The observer connection remains independent of the
                        // blocked writer. Confirm rendered audio before expiry.
                        string[] meter;
                        do{
                            meter=await app.CueProbe("STATUS");
                            Check(Stopwatch.GetTimestamp()<result.Deadline,"No audible onset before deadline");
                        }while(double.Parse(meter[9])<=.32);
                        // The meter is published during render, slightly before
                        // the same callback commits the frames to the take.
                        int before=int.Parse((await app.CueProbe("MIX","STATUS"))[2]);
                        do{
                            await Task.Delay(2);
                            checkpoint=int.Parse((await app.CueProbe("MIX","STATUS"))[2]);
                            Check(Stopwatch.GetTimestamp()<result.Deadline,"Late PCM checkpoint");
                        }while(checkpoint<=before);
                        while(Stopwatch.GetTimestamp()-result.Sampled<Stopwatch.Frequency*350/1000)
                            await Task.Delay(4);
                        Check(clip.Uses==uses&&!app.LateCueHeld&&gate.Voices==voice,"Premature admission");
                    }
                }finally{gate.Release();}
                var take=await capture;
                int first=-1,count=0;
                try{
                    var pcm=take.Mix.Samples;
                    for(int i=0;i<pcm.Length/2;i++)if(pcm[i*2+1]>.32f){
                        if(first<0)first=i;
                        count++;
                    }
                }finally{take.Clear();app.Meters-=observe;gate.Sample=null;}
                Check(!app.LateCueHeld&&!app.IsPlaying(clip)&&app.State.Voice==0,"Active state survived playback");
                if(!tap&&result.First!="0"){
                    Check(result.First=="1"&&count>0&&clip.Uses==uses+1&&notices==0,"Unexpected first receipt");
                    Console.WriteLine("Setup missed pending window. Retrying with a fresh take.");
                    continue;
                }
                bool ok=gate.Plays==play+1&&clip.Uses==uses+1&&clip.LastUsed>last&&notices==0;
                double delay=tap?0:1000d*(result.Delivered-result.Sampled)/Stopwatch.Frequency;
                if(tap)ok&=count==48&&result.Last=="4"&&!active&&!held&&gate.Voices==voice;
                else ok&=first>=0&&first<checkpoint&&delay>=350&&result.Queries>=2&&result.Last=="1"&&
                    active&&held&&gate.Voices==voice+1;
                Console.WriteLine("{0} {1} | answer {2} to {3}, queries {4}, hold {5:F1} ms, frames {6}, uses {7}, linked {8}, active {9}, notices {10}",
                    ok?"PASS":"FAIL",tap?"finished 1 ms tap":"delayed pending reply",result.First,result.Last,
                    result.Queries,delay,count,clip.Uses-uses,gate.Voices-voice,active,notices);
                return ok;
            }
            throw new Exception("Could not observe a real pending answer");
        }
        static async Task<bool> Trial(string name,bool cold,int hold=0,bool slowLoad=false,int talk=0){
            app.Settings.PadDelayMs=talk;
            if(cold)await app.EvictLateCue(pad);
            Check(app.LateCueLoaded(pad)!=cold,"Wrong initial cache state");
            int before=pad.Uses,play=gate.Plays,voice=gate.Voices;
            long last=pad.LastUsed;
            notices=0;
            var capture=app.CheckMix(ReviewTap.Mix,hold>250||slowLoad||talk>0?2:1);
            await Task.Delay(75);
            var quiet=await app.CueProbe("STATUS");
            Check(quiet[5]=="1"&&quiet[6]=="0"&&quiet[11]=="0"&&quiet[12]=="0"&&
                double.Parse(quiet[9])<=.15&&!app.LateCueHeld,"Unclear synthetic baseline");
            Task<string[]> preceding=null;
            if(hold!=0){
                preceding=gate.Hold();
                await Wait(()=>gate.Held,600,"Missing HEALTH barrier");
            }
            if(slowLoad)await app.HoldCueLoad();
            double queued=-1,release=-1;
            bool held=false;
            int frame=-1;
            long start=Stopwatch.GetTimestamp();
            var clock=Stopwatch.StartNew();
            try{
                app.RunGesture(gesture);
                if(hold!=0){
                    await Wait(gate.PlayQueued,200,"PLAY did not enter the writer queue");
                    queued=clock.Elapsed.TotalMilliseconds;
                    Check(queued<230&&app.LateCueLoaded(pad),"Already late at enqueue");
                }
                int pause=slowLoad?420:hold;
                if(pause!=0){
                    while(clock.ElapsedMilliseconds<pause)await Task.Delay(2);
                    var head=await app.CueProbe("MIX","STATUS");
                    frame=int.Parse(head[2]);
                    Check(head[1]=="capturing"&&head[4]=="48000"&&frame>0,"No independent PCM cursor");
                    Check(gate.Plays==play&&pad.Uses==before,"Playback escaped barrier");
                    held=app.LateCueHeld;
                    release=clock.Elapsed.TotalMilliseconds;
                    Check(pause>250?release>=420:release<230,"Invalid hold duration");
                }
            }finally{
                if(hold!=0)gate.Release();
                if(slowLoad)app.ResumeCueLoad();
            }
            if(preceding!=null)await preceding;
            var take=await capture;
            int first=-1,pulses=0;
            try{
                var samples=take.Mix.Samples;
                bool high=false;
                for(int f=0;f<samples.Length/2;f++){
                    bool active=samples[f*2+1]>.32f;
                    if(active&&!high){if(first<0)first=f;pulses++;}
                    high=active;
                }
            }finally{take.Clear();}
            await Wait(()=>!app.LateCueHeld&&!app.IsPlaying(pad)&&app.State.Voice==0,1000,"Stuck linked voice or pad");
            int sent=gate.Plays-play,linked=gate.Voices-voice,uses=pad.Uses-before;
            double wire=sent==0?-1:1000d*(Interlocked.Read(ref gate.LastPlay)-start)/Stopwatch.Frequency;
            bool expired=hold>250||slowLoad;
            bool ok=expired
                ?sent==0&&linked==0&&!held&&uses==0&&pad.LastUsed==last&&pulses==0&&notices==1
                :sent==1&&linked==1&&uses==1&&pad.LastUsed>last&&pulses==1&&first>=frame&&
                    wire>=talk-2&&wire<talk+250&&notices==0;
            Console.WriteLine("{0} {1} | queued by {2:F1} ms, release {3:F1} ms, PLAY {4:F1} ms, linked {5}, held {6}, uses {7}, pulses {8}, late notices {9}",
                ok?"PASS":"FAIL",name,queued,release,wire,linked,held,uses,pulses,notices);
            return ok;
        }
    }
}
