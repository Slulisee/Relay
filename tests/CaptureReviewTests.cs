using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {
        internal Task<string[]> CaptureProbe(params object[] command){return loader.Send(command);}
        internal void ExpireCapture(){recordAt=time.ElapsedMilliseconds-30100;}
        internal int SavedPadCount {get{return db.Load(false).Count;}}
    }

    internal static class CaptureReviewTests
    {
        static Controller app;
        static string root,cache,assets;
        static int result=1;
        internal static void Require(bool ok,string label){
            if(!ok)throw new Exception("FAIL "+label);
            Console.WriteLine("PASS "+label);
        }
        internal static async Task Wait(Func<bool> ready,string label,int ms=5000){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<ms)await Task.Delay(20);
            Require(ready(),label);
        }
        static void SyntheticWav(string path,int rate,int frames){
            using(var w=new BinaryWriter(File.Open(path,FileMode.CreateNew))){
                foreach(int value in new[]{0x46464952,36+4*frames,0x45564157,0x20746d66,16,0x00020001,rate,4*rate,0x00100004,0x61746164,4*frames})w.Write(value);
                for(int i=0;i<frames;i++){w.Write((short)(i%2801));w.Write((short)(-i%2203));}
            }
        }
        // Same argv and byte protocol as the app capture helper, but emits
        // a known stereo test vector and never acquires an audio endpoint.
        static int Child(string[] args){
            string path=Path.GetFullPath(args[1]);
            int pid;
            if(!int.TryParse(args[0],out pid)||pid<=0||
                Path.GetDirectoryName(path)!=Path.Combine(Environment.GetEnvironmentVariable("RELAY_DATA"),"Cache")||
                !Path.GetFileName(path).StartsWith("RelayMixCheck-")||Path.GetExtension(path)!=".wav")return 9;
            Console.WriteLine("READY");Console.Out.Flush();
            int command=Console.Read();
            if(command=='S')SyntheticWav(path,48000,48000);
            return 0;
        }
        [STAThread] public static int Main(string[] args){
            if(args.Length==2)return Child(args);
            if(args.Length!=0)return 9;
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static void Files(int count,string reason){
            Require(app.Pads.Count==count&&app.SavedPadCount==count&&
                Directory.GetFiles(assets,"*.f32").Length==count&&!Directory.GetFiles(cache,"RelayMixCheck-*").Any(),reason);
        }
        static async Task Record(bool timer=false){
            app.Capture();await Wait(()=>app.State.Recording,"mic recording starts");
            await Task.Delay(440);
            if(timer)app.ExpireCapture();else app.Capture();
            await Wait(()=>!app.State.Recording&&!app.PreparingCapture,"recording stops");
        }
        static async Task AppCapture(bool finish){
            using(var p=Process.GetCurrentProcess())app.StartLoopback(p.Id);
            await Wait(()=>app.State.Loopback&&!app.PreparingCapture,"synthetic app child ready");
            app.StopLoopback(finish);
            await Wait(()=>!app.State.Loopback&&!app.PreparingCapture,"synthetic app child ended");
        }
        static async Task Run(){
            root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            cache=Directory.CreateDirectory(Path.Combine(root,"Cache")).FullName;
            assets=Path.Combine(root,"Media");
            foreach(int rate in new[]{44100,48000,96000}){
                string path=Path.Combine(root,"rate-"+rate+".wav");
                SyntheticWav(path,rate,rate);
                var sample=CaptureTake.Read(path,"fixture","A");
                Require(sample.Frames==48000&&sample.Info.Duration==1,"one-second capture at "+rate);
                sample.Clear();File.Delete(path);
            }
            foreach(int rate in new[]{22050,48000,96000}){
                string path=Path.Combine(root,"bad-"+rate+".wav");
                SyntheticWav(path,rate,120);
                if(rate==48000)using(var f=File.OpenWrite(path))f.SetLength(516);
                if(rate==96000)using(var f=File.OpenWrite(path))f.SetLength(11520048);
                try{CaptureTake.Read(path,"","");throw new Exception("Invalid WAV accepted");}
                catch(InvalidDataException){}
                File.Delete(path);
            }
            var old=Path.Combine(cache,"RelayMixCheck-"+Guid.NewGuid().ToString("N")+".wav");
            File.WriteAllText(old,"unfinished");
            app=new Controller();
            app.Notify+=s=>Console.WriteLine("notice | "+s);
            app.Initialize(root,true);app.Settings.Language="en";
            Require(!app.Settings.ReviewCaptures&&!File.Exists(old),"opt-in default and stale capture cleanup");
            app.Start();await Wait(()=>app.State.Phase=="ready","fake test engine");
            Require(await app.ConnectAsync(),"simulation connected");
            await Wait(()=>app.State.Attached,"attached");
            app.Settings.Channel=1;app.ApplySettings();
            await Record();Files(9,"default one-step save");
            app.Settings.ReviewCaptures=true;app.ApplySettings();
            using(var p=Process.GetCurrentProcess())app.SyntheticCaptureHelper=p.MainModule.FileName;
            await Record(true);
            var take=app.CaptureReview;
            Require(take!=null&&!app.State.Preview&&app.State.Playing==0,"timer leads to private review without autoplay");
            Files(9,"no pending recording in DB, Media or cache");
            app.Capture();app.SaveReplay(5);
            Require(app.CaptureReview==take&&!app.State.Recording&&app.CheckRequirement(ReviewTap.Receiver)!=""&&
                app.PhraseRequirement()=="Finish the current recording or preview first.","recording, mix and phrase cannot replace a take");
            await app.HearCapture(take);
            await Wait(()=>app.State.Preview&&!app.State.Armed&&app.State.Playing==0,"explicit monitor preview only");
            app.DiscardCaptureReview();
            await Wait(()=>!app.State.Preview,"discard stops preview");
            Require(take.Selection().All(x=>x==0),"cleared discarded arrays");
            await Task.Delay(160);
            Require((await app.CaptureProbe("CACHED",999999997))[1]=="0","unloaded review cache");
            Files(9,"discard removes temporary audio");
            app.Settings.Replay=5;app.ApplySettings();await Task.Delay(480);
            app.RunGesture(new Gesture{Target="Save recent audio",Mode="Press",Key="Ctrl+F7"});
            await Wait(()=>app.HasCaptureReview&&!app.PreparingCapture,"replay shortcut creates a review");
            Files(9,"replay held outside library");
            await app.CaptureProbe("LOCK");await app.CaptureProbe("UNLOCK");
            await Wait(()=>!app.HasCaptureReview&&app.Settings.Replay==0,"lock drops both replay and unsaved review");
            await AppCapture(false);
            Require(!app.HasCaptureReview,"cancelled app capture creates no take");
            Require(await app.ArmAsync(true),"simulation armed");
            await Wait(()=>app.State.Armed,"output active");
            await AppCapture(true);
            take=app.CaptureReview;
            Require(take!=null&&!app.CanHearCapture,"armed review cannot preview");
            try{await app.HearCapture(take);throw new Exception("allowed armed monitor");}catch(InvalidOperationException){}
            Require(await app.ArmAsync(false),"manual disarm");
            await Wait(()=>!app.State.Armed&&app.CanHearCapture,"completed take survives manual disarm");
            Require(app.CaptureReview==take,"same review after disarm");
            var full=take.Selection();
            take.Start=2400;take.End=24000;take.Name="Unique trim";
            var expected=take.Selection();
            Require(expected.SequenceEqual(full.Skip(4800).Take(43200)),"exact exclusive stereo range");
            Require(await app.SaveCaptureReview(take),"save selection");
            var saved=app.Pads.Last();
            var pcm=File.ReadAllBytes(saved.File);
            var bytes=new byte[expected.Length*4];Buffer.BlockCopy(expected,0,bytes,0,bytes.Length);
            Require(saved.Duration==.45&&saved.Start==0&&saved.End==0&&saved.Source==""&&saved.Name=="Unique trim"&&
                pcm.SequenceEqual(bytes),"stored bytes contain only selected frames");
            Files(10,"single trimmed pad committed");
            await AppCapture(true);take=app.CaptureReview;
            var delayed=app.SaveCaptureReview(take);app.Mute(true);
            Require(!await delayed&&!app.HasCaptureReview,"mute cancels delayed save");
            await Wait(()=>app.State.Muted,"muted");app.Mute(false);await Wait(()=>!app.State.Muted,"unmuted");
            Files(10,"no stale save after invalidation");
            await Record();
            Require(app.HasCaptureReview&&await app.ConnectAsync()&&!app.HasCaptureReview,"reconnect discards pending recording");
            await Wait(()=>app.State.Attached,"connected");
            await AppCapture(true);
            await new MainWindow(app).CaptureUi();
            Files(10,"UI discard keeps all previous pads");
            await AppCapture(true);take=app.CaptureReview;
            app.Shutdown();
            Require(!app.HasCaptureReview&&take.Selection().All(x=>x==0),"shutdown clears owned sample buffer");
            app=new Controller();app.Initialize(root,true);
            Require(!app.HasCaptureReview&&app.Settings.ReviewCaptures,"only opt-in preference persists");
            Files(10,"restart keeps the intended library only");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<FrameworkElement> CaptureControls(DependencyObject root){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is FrameworkElement)yield return (FrameworkElement)child;
                foreach(var node in CaptureControls(child))yield return node;
            }
        }
        internal async Task CaptureUi(){
            Width=1080;Height=740;Layout();RefreshBoard(true);
            Action frame=()=>{
                chrome.Measure(new Size(1080,740));chrome.Arrange(new Rect(0,0,1080,740));chrome.UpdateLayout();
                Layout();UpdateStatus(false);panelTick?.Invoke();
            };
            Func<string,Button> button=label=>CaptureControls(openPanel).OfType<Button>().First(b=>AutomationProperties.GetName(b)==Loc.Text(label));
            Action<string> press=label=>{
                var b=button(label);if(!b.IsEnabled)throw new Exception("blocked "+label);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));frame();
            };
            foreach(var language in new[]{"de","fr","es","en"}){
                Loc.Select(this,language);OpenCapture();frame();
                var bitmap=new RenderTargetBitmap(1080,740,96,96,PixelFormats.Pbgra32);
                bitmap.Render(chrome);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
                using(var f=File.Create(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"capture-"+language+".png")))png.Save(f);
                CaptureReviewTests.Require(!IsVisible&&!Live.Preview&&button("Save selection").IsEnabled&&
                    (language=="en"||Loc.Text("Review recording")!="Review recording"),"offscreen review in "+language);
                ClosePanel();
            }
            OpenCapture();frame();
            var wave=CaptureControls(openPanel).OfType<Waveform>().First();
            var peer=UIElementAutomationPeer.CreatePeerForElement(wave);
            wave.Set(.1,.8,true);frame();
            CaptureReviewTests.Require(peer.GetItemStatus().Contains("0.1")&&app.CaptureReview.Start==4800&&
                app.CaptureReview.End==38400,"accessible waveform applies frame selection");
            var start=CaptureControls(openPanel).OfType<TextBox>().First(t=>AutomationProperties.GetName(t)=="Start in seconds");
            start.Text="0.9";frame();CaptureReviewTests.Require(!button("Save selection").IsEnabled,"inverted range prevents save");
            start.Text="0,25";frame();press("Private preview");
            await CaptureReviewTests.Wait(()=>Live.Preview&&app.CaptureReview.Start==12000,"localized decimal trim and headphone audition");
            ClosePanel();
            await CaptureReviewTests.Wait(()=>!Live.Preview&&app.HasCaptureReview,"closing stops preview, allows resuming");
            OpenCapture();frame();press("Reset");
            CaptureReviewTests.Require(app.CaptureReview.Start==0&&app.CaptureReview.End==48000,"reset range");
            press("Discard take");ClosePanel();
        }
    }
}
