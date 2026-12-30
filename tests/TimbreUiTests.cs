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
using static Relay.TimbreUiTests;

namespace Relay
{
    // Nothing is shown. Use a disposable synthetic library, generated vowels
    // and the --fake-test engine. No system input, file dialogs or sound cards.
    internal static class TimbreUiTests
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
        static void Signal(string path,bool bright){
            const int count=192000;
            using(var output=new BinaryWriter(File.Create(path))){
                output.Write(0x46464952);output.Write(36+count*2);output.Write(0x45564157);
                output.Write(0x20746D66);output.Write(16);output.Write(0x00010001);output.Write(48000);
                output.Write(96000);output.Write(0x00100002);output.Write(0x61746164);output.Write(count*2);
                for(int i=0;i<count;i++){
                    double t=i/48000d,p=Math.PI*2*(144*t+1.7*Math.Sin(5.1*t));
                    double v=(.65+.22*Math.Sin(8.7*t))*((bright?.21:.36)*Math.Sin(p)+.14*Math.Sin(3*p)+
                        (bright?.38:.17)*Math.Sin(12*p)+.09*Math.Sin(18*p)+.05*Math.Sin(29*p));
                    output.Write((short)(v*32767));
                }
            }
        }
        static async Task Run(string code,bool frames){
            var dir=Directory.CreateDirectory(Path.Combine(Folder,"library-"+Guid.NewGuid().ToString("N"))).FullName;
            Signal(Path.Combine(dir,"a.wav"),false);Signal(Path.Combine(dir,"b.wav"),true);
            Environment.SetEnvironmentVariable("RELAY_DATA",dir);
            var app=new Controller();MainWindow ui=null;
            try{
                app.Initialize(dir,true);
                app.Settings.Language=code;app.Settings.GlobalKeys=false;app.Settings.Channel=1;
                app.Settings.Theme=(code=="fr"||code=="es")?"Paper":"Graphite";
                if(!app.Fake||app.Settings.Standalone||app.Root!=dir)throw new Exception("Test requires a private simulator");
                app.Start();
                await Wait(()=>app.State.Simulated&&app.State.Phase=="ready","synthetic startup");
                ui=new MainWindow(app);
                await ui.ExerciseTimbres(code,dir,frames?Folder:null);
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
        static IEnumerable<FrameworkElement> TimbreElements(DependencyObject root){
            foreach(var value in LogicalTreeHelper.GetChildren(root)){
                if(value is FrameworkElement element)yield return element;
                if(value is DependencyObject child)
                    foreach(var nested in TimbreElements(child))yield return nested;
            }
        }
        T TimbreNode<T>(string id) where T:FrameworkElement=>TimbreElements(openPanel).OfType<T>()
            .FirstOrDefault(n=>AutomationProperties.GetAutomationId(n)=="Timbre"+id);
        void TimbreFrame(string dir,string key,int width=1150,int height=810){
            Width=width;Height=height;
            for(int i=0;i<3;i++){
                Layout();UpdateStatus(false);panelTick?.Invoke();
                chrome.Measure(new Size(width,height));chrome.Arrange(new Rect(0,0,width,height));chrome.UpdateLayout();
            }
            foreach(var b in TimbreElements(openPanel).OfType<Button>().Where(b=>b.Visibility==Visibility.Visible&&
                b.ActualHeight>0&&AutomationProperties.GetAutomationId(b).StartsWith("Timbre"))){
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
        internal async Task ExerciseTimbres(string code,string dir,string frames){
            string a=Path.Combine(dir,"a.wav"),b=Path.Combine(dir,"b.wav");
            string another=Path.Combine(dir,"other.rvcprofile"),copy=Path.Combine(dir,"copy.rvcprofile");
            string label="Save · Preview",longName="Night radio   /   Atelier   /   München — 2026";
            bool approve=false;int questions=0;string prompt="";Action concurrentChange=null;
            bool ConfirmAction(string text){questions++;prompt=text;concurrentChange?.Invoke();return approve;}
            Button ButtonOf(string key)=>TimbreNode<Button>(key);
            ListBox Saved()=>TimbreNode<ListBox>("Saved");
            string Active()=>TimbreNode<TextBlock>("ActiveName")?.Text;
            string MessageText()=>TimbreNode<TextBlock>("Status")?.Text;
            void Press(string key){
                var button=ButtonOf(key);
                if(button==null||!button.IsEnabled||button.Visibility!=Visibility.Visible)
                    throw new Exception("Missing or unavailable "+key+" "+MessageText());
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            Task Ready()=>Wait(()=>ButtonOf("Import")?.IsEnabled==true,"library ready");
            void Open()=>TimbrePanel(null,ConfirmAction,()=>another,x=>copy);
            void Choose(string name){
                Saved().SelectedItem=Saved().Items.Cast<ListBoxItem>().Single(x=>((TimbreEntry)x.Tag).Name==name);
            }
            void SaveAs(string name){
                Press("SaveCopy");TimbreNode<TextBox>("Name").Text=name;Press("Commit");
            }
            Layout();UpdateStatus(true);RefreshBoard(true);
            Open();await Ready();
            TimbreFrame(frames,"empty-"+code);
            Verify(!IsVisible&&Loc.Current==code&&panelTitle.Text==Loc.Text("My timbres")&&
                (code=="en"||panelTitle.Text!="My timbres")&&Saved().Items.Count==0&&
                ButtonOf("SaveCopy").Visibility==Visibility.Collapsed,code+" empty library, localized desktop stays hidden");
            Press("New");TimbreFrame(frames,"train-"+code);
            Verify(panelTitle.Text==Loc.Text("Train my timbre"),code+" training reachable");
            TrainingPanel(ConfirmAction,title=>title=="Source recording"?a:b);
            Press("Source");Press("Reference");Press("Train");
            await Wait(()=>!learning&&ButtonOf("SaveCopy")?.Visibility==Visibility.Visible,"training result");
            Open();await Ready();TimbreFrame(frames,"unsaved-"+code);
            var first=File.ReadAllBytes(ActiveProfile);
            Verify(Active()==Loc.Text("Unsaved profile")&&questions==0,code+" generated profile is active and unsaved");
            Press("ExportActive");await Ready();
            Verify(File.ReadAllBytes(copy).SequenceEqual(first),code+" export unsaved active");
            await RunTrainer("--train "+QuotePath(b)+" "+QuotePath(a)+" "+QuotePath(another));
            Press("Import");await Ready();
            Verify(questions==1&&prompt==Loc.Text(TimbreReplace)&&File.ReadAllBytes(ActiveProfile).SequenceEqual(first),
                code+" declining unsaved replacement leaves original intact");
            SaveAs(label);await Ready();
            Verify(Saved().Items.Count==1&&Active()==label,code+" saved name stays literal");
            Press("Rename");TimbreNode<TextBox>("Name").Text=longName;Press("Cancel");
            Verify(Active()==label,code+" cancelled rename preserves name");
            Press("Rename");TimbreNode<TextBox>("Name").Text=longName;Press("Commit");await Ready();
            Verify(Active()==longName,code+" renamed active copy");
            Press("Import");await Ready();
            var second=File.ReadAllBytes(another);
            Verify(!second.SequenceEqual(first)&&File.ReadAllBytes(ActiveProfile).SequenceEqual(second),code+" disarmed import");
            SaveAs(label);await Ready();Choose(longName);
            TimbreFrame(frames,"saved-"+code);
            TimbreFrame(frames,"short-"+code,612,482);
            Verify(Active()==label&&ButtonOf("Activate").IsEnabled&&Saved().Items.Count==2&&
                File.ReadAllBytes(ActiveProfile).SequenceEqual(second),code+" selection does not activate");
            File.Delete(copy);Press("Export");await Ready();
            Verify(File.ReadAllBytes(copy).SequenceEqual(first),code+" selected export contains the selected saved profile");
            if(!await app.ConnectAsync())throw new Exception("Simulated connection failed");
            await Wait(()=>Live.Attached&&Live.Simulated,"simulated attachment");
            Press("Preview");
            var search=TimbreNode<TextBox>("Search");
            search.Text="unmatched fixture";Verify(!ButtonOf("Play").IsEnabled,code+" no preview without a source");
            search.Text="Room tone";TimbreFrame(frames,"preview-"+code);
            Press("Play");Press("Stop");
            await Wait(()=>ButtonOf("Play").IsEnabled,"preview cancellation");
            Press("Play");
            await Wait(()=>Live.Preview||!ButtonOf("Stop").IsEnabled,"private preview");
            Verify(Live.Preview&&!Live.Armed&&File.ReadAllBytes(ActiveProfile).SequenceEqual(second),
                code+" monitor-only preview keeps active profile "+TimbreNode<TextBlock>("PreviewStatus").Text);
            Press("Stop");Press("Back");await Ready();
            await Wait(()=>!Live.Preview,"preview stopped");
            Open();await Ready();Choose(longName);Press("Activate");await Ready();
            Verify(!Live.Armed&&Active()==longName&&File.ReadAllBytes(ActiveProfile).SequenceEqual(first),code+" explicit disarmed activation");
            Choose(label);
            if(!await app.ArmAsync(true))throw new Exception("Simulated arm failed");
            await Wait(()=>Live.Armed&&app.CanUseLiveTimbre,"live readiness");panelTick?.Invoke();
            TimbreFrame(frames,"live-"+code);
            Verify(!ButtonOf("Import").IsEnabled&&!ButtonOf("New").IsEnabled&&!ButtonOf("Preview").IsEnabled&&
                ButtonOf("Activate").Visibility==Visibility.Collapsed,code+" armed guard on disarmed paths");
            int before=questions;Press("UseLive");
            Verify(questions==before+1&&prompt.Contains(label)&&Live.Voice==0&&Active()==longName,code+" rejected live switch");
            approve=true;Press("UseLive");
            await Wait(()=>ButtonOf("UseLive").IsEnabled,"live action finished");
            Verify(Active()==label&&File.ReadAllBytes(ActiveProfile).SequenceEqual(second)&&S.Voice==24&&
                MessageText()==Loc.Text("Live voice switched."),code+" confirmed simulated live switch "+MessageText());
            if(!await app.ArmAsync(false))throw new Exception("Simulated disarm failed");
            await Wait(()=>!Live.Armed,"disarm");panelTick?.Invoke();
            approve=false;Press("Remove");
            Verify(prompt.Contains(label)&&Saved().Items.Count==2,code+" declined removal");
            approve=true;Press("Remove");await Ready();
            Verify(Saved().Items.Count==1&&File.ReadAllBytes(ActiveProfile).SequenceEqual(second)&&Active()==Loc.Text("Unsaved profile"),
                code+" confirmed removal preserves active profile");
            string pack=Path.Combine(dir,"example.relayvoice");
            var packaged=await RunTrainer("--pack "+QuotePath(copy)+" "+QuotePath(pack)+" own 1 .87 -3 .43 .63 2.5");
            var digest=Wire.Read<VoicePackage>(packaged).digest;
            await InstallTimbrePackage(pack,digest,CancellationToken.None,(await app.ListTimbresAsync()).ActiveId);
            Verify(File.ReadAllBytes(ActiveProfile).SequenceEqual(first)&&
                !Directory.EnumerateDirectories(Path.Combine(dir,"Cache"),"package-*").Any(),code+" package staging and verified installation");
            Open();await Ready();Press("Import");await Ready();
            Verify(File.ReadAllBytes(ActiveProfile).SequenceEqual(second),code+" reimported unsaved profile");
            // Replace the disposable profile inside the callback, between
            // the displayed confirmation and its attempted commit.
            byte[] broken={1,2,3};
            concurrentChange=()=>File.WriteAllBytes(ActiveProfile,broken);
            Press("Activate");await Ready();concurrentChange=null;
            Verify(File.ReadAllBytes(ActiveProfile).SequenceEqual(broken)&&Active()==Loc.Text("Unreadable profile")&&
                MessageText()==Loc.Text("Save the current timbre first."),code+" approval cannot replace a different profile");
            Press("Activate");await Ready();
            Verify(prompt==Loc.Text("Replace the unreadable profile?")&&File.ReadAllBytes(ActiveProfile).SequenceEqual(first),
                code+" fresh approval restores the damaged active file");
            ClosePanel();
        }
    }
}
