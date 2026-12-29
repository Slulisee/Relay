// Drives the actual panel and the synthetic SID-test pipe only. No window is shown.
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
    internal static class TransportTests
    {
        static Controller app;
        static int result=1;
        static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label+" / "+app.State.Phase+" / "+app.State.Note+" / "+app.State.Activity+
                " · B1 "+app.State.B1+" · A1 "+app.State.A1+" · "+String.Join(",",app.TransportRows().Select(r=>r.Token+"@"+r.Position+"/"+r.Frames+"("+r.Flags+")")));
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            for(int i=0;i<200&&!ready();i++)await Task.Delay(20);
            Check(ready(),label);
        }
        [STAThread] public static int Main(){
            var hidden=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{
                    app=new Controller();app.Initialize(root,true);app.Settings.Language="en";
                    await Run(root);result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{
                    app?.Shutdown();
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            }));
            Dispatcher.Run();
            return result;
        }
        static async Task Run(string root){
            var media=new Media(root);
            var pcm=new float[20*48000*2];
            for(int i=0;i<pcm.Length/2;i++)pcm[i*2]=pcm[i*2+1]=i<10*48000?.04f:.36f;
            var pad=media.Store(pcm,"Two sections",app.Boards[0],"");
            pad.Id=app.Pads[0].Id;pad.Start=1;pad.End=19;pad.Mode="Overlap";pad.MaxCopies=2;
            pad.LiveSend=1;pad.MonitorSend=0;pad.DuckUnderSpeech=false;pad.Normalize=false;
            app.Save(pad);
            var window=new MainWindow(app);
            app.Settings.Channel=1;app.Settings.Monitor=true;app.Settings.LocalDb=0;app.Settings.LiveDb=0;
            app.Start();
            await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"dedicated synthetic host");
            Check(await app.ConnectAsync()&&await app.ArmAsync(true),"connected and armed fake host");
            await Wait(()=>app.State.Armed,"synthetic signal");
            app.Play(pad);
            await Wait(()=>app.TransportRows().Count()==1,"streaming first copy");
            var first=app.TransportRows().Single();
            Check(first.Frames==18*48000,"trim-relative telemetry");
            app.Play(pad);
            await Wait(()=>app.TransportRows().Count()==2,"second copy on same pad");
            var second=app.TransportRows().Single(x=>x!=first);
            window.FixtureTransportOpen();
            window.TransportClick(first,"Pause");
            await Wait(()=>first.Paused&&!second.Paused,"button pauses one token");
            int before=first.Position;
            window.TransportValue(first,"Seek position",12*48000);
            await Task.Delay(170);
            Check(first.Position==before&&second.Position>0&&app.State.B1<.17,"pending seek stays local");
            window.TransportClick(first,"Cancel");
            Check(first.Position==before&&window.TransportSlider(first,"Seek position")==before,"cancel restores current position");
            window.TransportValue(first,"Seek position",12*48000);
            window.TransportClick(first,"Seek");
            await Wait(()=>first.Position==12*48000&&first.Paused,"commit seek on paused stream");
            window.TransportClick(first,"Resume");
            await Wait(()=>!first.Paused&&app.State.B1>.35,"new section actually audible on synthetic live output");
            window.TransportValue(first,"Copy level",500);
            await Wait(()=>first.Level==500&&app.State.B1<.32,"individual gain change");
            pad.VolumeLocked=true;
            Check(!await app.LevelItem(first.Token,1200),"volume lock blocks temporary gain");
            pad.VolumeLocked=false;
            window.TransportClick(second,"Solo");
            await Wait(()=>app.TransportRows().Any(x=>x.Solo)&&app.State.A1>.02,"private solo opens");
            var solo=app.TransportRows().Single(x=>x.Solo);
            Check(solo.Preview&&solo.SoloSource==second.Token&&app.State.A1<.08,"private route and ownership");
            window.TransportValue(solo,"Seek position",13*48000);
            window.TransportClick(solo,"Seek");
            await Wait(()=>app.State.A1>.34&&app.State.B1<.32&&second.Position<9*48000,"private seek leaves both live copies untouched");
            window.TransportClick(second,"End solo");
            await Wait(()=>!app.State.Preview&&app.State.Playing==2,"toggle solo off");
            window.TransportClick(second,"Solo");
            await Wait(()=>app.TransportRows().Any(x=>x.Solo),"reopen solo");
            window.TransportClose();
            await Wait(()=>!app.State.Preview&&app.State.Playing==2&&app.State.A1<.001,"close panel ends solo only");
            var pending=app.SoloItem(second.Token);
            app.EndTransportSolo();
            await pending;
            await Task.Delay(230);
            Check(!app.State.Preview&&app.State.Playing==2,"cancel in-flight solo");
            window.FixtureTransportOpen();
            window.TransportClick(first,"Fade stop");
            await Wait(()=>first.Fading&&first.FadeMs>0,"timed fade starts");
            Check(!await app.SeekItem(first.Token,4000),"seek cannot revive a fading token");
            await Wait(()=>app.TransportRows().Count()==1&&app.TransportRows().Single()==second,"timed fade leaves the other copy running");
            window.TransportClick(second,"Stop");
            await Wait(()=>!app.TransportRows().Any()&&!app.State.Preview,"stop individual copy");
            window.TransportClose();
            Check(!await app.SeekItem(second.Token,1000)&&pad.GainDb==0,"retired token stays retired and saved gain unmodified");
            Check(await app.ArmAsync(false),"disarm synthetic route");
        }
    }
    public sealed partial class MainWindow
    {
        static IEnumerable<T> TransportNodes<T>(DependencyObject root) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is T)yield return (T)child;
                foreach(var sub in TransportNodes<T>(child))yield return sub;
            }
        }
        void TransportLayout(){
            for(int i=0;i<3;i++){
                chrome.Measure(new Size(1150,830));
                chrome.Arrange(new Rect(0,0,1150,830));chrome.UpdateLayout();Layout();
            }
        }
        internal void FixtureTransportOpen(){
            Width=1150;Height=830;
            TransportLayout();RefreshBoard(true);OpenPlaying();TransportLayout();
            var bmp=new RenderTargetBitmap(1150,830,96,96,PixelFormats.Pbgra32);
            bmp.Render(chrome);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"transport.png")))png.Save(file);
        }
        internal void TransportClose(){ClosePanel();}
        T TransportFind<T>(TransportRow row,string control) where T:FrameworkElement{
            panelTick();TransportLayout();
            var card=TransportNodes<Border>(openPanel).Single(b=>b.Tag==row);
            return TransportNodes<T>(card).Single(x=>AutomationProperties.GetName(x)==control);
        }
        internal void TransportClick(TransportRow row,string control){
            var button=TransportFind<Button>(row,control);
            if(!button.IsEnabled)throw new Exception(control+" is disabled");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        internal void TransportValue(TransportRow row,string control,int value){
            TransportFind<Slider>(row,control).Value=value;
        }
        internal int TransportSlider(TransportRow row,string control){
            return (int)TransportFind<Slider>(row,control).Value;
        }
    }
}
