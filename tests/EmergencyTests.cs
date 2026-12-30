using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    // Tests the same controller entry point as the global key worker. No
    // global keys are registered, no key events are generated, no real I/O.
    public partial class Controller
    {
        internal bool IsPolling=>polling;
        internal void PeriodicStatus(bool run){if(run)clock.Start();else clock.Stop();}
        internal bool CutsSettled {get{lock(keyGate)return activeCuts==0&&mutePending==0;}}
        internal bool ConfirmedMute {get{lock(keyGate)return canUnmute;}}
        internal Task<string[]> SampleThroughLoader(){return loader.Send("STATUS");}
        internal Task<string[]> ProbeStart(int id,int token){
            return engine.Send("PLAY",id,token,1,1,1,0,0,0,0,0,0,1);
        }
    }

    internal static class EmergencyTests
    {
        static Controller app;
        [STAThread] static int Main(){
            int result=1;
            var ui=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(ui));
            ui.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();ui.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label);
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<5000)await Task.Delay(13);
            Check(ready(),label);
        }
        static void Press(bool mute,bool valid=true){
            app.EmergencyPress(mute,Environment.TickCount,()=>valid);
        }
        static void Stall(bool mute,int id){
            // Deliberately do not pump WPF until the independent observer
            // sees the cut and an old preview has crossed the normal pipe.
            var probe=Task.Run(async ()=>{
                Press(mute);
                if(mute){
                    Check(app.CheckMuteOnExit,"close warning before UI reconciliation");
                    Press(true);
                }
                var timer=Stopwatch.StartNew();
                while(true){
                    var row=await app.SampleThroughLoader();
                    if(row[11]=="0"&&row[6]==(mute?"1":"0")&&row[5]==(mute?"0":"1"))break;
                    if(timer.ElapsedMilliseconds>1500)throw new TimeoutException("Emergency did not reach mixer");
                    await Task.Delay(5);
                }
                bool refused=false;
                try{await app.ProbeStart(id,35001);}
                catch(InvalidOperationException e){refused=e.Message=="Playback interrupted. Try again.";}
                Check(refused,"old preview blocked on ordinary FIFO during "+(mute?"Mute":"Stop"));
            });
            if(!probe.Wait(3500))throw new TimeoutException("blocked on WPF");
        }
        static async Task Run(){
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);app.Settings.GlobalKeys=false;
            app.Settings.Language="en";app.Settings.Center=app.Settings.Listen=false;
            app.Notify+=s=>Console.WriteLine("notice | "+s);
            var first=app.ClockMarker("First",.125f);
            var second=app.ClockMarker("Later",.0625f);
            var plan=new Scene{Name="Emergency",Duration=2800,Hold=true,AudioClock=true,Cues={
                new SceneCue{Id=first.Id},
                new SceneCue{Id=second.Id,At=600}
            }};
            Check(app.SaveScene(plan),"saved clocked test scene");
            Press(false);Press(true);
            Check(app.CutsSettled,"inactive engine ignores shortcuts");
            app.Start();
            await Wait(()=>app.Fake&&app.State.Phase=="ready"&&app.State.Simulated,"isolated simulator");
            Check(await app.ConnectAsync(),"connected simulated route");
            await Wait(()=>app.ClockIdle,"initial preparation completed");
            app.ConfirmInputChannel(1,false,true);
            Check(await app.ArmAsync(true),"enable synthetic output");
            await Wait(()=>app.State.Armed&&app.State.Rate==48000,"48 kHz host");
            app.Voice(1);
            await Wait(()=>app.State.Voice==1,"Dispatch active before Stop");
            await app.ClockPin(first);await app.ClockPin(second);
            app.StartScene(plan,false);
            await Wait(()=>app.State.Playing==1,"one clocked loop before stop");
            Stall(false,first.Id);
            await Wait(()=>app.CutsSettled&&app.RunningScene==null&&app.State.Playing==0,"Stop clears scene and releases barrier");
            Check(app.State.Voice==1&&app.State.Armed&&!app.State.Muted,"Stop preserves voice and arming");
            await Task.Delay(650);
            Check(second.Uses==0&&app.State.Playing==0,"later cue never returns");
            app.Play(first);
            await Wait(()=>app.State.Playing==1,"fresh pad allowed after Stop");
            Stall(true,first.Id);
            await Wait(()=>app.CutsSettled&&app.State.Muted&&app.ConfirmedMute&&app.State.Playing==0,"two Mutes before UI returns stay latched");
            Check(!app.State.Armed&&app.State.Voice==0,"mute clears voice and disarms");
            Press(true,false);
            await Wait(()=>app.ConfirmedMute,"lost binding cannot clear mute");
            Press(true);Thread.Sleep(325);
            await Wait(()=>app.ConfirmedMute,"stale unmute expires");
            Press(true);Press(true);
            await Wait(()=>app.CutsSettled&&app.ConfirmedMute,"press during pending unmute keeps output muted");
            Check((await app.SampleThroughLoader())[6]=="1","independent mute confirmation");
            Press(true);
            await Wait(()=>!app.State.Muted&&!app.CheckMuteOnExit,"fresh explicit shortcut unmutes");
            Check(!app.State.Armed&&app.State.Playing==0&&app.RunningScene==null,"unmute does not arm or restart");
            Check(await app.ArmAsync(true),"fresh arm");
            await Wait(()=>app.State.Armed&&app.ClockIdle,"ready after arm");
            await app.BlockClock(first);
            try{
                app.StartScene(plan,false);
                Check(app.Submitting,"clock waiting for delayed preparation");
                Press(false);
                await Wait(()=>app.CutsSettled&&app.RunningScene==null,"Stop cancels preparation");
            }finally{app.UnblockClock();}
            await Task.Delay(280);
            Check(app.State.Playing==0,"delayed preparation never restarts");
            app.Play(second);
            await Wait(()=>app.State.Playing==1,"new request after stopped preparation");
            Press(false);Press(true);Press(false);
            await Wait(()=>app.CutsSettled&&app.ConfirmedMute&&app.State.Playing==0,"overlapping cuts preserve mute");
            app.Mute(false);
            await Wait(()=>!app.State.Muted&&!app.CheckMuteOnExit,"ordinary explicit unmute works");
            Check(!app.State.Armed,"disarmed after manual unmute");
            app.Mute(true);
            await Wait(()=>app.ConfirmedMute&&app.State.Muted,"confirmed mute before reconnect");
            app.PeriodicStatus(false);
            try{
                await Wait(()=>!app.IsPolling,"stationary poll window");
                Check(await app.ConnectAsync()&&!app.State.Muted,"reconnect returns to an unmuted disarmed route");
                Press(true);
                await Task.Delay(180);
                Check((await app.SampleThroughLoader())[6]=="1","first shortcut before next periodic poll mutes new route");
            }finally{app.PeriodicStatus(true);}
            await Wait(()=>app.ConfirmedMute&&app.CutsSettled,"new route confirms mute");
            app.Mute(false);
            await Wait(()=>!app.CheckMuteOnExit,"fresh route releases explicitly");
            Press(true);
            Check(app.CheckMuteOnExit,"disconnect and exit warn before Mute reply");
            await Wait(()=>app.ConfirmedMute&&app.CheckMuteOnExit,"mute warning held after reply");
            app.Disconnect();
            await Wait(()=>!app.State.Attached&&!app.CheckMuteOnExit&&!app.ConfirmedMute,"disconnected poll retires confirmation and pending warning");
        }
    }
}
