// Isolated fake Relay engine and an off-screen WPF tree, never registered with Windows.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Relay
{
    internal static class PadPlaybackTests
    {
        static Controller app;
        static int result=1;
        internal static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label+" / "+app.State.Phase+" / "+app.State.Note+" / "+app.State.Activity);
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            for(int i=0;i<200&&!ready();i++)await Task.Delay(20);
            Check(ready(),label);
        }
        [STAThread] public static int Main(string[] args){
            var hidden=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{
                    app=new Controller();app.Initialize(root,true);app.Settings.Language="en";
                    await Run(root,args.Contains("--visual-only"));result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{
                    app?.Shutdown();
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            }));
            Dispatcher.Run();
            return result;
        }
        static async Task Run(string root,bool visualOnly){
            var legacy=Wire.Read<Pad>("{\"Name\":\"old\",\"Duration\":1,\"Pan\":0.4}");
            Controller.Sanitize(legacy);
            Check(legacy.LiveSend==1&&legacy.MonitorSend==1&&legacy.DuckUnderSpeech&&!legacy.VolumeLocked&&legacy.OtherPads==0&&legacy.LoopCrossfadeMs==0&&legacy.Pan==.4,
                "old library and pack defaults");
            var invalid=new Pad{Duration=1,LiveSend=9,MonitorSend=-1,OtherPads=8,LoopCrossfadeMs=1000};
            Controller.Sanitize(invalid);
            Check(invalid.LiveSend==2&&invalid.MonitorSend==0&&invalid.OtherPads==0&&invalid.LoopCrossfadeMs==200,"send and overlap sanitization");
            var media=new Media(root);
            var pcm=new float[19200];
            for(int i=0;i<pcm.Length/2;i++){pcm[2*i]=.22f;pcm[2*i+1]=-.24f;}
            var local=media.Store(pcm,"Headphone loop",app.Boards[0],"");
            local.Id=app.Pads[0].Id;local.Group="Live cues";local.SceneVoice=3;
            local.Mode="Loop";local.VolumeLocked=true;local.LiveSend=0;local.MonitorSend=1.5;
            local.Pan=.25;local.LoopCrossfadeMs=35;local.DuckUnderSpeech=false;
            app.Save(local);
            var batch=local.Clone();
            batch.VolumeLocked=false;batch.GainDb=9;batch.Normalize=true;batch.LiveSend=1;batch.Pan=-1;batch.MonitorSend=.1;
            batch.Tags="kept";
            app.Bulk(new List<Pad>{batch},new List<int>());
            var saved=app.Pads.Single(p=>p.Id==local.Id);
            Check(saved.VolumeLocked&&saved.GainDb==0&&!saved.Normalize&&saved.LiveSend==0&&saved.MonitorSend==1.5&&saved.Pan==.25&&saved.Tags=="kept",
                "locked mix resists batch level changes while accepting unrelated edits");
            var clone=Wire.Read<Pad>(Wire.Json(saved));
            Check(clone.LoopCrossfadeMs==35&&clone.MonitorSend==1.5&&!clone.DuckUnderSpeech&&clone.VolumeLocked,"pad mix serialization");
            var window=new MainWindow(app);
            window.PadFixture(saved);
            if(visualOnly)return;
            var live=local.Clone();
            live.Id=app.Pads[1].Id;live.Name="Live loop";live.LiveSend=1;live.MonitorSend=0;
            live.VolumeLocked=false;live.SceneVoice=-1;live.Group="OTHER";live.OtherPads=1;
            app.Save(live);
            app.Settings.Channel=1;app.Settings.Monitor=true;app.Settings.LocalDb=-6;
            app.Start();
            await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"dedicated synthetic host");
            Check(await app.ConnectAsync(),"connected disarmed");
            int draft=app.PreviewDraft(local,true);
            await Wait(()=>app.State.Preview&&app.State.A1>.06,"private repeating audition");
            await Task.Delay(480);
            Check(app.State.Preview&&app.State.Playing==0&&app.State.Voice==0,"loop cue crosses multiple boundaries");
            Check(await app.ArmAsync(true),"armed simulator");
            await Wait(()=>app.State.Armed&&app.State.Preview&&Math.Abs(app.State.Left-app.State.B1)<1e-5,"arming preserves B1 during audition");
            app.StopDraft(draft);
            await Wait(()=>!app.State.Preview,"stop owned cue");
            app.Play(local);
            await Wait(()=>app.State.Playing==1&&app.State.A1>.12&&Math.Abs(app.State.Left-app.State.B1)<1e-5&&app.State.Voice==0,
                "local-only pad bypasses voice and keeps B1 unchanged");
            app.Play(live);
            await Wait(()=>app.State.Playing==2&&app.State.A1<.0001&&app.State.B1>.19,"mute gate suppresses the bed while live pad plays");
            app.StopGroup(new Pad{Group=" other "});
            await Wait(()=>app.State.Playing==1&&app.State.A1>.12&&app.State.B1<.1,"case-insensitive group stop restores the bed");
            live.OtherPads=2;app.Play(live);
            await Wait(()=>app.State.Playing==1&&!app.IsPlaying(local)&&app.IsPlaying(live)&&app.State.B1>.19,"stop others retires bed");
            app.StopGroup(live);
            await Wait(()=>app.State.Playing==0,"stop saved group");
            app.Play(local);app.StopGroup(local);await Task.Delay(320);
            Check(!app.IsPlaying(local)&&app.State.Playing==0,"stop group cancels a pending trigger");
            Check(await app.ArmAsync(false),"disarm synthetic route");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<T> PadNodes<T>(DependencyObject root) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is T)yield return (T)child;
                foreach(var sub in PadNodes<T>(child))yield return sub;
            }
        }
        internal void PadFixture(Pad pad){
            Width=1150;Height=830;
            Action layout=()=>{
                for(int i=0;i<3;i++){
                    chrome.Measure(new Size(1150,830));
                    chrome.Arrange(new Rect(0,0,1150,830));chrome.UpdateLayout();Layout();
                }
            };
            layout();RefreshBoard(true);OpenPad(pad);layout();
            Func<string,Slider> slider=name=>PadNodes<Slider>(openPanel).First(s=>AutomationProperties.GetName(s)==name);
            var locked=PadNodes<Button>(openPanel).First(x=>AutomationProperties.GetName(x).StartsWith("Volume lock"));
            PadPlaybackTests.Check(!slider("Gain").IsEnabled&&!slider("Headphone send").IsEnabled&&!slider("Live send").IsEnabled&&
                !slider("Headphone pan").IsEnabled&&slider("Loop crossfade").IsEnabled,"editor protects gain, sends and pan while allowing loop adjustment");
            locked.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PadPlaybackTests.Check(slider("Live send").IsEnabled&&slider("Headphone pan").IsEnabled,"editor unlock");
            slider("Live send").Value=.35;
            panelScroll.ScrollToVerticalOffset(340);layout();
            var bmp=new RenderTargetBitmap(1150,830,96,96,PixelFormats.Pbgra32);
            bmp.Render(chrome);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture.png")))png.Save(file);
            ClosePanel();
            PadPlaybackTests.Check(pad.VolumeLocked&&pad.LiveSend==0,"cancel leaves saved pad unchanged");
            foreach(string language in new[]{"de","fr","es"}){
                Loc.Init(this,language);
                PadPlaybackTests.Check(Loc.Text("Live send")!="Live send"&&Loc.Text("Loop crossfade")!="Loop crossfade","pad translations "+language);
            }
            Loc.Init(this,"en");
        }
    }
}
