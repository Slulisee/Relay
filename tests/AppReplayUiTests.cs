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
    public partial class Controller
    {
        // Synchronous display fixtures only. Do not start a performance, send
        // transport commands, change saved settings or wait for device I/O.
        internal void DisplayTransport(string kind,Action draw){
            const string title="Save · Preview";
            var cue=new SceneRun{Plan=new Scene{Name=title}};
            if(kind=="scene")activeScenes.Add(cue);
            if(kind=="setlist")performance=new Performance{List=new Setlist{Name=title},First=false};
            if(kind=="talk")talkWaits.Add(-1,new WaitingPad{Due=time.ElapsedMilliseconds+1200});
            try{draw();}
            finally{
                if(kind=="scene")activeScenes.Remove(cue);
                if(kind=="setlist")performance=null;
                if(kind=="talk"){talkWaits[-1].Cancel.Dispose();talkWaits.Remove(-1);}
            }
        }
    }

    internal static class AppReplayUiTests
    {
        [STAThread] public static int Main(string[] args){
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"app-replay-ui-"+Guid.NewGuid().ToString("N"));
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
                    await ui.CheckAppReplayInterface(args.Contains("--frames")?root:null);
                    result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{app.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
    }

    public sealed partial class MainWindow
    {
        static void AppReplayAssert(bool ok,string detail){
            if(!ok)throw new InvalidOperationException(detail);
            Console.WriteLine("PASS "+detail);
        }
        async Task AwaitAppReplay(Func<bool> ready,string label){
            var wait=Stopwatch.StartNew();
            while(!ready()){
                if(wait.ElapsedMilliseconds>5000)throw new TimeoutException(label+" / "+Live.Note+" / "+notice.Text);
                await Task.Delay(10);
            }
            UpdateStatus(false);panelTick?.Invoke();
            AppReplayAssert(true,label);
        }
        static IEnumerable<T> AppReplayNodes<T>(DependencyObject root) where T:DependencyObject{
            foreach(var value in LogicalTreeHelper.GetChildren(root)){
                if(value is T found)yield return found;
                if(value is DependencyObject child)
                    foreach(var nested in AppReplayNodes<T>(child))yield return nested;
            }
        }
        bool AppReplayText(string label)=>AppReplayNodes<TextBlock>(openPanel).Any(x=>x.Text==label&&x.Visibility==Visibility.Visible);
        static string AppReplayCaption(Button b)=>AutomationProperties.GetName(b);
        Button AppReplayControl(string name)=>AppReplayNodes<Button>(openPanel).First(b=>AppReplayCaption(b)==Loc.Text(name));
        static void PressAppReplay(Button b){
            if(!b.IsEnabled)throw new InvalidOperationException("Disabled control "+AppReplayCaption(b));
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void AppReplayFrame(string dir,string key,int width=1150,int height=810){
            Width=width;Height=height;
            for(int i=0;i<3;i++){
                Layout();UpdateStatus(false);panelTick?.Invoke();
                chrome.Measure(new Size(width,height));chrome.Arrange(new Rect(0,0,width,height));chrome.UpdateLayout();
            }
            foreach(var b in new[]{arm,mute,stop}){
                if(b.ActualWidth<40||b.TransformToAncestor(chrome).Transform(new Point(b.ActualWidth,0)).X>width+1)
                    throw new Exception(key+" clipped "+AppReplayCaption(b));
            }
            if(dir==null)return;
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(chrome);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var f=File.Create(Path.Combine(dir,key+".png")))png.Save(f);
        }
        internal async Task CheckAppReplayInterface(string dir){
            Width=1150;Height=810;
            Layout();UpdateStatus(true);RefreshBoard(true);
            AppReplayAssert(app.Fake&&!IsVisible,"synthetic profile and hidden visual tree");
            int failures=0;
            void CheckStatus(string code,string kind,params string[] expected){
                string value=status.Text;
                bool ok=(!app.AppReplayActive||value.Contains(Loc.Text("App replay")))&&expected.All(value.Contains)
                    &&(string)status.ToolTip==value&&AutomationProperties.GetHelpText(status)==value;
                // Use the window's actual WPF text metrics. Display-mode glyph
                // widths can differ enough from ideal text to clip a whole word.
                var measure=new TextBlock{Text=value,FontFamily=status.FontFamily,FontSize=status.FontSize,
                    FontStyle=status.FontStyle,FontWeight=status.FontWeight,FontStretch=status.FontStretch};
                TextOptions.SetTextFormattingMode(measure,TextOptions.GetTextFormattingMode(status));
                measure.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                if(measure.DesiredSize.Width>status.ActualWidth||measure.DesiredSize.Height>status.ActualHeight+1)ok=false;
                if(!ok)failures++;
                Console.WriteLine((ok?"PASS ":"FAIL ")+code+" "+kind+" "+value.Replace("\n"," / ")+" needed="+measure.DesiredSize.Width+" width="+status.ActualWidth+" height="+status.ActualHeight);
            }
            void CheckTransport(string code){
                var previousOutput=S.OutputDevice;
                bool previousPlatform=S.Standalone,simulation=Live.Simulated,voiceLock=S.VoiceLock;
                int neural=Live.Neural;
                string phase=Live.Phase;
                string T(string s)=>Loc.Text(s);
                void Frame(string kind,params string[] text){
                    int w=compact?396:1150,h=compact?310:810;
                    string key=(compact?"mini-":"normal-")+kind;
                    app.DisplayTransport(kind,()=>AppReplayFrame(compact||code=="de"||code=="es"?dir:null,key+"-"+code,w,h));
                    CheckStatus(code,key,text);
                }
                try{
                    // Set presentation flags synchronously. The host remains fake.
                    Live.Simulated=false;S.Standalone=false;
                    Live.Recording=true;Frame("mic",T("●  Recording mic"));
                    Live.Loopback=true;Frame("app",T("●  Recording app"));
                    Live.Recording=Live.Loopback=false;
                    Live.Muted=true;Live.Phase="fault";
                    Frame("mute-fault",T("App mute"),T("Route fault"));
                    Live.Muted=false;Live.Phase=phase;
                    Live.StripMuted=true;Frame("strip",T("Mic strip muted"));
                    Live.Simulated=true;Frame("sim-strip",T("Simulation"),T("Mic strip muted"));
                    Live.PadsOnly=Live.Armed=true;
                    Frame("pads-only",T("Simulation"),"B1",T("Pads only"));
                    Live.StripMuted=Live.Simulated=Live.PadsOnly=false;
                    Live.Armed=true;Live.Voice=1;
                    Frame("b1",T("Dispatch"),T("B1 active"));
                    Live.Preview=true;Live.Playing=3;
                    Frame("playing",T("Dispatch"),T("B1 active"),T("Preview"),T("3 playing"));
                    Live.Preview=false;Live.Playing=0;
                    Frame("talk",T("Hold talk")," ms",T("Dispatch"),T("B1 active"));
                    Frame("scene",T("Scene"),"Save · Preview");
                    Frame("setlist",T("Setlist"),"Save · Preview");
                    Live.Voice=0;Live.VoiceWaiting=true;
                    Frame("waiting",T("Speech muted"),T("Voice lock"),T("B1 active"));
                    Live.VoiceWaiting=false;Live.Voice=24;Live.Neural=2;S.VoiceLock=true;
                    Frame("paused",T("My timbre"),T("Voice paused"),T("reselect to retry"));
                    S.VoiceLock=false;
                    Frame("fallback",T("My timbre"),T("Radio fallback"),T("reselect to retry"));
                    Live.Voice=1;Live.Neural=neural;S.VoiceLock=voiceLock;
                    S.Standalone=true;S.OutputDevice="test";
                    Frame("output",T("Dispatch"),T("Output active"));
                    S.OutputDevice="";
                    Frame("monitor",T("Dispatch"),T("Headphones only"));
                    Live.Simulated=true;Live.Voice=6;
                    Frame("sim-monitor",T("Simulation"),T("Underwater"),T("Headphones only"));
                }finally{
                    Live.Muted=Live.Recording=Live.Loopback=Live.Armed=Live.Preview=Live.StripMuted=false;
                    Live.Voice=Live.Playing=0;Live.Phase=phase;Live.Simulated=simulation;
                    Live.PadsOnly=false;Live.Neural=neural;S.VoiceLock=voiceLock;
                    S.Standalone=previousPlatform;S.OutputDevice=previousOutput;
                }
            }
            int original=app.Pads.Count;
            CaptureSource source;
            using(var own=Process.GetCurrentProcess())source=new CaptureSource{
                Name=own.ProcessName,Pid=own.Id,Created=own.StartTime.ToUniversalTime().ToFileTimeUtc()
            };
            Action<Action<CaptureSource>> pick=apply=>apply(source);
            Button SelectButton()=>AppReplayControl("Application to record · Choose an app…");
            void Press(string title)=>PressAppReplay(AppReplayControl(title));
            void Open(){
                ShowCapture(CapturePage.Mic,pick);
                Press("App replay");
            }
            app.Start();
            await AwaitAppReplay(()=>Live.Phase=="ready"&&Live.Simulated,"simulator ready");
            Open();PressAppReplay(SelectButton());
            AppReplayAssert(!AppReplayControl("Start app replay").IsEnabled&&
                AppReplayText("Connect audio and turn off mic replay first."),"disconnected replay blocked");
            Press("App");PressAppReplay(SelectButton());
            AppReplayAssert(AppReplayControl("Record app").IsEnabled&&!Live.Recording,"one-shot app capture still accessible offline");
            Press("Mic");
            AppReplayAssert(!AppReplayControl("Record mic").IsEnabled&&AppReplayControl("Mix check").IsEnabled,
                "original microphone controls remain on first tab");
            AppReplayAssert(await app.ConnectAsync()&&Live.Attached,"attached to synthetic Potato");
            OpenCapture();Press("App replay");PressAppReplay(SelectButton());
            AppReplayAssert(!app.AppReplayActive&&AppReplayText("App replay is unavailable in simulation.")&&
                !AppReplayControl("Start app replay").IsEnabled,"ordinary simulation has no process picker or active replay");
            app.SyntheticCaptureHelper=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AppReplayHelper.exe");
            Environment.SetEnvironmentVariable("RELAY_APP_TEST_MODE",null);
            Environment.SetEnvironmentVariable("RELAY_APP_TEST_GATE",null);
            Open();Press("Mic");Press("5 s");Press("App replay");PressAppReplay(SelectButton());
            AppReplayAssert(S.Replay==5&&!AppReplayControl("Start app replay").IsEnabled&&!Live.Recording,
                "choosing a process cannot replace microphone replay");
            Press("Mic");Press("Off");await Task.Delay(150);
            Open();PressAppReplay(SelectButton());Live.StripMuted=true;panelTick();
            AppReplayAssert(!AppReplayControl("Start app replay").IsEnabled,"muted strip blocks app replay");
            Live.StripMuted=false;
            using(var icon=Program.RecordingIcon(System.Drawing.SystemIcons.Application))
            using(var bitmap=icon.ToBitmap()){
                var dot=bitmap.GetPixel(23,23);
                AppReplayAssert(dot.R>220&&dot.G<40&&dot.B<40,"red tray badge rendered in memory");
            }
            using(var menu=new System.Windows.Forms.ContextMenuStrip()){
                var tray=new Program.ReplayMenu(menu,app,ReviewTrayReplay);
                tray.Refresh();
                AppReplayAssert(!tray.Review.Available&&!tray.Forget.Available,"tray actions hidden while idle");
                Environment.SetEnvironmentVariable("RELAY_APP_TEST_MODE","pending");
                Open();PressAppReplay(SelectButton());Press("Start app replay");tray.Refresh();
                AppReplayAssert(app.AppReplayActive&&app.AppReplaySeconds==5&&!app.AppReplayReady&&
                    tray.Forget.Available&&!tray.Review.Enabled&&AppReplayControl("Stop & forget").IsEnabled,
                    "startup permits forgetting but blocks review");
                tray.Forget.PerformClick();
                await AwaitAppReplay(()=>!app.AppReplayActive,"tray forget cancels pending startup");
                Environment.SetEnvironmentVariable("RELAY_APP_TEST_MODE",null);
                int run=0;
                foreach(string code in new[]{"en","de","fr","es"}){
                    S.Language=code;Loc.Select(this,code);
                    S.Theme=code=="de"||code=="es"?"Graphite":"Paper";
                    Ui.ApplyTheme(S,this);UpdateStatus(true);
                    int seconds=new[]{15,30,5,15}[run++];
                    Open();
                    AppReplayAssert(!AppReplayControl("Start app replay").IsEnabled&&
                        (code=="en"||Loc.Text("App replay")!="App replay"&&Loc.Text("Stop & review")!="Stop & review"),
                        "localization and unselected source "+code);
                    PressAppReplay(SelectButton());Press(seconds+" s");
                    AppReplayFrame(dir,"setup-"+code);
                    AppReplayAssert(!app.AppReplayActive&&AppReplayText(source.Title)&&
                        AppReplayControl("Start app replay").IsEnabled,"selection alone never starts "+code);
                    Press("Start app replay");
                    await AwaitAppReplay(()=>app.AppReplayReady&&app.AppReplayBuffered>0,"synthetic replay ready "+code);
                    if(dir!=null&&(code=="en"||code=="fr"))await Task.Delay(1600);
                    AppReplayFrame(dir,"active-"+code);
                    CheckStatus(code,"full",Loc.Text("Clean mic   ·   Pads disarmed"));
                    string tip=tray.Refresh();
                    AppReplayAssert(app.AppReplayPid==source.Pid&&app.AppReplayName==source.Name&&app.AppReplaySeconds==seconds&&
                        !AppReplayControl("Mic").IsEnabled&&!AppReplayControl("15 s").IsEnabled&&
                        tray.Review.Available&&tray.Review.Enabled&&tray.Forget.Available&&tip.Length<=63&&tip.Contains(Loc.Text("App replay")),
                        "locked source, duration and active tray "+code);
                    ClosePanel();
                    AppReplayFrame(dir,"closed-"+code,612,520);
                    AppReplayAssert(record.Visibility==Visibility.Visible&&status.Text.Contains(Loc.Text("App replay"))&&
                        AppReplayCaption(record).Contains(source.Name)&&notice.Text==Loc.Text("App replay is on. Open Capture & replay to review or stop.")&&
                        app.AppReplayReady&&!Live.Preview&&!Live.Armed&&app.Pads.Count==original,
                        "closing keeps status until explicit stop "+code);
                    ToggleCompact();AppReplayFrame(dir,"compact-"+code,396,310);
                    AppReplayAssert(status.Text.Contains(Loc.Text("App replay"))&&app.AppReplayReady,"compact recording indicator "+code);
                    CheckStatus(code,"compact",Loc.Text("Clean mic   ·   Pads disarmed").Replace("   ·   "," · "));
                    Live.Muted=true;
                    AppReplayFrame(dir,"muted-"+code,396,310);
                    CheckStatus(code,"muted",Loc.Text("App mute"));
                    string phase=Live.Phase;Live.Phase="fault";
                    AppReplayFrame(dir,"fault-"+code,396,310);
                    CheckStatus(code,"fault",Loc.Text("App mute")+" · "+Loc.Text("Route fault"));
                    Live.Phase=phase;Live.Muted=false;Live.Armed=true;Live.Voice=1;
                    AppReplayFrame(dir,"voice-"+code,396,310);
                    CheckStatus(code,"voice",Loc.Text("Dispatch")+" · "+Loc.Text("B1 active"));
                    Live.Armed=false;Live.Voice=0;
                    ToggleCompact();
                    PressAppReplay(record);
                    AppReplayFrame(dir,"narrow-"+code,612,520);
                    AppReplayAssert(AppReplayText(source.Title)&&app.AppReplayReady&&AppReplayControl("Stop & review").IsEnabled,
                        "recording badge reopens without stopping "+code);
                    if(code=="fr"||code=="es"){
                        if(code=="fr")Press("Stop & forget");else tray.Forget.PerformClick();
                        await AwaitAppReplay(()=>!app.AppReplayActive,"forget completed "+code);
                        AppReplayAssert(!app.HasCaptureReview&&!Live.Recording&&app.Pads.Count==original,
                            "forget leaves no draft or saved sound "+code);
                    }else{
                        if(code=="de"){ClosePanel();tray.Review.PerformClick();}
                        else Press("Stop & review");
                        tray.Refresh();
                        AppReplayAssert(!tray.Review.Enabled&&tray.Forget.Available&&Live.Recording&&
                            status.Text.Contains(Loc.Text("App replay")),"review transition remains indicated "+code);
                        await AwaitAppReplay(()=>app.HasCaptureReview&&!app.AppReplayActive,"review arrived "+code);
                        AppReplayFrame(dir,"review-"+code);
                        AppReplayAssert(!S.ReviewCaptures&&app.CaptureReview.Frames==48000&&app.Pads.Count==original&&
                            AppReplayControl("Save selection").IsEnabled&&!Live.Preview&&!Live.Recording,
                            "review always required even with quick saves enabled "+code);
                        Press("Discard take");
                    }
                    tray.Refresh();
                    AppReplayAssert(!tray.Forget.Available&&!tray.Review.Available&&!app.AppReplayActive&&!app.HasCaptureReview,
                        "tray clears and replay stays off "+code);
                    ClosePanel();CheckTransport(code);ToggleCompact();CheckTransport(code);ToggleCompact();
                }
            }
            ClosePanel();
            AppReplayAssert(failures==0,failures+" replay status failures");
            AppReplayAssert(app.Pads.Count==original&&!Live.Armed&&!Live.Preview&&!Live.Recording&&S.Replay==0,
                "no implicit playback, saved audio or mic replay");
        }
    }
}
