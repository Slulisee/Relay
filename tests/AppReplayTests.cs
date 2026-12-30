using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {
        internal bool ReplayWritePending{get=>replayWrites!=0;set=>replayWrites=value?1:0;}
        internal void ReplayTestElapsed(){recordAt=time.ElapsedMilliseconds-31000;}
        internal int ReplayTestRows=>db.Load(false).Count;
    }

    // Only the simulated engine and the synthetic helper run. No global
    // shortcuts are installed and no real application is recorded.
    internal static class AppReplayTests
    {
        static readonly string home=AppDomain.CurrentDomain.BaseDirectory;
        static readonly string root=Path.Combine(home,"replay-"+Guid.NewGuid().ToString("N"));
        static readonly string helper=Path.Combine(home,"AppReplayHelper.exe");
        static readonly string gate=@"Local\RelayTest-"+Guid.NewGuid().ToString("N");
        static readonly ConcurrentQueue<string> writes=new ConcurrentQueue<string>();
        static readonly Process self=Process.GetCurrentProcess();
        static EventWaitHandle opened,requested,cancelled,started,resume;
        static Controller app;
        static int result=1,initial;
        static bool sawActive,sawReady,sawReview;
        [STAThread] public static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{
                    Environment.SetEnvironmentVariable("RELAY_DATA",root);
                    Environment.SetEnvironmentVariable("RELAY_APP_TEST_GATE",gate);
                    using(opened=Gate("Opened"))using(requested=Gate("Requested"))using(cancelled=Gate("Cancelled"))
                    using(started=Gate("Started"))using(resume=Gate("Resume")){
                        try{await Run();result=0;}
                        finally{resume.Set();app?.Shutdown();}
                    }
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{self.Dispose();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static EventWaitHandle Gate(string suffix)=>new EventWaitHandle(false,EventResetMode.ManualReset,gate+suffix);
        static void Check(bool success,string label){
            if(!success)throw new InvalidOperationException("FAIL "+label);
            Console.WriteLine("PASS "+label);
        }
        static async Task Until(Func<bool> ready,string label){
            var timer=Stopwatch.StartNew();
            while(!ready()){
                if(timer.ElapsedMilliseconds>8000)throw new TimeoutException(label);
                await Task.Delay(15);
            }
        }
        static long Created(Process p)=>p.StartTime.ToUniversalTime().ToFileTimeUtc();
        static bool Idle()=>!app.AppReplayActive&&!app.AppReplayReady&&!app.State.Loopback&&!app.State.Recording&&!app.PreparingCapture;
        static void Begin(string mode="",int seconds=5,Process target=null){
            opened.Reset();requested.Reset();cancelled.Reset();started.Reset();resume.Reset();
            Environment.SetEnvironmentVariable("RELAY_APP_TEST_MODE",mode);
            target=target??self;
            app.StartAppReplay(target.Id,Created(target),seconds);
        }
        static async Task Ready(string mode="",int seconds=5,Process target=null){
            Begin(mode,seconds,target);
            await Until(()=>app.AppReplayReady&&opened.WaitOne(0),"helper not ready "+mode);
            if(!app.AppReplayActive||!app.State.Recording||!app.State.Loopback||app.AppReplayPid!=(target??self).Id||
               String.IsNullOrWhiteSpace(app.AppReplayName)||app.AppReplaySeconds!=seconds||app.HasCaptureReview||
               app.AppReplayBuffered<0||app.AppReplayBuffered>seconds||requested.WaitOne(0))
                throw new Exception("Inconsistent active replay "+mode);
        }
        static async Task NoTake(string label){
            await Until(Idle,"still capturing "+label);
            Check(!app.HasCaptureReview&&!app.State.Preview&&app.State.Playing==0&&app.AppReplayPid==0&&
                app.AppReplaySeconds==0&&app.AppReplayBuffered==0&&String.IsNullOrEmpty(app.AppReplayName),label);
        }
        static void Refused(string reason){
            Check(Idle()&&!app.HasCaptureReview&&!opened.WaitOne(0),"refused "+reason);
        }
        static void Open(){
            app=new Controller();
            app.Notify+=s=>Console.WriteLine("notice | "+s);
            app.Changed+=()=>{
                sawActive|=app.AppReplayActive;
                sawReady|=app.AppReplayReady;
                sawReview|=app.HasCaptureReview;
            };
            app.Initialize(root,true);app.Settings.Language="en";
        }
        static async Task Refusals(){
            Begin();Refused("without connection");
            Check(await app.ConnectAsync(),"simulation attached");
            app.Settings.Channel=1;app.ApplySettings();
            Begin();Refused("without a test helper");
            app.SyntheticCaptureHelper=helper;
            app.ReplayWritePending=true;
            Begin();Refused("during an unconfirmed mic replay change");
            app.ReplayWritePending=false;
            Begin("",0);Refused("zero seconds");
            Begin("",31);Refused("above the limit");
            app.StartAppReplay(self.Id,Created(self)+10000000,5);
            await NoTake("mismatched process creation time");
            app.Settings.Replay=5;app.ApplySettings();
            Begin();Refused("while mic replay is selected");
            app.Settings.Replay=0;app.ApplySettings();
            app.Capture();await Until(()=>app.State.Recording&&!app.PreparingCapture,"simulated mic start");
            Begin();
            Check(!app.AppReplayActive&&app.State.Recording&&!app.State.Loopback,"ongoing mic recording kept");
            app.CaptureCancel();await NoTake("mic cancel");
            app.Mute(true);await Until(()=>app.State.Muted,"mute");
            Begin();Refused("while muted");
            app.Mute(false);await Until(()=>!app.State.Muted,"unmute");
            app.SimulateStripMute(true);await Until(()=>app.State.StripMuted,"muted strip");
            Begin();Refused("invalid route");
            app.SimulateStripMute(false);await Until(()=>!app.State.StripMuted,"restored strip");
        }
        static async Task Interruptions(){
            foreach(bool atReady in new[]{false,true}){
                bool failed=false;
                Action display=()=>{
                    if(!failed&&app.AppReplayActive&&app.AppReplayReady==atReady){
                        failed=true;throw new Exception("Test indicator failure");
                    }
                };
                app.Changed+=display;
                try{
                    Begin();
                    await Until(()=>failed,"indicator test");
                    await NoTake("indicator failure "+(atReady?"after":"before")+" helper start");
                    Check(atReady?cancelled.WaitOne(0):!opened.WaitOne(0),"no unmonitored worker");
                }finally{app.Changed-=display;}
            }
            Begin("pending");
            await Until(()=>opened.WaitOne(0),"pending helper launch");
            Check(app.AppReplayActive&&!app.AppReplayReady,"not ready before handshake");
            app.ReviewAppReplay();
            app.ForgetAppReplay();await NoTake("forget during startup");
            Check(!requested.WaitOne(0),"no snapshot during startup");
            await Ready();
            app.Capture();app.StartLoopback(self.Id);
            app.Settings.Replay=5;app.ApplySettings();
            Check(app.AppReplayReady&&app.Settings.Replay==0,"mic, recorder and mic replay cannot replace the stream");
            app.ReplayTestElapsed();
            await Task.Delay(240);
            Check(app.AppReplayReady&&app.AppReplayBuffered>0&&app.AppReplayBuffered<=5&&!requested.WaitOne(0),
                "ordinary 30-second timer never stops or snapshots rolling audio");
            app.StartAppReplay(self.Id,Created(self),30);
            Check(app.AppReplaySeconds==5,"second request cannot replace active session");
            app.ForgetAppReplay();await NoTake("explicit forget");
            Check(cancelled.WaitOne(0)&&!requested.WaitOne(0),"helper received cancel without a snapshot request");

            foreach(bool transmitting in new[]{false,true})
            using(var target=Process.Start(new ProcessStartInfo(helper,"--target"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true
            })){
                try{
                    await Ready(transmitting?"pause":"",15,target);
                    if(transmitting){
                        app.ReviewAppReplay();
                        await Until(()=>started.WaitOne(0),"target loss transfer never began");
                    }
                }
                finally{target.StandardInput.Close();}
                await Until(()=>target.HasExited,"test target did not close");
                resume.Set();
                await NoTake(transmitting?"target exit during snapshot invalidates data":"selected process exited");
            }
            await Ready();
            Check(await app.Send("LOCK")&&await app.Send("UNLOCK"),"simulated session interruption");
            await NoTake("session lock discards rolling audio");
            foreach(string cause in new[]{"forget","mute","disconnect"}){
                await Ready("pause");
                app.ReviewAppReplay();
                await Until(()=>started.WaitOne(0),"transfer never began");
                if(cause=="forget")app.ForgetAppReplay();
                else if(cause=="mute")app.Mute(true);
                else app.Disconnect();
                resume.Set();
                await NoTake(cause+" while transferring");
                if(cause=="mute"){
                    await Until(()=>app.State.Muted,"mute confirmation");
                    app.Mute(false);await Until(()=>!app.State.Muted,"mute reset");
                }
                if(cause=="disconnect"){
                    await Until(()=>!app.State.Attached,"disconnect confirmation");
                    Check(await app.ConnectAsync(),"reconnected after interrupted transfer");
                }
            }
        }
        static async Task InvalidTransfers(){
            foreach(string mode in new[]{"bad-ready","unsolicited"}){
                Begin(mode);await Until(()=>opened.WaitOne(0),"no launch for "+mode);
                await NoTake(mode+" before a snapshot request");
            }
            foreach(string mode in new[]{"silent","zero","dither","cut","partial","rate","mono","tail","long","error"}){
                await Ready(mode);app.ReviewAppReplay();
                await Until(()=>requested.WaitOne(0),"no request for "+mode);
                await NoTake("discarded "+mode+" response");
            }
        }
        static async Task<CaptureTake> Review(){
            await Until(()=>Idle()&&app.HasCaptureReview,"review not available");
            Check(!app.State.Preview&&app.State.Playing==0&&requested.WaitOne(0),"snapshot stopped without autoplay");
            return app.CaptureReview;
        }
        static FileSystemWatcher Watch(){
            var watcher=new FileSystemWatcher(root){IncludeSubdirectories=true,NotifyFilter=NotifyFilters.FileName|NotifyFilters.LastWrite|NotifyFilters.Size};
            FileSystemEventHandler track=(s,e)=>{
                if(e.Name.StartsWith(@"Cache\",StringComparison.OrdinalIgnoreCase)||e.Name.StartsWith(@"Media\",StringComparison.OrdinalIgnoreCase)||
                   e.Name.EndsWith(".f32",StringComparison.OrdinalIgnoreCase)||e.Name.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))writes.Enqueue(e.Name);
            };
            watcher.Created+=track;watcher.Changed+=track;watcher.Deleted+=track;
            watcher.Renamed+=(s,e)=>track(s,e);
            watcher.Error+=(s,e)=>writes.Enqueue("watcher error");
            watcher.EnableRaisingEvents=true;return watcher;
        }
        static async Task Run(){
            if(!File.Exists(helper))throw new FileNotFoundException(helper);
            Open();initial=app.Pads.Count;
            Check(Idle()&&!app.HasCaptureReview&&!app.Settings.ReviewCaptures,"fresh library, manual review preference off");
            app.Start();await Until(()=>app.State.Phase=="ready"&&app.State.Simulated,"simulation startup");
            await Refusals();
            CaptureTake take;
            using(Watch()){
                await Interruptions();
                await InvalidTransfers();
                await Ready("full",30);
                app.SaveReplay(app.Settings.Replay);
                var full=await Review();
                Check(full.Frames==30*48000&&app.Settings.Replay==0,"Save recent audio snapshots the app at maximum length");
                app.DiscardCaptureReview();
                Check(full.Selection().All(x=>x==0),"discard clears the sample array");
                await Ready("split");
                app.RunGesture(new Gesture{Target="Save recent audio",Mode="Press",Key="Ctrl+F7"});
                take=await Review();
                var samples=take.Selection();
                Check(samples.Length==96000&&Enumerable.Range(0,48000).All(i=>
                    samples[2*i]==(i-24000)/32768f&&samples[2*i+1]==(16000-i%32000)/32768f),
                    "fragmented handshake and exact stereo PCM including channel order");
                Check(sawActive&&sawReady&&sawReview,"controller notifies active, ready and review states");
                Begin();await Task.Delay(120);
                Check(Idle()&&!opened.WaitOne(0)&&take==app.CaptureReview,"existing review cannot be replaced");
                Check(writes.IsEmpty&&app.Pads.Count==initial&&app.ReplayTestRows==initial&&
                    !Directory.GetFiles(Path.Combine(root,"Cache")).Any()&&
                    Directory.GetFiles(Path.Combine(root,"Media"),"*.f32").Length==initial,
                    "no cache, media or pad writes before explicit save"+(writes.IsEmpty?"":" "+String.Join(", ",writes)));
            }
            take.Start=301;take.End=24002;take.Name="App excerpt";
            var expected=take.Selection();
            var bytes=new byte[expected.Length*4];Buffer.BlockCopy(expected,0,bytes,0,bytes.Length);
            Check(await app.SaveCaptureReview(take)&&!app.HasCaptureReview&&take.Selection().All(x=>x==0),
                "explicit save clears the draft");
            var pad=app.Pads.Last();
            Check(app.Pads.Count==initial+1&&app.ReplayTestRows==initial+1&&pad.Name=="App excerpt"&&pad.Source==""&&
                pad.Duration==(24002-301)/48000d&&File.ReadAllBytes(pad.File).SequenceEqual(bytes),
                "only the selected stereo frames reached a single new pad");
            await Ready();app.Shutdown();
            await Until(()=>cancelled.WaitOne(0),"helper not cancelled on shutdown");
            Open();
            Check(Idle()&&!app.HasCaptureReview&&app.Settings.Replay==0&&app.Pads.Count==initial+1&&
                app.Pads.Last().Hash==pad.Hash&&File.ReadAllBytes(app.Pads.Last().File).SequenceEqual(bytes),
                "restart leaves replay off and keeps only the saved excerpt");
        }
    }
}
