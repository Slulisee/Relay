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
using static Relay.SoundcheckTests;

namespace Relay
{
    // Nothing is shown. Use a disposable synthetic library, generated meters
    // and the --fake-test engine. No system input, file dialogs or sound cards.
    internal static class SoundcheckTests
    {
        static readonly string Folder=AppDomain.CurrentDomain.BaseDirectory;
        internal static void Verify(bool value,string label){
            if(!value)throw new InvalidOperationException(label);
            Console.WriteLine("PASS "+label);
        }
        internal static async Task Wait(Func<bool> ready,string label){
            var timer=Stopwatch.StartNew();
            while(!ready()){
                if(timer.ElapsedMilliseconds>18000)throw new TimeoutException(label);
                await Task.Delay(20);
            }
        }
        static void CheckPattern(){
            var clip=HeadphonePattern.Render();
            var data=clip.Samples;
            Verify(data.Length==288000&&clip.Variant.LiveSend==0&&clip.Variant.SceneVoice<0,"3 seconds, stereo, no live send or voice");
            double peak=0,energy=0;
            for(int i=0;i<48000;i++){
                double x=data[2*i],m=data[96000+2*i];
                if(data[2*i+1]!=0||data[192000+2*i]!=0||data[192001+2*i]!=x||
                    data[96001+2*i]!=m||Math.Abs(x*Math.Sqrt(.5)-m)>1e-7||
                    ((i<=4800||i>=33599)&&x!=0))throw new Exception("Channel or envelope at "+i);
                peak=Math.Max(peak,Math.Abs(x));energy+=x*x;
            }
            Verify(peak>.054&&peak<.056&&energy>30,"left, equal power center, right, silent intervals and bounded peak");
        }
        static async Task Run(string code,bool frames){
            var dir=Directory.CreateDirectory(Path.Combine(Folder,"library-"+Guid.NewGuid().ToString("N"))).FullName;

            Environment.SetEnvironmentVariable("RELAY_DATA",dir);
            var app=new Controller();MainWindow ui=null;
            try{
                app.Initialize(dir,true);
                app.Settings.Language=code;app.Settings.GlobalKeys=false;app.Settings.Channel=0;
                app.Settings.Theme=(code=="fr"||code=="es")?"Paper":"Graphite";
                if(!app.Fake||app.Settings.Standalone||app.Root!=dir)throw new Exception("Test requires a private simulator");
                app.Start();
                await Wait(()=>app.State.Simulated&&app.State.Phase=="ready","synthetic startup");
                Verify(await app.ConnectAsync(),code+" simulated engine attached");
                ui=new MainWindow(app);
                await ui.ExerciseSoundchecks(code,dir,frames?Folder:null);
            }finally{ui?.Close();app.Shutdown();}
            Verify(!File.Exists(Path.Combine(dir,"Errors.log")),code+" no application errors");
        }
        [STAThread] public static int Main(string[] args){
            var application=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            int result=1;
            dispatcher.BeginInvoke((Action)(async()=>{
                try{
                    CheckPattern();
                    foreach(var code in new[]{"en","de","fr","es"})await Run(code,args.Contains("--frames"));
                    result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<FrameworkElement> SoundcheckElements(DependencyObject root){
            foreach(var value in LogicalTreeHelper.GetChildren(root)){
                if(value is FrameworkElement element)yield return element;
                if(value is DependencyObject child)
                    foreach(var nested in SoundcheckElements(child))yield return nested;
            }
        }
        T SoundcheckNode<T>(string id) where T:FrameworkElement=>SoundcheckElements(openPanel).OfType<T>()
            .FirstOrDefault(n=>AutomationProperties.GetAutomationId(n)==id);
        void SoundcheckFrame(string dir,string key,int width=1150,int height=810){
            Width=width;Height=height;
            for(int i=0;i<3;i++){
                Layout();UpdateStatus(false);panelTick?.Invoke();
                chrome.Measure(new Size(width,height));chrome.Arrange(new Rect(0,0,width,height));chrome.UpdateLayout();
            }
            foreach(var b in SoundcheckElements(openPanel).OfType<Button>().Where(b=>b.Visibility==Visibility.Visible&&
                b.ActualHeight>0&&AutomationProperties.GetAutomationId(b)!="")){
                if(b.ActualWidth<40||String.IsNullOrEmpty(AutomationProperties.GetName(b)))
                    throw new Exception(key+" unlabeled or narrow control "+AutomationProperties.GetAutomationId(b));
                if(b.Content is StackPanel row&&row.DesiredSize.Width>b.ActualWidth-b.Padding.Left-b.Padding.Right+1)
                    throw new Exception(key+" clipped "+AutomationProperties.GetAutomationId(b));
            }
            if(dir==null)return;
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(chrome);
            var point=openPanel.TransformToAncestor(chrome).Transform(new Point());
            var crop=new Int32Rect((int)point.X,(int)point.Y,(int)Math.Ceiling(openPanel.ActualWidth),(int)Math.Ceiling(openPanel.ActualHeight));
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(new CroppedBitmap(bitmap,crop)));
            using(var f=File.Create(Path.Combine(dir,key+".png")))png.Save(f);
        }
        internal async Task ExerciseSoundchecks(string code,string dir,string frames){
            Layout();UpdateStatus(true);RefreshBoard(true);OpenSoundcheck();
            Button Find(string id)=>SoundcheckNode<Button>(id);
            void Press(string id){
                var b=Find(id);
                if(b==null||!b.IsEnabled||b.Visibility!=Visibility.Visible)throw new Exception("Unavailable "+id);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            SoundcheckFrame(frames,"start-"+code);
            Verify(!IsVisible&&Loc.Current==code&&panelTitle.Text==Loc.Text("Soundcheck")&&
                Find("ConfirmMic").Visibility==Visibility.Collapsed,code+" hidden, disarmed, no automatic suggestion");
            int count=app.Pads.Count;
            string[] Saved()=>Directory.GetFiles(dir,"*.f32",SearchOption.AllDirectories).OrderBy(f=>f).ToArray();
            var before=Saved();
            if(code=="en"){
                await app.HoldAudioLoader();
                try{
                    Press("StereoTest");
                    Verify(app.TestingHeadphones&&!await app.ArmAsync(true),"cannot arm while the headphone test is loading");
                    Press("StereoStop");
                }finally{app.ReleaseAudioLoader();}
                await Task.Delay(150);panelTick();
                Verify(!app.TestingHeadphones&&!Live.Preview,"stop during load cancels the private test");
                Press("StereoTest");
                await Wait(()=>Live.Preview,"private preview");
                ClosePanel();
                await Wait(()=>!Live.Preview&&!app.AnyPreview,"close stops test");
                OpenSoundcheck();
            }
            Press("StereoTest");
            await Wait(()=>Live.Preview&&Live.A1>.001,"private headphone samples");
            Verify(app.TestingHeadphones&&Live.Playing==0&&!Live.Armed&&Live.Voice==0&&
                Math.Abs(Live.B1-Live.Left)<1e-5,code+" private monitor only, dry synthetic B1 unchanged");
            if(code=="en"){
                var seen=new HashSet<int>();var timer=Stopwatch.StartNew();
                while(app.TestingHeadphones&&timer.ElapsedMilliseconds<6000){
                    panelTick();
                    int step=app.EarPosition();
                    if(step>=0&&seen.Add(step))SoundcheckFrame(frames,"ear-"+step,1150,995);
                    if(Live.Armed||Live.Playing!=0||Math.Abs(Live.B1-Live.Left)>1e-5)throw new Exception("Live mix changed");
                    await Task.Delay(32);
                }
                Verify(seen.SetEquals(new[]{0,1,2})&&!app.TestingHeadphones,"transport lit all three positions and expired");
            }else Press("StereoStop");
            await Wait(()=>!app.AnyPreview&&!Live.Preview,"preview cleared");
            panelTick();
            Verify(app.Pads.Count==count&&Saved().SequenceEqual(before),code+" no library or draft left behind");
            Press("MeasureMic");
            Verify(app.CheckingChannel&&!Find("StereoTest").IsEnabled,code+" mic check excludes headphones");
            if(code!="en"){
                ClosePanel();Verify(!app.CheckingChannel,"panel close cancels mic check");return;
            }
            var clock=Stopwatch.StartNew();
            while(app.CheckingChannel&&clock.ElapsedMilliseconds<7000){
                app.SyntheticSpeech(clock.ElapsedMilliseconds>2100);panelTick();
                await Task.Delay(30);
            }
            SoundcheckFrame(frames,"choose-"+code);
            Verify(!app.CheckingChannel&&Find("ConfirmMic").Visibility==Visibility.Visible&&S.Channel==0,"right-side quiet and speech vote requires confirmation");
            Press("ConfirmMic");
            Verify(S.Channel==2&&!Live.Armed&&Find("ConfirmMic").Visibility==Visibility.Collapsed,"one click applies right mic without arming");
            ClosePanel();
            app.CheckMicGuards();
            Verify(await app.ArmAsync(true),"arm simulated route after closing soundcheck");
            await Wait(()=>Live.Armed,"armed");
            OpenSoundcheck();panelTick();
            Verify(!Find("StereoTest").IsEnabled&&!Find("MeasureMic").IsEnabled,"live route disables both tests");
            ClosePanel();await app.ArmAsync(false);
            await Wait(()=>!Live.Armed,"disarmed");
            S.Standalone=true;S.MicDevice="none";
            Verify(await app.ConnectAsync(),"standalone simulated pads only");
            OpenSoundcheck();panelTick();
            Verify(Find("StereoTest").IsEnabled&&!Find("MeasureMic").IsEnabled,"pads only still offers a headphone test");
            SoundcheckFrame(frames,"windows-"+code);
            ClosePanel();
        }
    }

    public partial class Controller
    {
        internal Task HoldAudioLoader()=>loading.WaitAsync();
        internal void ReleaseAudioLoader()=>loading.Release();
        internal int EarPosition()=>HeadphonePosition(previewToken);
        internal void SyntheticSpeech(bool loud){
            if(!Fake)throw new Exception("Simulation required");
            State.Left=.001;State.Right=loud?.12:.001;State.InputCorrelation=0;InputSample++;
        }
        internal void CheckMicGuards(){
            Verify(new[]{InputVerdict.Ambiguous,InputVerdict.Opposite,InputVerdict.Insufficient}.All(v=>RecommendMic(v)==null),
                "uncertain, inverted or insufficient readings offer no button");
            var left=RecommendMic(InputVerdict.Left);var mirror=RecommendMic(InputVerdict.Mirrored);
            Verify(CanConfirmMic(left)&&mirror.Channel==1,"left and mirrored select left");
            BeginChannelCheck();EndChannelCheck();
            Verify(!UseMicChoice(left,true),"previous check invalidated by retry");
            left=RecommendMic(InputVerdict.Left);InputRevision++;
            Verify(!UseMicChoice(left,true),"input revision invalidates choice");
            left=RecommendMic(InputVerdict.Left);var old=Settings.InputBinding;Settings.InputBinding=new string('b',64);
            Verify(!UseMicChoice(left,true),"changed device blocks confirmation");
            Settings.InputBinding=old;
            left=RecommendMic(InputVerdict.Left);armGeneration++;observedArmGeneration=armGeneration;
            Verify(!UseMicChoice(left,true),"arm cycle invalidates choice");
            left=RecommendMic(InputVerdict.Left);State.StripMuted=true;
            Verify(!UseMicChoice(left,true),"strip mute prevents confirmation");State.StripMuted=false;
            left=RecommendMic(InputVerdict.Left);session++;
            Verify(!UseMicChoice(left,true)&&Settings.Channel==2,"reconnection leaves existing channel intact");
        }
    }
}
