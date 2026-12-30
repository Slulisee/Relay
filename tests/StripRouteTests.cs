using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    // The test launches only a simulated child on its own pipes. No VM
    // installation, global shortcut or Windows audio device is required.
    public partial class Controller
    {
        internal Task<string[]> StripProbe(params object[] command)=>engine.Send(command);
        internal bool StripSettled=>!requestingPads&&armRequests==0&&!updating;
    }
    internal static class StripRouteTests
    {
        static Controller app;
        static int checks;
        [STAThread] static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            int result=1;
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();
            return result;
        }
        static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label);
            checks++;Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<4500)await Task.Delay(13);
            Check(ready(),label);
        }
        static async Task Start(string root){
            app=new Controller();app.Initialize(root,true);
            app.Settings.GlobalKeys=false;
            app.Start();
            await Wait(()=>app.Fake&&app.State.Simulated&&app.State.Phase=="ready","isolated synthetic engine ready");
            Check(await app.ConnectAsync(),"connected simulated route");
            await Wait(()=>app.State.Rate==48000&&app.ClockIdle,"initial preload complete");
        }
        static async Task Run(){
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            await Start(root);
            var s=app.State;
            var prefs=app.Settings;
            Check(!s.Armed&&!s.StripMuted&&!s.PadsOnly&&!prefs.PadsWhileMuted,"normal disarmed default");
            var loop=app.ClockMarker("Direct",.125f);
            var delayed=app.ClockMarker("Delayed",.0625f);
            app.ConfirmInputChannel(1,false,true);
            await app.ClockPin(loop);await app.ClockPin(delayed);
            Check(await app.ArmAsync(true),"normal arm");
            await Wait(()=>s.Armed,"normal arm observed");
            app.Voice(1);
            await Wait(()=>s.Voice==1,"Dispatch before mute");
            app.Play(loop);
            await Wait(()=>s.Playing==1,"normal loop");
            prefs.PadDelayMs=1500;
            app.Play(delayed);
            await Wait(()=>app.TalkRemaining>0,"delayed live pad queued");
            app.SimulateStripMute(true);
            await Wait(()=>s.StripMuted&&!s.Armed&&s.Attached&&!s.Muted&&!s.PadsOnly&&s.Playing==0&&s.Voice==0,"sole strip mute cancels active sounds and keeps A1");
            Check(app.TalkRemaining==0&&!app.IsPlaying(loop)&&prefs.Voice==0&&!prefs.Listen,"old delay and voice cleared");
            Check(!await app.ArmPadsAsync()&&!await app.ArmAsync(true),"preference off blocks pads-only and ordinary arm");
            Check(!app.CanUseMic&&!app.CanCheckChannel&&!app.CanMeasureSpeech,"mic checks disabled");
            Check(app.PhraseRequirement()==Controller.MutedStripNotice&&app.CheckRequirement(ReviewTap.Mix)==Controller.MutedStripNotice,"phrase and receiver checks disabled");
            app.Capture();app.Voice(2);
            prefs.Listen=true;prefs.Replay=5;app.ApplySettings();
            await Wait(()=>app.StripSettled&&!prefs.Listen&&prefs.Replay==0&&!s.Recording,"capture, replay and listen stay off");
            app.Play(loop,true);
            await Wait(()=>s.Preview&&s.A1>.005&&!s.Armed,"private audition works before pads-only arm");
            app.SavePadsWhileMuted(true);
            Check(!s.Armed&&!s.PadsOnly,"opt-in alone never arms");
            Check(await app.ArmPadsAsync(),"deliberate pads-only arm");
            await Wait(()=>s.Armed&&s.PadsOnly&&!s.Preview&&s.Playing==0&&s.B1==0&&app.StripSettled,"old preview cancelled, idle bus silent");
            Check(app.CheckMuteOnExit,"warn before ending a protected insert");
            var first=await app.StripProbe("STATUS");
            Check(first.Length==34&&first[31]=="0"&&first[32]=="1"&&first[33]!="0","owner field intact and fresh ticket published");
            loop.SceneVoice=1;
            app.Play(loop);
            Check(app.TalkRemaining==0,"direct pad bypasses voice delay");
            await Wait(()=>s.Playing==1&&s.B1>.1&&s.B1<.15&&s.Voice==0,"one direct pad, no linked voice");
            app.StartScene(new Scene{Duration=1500,Cues={new SceneCue{Id=delayed.Id}}},false);
            Check(app.RunningScene==null&&!app.StartSetlist(new Setlist(),false),"scene and setlist blocked");
            await Task.Delay(1580);
            Check(s.Playing==1&&!app.IsPlaying(delayed)&&s.Voice==0,"no resurrection past old delay");
            app.Stop();
            await Wait(()=>s.PadsOnly&&s.Playing==0&&s.B1==0,"Stop preserves pads-only with a silent bus");
            await app.BlockClock(delayed);
            try{
                app.Play(delayed);
                app.SimulateStripMute(false);
                await Wait(()=>!s.StripMuted&&!s.Armed&&!s.PadsOnly&&s.Muted&&s.B1==0,"strip recovery latches app mute");
            }finally{app.UnblockClock();}
            Check(!await app.ArmAsync(true),"latched mute prevents normal arm");
            app.Play(loop,true);
            await Wait(()=>s.Preview&&s.Muted&&s.B1==0&&s.A1>.005,"fresh A1 audition works under app mute");
            app.Mute(false);
            await Wait(()=>!s.Muted&&!s.Armed&&s.Playing==0&&!s.Preview&&s.B1>.01,"explicit unmute restores disarmed dry input");
            app.SimulateStripMute(true);
            await Wait(()=>s.StripMuted&&!s.Armed,"second mute stays disarmed");
            Check(await app.ArmPadsAsync(),"second deliberate arm");
            await Wait(()=>s.PadsOnly&&s.B1==0,"idle pads-only again");
            var second=await app.StripProbe("STATUS");
            Check(second[33]!=first[33],"new session ticket");
            await Task.Delay(250);
            Check(s.Playing==0&&!app.IsPlaying(delayed),"blocked preparation cannot cross session");
            app.SavePadsWhileMuted(false);
            await Wait(()=>s.Muted&&!s.Armed&&!s.PadsOnly,"preference revocation latches mute");
            app.Mute(false);
            await Wait(()=>!s.Muted&&!s.Armed&&s.StripMuted,"unmute remains private on muted strip");
            app.SavePadsWhileMuted(true);
            var pending=app.ArmPadsAsync();
            app.SavePadsWhileMuted(false);
            await pending;
            await Wait(()=>s.Muted&&!s.Armed&&!s.PadsOnly&&app.StripSettled,"revoking a pending arm cannot leave live pads");
            app.Mute(false);
            await Wait(()=>!s.Muted&&s.StripMuted,"recovered for reconnect");
            app.SavePadsWhileMuted(true);
            Check(await app.ConnectAsync(),"connect while strip already muted");
            Check(s.StripMuted&&!s.Armed&&!s.PadsOnly,"reconnect requires a fresh arm");
            app.Shutdown();
            await Start(root);
            Check(app.Settings.PadsWhileMuted&&!app.State.StripMuted&&!app.State.PadsOnly&&!app.State.Armed&&
                !app.Settings.Listen&&app.Settings.Replay==0&&app.Settings.Voice==0,"only the opt-in survives a restart");
            Check(!await app.ArmPadsAsync(),"open microphone blocks pads-only");
            Check(await app.ArmAsync(true),"normal mode remains available after restart");
            await Wait(()=>app.State.Armed&&!app.State.PadsOnly,"normal path restored");
            Check(await app.ArmAsync(false),"normal disarm");
            await Wait(()=>!app.State.Armed&&!app.State.Muted,"normal disarm does not latch mute");
            Console.WriteLine("Strip route checks "+checks);
        }
    }
}
