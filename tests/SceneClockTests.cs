using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {
        internal Pad ClockMarker(string name,float level){
            var x=Enumerable.Repeat(level,24000).ToArray();
            var pad=media.Store(x,name,Boards[0],"synthetic");
            pad.Mode="Loop";pad.DuckUnderSpeech=pad.Normalize=false;
            pad.FadeInMs=pad.FadeOutMs=pad.GainDb=0;
            Append(new List<Pad>{pad},Boards[0]);return pad;
        }
        internal Task ClockEvict(Pad p){return loader.Send("UNLOAD",p.Id);}
        internal Task ClockPin(Pad p){return Load(p,p.Id,pin:true);}
        internal bool ClockIdle=>preloading==null;
        internal bool Submitting=>sequence?.Clock!=null&&!sequence.Clock.Submitted;
        internal async Task BlockClock(Pad p){await loading.WaitAsync();loaded.Remove(p.Id);}
        internal void UnblockClock(){loading.Release();}
    }

    internal static class SceneClockTests
    {
        static Controller app;
        static int result=1;
        [STAThread] static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        internal static void Check(bool success,string label){
            if(!success)throw new InvalidOperationException("FAIL "+label+" / "+app.State.Phase+" / "+app.State.Note);
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<5000)await Task.Delay(14);
            Check(ready(),label);
        }
        static async Task Run(){
            Check(MainWindow.RulerTime(416,8,1000)==0&&MainWindow.RulerTime(416,108,1000)==250&&
                MainWindow.RulerTime(416,410,1000)==999,"ruler ticks and right boundary");
            Check(MainWindow.NudgeTime(101,1000,true,false)==102&&MainWindow.NudgeTime(101,1000,false,true)==91&&
                MainWindow.NudgeTime(0,1000,false,true)==0&&MainWindow.NudgeTime(996,1000,true,true)==999,
                "time nudges by 1 and 10 ms stop at scene bounds");
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);app.Settings.Language="en";
            app.Settings.GlobalKeys=false;app.Settings.Center=app.Settings.Listen=false;app.Settings.LiveDb=0;
            app.Notify+=s=>Console.WriteLine("notice | "+s);
            var first=app.ClockMarker("First",.125f);
            var second=app.ClockMarker("Second",.0625f);
            var plan=new Scene{Name="Precise",Duration=1000,AudioClock=true,Cues={
                new SceneCue{Id=first.Id},
                new SceneCue{Id=second.Id,At=101},
                new SceneCue{Kind="Ramp",Id=first.Id,At=223,LevelPermille=500,RampMs=12},
                new SceneCue{Kind="Stop",Id=second.Id,At=407}
            }};
            Check(!Wire.Read<Scene>("{\"Name\":\"Legacy\"}").AudioClock,"existing scene defaults to desktop clock");
            Check(app.SaveScene(plan)&&plan.Copy().AudioClock,"save and copy audio clock preference");
            var changed=plan.Copy();changed.Cues.Add(new SceneCue{Kind="Voice",Id=1});
            Check(app.SceneIssue(changed)!=null,"reject unavailable voice timing before launch");
            changed.AudioClock=false;
            Check(app.SceneIssue(changed)==null,"regular clock still accepts voice cues");
            first.VolumeLocked=true;
            Check(app.SceneIssue(plan)!=null,"honor a level lock");
            first.VolumeLocked=false;first.CooldownMs=200;
            Check(app.SceneIssue(plan)!=null,"explicit cooldown conflict");
            first.CooldownMs=0;first.SceneVoice=1;
            Check(app.SceneIssue(plan)!=null,"explicit linked voice conflict");
            first.SceneVoice=-1;
            double saved=first.Duration;first.Duration=10;
            Check(app.SceneIssue(plan)!=null,"long file rejected before transmission");
            first.Duration=saved;
            new MainWindow(app).ClockEditor(plan);
            app.Start();
            await Wait(()=>app.Fake&&app.State.Phase=="ready"&&app.State.Simulated,"isolated simulator");
            Check(await app.ConnectAsync(),"simulated connection");
            await Wait(()=>app.ClockIdle,"initial preparation");
            app.StartScene(plan,false);Check(app.RunningScene==null,"disarmed clock start rejected");
            app.StartScene(plan,true);
            await Wait(()=>app.State.Preview&&app.State.Playing==0&&!app.State.Armed,"regular private rehearsal on a clocked scene");
            app.CancelScene();await Wait(()=>!app.State.Preview,"stop private preview");
            Check(await app.ArmAsync(true),"enable synthetic output");
            await Wait(()=>app.State.Armed&&app.State.Rate==48000,"48 kHz host");
            await app.ClockEvict(first);
            app.LaunchScene(plan.Id);
            await Wait(()=>app.RunningScene==null,"evicted clip refuses the batch without partial playback");
            Check(app.State.Playing==0&&first.Uses==0&&second.Uses==0,"rejected batch consumes no trigger");
            app.LaunchScene(plan.Id);
            await Wait(()=>app.IsPlaying(first)&&first.Uses==1,"retry reloads a previously evicted sound");
            app.CancelScene();await Wait(()=>app.State.Playing==0,"cancel before the next performance");
            int firstCount=first.Uses,secondCount=second.Uses;
            await app.ClockPin(first);await app.ClockPin(second);
            var capture=app.CheckMix(ReviewTap.Mix,2);
            await Wait(()=>app.CheckSeconds>.15,"start capturing generated mix");
            app.LaunchScene(plan.Id);
            Check(app.HasScene(plan.Id)&&!app.Submitting,"warm submission before dispatcher stall");
            Thread.Sleep(500);
            await Wait(()=>app.IsPlaying(first)&&!app.IsPlaying(second)&&app.TransportRows().Any(t=>t.Level==500),
                "correct surviving loop after dispatcher resumes");
            await Wait(()=>app.RunningScene==null&&app.State.Playing==0,"native duration releases scene");
            var take=await capture;
            try{
                var x=take.Mix.Samples;
                int at=1;while(at<x.Length&&x[at]<.1f)at+=2;
                Check(at+2*48500<x.Length,"complete stereo timing marker");
                Func<int,float> right=frame=>x[at+frame*2];
                // The simulated right mic contains a 0.00005 sine. Allow
                // for it plus 16-bit quantization. Frame locations stay exact.
                Func<int,double,bool> near=(i,v)=>Math.Abs(right(i)-v)<=.000080;
                Check(near(0,.125)&&near(4847,.125)&&near(4848,.1875),"odd cue enters at frame 4848 under a 500 ms UI stall");
                Check(near(10703,.1875)&&near(10704,.1875-.0625/576)&&near(11279,.125),"12 ms fade reaches target on sample 576");
                Check(near(19536,.125)&&near(19537,.125-.0625/144)&&near(19680,.0625),"stop fades one pad at 407 ms");
                Check(near(48000,.0625)&&near(48001,.0625-.0625/144)&&near(48144,0),"native end on frame 48000 then 3 ms release");
                for(int f=0;f<48500;f++){
                    double a=.125-.0625*Math.Min(1,Math.Max(0,(f-10703)/576.0));
                    double b=f<4848?0:.0625;
                    if(!near(f,a*Math.Min(1,Math.Max(0,(48144-f)/144.0))+b*Math.Min(1,Math.Max(0,(19680-f)/144.0))))
                        throw new Exception("Unexpected mix at frame "+f+" amplitude="+right(f));
                }
                Check(true,"all 48500 positions agree with the reference mix");
            }finally{take.Clear();}
            Check(first.Uses==firstCount+1&&second.Uses==secondCount+1,"uses include short clips missed by a poll");
            var held=plan.Copy();held.Id=100;held.Hold=true;held.Duration=1800;
            held.Cues=new List<SceneCue>{new SceneCue{Id=first.Id},new SceneCue{At=1200,Id=second.Id}};
            held.Cues.Insert(1,new SceneCue{Kind="Prompt",Prompt="Wait for it",ShowMs=350,At=77});
            app.StartScene(held,false);
            await Wait(()=>app.ScenePrompt=="Wait for it"&&app.State.Playing==1,"prompt follows the running timeline");
            await Wait(()=>app.ScenePrompt==null&&app.HasScene(held.Id),"expired prompt clears before the next cue");
            app.Voice(0);
            Check(app.HasScene(held.Id),"Clean leaves a scheduled bed playing");
            app.CancelScene(held.Id);
            await Wait(()=>app.State.Playing==0,"individual cancellation");
            int uses=second.Uses;
            await app.BlockClock(first);
            try{
                app.StartScene(plan,false);
                Check(app.Submitting,"delayed load holds all cues");
                app.StopPad(first);
                Check(app.RunningScene==null,"Stop pad while loading cancels submission");
            }finally{app.UnblockClock();}
            await Task.Delay(180);
            Check(app.State.Playing==0&&second.Uses==uses,"no queued second cue after cancellation");
            await app.ClockPin(first);
            app.StartScene(held,false);
            await Wait(()=>app.IsPlaying(first),"active bed before an edit");
            var edit=first.Clone();edit.VolumeLocked=true;
            Check(app.TrySavePad(edit)&&app.RunningScene==null,"editing a scheduled pad cancels the old mix");
            await Wait(()=>app.State.Playing==0&&app.ClockIdle,"no old sound after edit");
            app.StartScene(held,false);
            await Wait(()=>app.State.Playing==1,"second performance");
            app.Mute(true);
            await Wait(()=>app.State.Muted&&app.RunningScene==null&&app.State.Playing==0,"mute releases current and future cues");
            app.Shutdown();app=new Controller();app.Initialize(root,true);
            Check(app.Settings.Scenes.Single(s=>s.Id==plan.Id).AudioClock&&app.RunningScene==null,
                "restart restores preference without a pending run");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<T> ClockNodes<T>(DependencyObject root) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is T)yield return (T)child;
                foreach(var c in ClockNodes<T>(child))yield return c;
            }
        }
        internal void ClockEditor(Scene scene){
            Width=1140;Height=930;Live.Note="";Layout();RefreshBoard(true);
            Action render=()=>{
                chrome.Measure(new Size(Width,Height));chrome.Arrange(new Rect(0,0,Width,Height));
                chrome.UpdateLayout();Layout();UpdateStatus(false);panelTick?.Invoke();chrome.UpdateLayout();
            };
            foreach(string language in new[]{"de","fr","es","en"}){
                Loc.Select(this,language);
                var draft=scene.Copy();OpenSequence(draft);render();
                string title=Loc.Text("Audio clock");
                var toggle=ClockNodes<Button>(openPanel).Single(b=>AutomationProperties.GetName(b).StartsWith(title,StringComparison.Ordinal));
                SceneClockTests.Check((language=="en"||title!="Audio clock")&&toggle.IsEnabled&&toggle.Focusable,
                    "localized keyboard switch "+language);
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));render();
                SceneClockTests.Check(!draft.AudioClock&&scene.AudioClock,"regular timing in draft only "+language);
                toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));render();
                SceneClockTests.Check(draft.AudioClock,"audio timing restored "+language);
                var bmp=new RenderTargetBitmap((int)Width,(int)Height,96,96,PixelFormats.Pbgra32);
                bmp.Render(chrome);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                using(var f=File.Create(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"clock-"+language+".png")))png.Save(f);
                var marker=ClockNodes<Canvas>(openPanel).Single(c=>c.Tag==draft.Cues[2]);
                marker.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){
                    RoutedEvent=UIElement.MouseLeftButtonDownEvent});render();
                var field=ClockNodes<TextBox>(openPanel).Single(x=>AutomationProperties.GetName(x)==Loc.Text("Cue start in milliseconds"));
                SceneClockTests.Check(field.Text=="223"&&ClockNodes<Slider>(openPanel).Any(x=>x.Value==500),
                    "timeline selects the correct fade "+language);
                ClosePanel();
            }
        }
    }
}
