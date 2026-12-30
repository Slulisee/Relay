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
    internal static class StripUiTests
    {
        [STAThread] public static int Main(string[] args){
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"strip-ui-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            var wpf=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            int result=1;
            dispatcher.BeginInvoke((Action)(async()=>{
                var app=new Controller();
                try{
                    app.Initialize(root,true);
                    app.Settings.Language="en";app.Settings.Channel=1;
                    // Never show the window, install input hooks or connect hardware.
                    var ui=new MainWindow(app);
                    await ui.CheckStripInterface(args.Contains("--frames")?root:null);
                    result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{app.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
    }

    public sealed partial class MainWindow
    {
        static void StripAssert(bool ok,string detail){
            if(!ok)throw new InvalidOperationException(detail);
            Console.WriteLine("PASS "+detail);
        }
        async Task AwaitStrip(Func<bool> ready,string label){
            var wait=Stopwatch.StartNew();
            while(!ready()){
                if(wait.ElapsedMilliseconds>5000)throw new TimeoutException(label+" / "+Live.Note+" / "+notice.Text);
                await Task.Delay(10);
            }
            UpdateStatus(false);panelTick?.Invoke();
            StripAssert(true,label);
        }
        static IEnumerable<Button> StripButtons(DependencyObject root){
            foreach(var value in LogicalTreeHelper.GetChildren(root)){
                if(value is Button b)yield return b;
                else if(value is DependencyObject child)
                    foreach(var nested in StripButtons(child))yield return nested;
            }
        }
        static string CaptionOf(Button b)=>AutomationProperties.GetName(b);
        Button StripControl(string name)=>StripButtons(openPanel).First(b=>CaptionOf(b)==Loc.Text(name));
        static void PressStrip(Button b){
            if(!b.IsEnabled)throw new InvalidOperationException("Disabled control "+CaptionOf(b));
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void StripFrame(string dir,string key,int width=1150,int height=810){
            Width=width;Height=height;
            for(int i=0;i<3;i++){
                Layout();UpdateStatus(false);panelTick?.Invoke();
                chrome.Measure(new Size(width,height));chrome.Arrange(new Rect(0,0,width,height));chrome.UpdateLayout();
            }
            foreach(var b in new[]{arm,mute,stop}){
                if(b.ActualWidth<40||b.TransformToAncestor(chrome).Transform(new Point(b.ActualWidth,0)).X>width+1)
                    throw new Exception(key+" clipped "+CaptionOf(b));
            }
            if(dir==null)return;
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(chrome);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var f=File.Create(Path.Combine(dir,key+".png")))png.Save(f);
        }
        internal async Task CheckStripInterface(string dir){
            Width=1150;Height=810;
            Layout();UpdateStatus(true);RefreshBoard(true);
            StripAssert(app.Fake&&!IsVisible&&!S.PadsWhileMuted,"offscreen synthetic controller starts opted out");
            // Exercise presentation only, before a host exists.
            S.Standalone=true;Live.Attached=true;Live.Phase="attached";
            UpdateStatus(false);
            StripAssert(CaptionOf(arm)=="Enable Local"&&levelName.Text=="OUT"&&status.Text.Contains("Pads disarmed"),
                "standalone headphone mode retains local controls");
            S.Standalone=false;Live.Attached=false;Live.Phase="fault";Live.Muted=true;Live.Note="Fixture route fault";
            UpdateStatus(false);
            StripAssert(status.Text.Contains("App mute")&&status.Text.Contains("Route fault")&&notice.Text==Live.Note&&!arm.IsEnabled,
                "a route failure and App mute are visible together");
            Live.Phase="offline";Live.Note="";Live.Muted=false;UpdateStatus(false);
            app.Start();
            await AwaitStrip(()=>Live.Phase=="ready"&&Live.Simulated,"simulator ready");
            StripAssert(await app.ConnectAsync()&&Live.Attached,"attached to synthetic Potato");
            OpenRoutes();PressStrip(StripControl("Mute test strip"));
            await AwaitStrip(()=>Live.StripMuted&&!Live.Armed&&!Live.Muted,"strip mute keeps preview route");
            ClosePanel();
            StripFrame(dir,"preview");
            StripAssert(CaptionOf(arm)=="Preview only"&&!CanSend()&&!listen.IsEnabled&&favorites.All(b=>!b.IsEnabled),
                "preview-only UI blocks performance and microphone controls");
            PressStrip(arm);
            StripAssert(openPanel!=null&&!Live.Armed&&!StripControl("Check microphone").IsEnabled,
                "preview-only button opens setup without enabling pads");
            ClosePanel();
            var card=cells.Values.Where(c=>c.Pad!=null).OrderByDescending(c=>c.Pad.Duration).First();
            PressStrip(card.Cue);
            // The simulator supplies up to 0.1 dry signal even on a muted strip.
            // A private cue must leave that pre-master bus alone.
            await AwaitStrip(()=>Live.Preview&&Live.A1>.001&&Live.B1<=.1001&&Live.Playing==0&&!Live.Armed,
                "private cue on A1 leaves B1 within its synthetic dry range");
            app.StopPreview();
            await AwaitStrip(()=>!Live.Preview,"preview stops");
            int requests=0;
            RoutePanel(text=>{requests++;return text==StripConsent&&requests==2;});
            var option=StripControl(StripPermission+" · Off");
            PressStrip(option);
            StripAssert(requests==1&&!S.PadsWhileMuted&&CaptionOf(option).EndsWith("Off"),"declined permission stays off");
            PressStrip(option);
            StripAssert(requests==2&&S.PadsWhileMuted&&!Live.Armed&&CaptionOf(arm)=="Enable pads","permission alone never arms");
            StripAssert(!await app.ArmAsync(true)&&!Live.Armed,"normal arm cannot enter pads-only");
            StripFrame(dir,"setup");
            ClosePanel();
            PressStrip(arm);
            await AwaitStrip(()=>Live.PadsOnly&&Live.Armed&&!Live.Muted,"dedicated button enables pads-only");
            await AwaitStrip(()=>Live.B1==0,"pads-only silences the synthetic dry signal");
            StripAssert(app.CheckMuteOnExit&&CanSend()&&!CanListen()&&!app.CanHoldVoiceButton&&CaptionOf(arm)=="Disarm pads",
                "exit protection, private voice gates and explicit disarm label");
            S.PadDelayMs=275;
            StripAssert(app.DirectDelay(card.Pad)==0,"muted strip bypasses the mic lead-in delay");
            app.StartScene(new Scene{Id=1},true);
            StripAssert(app.RunningScene==null&&notice.Text==Controller.MutedStripNotice,"scene rehearsal blocked with reason");
            if(CanSend())app.Play(card.Pad);
            await AwaitStrip(()=>Live.Playing==1&&Live.B1>.001,"selected pad reaches simulated B1");
            app.Stop();await AwaitStrip(()=>Live.Playing==0,"live pad stops");
            OpenStudio();
            StripAssert(!StripControl("Try my voice").IsEnabled,"voice recording unavailable in pads-only");
            ClosePanel();
            OpenSequence(new Scene{Name="Test"});
            StripAssert(!StripControl("Rehearse").IsEnabled&&StripControl("Save scene").IsEnabled,
                "muted-strip scene editor allows edits and blocks rehearsal");
            ClosePanel();
            foreach(string code in new[]{"en","de","fr","es"}){
                S.Language=code;Loc.Select(this,code);
                S.Theme=code=="de"||code=="es"?"Graphite":"Paper";
                Ui.ApplyTheme(S,this);
                UpdateStatus(true);
                StripFrame(dir,"pads-"+code,612,520);
                ToggleCompact();StripFrame(dir,"mini-"+code,396,310);ToggleCompact();
                OpenRoutes();StripFrame(dir,"routes-"+code);
                StripAssert(CaptionOf(arm)==Loc.Text("Disarm pads")&&status.Text.Contains(Loc.Text("Pads only"))&&
                    StripControl(StripPermission+" · On").IsEnabled&&StripControl("Unmute test strip").IsEnabled&&
                    (code=="en"||StripConsent.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).All(t=>t!=Loc.Text(t))),
                    code+" localized warning, controls and compact-width layout");
                ClosePanel();
            }
            S.Language="en";Loc.Select(this,"en");UpdateStatus(true);
            PressStrip(arm);
            await AwaitStrip(()=>Live.Muted&&!Live.Armed&&!Live.PadsOnly,"disarm latches App mute");
            StripAssert(!arm.IsEnabled&&mute.IsEnabled&&status.Text=="App mute","app mute takes precedence over strip status");
            PressStrip(mute);
            await AwaitStrip(()=>!Live.Muted&&Live.StripMuted&&!Live.Armed,"explicit unmute leaves pads off");
            OpenRoutes();PressStrip(StripControl("Unmute test strip"));
            await AwaitStrip(()=>!Live.StripMuted&&!Live.Armed,"unmuting test strip restores the normal route disarmed");
            ClosePanel();
            StripAssert(CaptionOf(arm)=="Enable B1"&&favorites.All(b=>b.IsEnabled)&&!IsVisible,"normal B1 controls restored");
            StripAssert(app.DirectDelay(card.Pad)==275,"unmuted input restores the chosen mic delay");
        }
    }
}
