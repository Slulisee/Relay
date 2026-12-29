using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {

        internal int WaitCount=>talkWaits.Count;
        internal void ClearTestCooldown(Pad p){lastPress.Remove(p.Id);}
        internal async Task BlockCold(Pad p){
            await loading.WaitAsync();loaded.Remove(p.Id);
            await loader.Send("UNLOAD",p.Id);
        }
        internal async Task<bool> ReleaseCold(Pad p){
            loading.Release();
            await loading.WaitAsync();
            try{return (await loader.Send("CACHED",p.Id))[1]=="0";}
            finally{loading.Release();}
        }
        internal bool TimingIdle=>preloading==null;
        internal async Task<Pad> MakeMarker(){
            var pad=media.Store(Enumerable.Repeat(.54f,48000).ToArray(),"Timing marker",Boards[0],"");
            pad.FadeInMs=pad.FadeOutMs=0;pad.DuckUnderSpeech=false;pad.Mode="Restart";
            Append(new List<Pad>{pad},Boards[0]);
            await Load(pad,pad.Id);return pad;
        }
        internal async Task<bool> Marker(){
            var status=await loader.Send("STATUS");
            return Double.Parse(status[9],System.Globalization.CultureInfo.InvariantCulture)>.3;
        }
    }

    internal static class TalkTimingTests
    {
        static Controller app;
        static int result=1;
        internal static void Check(bool success,string label){
            if(!success)throw new InvalidOperationException("FAIL "+label+" / "+app.State.Phase+" / "+app.State.Note);
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            var watch=Stopwatch.StartNew();
            while(!ready()&&watch.ElapsedMilliseconds<8000)await Task.Delay(15);
            Check(ready(),label);
        }
        [STAThread] static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static async Task Run(){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);
            app.Notify+=s=>Console.WriteLine("notice | "+s);
            var view=new MainWindow(app);

            Check(app.TalkDelay==0,"immediate by default");
            app.Settings.PadDelayMs=-10;Check(app.TalkDelay==0,"negative saved delay disabled");
            app.Settings.PadDelayMs=1501;Check(app.TalkDelay==0,"excessive saved delay disabled");
            app.SaveTalkDelay(300);
            view.TimingLayout();
            app.Start();
            await Wait(()=>app.State.Phase=="ready","isolated synthetic engine");
            Check(await app.ConnectAsync(),"simulation connected");
            await Wait(()=>app.TimingIdle,"speculative work completed");
            var pad=await app.MakeMarker();
            await Wait(()=>app.TimingIdle,"marker prepared");
            app.Play(pad);Check(app.WaitCount==0,"no waiting while disarmed");
            app.Play(pad,true);
            Check(app.WaitCount==0,"headphone preview skips delay");
            await Wait(()=>app.State.Preview,"preview started");
            app.StopPreview();await Wait(()=>!app.State.Preview,"preview stopped");
            Check(await app.ArmAsync(true),"simulation armed");
            await Wait(()=>app.State.Armed,"active");
            view.ArmedTiming();
            var clock=Stopwatch.StartNew();
            app.Play(pad);
            Check(app.TalkRemaining>0&&app.WaitCount==1,"one countdown");
            bool early=false;
            while(!await app.Marker()){
                if(clock.ElapsedMilliseconds>1300)throw new Exception("timed marker never arrived");
                await Task.Delay(1);
            }
            early=clock.ElapsedMilliseconds<299;
            Console.WriteLine("Simulated marker after "+clock.ElapsedMilliseconds+" ms for 300 ms delay.");
            Check(!early&&pad.Uses==1&&app.WaitCount==0,"measured live marker, no early marker and one play");
            app.Stop();
            await Wait(()=>app.State.Playing==0&&!app.IsPlaying(pad),"stop after marker");
            await app.BlockCold(pad);
            pad.Mode="Hold";pad.CooldownMs=1000;
            // Last marker was a direct trigger. Reset just its test cooldown.
            app.ClearTestCooldown(pad);
            app.Play(pad);app.Play(pad);
            Check(app.WaitCount==1,"cooldown ignores duplicate held launch");
            app.Release(pad);pad.CooldownMs=0;
            Check(await app.ReleaseCold(pad),"cancelled cold launch never acquired the load slot");
            Check(app.WaitCount==0,"early release cancels pending hold");
            pad.Mode="Loop";app.Play(pad);app.Play(pad);
            Check(app.WaitCount==0,"second toggle cancels before start");
            pad.Mode="Restart";app.Play(pad);app.Play(pad);
            Check(app.WaitCount==1,"new restart supersedes old wait");
            pad.Group="test";app.StopGroup(pad);
            Check(app.WaitCount==0,"group stop cancels before start");
            pad.Group="";pad.Mode="One shot";app.Play(pad);app.Play(pad);
            Check(app.WaitCount==1,"one shot does not double schedule");
            app.StopPad(pad);Check(app.WaitCount==0,"stop pad cancels pending launch");
            pad.Mode="Overlap";
            for(int i=0;i<17;i++)app.Play(pad);
            Check(app.WaitCount==16,"bounded delayed launches");
            app.Stop();Check(app.WaitCount==0,"stop clears count");
            await Task.Delay(440);
            Check(!await app.Marker()&&pad.Uses==1&&app.State.Playing==0,"no delayed playback after cancellation");
            pad.Mode="Restart";
            var hold=new Gesture{Key="Ctrl+F7",Target="Play pad",Id=pad.Id,Mode="While held"};
            var release=app.RunGesture(hold);
            Check(release!=null&&app.WaitCount==1,"paired gesture gets a wait");
            release();
            await Task.Delay(380);
            Check(pad.Uses==1&&app.WaitCount==0,"early gesture release stays silent");
            release=app.RunGesture(hold);
            await Wait(()=>app.IsPlaying(pad)&&pad.Uses==2,"held gesture starts after wait and counts on source");
            release();await Wait(()=>!app.IsPlaying(pad),"gesture release");
            var toggle=app.BindGesture(new Gesture{Target="Play pad",Id=pad.Id,Mode="Toggle",Key="Ctrl+F8"});
            toggle.Press(1);toggle.Up();Check(app.WaitCount==1,"toggle schedules wait");app.SaveTalkDelay(400);
            Check(app.WaitCount==0&&app.TalkDelay==400,"changing delay drops waiting sends");
            toggle.Press(2);toggle.Up();Check(app.WaitCount==1,"new toggle ignores cancelled owner");
            toggle.Press(3);toggle.Up();Check(app.WaitCount==0,"next toggle cancels that owner");
            app.Play(pad);app.Mute(true);
            Check(app.WaitCount==0,"mute clears immediately");
            await Wait(()=>app.State.Muted,"muted");
            app.Mute(false);await Wait(()=>!app.State.Muted,"manual unmute");
            Check(await app.ArmAsync(true),"manual rearm");await Wait(()=>app.State.Armed,"armed again");
            await Task.Delay(510);
            Check(pad.Uses==2&&app.State.Playing==0,"no revival after mute");
            app.Play(pad);Check(await app.ArmAsync(false),"disarm");
            Check(app.WaitCount==0,"disarm cancels");
            Check(await app.ArmAsync(true),"arm for sequence test");await Wait(()=>app.State.Armed,"active for scene");
            app.SaveTalkDelay(1250);
            var scene=new Scene{Id=0,Name="Timing",Duration=1750,Cues=new List<SceneCue>{new SceneCue{Id=pad.Id}}};
            Check(app.SaveScene(scene),"scene saved");
            clock.Restart();app.LaunchScene(scene.Id);
            while(!app.IsPlaying(pad)&&clock.ElapsedMilliseconds<1100){
                if(app.WaitCount!=0)throw new InvalidOperationException("scene entered direct countdown");
                await Task.Delay(10);
            }
            Check(app.IsPlaying(pad)&&pad.Uses==3&&clock.ElapsedMilliseconds<1250,"scene sends before the direct delay expires");
            Check(app.WaitCount==0,"scene bypasses direct delay");app.Stop();
            await Wait(()=>!app.IsPlaying(pad)&&app.State.Playing==0,"scene stopped");
            app.Play(pad);app.Disconnect();Check(app.WaitCount==0,"disconnect cancels");
            await Wait(()=>!app.State.Attached,"disconnected");
            app.Settings.Standalone=true;app.Settings.OutputDevice="";
            Check(app.DirectDelay(pad)==0,"headphones only");
            app.Settings.OutputDevice="simulated";
            Check(app.DirectDelay(pad)==1250,"broadcast cable uses delay");
            pad.LiveSend=0;Check(app.DirectDelay(pad)==0,"monitor-only pad skips wait");
            app.Shutdown();
            app=new Controller();app.Initialize(root,true);
            Check(app.TalkDelay==1250&&!app.State.Armed&&app.WaitCount==0,"saved delay, disarmed reopen, no waiting sends");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<Button> TalkButtons(DependencyObject root){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is Button b)yield return b;
                foreach(var sub in TalkButtons(child))yield return sub;
            }
        }
        void TalkFrame(){
            chrome.Measure(new Size(Width,Height));chrome.Arrange(new Rect(0,0,Width,Height));chrome.UpdateLayout();
            Layout();UpdateStatus(false);UpdateTiles();panelTick?.Invoke();chrome.UpdateLayout();
        }
        Button TalkButton(string key)=>TalkButtons(openPanel).Single(x=>AutomationProperties.GetName(x)==Loc.Text(key));

        internal void TimingLayout(){
            using(var target=new HwndSource(new HwndSourceParameters("Silent exercise"){WindowStyle=0,Width=1,Height=1})){
                foreach(string lang in new[]{"de","es","fr","en"}){
                    Width=lang=="en"?1140:700;Height=830;
                    Layout();RefreshBoard(true);Loc.Select(this,lang);OpenTalkTiming();TalkFrame();
                    var button=TalkButton("Hold Space or press here");
                    TalkTimingTests.Check(button.IsEnabled&&button.ActualWidth>160&&TalkButton("Save delay").IsEnabled&&
                        (lang=="en"||Loc.Text("Try the timing")!="Try the timing"),"timing layout "+lang);
                    foreach(var evt in new[]{Keyboard.PreviewKeyDownEvent,Keyboard.PreviewKeyUpEvent}){
                        var e=new KeyEventArgs(Keyboard.PrimaryDevice,target,Environment.TickCount,Key.Space){RoutedEvent=evt};
                        button.RaiseEvent(e);TalkTimingTests.Check(e.Handled,"silent practice key "+evt.Name);
                    }
                    TalkTimingTests.Check(!Live.Armed&&!Live.Attached&&app.WaitCount==0,"practice did not connect or play");
                    ClosePanel();
                }
            }
        }
        internal void ArmedTiming(){
            OpenTalkTiming();TalkFrame();
            TalkTimingTests.Check(!TalkButton("Hold Space or press here").IsEnabled,"practice unavailable while live");
            ClosePanel();
        }
    }
}
