// Feed synthetic meter values directly to the existing UI event. No engine, device, signal or audio file.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Relay
{
    internal static class SpeechLevelTests
    {
        internal static void Check(bool success,string what){
            if(!success)throw new Exception("FAIL "+what);
            Console.WriteLine("PASS "+what);
        }
        internal static double Speech(int ms){
            if(ms<1500||ms/250%5==1)return .001;
            return Media.Ratio(-24+(ms/250%3)*6);
        }
        static string TestWindow(int channel,Func<int,double> l,Func<int,double> r,int period,out double db){
            var window=new SpeechWindow(channel);
            for(int ms=0;ms<10000;ms+=period)window.Add(ms,l(ms),r(ms));
            return window.Finish(out db);
        }
        static void Validate(){
            double db;
            Check(TestWindow(1,Speech,i=>1,35,out db)==null&&Math.Abs(db+18)<.01,"left-channel active median excludes gaps and unused channel");
            Check(TestWindow(2,i=>1,Speech,40,out db)==null&&Math.Abs(db+18)<.01,"right-channel reference");
            Check(TestWindow(3,Speech,i=>0,37,out db)==null&&Math.Abs(db+24.02)<.02,"two-channel peak estimate");
            Check(TestWindow(1,i=>i==7000?1:Speech(i),i=>0,35,out db)==null&&Math.Abs(db+18)<.01,"single peak outlier does not set reference");
            Check(TestWindow(1,Speech,Speech,150,out db)!=null,"too few readings rejected");
            Check(TestWindow(1,i=>0,i=>0,35,out db)!=null,"silence rejected");
            Check(TestWindow(1,i=>.1,i=>0,35,out db)!=null,"high background rejected");
            Check(TestWindow(1,i=>i<1500?0:.1,i=>0,35,out db)!=null,"steady tone after silence rejected");
            Check(TestWindow(1,i=>i<1500?0:1,i=>0,35,out db)!=null,"clipping rejected");
            Check(TestWindow(1,i=>i<3800?Speech(i):0,i=>0,35,out db)!=null,"short speech rejected");
            Check(TestWindow(1,i=>double.NaN,i=>0,35,out db)!=null,"invalid meter rejected");
            var s=new Settings{Channel=1,SpeechLevel=new SpeechReference{Channel=1,Input="Voicemeeter",PeakDb=-18}};
            var p=new Pad{PeakDb=-3,GainDb=0};
            double value;
            Check(SpeechMatch.Estimate(s,p,3,out value)==null&&value==-18&&p.GainDb==0,"reference match is a draft calculation");
            p.PeakDb=-55;
            Check(SpeechMatch.Estimate(s,p,3,out value)==null&&value==6,"maximum 6 dB boost");
            p.GainDb=-30;
            Check(SpeechMatch.Estimate(s,p,3,out value)==null&&value==-24,"maximum relative increase 6 dB");
            p.GainDb=0;p.Normalize=true;p.Loudness=-38;
            Check(SpeechMatch.Estimate(s,p,3,out value)==null&&value==0,"normalization counts toward boost");
            p.Normalize=false;p.PeakDb=-1;p.MonitorSend=2;p.LiveSend=.01;s.LocalDb=6;
            Check(SpeechMatch.Estimate(s,p,0,out value)==null&&value+Media.Db(2)+6-1<=-6,"monitor headroom and rounding");
            p.VolumeLocked=true;
            Check(SpeechMatch.Estimate(s,p,3,out value)!=null&&value==p.GainDb,"locked pad refused");
            p.VolumeLocked=false;p.LiveSend=0;
            Check(SpeechMatch.Estimate(s,p,3,out value)!=null,"zero live send refused");
            p.LiveSend=1;s.Channel=2;
            Check(SpeechMatch.Estimate(s,p,3,out value)!=null,"channel change invalidates reference");
            s.Channel=1;s.Standalone=true;
            Check(SpeechMatch.Estimate(s,p,3,out value)!=null,"backend change invalidates reference");
            Check(Wire.Read<Settings>("{}").SpeechLevel==null,"legacy library starts without reference");
        }
        [STAThread] public static int Main(){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            int result=1;
            dispatcher.BeginInvoke(new Action(async()=>{
                var control=new Controller();
                try{
                    Validate();
                    control.SeedSpeechFixture();
                    var window=new MainWindow(control);
                    await window.SpeechFixture();
                    result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{control.CloseSpeechFixture();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
    }

    public partial class Controller
    {
        internal void SeedSpeechFixture(){
            simulated=State.Simulated=true;State.Rate=48000;State.Attached=true;State.Phase="attached";
            Settings.Channel=1;Settings.Language="en";Settings.Standalone=false;connectedRoute=RouteKey();
            db=new Storage(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Guid.NewGuid().ToString("N")+".db"));
        }
        internal void SpeechTick(double level){State.Left=level;State.Right=0;Meters?.Invoke();}
        internal SpeechReference StoredSpeech(){return Wire.Read<Settings>(db.Read("settings")).SpeechLevel;}
        internal void CloseSpeechFixture(){if(db!=null)db.Dispose();}
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<T> SpeechTree<T>(DependencyObject root) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var node=VisualTreeHelper.GetChild(root,i);
                if(node is T)yield return (T)node;
                foreach(var n in SpeechTree<T>(node))yield return n;
            }
        }
        internal async Task SpeechFixture(){
            Width=1150;Height=830;
            Action layout=()=>{
                for(int i=0;i<3;i++){
                    chrome.Measure(new Size(1150,830));
                    chrome.Arrange(new Rect(0,0,1150,830));chrome.UpdateLayout();Layout();
                }
            };
            Func<string,Button> button=name=>SpeechTree<Button>(openPanel).First(b=>AutomationProperties.GetName(b)==name);
            Action<string> press=name=>button(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Action<bool,string> check=SpeechLevelTests.Check;
            layout();OpenSpeechLevel();layout();
            check(!button("Use reference").IsEnabled&&app.Settings.SpeechLevel==null,"no automatic measurement or save");
            Live.Armed=true;panelTick();check(!button("Measure · 10 s").IsEnabled,"armed measurement disabled");
            Live.Armed=false;S.Channel=0;panelTick();check(!button("Measure · 10 s").IsEnabled,"unconfirmed channel disabled");
            S.Channel=1;panelTick();
            press("Measure · 10 s");Live.Muted=true;app.SpeechTick(.3);
            check(!button("Use reference").IsEnabled&&!button("Cancel").IsEnabled,"mute aborts measurement");
            Live.Muted=false;panelTick();press("Measure · 10 s");
            var now=Stopwatch.StartNew();
            while(now.ElapsedMilliseconds<10300){
                app.SpeechTick(SpeechLevelTests.Speech((int)now.ElapsedMilliseconds));
                await Task.Delay(32);
            }
            layout();
            check(button("Use reference").IsEnabled&&S.SpeechLevel==null,"ten-second simulated meter result requires explicit save");
            var bmp=new RenderTargetBitmap(1150,830,96,96,PixelFormats.Pbgra32);
            bmp.Render(chrome);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"speech.png")))png.Save(file);
            press("Use reference");
            check(Math.Abs(app.StoredSpeech().PeakDb+18)<.1&&!Live.Armed&&Live.Playing==0&&!Live.Recording,"reference stored without audio or live send");
            var draft=new Pad{PeakDb=-3,VolumeLocked=true};
            double gain=99;
            var panel=PanelView("Draft");
            AddSpeechMatch(panel,draft,x=>gain=x);layout();press("Match speech level");layout();
            press("Set draft gain");check(gain==99,"locked UI never sends gain callback");
            draft.VolumeLocked=false;press("Set draft gain");
            check(Math.Abs(gain+18)<.01&&!Live.Armed,"user action sets proposed gain only");
            draft.Id=10;draft.Duration=2;draft.PeakDb=-49;draft.GainDb=-30;
            OpenPad(draft);layout();press("Match speech level");layout();
            press("Set draft gain");press("Set draft gain");
            var slider=SpeechTree<Slider>(openPanel).First(x=>AutomationProperties.GetName(x)=="Gain");
            check(slider.Value==-24&&draft.GainDb==-30,"real editor hook, repeated clicks cannot stack gain");
            OpenSpeechLevel();layout();press("Clear reference");
            check(app.StoredSpeech()==null,"clear persisted reference");
            ClosePanel();
            foreach(var language in new[]{"de","fr","es"}){
                Loc.Init(this,language);
                check(Loc.Text("Speech reference")!="Speech reference"&&Loc.Text("Set draft gain")!="Set draft gain","speech translations "+language);
            }
        }
    }
}
