using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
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
        internal async Task<Pad> MakeOwnershipLoop(string name,float marker){
            if(!simulated||!State.Armed)throw new InvalidOperationException("Simulation only");
            var p=media.Store(Enumerable.Repeat(marker,2*48000).ToArray(),name,Boards[0],"");
            p.FadeInMs=p.FadeOutMs=p.CooldownMs=0;
            p.Mode="Loop";p.SceneVoice=-1;p.DuckUnderSpeech=false;
            Append(new List<Pad>{p},Boards[0]);
            await Load(p,p.Id);
            return p;
        }
        internal bool OwnershipReady=>preloading==null;
        internal int OwnershipToken=>nextToken;
        internal int OwnershipVoice=>CurrentVoice();
        internal int OwnershipHolds=>voiceHolds.Count;
        internal bool OwnershipPending=>launching.Count!=0||talkWaits.Count!=0;
        internal Task<string[]> OwnershipStatus()=>loader.Send("STATUS");
        internal OwnershipGate InstallOwnershipGate(){
            if(!simulated||!State.Armed)throw new InvalidOperationException("Simulation only");
            var gate=new OwnershipGate(engine);
            engine=gate.Client;
            return gate;
        }
        internal void RemoveOwnershipGate(OwnershipGate gate){engine=gate.Original;gate.Dispose();}
    }

    // Only the first successful PLAYRESULT is withheld. The live mixer has
    // already accepted the play, and a separate STATUS connection remains free.
    // Forward every request and response without rewriting any fields.
    internal sealed class OwnershipGate : IDisposable
    {
        internal readonly Link Original,Client;
        readonly NamedPipeServerStream server;
        readonly Thread thread;
        readonly ManualResetEventSlim resume=new ManualResetEventSlim(true);
        int requested;
        internal volatile bool Held;
        internal volatile Exception Fault;
        internal int Plays,LinkedVoices;
        internal OwnershipGate(Link original){
            Original=original;
            string suffix="-test-"+Guid.NewGuid().ToString("N");
            var user=WindowsIdentity.GetCurrent().User;
            var acl=new PipeSecurity();
            acl.SetAccessRuleProtection(true,false);
            acl.AddAccessRule(new PipeAccessRule(user,PipeAccessRights.FullControl,AccessControlType.Allow));
            server=new NamedPipeServerStream("RelayB1-"+user.Value+suffix,PipeDirection.InOut,1,
                PipeTransmissionMode.Byte,PipeOptions.None,8192,8192,acl);
            thread=new Thread(Serve){Name="Relay receipt test",IsBackground=true};
            thread.Start();
            Client=new Link(suffix,Process.GetCurrentProcess());
        }
        internal void HoldNext(){
            if(Held||requested!=0)throw new InvalidOperationException("Previous barrier is still active");
            resume.Reset();Interlocked.Exchange(ref requested,1);
        }
        internal void Release(){Interlocked.Exchange(ref requested,0);resume.Set();}
        void Serve(){
            try{
                server.WaitForConnection();
                var utf=new UTF8Encoding(false);
                using(var input=new StreamReader(server,utf,false,8192,true))
                using(var output=new StreamWriter(server,utf,8192,true){NewLine="\n",AutoFlush=true}){
                    while(true){
                        var line=input.ReadLine();
                        if(line==null)return;
                        var command=line.Split('\t');
                        if(command[0]=="PLAY")Interlocked.Increment(ref Plays);
                        if(command[0]=="VOICE"&&command[1]=="1")Interlocked.Increment(ref LinkedVoices);
                        string[] reply;
                        try{reply=Original.Send(command).GetAwaiter().GetResult();}
                        catch(InvalidOperationException e){reply=new[]{"ERR",e.Message};}
                        if(command[0]=="PLAYRESULT"&&reply.Length>=2&&reply[0]=="OK"&&reply[1]=="1"
                           &&Interlocked.Exchange(ref requested,0)==1){
                            Held=true;
                            try{if(!resume.Wait(3500))throw new TimeoutException("Receipt was not released");}
                            finally{Held=false;}
                        }
                        output.WriteLine(String.Join("\t",reply));
                    }
                }
            }catch(Exception e){Fault=e;}
        }
        public void Dispose(){
            Release();Client.Dispose();
            if(thread.Join(1800))resume.Dispose();
            server.Dispose();
        }
    }

    internal static class CueOwnershipTests
    {
        static Controller app;
        static OwnershipGate gate;
        static Pad first,second;
        static int result=1,failed;
        static void Check(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
        static async Task Wait(Func<bool> ready,string reason,int limit=2400){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<limit)await Task.Delay(5);
            Check(ready(),reason);
        }

        // Verify exact engine tokens across several rendered blocks. Do not
        // infer a stop or a voice change from an optimistic UI state.
        static async Task Expect(int voice,params int[] wanted){
            var expected=new HashSet<int>(wanted);
            var timer=Stopwatch.StartNew();
            long since=-1;
            string last="";
            do{
                var row=await app.OwnershipStatus();
                long block=long.Parse(row[21]);
                var actual=row[16].Length==0?new int[0]:row[16].Split(',').Select(int.Parse).ToArray();
                last="voice="+row[12]+" tokens=["+row[16]+"]";
                bool match=row[5]=="1"&&row[6]=="0"&&row[11]==wanted.Length.ToString()
                    &&row[12]==voice.ToString()&&actual.Length==wanted.Length&&expected.SetEquals(actual);
                if(!match)since=-1;
                else if(since<0)since=block;
                else if(block-since>=3)return;
                await Task.Delay(9);
            }while(timer.ElapsedMilliseconds<1000);
            throw new InvalidOperationException("Expected voice="+voice+" tokens=["+String.Join(",",wanted)+"], got "+last);
        }
        static void Defaults(Pad p){
            p.Mode="Loop";p.SceneVoice=-1;p.OtherPads=0;p.Group="";p.CooldownMs=0;
        }
        static async Task Reset(){
            gate.Release();
            app.Stop();app.Voice(0);
            await gate.Client.Send("STATUS");
            await Wait(()=>!gate.Held&&!app.OwnershipPending&&app.OwnershipHolds==0,"Pending owners did not clear");
            await Expect(0);
            app.Settings.PadDelayMs=0;
            Defaults(first);Defaults(second);
        }
        static async Task Test(string name,Func<Task> run){
            await Reset();
            try{
                await run();
                Check(gate.Fault==null,"Receipt gate failed");
                Console.WriteLine("PASS "+name);
            }catch(Exception e){
                ++failed;Console.WriteLine("FAIL "+name+" / "+e.Message);
            }finally{gate.Release();}
        }
        static async Task Held(int token){
            await Wait(()=>gate.Held,"No successful PLAYRESULT to hold");
            await Expect(0,token);
            Check(gate.Held&&app.OwnershipPending,"Missing pending UI owner");
        }
        static async Task Resume(){
            gate.Release();
            await Wait(()=>!gate.Held&&!app.OwnershipPending,"Confirmed request did not settle");
            await gate.Client.Send("STATUS");
        }
        static async Task Toggle(int delay){
            app.Settings.PadDelayMs=delay;
            int sent=gate.Plays;
            gate.HoldNext();
            app.Play(first);
            int token=app.OwnershipToken;
            await Held(token);
            app.Play(first);
            await Resume();
            Check(gate.Plays==sent+1,"Second Loop press submitted another PLAY");
            await Expect(0);
            await Wait(()=>!app.IsPlaying(first),"Toggle retained a stale playing indicator");
        }
        static async Task Linked(bool manual){
            first.Mode="Hold loop";first.SceneVoice=1;
            int before=gate.LinkedVoices;
            gate.HoldNext();
            Action release=app.PressPad(first);
            Check(release!=null,"Missing key-up owner");
            int token=app.OwnershipToken;
            await Held(token);
            if(manual)app.Voice(7);
            await Resume();
            int voice=manual?7:1;
            await Expect(voice,token);
            Check(app.OwnershipVoice==voice&&app.OwnershipHolds==(manual?0:1),"Incorrect held voice");
            Check(gate.LinkedVoices==before+(manual?0:1),"Unexpected linked voice request");
            release();
            await Expect(manual?7:0);
            await Wait(()=>app.OwnershipHolds==0&&!app.IsPlaying(first),"Stale hold after release");
            Check(app.OwnershipVoice==(manual?7:0),"Key-up displaced the manual voice");
        }
        static async Task Stop(bool replace){
            first.Mode="Hold loop";first.SceneVoice=1;
            int before=gate.LinkedVoices;
            gate.HoldNext();
            var old=app.PressPad(first);
            Check(old!=null,"Missing first hold");
            int token=app.OwnershipToken;
            await Held(token);
            app.Stop();
            if(replace)app.Play(second);
            int next=app.OwnershipToken;
            old();
            await Resume();
            await Expect(0,replace?new[]{next}:new int[0]);
            Check(gate.LinkedVoices==before&&app.OwnershipHolds==0,"Stopped receipt selected its voice");
            Check(!app.IsPlaying(first)&&app.IsPlaying(second)==replace,"Stale ownership after Stop");
        }
        static async Task Ordered(bool firstStops,int delay=0){
            first.OtherPads=firstStops?2:0;
            second.OtherPads=firstStops?0:2;
            int sent=gate.Plays,uses=second.Uses;
            gate.HoldNext();
            app.Play(first);
            int a=app.OwnershipToken;
            await Held(a);
            app.Settings.PadDelayMs=delay;
            app.Play(second);
            int b=app.OwnershipToken;
            Check(a!=b&&gate.Held,"Press order changed");
            await Resume();
            await Expect(0,firstStops?new[]{a,b}:new[]{b});
            Check(gate.Plays==sent+2&&second.Uses==uses+1,"Second pad lost its single admission");
            await Wait(()=>app.IsPlaying(second)&&app.IsPlaying(first)==firstStops,"Wrong surviving pad owners");
        }
        static async Task Run(){
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();
            app.Initialize(root,true);
            Check(app.State.Simulated,"Simulation required");
            app.Start();
            await Wait(()=>app.State.Phase=="ready","No simulated host",5000);
            Check(await app.ConnectAsync(),"No simulated connection");
            app.ConfirmInputChannel(1,false,true);app.ApplySettings();
            Check(await app.ArmAsync(true),"No synthetic arm");
            await Wait(()=>app.State.Armed&&app.OwnershipReady,"No stable synthetic route",4500);
            first=await app.MakeOwnershipLoop("First",.30f);
            second=await app.MakeOwnershipLoop("Second",.38f);
            await Wait(()=>app.OwnershipReady,"Cache still active");
            gate=app.InstallOwnershipGate();
            await Test("Loop second press cancels pending start",()=>Toggle(0));
            await Test("Loop second press after talk delay",()=>Toggle(130));
            await Test("linked hold selects once and releases",()=>Linked(false));
            await Test("newer manual voice survives hold confirmation and key-up",()=>Linked(true));
            await Test("Stop discards pending linked voice",()=>Stop(false));
            await Test("Stop followed by new loop survives stale key-up",()=>Stop(true));
            await Test("older Stop others preserves newer pad",()=>Ordered(true));
            await Test("older Stop others preserves newer countdown",()=>Ordered(true,130));
            await Test("newer Stop others stops older pad",()=>Ordered(false));
            await Reset();
            Check(await app.ArmAsync(false),"No synthetic disarm");
            Check(gate.Fault==null,"Receipt gate failed");
            Console.WriteLine("SUMMARY passed={0} failed={1}",9-failed,failed);
            result=failed==0?0:2;
        }
        [STAThread] public static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();}catch(Exception e){Console.Error.WriteLine(e);}
                finally{
                    if(gate!=null)app.RemoveOwnershipGate(gate);
                    app?.Shutdown();
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            }));
            Dispatcher.Run();
            return result;
        }
    }
}
