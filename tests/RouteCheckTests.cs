using System;
using System.IO;
using System.Threading;
using System.Globalization;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Relay
{
    internal static class RouteCheckTests
    {
        internal static void Check(bool ok,string name)
        {
            if(!ok)throw new Exception(name);
            Console.WriteLine("PASS "+name);
        }
        static B1Report Read(string fixture,bool levels=false)
        {
            using(var child=Process.Start(new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayRouteCheck.exe"),(levels?"--levels-fixture ":"--fixture ")+fixture){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true
            })){
                if(!child.WaitForExit(3000)||child.ExitCode!=0)throw new Exception("Fixture failed");
                return B1Report.Parse(child.StandardOutput.ReadToEnd());
            }
        }
        [STAThread] public static int Main()
        {
            try{
                CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("de-DE");
                var active=B1Report.Query(true,true,CancellationToken.None);
                Check(active.Status=="ok"&&active.Sessions==3&&active.Clients==2&&!active.Partial&&active.Peak==.5,
                    "fixture peak maximum, duplicate clients, inactive sessions, locale");
                Check(!active.NearFullScale&&new B1Report{Peak=1}.NearFullScale&&
                    new B1Report{Peak=.989}.NearFullScale&&!new B1Report{Peak=.988}.NearFullScale,
                    "warning at minus 0.1 dBFS with adjacent levels");
                var idle=B1Report.Query(false,true,CancellationToken.None);
                Check(idle.InputDb==0&&!idle.InputMuted&&active.InputDb==-6.25&&!active.InputMuted,"Windows gain in dB, invariant decimal, unmuted");
                Check(Read("muted",true).InputMuted&&Read("muted",true).InputDb==-18,"endpoint mute distinct from gain");
                Check(!Read("partial",true).InputDb.HasValue&&!Read("idle").InputDb.HasValue,"unavailable gain and old reports never imply unity");
                foreach(string suffix in new[]{"1","1\tNaN","-\t0","1\t-","2\t0","0\t-201","0\t101","1\t0\t0"}){
                    try{B1Report.Parse("RelayRoute2\tok\t0\t0\t0\t-1\t"+suffix);throw new Exception("Invalid endpoint level accepted");}
                    catch(InvalidDataException){}
                }
                Check(idle.Status=="ok"&&idle.Sessions==0&&idle.Clients==0&&idle.Peak==-1,"fixture no active sessions, meter skipped");
                Check(Read("quiet").Peak==0,"quiet meter distinct from unavailable");
                var partial=Read("partial");
                Check(partial.Partial&&partial.Sessions==1&&partial.Clients==0&&partial.Peak==-2,"partial count, unknown process, missing meter");
                foreach(var status in new[]{"unavailable","missing","ambiguous"})Check(Read(status).Status==status,status);
                int errors=0;
                foreach(string invalid in new[]{"","RelayRoute1\tok\t0\t1\t0\t0","RelayRoute1\tok\t1\t1\t0\tNaN","RelayRoute1\twrong\t1\t1\t0\t0"}){
                    try{B1Report.Parse(invalid);}catch(InvalidDataException){errors++;}
                }
                Check(errors==4,"malformed output rejected");
                bool cancelled=false;
                try{B1Report.Query(true,true,new CancellationToken(true));}
                catch(OperationCanceledException){cancelled=true;}
                Check(cancelled,"cancelled before launch");
                var runtime=new Application();
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                var controller=new Controller();
                controller.RouteFixtureOnly();
                new MainWindow(controller).RunRouteFixture();
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
    // Neither Initialize nor Start runs. No audio devices or real endpoint objects are used.
    public partial class Controller
    {
        internal void RouteFixtureOnly(){simulated=State.Simulated=true;Settings.Language="en";}
    }
    public sealed partial class MainWindow
    {
        static IEnumerable<T> RouteChildren<T>(DependencyObject root) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var node=VisualTreeHelper.GetChild(root,i);
                if(node is T)yield return (T)node;
                foreach(var n in RouteChildren<T>(node))yield return n;
            }
        }
        internal void RunRouteFixture(){
            Width=1150;Height=830;
            RouteCheckTests.Check(app.Fake&&!Live.Attached,"offscreen synthetic panel");
            Layout();OpenRouteCheck();
            Action pump=()=>{
                chrome.Measure(new Size(1150,830));
                chrome.Arrange(new Rect(0,0,1150,830));chrome.UpdateLayout();Layout();
                var frame=new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,(Action)(()=>frame.Continue=false));
                Dispatcher.PushFrame(frame);
            };
            Action<string> wait=text=>{
                var timer=Stopwatch.StartNew();
                while(timer.ElapsedMilliseconds<4000){
                    pump();
                    if(RouteChildren<TextBlock>(openPanel).Any(x=>x.Text==text))return;
                    Thread.Sleep(10);
                }
                throw new TimeoutException(text);
            };
            wait("No active sessions reported");
            RouteChildren<Button>(openPanel).First(b=>AutomationProperties.GetName(b)=="Peak · 1 s").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            wait("-6.02 dBFS");wait("-6.25 dB");pump();
            RouteCheckTests.Check(!Live.Attached&&!Live.Armed&&!Live.Recording,"simulated peak display leaves route disconnected");
            var bmp=new RenderTargetBitmap(1150,830,96,96,PixelFormats.Pbgra32);
            bmp.Render(chrome);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture.png")))png.Save(file);
            ClosePanel();
            foreach(var language in new[]{"de","fr","es"}){
                Loc.Init(this,language);
                RouteCheckTests.Check(Loc.Text("Check B1")!="Check B1"&&Loc.Text("Active sessions")!="Active sessions"&&Loc.Text("Windows input level")!="Windows input level","route translations "+language);
            }
        }
    }
}
