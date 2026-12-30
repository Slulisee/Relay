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
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Relay.RecoveryUiTests;

namespace Relay
{
    public partial class Controller
    {
        internal int RecoveryTestPid=>audio.Id;
        internal Task<string[]> RecoveryTestState()=>engine.Send("STATUS");
    }

    // Only the isolated --fake-test engine is started. The sacrificial desktop
    // process drops its own IPC session without graceful controller shutdown.
    internal static class RecoveryUiTests
    {
        static readonly string Folder=AppDomain.CurrentDomain.BaseDirectory;
        internal static void Require(bool ok,string label){
            if(!ok)throw new InvalidOperationException(label);
            Console.WriteLine("PASS "+label);
        }
        internal static async Task Until(Func<bool> ready,string label){
            var timer=Stopwatch.StartNew();
            while(!ready()){
                if(timer.ElapsedMilliseconds>8000)throw new TimeoutException(label);
                await Task.Delay(20);
            }
        }
        static Controller Start(Guid tag,string code){
            string root=Path.Combine(Folder,"recovery-"+tag.ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            var app=new Controller();
            app.Initialize(root,true);app.Settings.Language=code;
            if(!app.Fake||app.Settings.Standalone)throw new InvalidOperationException("Expected synthetic Potato");
            app.Start();
            return app;
        }
        static async Task Owner(Guid tag){
            var app=Start(tag,"en");
            try{
                await Until(()=>app.State.Phase=="ready"&&app.State.Simulated,"simulator startup");
                if(!await app.ConnectAsync()||!await app.ArmAsync(true))throw new Exception("attach and arm fixture");
                await Until(()=>app.State.Armed,"synthetic route armed");
                app.Play(app.Pads.Last());
                await Until(()=>app.State.Playing>0,"synthetic playback");
                app.Mute(true);await Until(()=>app.State.Muted,"mute latch");
                Console.WriteLine(app.RecoveryTestPid);Console.Out.Flush();
                if(await Task.Run(()=>Console.ReadLine())=="exit")Environment.Exit(0);
            }finally{app.Shutdown();}
        }
        static async Task Run(string code,bool recover,string frames){
            var tag=Guid.NewGuid();
            var info=new ProcessStartInfo(Path.Combine(Folder,"RecoveryUiTests.exe"),"--owner "+tag.ToString("N")){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
            };
            using(var owner=Process.Start(info)){
                var line=owner.StandardOutput.ReadLineAsync();
                if(await Task.WhenAny(line,Task.Delay(16000))!=line)throw new TimeoutException("fixture owner");
                int pid;
                if(!int.TryParse(await line,out pid))throw new Exception("Fixture owner failed to report synthetic engine");
                using(var host=Process.GetProcessById(pid)){
                    owner.StandardInput.WriteLine("exit");owner.StandardInput.Flush();
                    if(!owner.WaitForExit(5000)||owner.ExitCode!=0)throw new Exception("owner did not exit");
                    var app=Start(tag,code);
                    MainWindow ui=null;
                    try{
                        await Until(()=>app.HasRetainedMute&&app.State.Muted,"detect retained mute");
                        Require(!host.HasExited&&app.RecoveryTestPid==host.Id&&!app.State.Attached&&!app.State.Armed&&
                            app.State.Playing==0&&!app.State.Preview&&app.CheckMuteOnExit,code+" held host after owner loss");
                        app.Settings.Theme=code=="de"||code=="es"?"Graphite":"Paper";
                        ui=new MainWindow(app);
                        await ui.ExerciseRecovery(code,recover,host,recover?frames:null);
                    }finally{ui?.Close();app.Shutdown(true);}
                    Require(host.WaitForExit(4000),code+" fixture closed");
                }
            }
        }
        [STAThread] public static int Main(string[] args){
            var wpf=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            int result=1;
            dispatcher.BeginInvoke((Action)(async()=>{
                try{
                    if(args.Length==2&&args[0]=="--owner")await Owner(Guid.ParseExact(args[1],"N"));
                    else {
                        string dir=args.Contains("--frames")?Folder:null;
                        foreach(var code in new[]{"en","de","fr","es"}){
                            await Run(code,true,dir);
                            await Run(code,false,dir);
                        }
                    }
                    result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<T> RecoveryNodes<T>(DependencyObject root) where T:DependencyObject{
            foreach(var value in LogicalTreeHelper.GetChildren(root)){
                if(value is T found)yield return found;
                if(value is DependencyObject child)
                    foreach(var nested in RecoveryNodes<T>(child))yield return nested;
            }
        }
        Button RecoveryControl(string id)=>RecoveryNodes<Button>(openPanel)
            .SingleOrDefault(b=>AutomationProperties.GetAutomationId(b)==id);
        void RecoveryRender(int width,int height,string frames,string key){
            Width=width;Height=height;
            for(int i=0;i<3;i++){
                Layout();UpdateStatus(false);panelTick?.Invoke();
                chrome.Measure(new Size(width,height));chrome.Arrange(new Rect(0,0,width,height));chrome.UpdateLayout();
            }
            if(arm.TransformToAncestor(chrome).Transform(new Point(0,0)).X<0||
                mute.TransformToAncestor(chrome).Transform(new Point(mute.ActualWidth,0)).X>width)
                throw new Exception(key+" clipped header");
            if(!compact)foreach(var id in new[]{"RecoverMuted","ReleaseMuted"}){
                var b=RecoveryControl(id);
                if(b==null||!b.IsEnabled||b.ActualWidth<40||
                    b.TransformToAncestor(chrome).Transform(new Point(b.ActualWidth,0)).X>width+1)
                    throw new Exception(key+" clipped or missing "+id);
                if(id=="RecoverMuted"){
                    var top=b.TransformToAncestor(openPanel).Transform(new Point()).Y;
                    if(top<0||top+b.ActualHeight>openPanel.ActualHeight+1||b.ActualHeight<32)
                        throw new Exception(key+" primary recovery action is outside the visible panel");
                }
            }
            if(frames==null)return;
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(chrome);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var f=File.Create(Path.Combine(frames,key+".png")))png.Save(f);
        }
        internal async Task ExerciseRecovery(string code,bool recover,Process host,string frames){
            const string warning="Disconnecting can restore the original mic. Check hardware or mixer mute first.";
            const string action="Recover while muted";
            int prompts=0;bool approve=false;string prompt="";
            void Open()=>RoutePanel(text=>{prompts++;prompt=text;return approve;});
            void Press(string id){
                var b=RecoveryControl(id);
                if(b==null||!b.IsEnabled)throw new Exception("Missing or disabled "+id);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            Layout();UpdateStatus(true);RefreshBoard(true);
            ToggleCompact();RecoveryRender(396,310,frames,"compact-"+code);
            Require(mute.IsEnabled&&AutomationProperties.GetName(mute)==Loc.Text("Audio setup")&&
                (string)mute.ToolTip==Loc.Text(Controller.RecoveryNotice),code+" retained mute replaces Unmute with Audio setup");
            mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(!compact&&openPanel!=null&&RecoveryControl("RecoverMuted")!=null&&app.HasRetainedMute&&Live.Muted,
                code+" compact shortcut opens recovery without releasing mute");
            RecoveryRender(1150,810,frames,"recovery-"+code);
            RecoveryRender(612,482,frames,"narrow-"+code);
            Require(!IsVisible&&!arm.IsEnabled&&status.Text.Contains(Loc.Text("App mute"))&&
                AutomationProperties.GetName(RecoveryControl("RecoverMuted"))==Loc.Text(action)&&
                AutomationProperties.GetName(RecoveryControl("ReleaseMuted"))==Loc.Text("Disconnect")&&
                RecoveryNodes<TextBlock>(openPanel).Any(x=>x.Text==Loc.Text(warning))&&
                (code=="en"||Loc.Text(action)!=action&&Loc.Text(warning)!=warning),code+" localized controls and warning");
            // Reopen with an injected confirmation callback. Never open a
            // native message box or synthesize global keyboard/mouse input.
            ClosePanel();Open();
            Press("ReleaseMuted");
            ClosePanel();
            var state=await app.RecoveryTestState();
            Require(prompts==1&&prompt==warning&&app.HasRetainedMute&&Live.Muted&&!Live.Attached&&
                !host.HasExited&&state.Length>31&&state[31]=="1"&&state[6]=="1"&&state[5]=="0"&&state[11]=="0",
                code+" refusing disconnect and closing keeps mute on");
            Open();approve=!recover;
            Press(recover?"RecoverMuted":"ReleaseMuted");
            await Until(()=>!app.HasRetainedMute&&!app.RecoveryBusy&&
                (recover?Live.Attached&&Live.Muted:!Live.Attached&&!Live.Muted&&Live.Phase=="ready"),
                code+" "+(recover?"muted recovery":"confirmed release"));
            UpdateStatus(true);panelTick?.Invoke();
            state=await app.RecoveryTestState();
            // Legacy STATUS omits the optional owner-lost flag when clear.
            Require(!Live.Armed&&!Live.Preview&&!Live.Recording&&Live.Playing==0&&
                (state.Length==31||state.Length>31&&state[31]=="0")&&
                state[5]=="0"&&state[11]=="0"&&state[13]=="0"&&state[23]=="0"&&
                (openPanel==null||RecoveryControl("RecoverMuted")==null&&RecoveryControl("ReleaseMuted")==null),
                code+" regular setup resumes without playback, capture or arming");
            if(recover)
                Require(prompts==1&&!host.HasExited&&host.Id==app.RecoveryTestPid&&state[1]=="attached"&&state[6]=="1"&&
                    app.CheckMuteOnExit&&status.Text.Contains(Loc.Text("App mute"))&&!arm.IsEnabled&&
                    mute.IsEnabled&&AutomationProperties.GetName(mute)==Loc.Text("Unmute"),
                    code+" recovered the same host without releasing mute");
            else
                Require(prompts==2&&host.HasExited&&host.Id!=app.RecoveryTestPid&&state[1]=="ready"&&state[6]=="0",
                    code+" confirmed disconnect closes the held host and leaves audio detached");
            ClosePanel();
        }
    }
}
