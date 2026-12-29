using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Automation;

namespace Relay
{
    public partial class Controller
    {
        internal int PreviewId {get{return previewToken;}}
        internal Task PauseLoader(){return loading.WaitAsync();}
        internal void ResumeLoader(){loading.Release();}
        internal Task<string[]> Probe(params object[] command){return loader.Send(command);}
    }
    internal static class MixReviewTests
    {
        static Controller c;
        static int result=1;
        internal static void Assert(bool ok,string label){
            if(!ok)throw new Exception("FAIL "+label+" / "+c.State.Phase+" / "+c.State.Note);
            Console.WriteLine("PASS "+label);
        }
        internal static async Task Wait(Func<bool> ready,string label,int ms=4500){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<ms)await Task.Delay(20);
            Assert(ready(),label);
        }
        [STAThread] public static int Main(string[] args){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run(args);result=0;}catch(Exception e){Console.Error.WriteLine(e);}
                finally{c?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static async Task Run(string[] args){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            string cache=Directory.CreateDirectory(Path.Combine(root,"Cache")).FullName;
            string interrupted=Path.Combine(cache,"RelayMixCheck-"+Guid.NewGuid().ToString("N"));
            string keepFile=Path.Combine(cache,"RelayMixCheck-myrecording.wav");
            foreach(string path in new[]{interrupted+".wav",interrupted+".f32",interrupted+".mp3",keepFile})File.WriteAllText(path,"fixture");
            c=new Controller();
            c.Notify+=s=>Console.WriteLine("notice | "+s);
            var startup=Stopwatch.StartNew();c.Initialize(root,true);
            Console.WriteLine("Fresh library milliseconds "+startup.ElapsedMilliseconds);
            Assert(!File.Exists(interrupted+".wav")&&!File.Exists(interrupted+".f32")&&File.Exists(keepFile)&&File.Exists(interrupted+".mp3"),"recover interrupted review audio only");
            File.Delete(keepFile);File.Delete(interrupted+".mp3");
            var sine=new float[192000];
            foreach(int rate in new[]{44100,96000}){
                for(int i=0;i<rate;i++)sine[2*i]=sine[2*i+1]=(float)(.45*Math.Sin(i*2*Math.PI*340/rate));
                var x=ReviewTake.ConvertRate(sine.Take(rate*2).ToArray(),rate);
                Assert(x.Length==96000&&Math.Abs(x[2*1121]-.45*Math.Sin(1121*2*Math.PI*340/48000))<.0002,"offline rate conversion "+rate);
            }
            for(int i=0;i<96000;i++)sine[2*i]=sine[2*i+1]=(float)Math.Sin(i*2*Math.PI*32000/96000);
            Assert(ReviewTake.ConvertRate(sine,96000).Skip(100).Take(95000).Max(v=>Math.Abs(v))<.002,"96 kHz antialias filter");
            var malformed=new byte[52];
            try{ReviewTake.Read(malformed,"x",48000,2);throw new Exception("accepted bad WAV");}catch(InvalidDataException){}
            c.Start();await Wait(()=>c.State.Phase=="ready","isolated synthetic engine");
            Assert(await c.ConnectAsync(),"connect");await Task.Delay(250);
            Assert(!c.State.Armed&&c.CheckRequirement(ReviewTap.Mix)!=""&&c.CheckRequirement(ReviewTap.Receiver)=="","disarmed endpoint-only check");
            var a=await c.CheckMix(ReviewTap.Receiver,1);
            Assert(a.Receiver.Samples.Length==96000&&a.Mix==null&&a.Receiver.Variant.PeakDb> -16&&a.Receiver.Variant.PeakDb< -14,"B1 fixture final stereo peak and duration");
            var captured=a.Receiver.Samples;
            a.Clear();Assert(captured.All(x=>x==0),"clear completed sample arrays");
            var cancel=c.CheckMix(ReviewTap.Receiver,5);
            await Task.Delay(130);
            Assert(!await c.ArmAsync(true),"cannot arm during receiver capture");
            c.CancelCheck();await Cancelled(cancel);
            Assert(await c.ArmAsync(true),"arm simulation");await Wait(()=>c.State.Armed,"armed");
            c.Play(c.Pads[0]);
            await Wait(()=>c.State.Playing>0,"playing a pad during check");
            var b=await c.CheckMix(ReviewTap.Both,1);
            Assert(b.Mix.Samples.Length==96000&&b.Receiver.Samples.Length==96000&&b.Mix.Variant.PeakDb> -65,"two actual capture paths with synthetic samples");
            Assert(!c.State.Preview&&c.Pads.Count==8&&c.Settings.Replay==0,"no automatic playback, library entry or mic history");
            Assert((await c.Probe("MIX","STATUS"))[1]=="idle","cleared native take after export");
            try{await c.HearCheck(b.Mix,0,CancellationToken.None);throw new Exception("armed playback");}catch(InvalidOperationException){}
            Assert(await c.ArmAsync(false),"disarm");
            await Wait(()=>!c.State.Armed,"live off");
            await c.HearCheck(b.Mix,1,CancellationToken.None);
            await Wait(()=>c.State.Preview&&c.State.Playing==0&&!c.State.Armed,"private mono preview only");
            int prior=c.PreviewId;
            await c.PauseLoader();
            try{
                var bad=c.Pads[1].Clone();bad.Hash=new string('a',64);
                c.PreviewDraft(bad,false);
                Assert(c.PreviewId>0&&c.PreviewId!=prior,"replacement claims preview while loader is busy");
                c.EndReviewPreview();
                await Wait(()=>!c.State.Preview,"discard interrupts old take during pending replacement",480);
            }finally{c.ResumeLoader();}
            await Wait(()=>c.PreviewId==0&&c.CheckRequirement(ReviewTap.Receiver)=="","failed preview does not leave Mix check blocked");
            await Task.Delay(250);
            Assert((await c.Probe("CACHED",999999997))[1]=="0","discard temporary review cache");
            b.Clear();
            Assert(await c.ArmAsync(true),"rearm");await Wait(()=>c.State.Armed,"live again");
            var stop=c.CheckMix(ReviewTap.Both,5);await Task.Delay(380);c.Mute(true);
            await Cancelled(stop);
            await Wait(()=>c.State.Muted&&!c.CheckingMix,"mute cancels both");
            c.Mute(false);await Wait(()=>!c.State.Muted,"explicit unmute");
            var locked=c.CheckMix(ReviewTap.Receiver,3);await Task.Delay(200);
            await c.Probe("LOCK");await c.Probe("UNLOCK");await Cancelled(locked);
            await new MainWindow(c).ReviewUi();
            Assert(!c.CheckingMix&&c.Pads.Count==8&&!c.State.Recording&&c.Settings.Replay==0,"no pending recording or persistent draft");
            Assert(!Directory.GetFiles(Path.Combine(root,"Cache"),"*.wav").Any(),"no temporary WAVs after review");
        }
        static async Task Cancelled(Task<ReviewTake> t){
            try{await t;throw new Exception("cancelled review returned audio");}
            catch(OperationCanceledException){}
            Assert(!c.CheckingMix,"recording cancelled");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<Button> ReviewButtons(DependencyObject root){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is Button)yield return (Button)child;
                foreach(var b in ReviewButtons(child))yield return b;
            }
        }
        internal async Task ReviewUi(){
            Width=1080;Height=740;Layout();RefreshBoard(true);
            Action frame=()=>{
                chrome.Measure(new Size(1080,740));chrome.Arrange(new Rect(0,0,1080,740));
                chrome.UpdateLayout();Layout();UpdateStatus(false);panelTick?.Invoke();
            };
            Func<string,Button> button=key=>ReviewButtons(openPanel).FirstOrDefault(b=>AutomationProperties.GetName(b)==key);
            Action<string> press=key=>{
                var b=button(key);if(b==null||!b.IsEnabled)throw new Exception("missing action "+key);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));frame();
            };
            Action<string> image=name=>{
                frame();var bmp=new RenderTargetBitmap(1080,740,96,96,PixelFormats.Pbgra32);
                bmp.Render(chrome);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
                using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png")))encoder.Save(f);
            };
            foreach(string lang in new[]{"de","fr","es","en"}){
                Loc.Select(this,lang);OpenMixReview();frame();image("review-"+lang);
                MixReviewTests.Assert(!app.CheckingMix&&!Live.Armed&&button(Loc.Text("Record mix"))?.IsEnabled==false,"idle review in "+lang);
                ClosePanel();
            }
            await app.ArmAsync(true);await MixReviewTests.Wait(()=>Live.Armed,"UI rearm");
            OpenRoutes();frame();press("Mix check");frame();press("Record mix");
            await Task.Delay(320);image("review-active");ClosePanel();
            await MixReviewTests.Wait(()=>!app.CheckingMix,"panel close cancels take");
            OpenCapture();frame();press("Mix check");frame();press("Record mix");
            await MixReviewTests.Wait(()=>{frame();return button("Relay mix")!=null;},"completed mix displayed",8500);
            MixReviewTests.Assert(!button("Relay mix").IsEnabled,"disabled until disarmed");
            press("Disarm output");await MixReviewTests.Wait(()=>{frame();return button("Relay mix").IsEnabled;},"disarm unlocks review");
            image("review-ready");press("Relay mix");
            await MixReviewTests.Wait(()=>Live.Preview&&!Live.Armed,"UI headphone playback");
            press("Discard take");await MixReviewTests.Wait(()=>!Live.Preview&&button("Relay mix")==null,"discard removes preview and graph");
            ClosePanel();
        }
    }
}
