using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Collections.Generic;

namespace Relay
{
    internal static class VoiceLabTests
    {
        static int result=1;
        static Controller app;
        internal static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label);Console.WriteLine("PASS "+label);
        }
        internal static async Task Wait(Func<bool> ready,string label){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<6500)await Task.Delay(20);
            Check(ready(),label);
        }
        [STAThread] public static int Main(string[] args){
            var runtime=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run(args.Contains("--cuda"));result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();
            return result;
        }
        static async Task Run(bool cuda){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);app.Settings.Language="en";
            var media=new Media(root);
            var samples=new float[144000];
            for(int i=0;i<samples.Length/2;i++){
                double a=(2*Math.PI*157/48000)*i;
                samples[i*2]=(float)(.2*Math.Sin(a)+.11*Math.Sin(4*a)+.06*Math.Sin(11*a)+.03*Math.Sin(19*a));
                samples[i*2+1]=-samples[i*2];
            }
            var p=media.Store(samples,"My phrase","Favorites","");
            var controls=new LabControls{Id=22,Studio=true,Amount=.9,Pitch=3.5,Tone=.58,Room=.27,Formant=-2.25};
            Check(!app.ApplyLab(controls)&&!app.State.Attached,"Disconnected lab cannot activate the live mic");
            Check(Math.Abs(VoiceCompare.Delay(48000,512)-37.333333)<.001&&
                Math.Abs(VoiceCompare.Delay(44100,256)-34.83)<.005&&
                Math.Abs(VoiceCompare.Delay(96000,1024)-37.333333)<.001&&VoiceCompare.Delay(48000,0)==0,
                "UI playout estimates for supported rates and fallback");
            Check(VoiceCompare.PitchMayExceedBudget(48000,2048,true)&&
                VoiceCompare.PitchMayExceedBudget(44100,2048,true)&&
                !VoiceCompare.PitchMayExceedBudget(48000,512,true)&&
                !VoiceCompare.PitchMayExceedBudget(44100,2048,false)&&
                !VoiceCompare.PitchMayExceedBudget(0,0,true),
                "Only warn on pitched voices that may exceed the live timing target");
            var trio=await app.CompareVoices(p,controls,false,CancellationToken.None);
            double diff=trio.Max(r=>r.Variant.Loudness)-trio.Min(r=>r.Variant.Loudness);
            Check(trio.Length==3&&diff<.20&&trio.All(r=>r.Samples.Length==samples.Length&&r.Variant.PeakDb<=-1.95)&&
                !trio[0].Samples.SequenceEqual(trio[1].Samples)&&!trio[1].Samples.SequenceEqual(trio[2].Samples),
                "Anti-phase source, three distinct results, matched loudness span "+diff.ToString("F2")+" LU");
            var studio=await app.CompareVoices(p,controls,false,CancellationToken.None,true);
            Check(studio.All(r=>r.Samples.Length==samples.Length&&r.Variant.PeakDb<=-1.95)&&
                studio.Max(r=>r.Variant.Loudness)-studio.Min(r=>r.Variant.Loudness)<.20&&
                studio[2].Variant.Tags=="voice detail"&&!studio[1].Samples.SequenceEqual(trio[1].Samples)&&
                !studio[2].Samples.SequenceEqual(trio[2].Samples)&&!studio[2].Samples.SequenceEqual(studio[1].Samples),
                "Detailed pitch reaches both offline branches at matched level");
            if(cuda){
                var gpu=await app.CompareVoices(p,controls,true,CancellationToken.None);
                Check(trio[0].Samples.SequenceEqual(gpu[0].Samples)&&trio[1].Samples.SequenceEqual(gpu[1].Samples)&&
                    gpu[2].Samples.Zip(trio[2].Samples,(x,y)=>Math.Abs(x-y)).Max()<.0002,"Optional CUDA comparison keeps CPU reference and pitch branches");
            }
            bool stopped=false,invalid=false;
            try{await app.CompareVoices(p,controls,false,new CancellationToken(true));}
            catch(OperationCanceledException){stopped=true;}
            var bad=controls.Clone();bad.Formant=9;
            try{await app.CompareVoices(p,bad,false,CancellationToken.None);}
            catch(InvalidDataException){invalid=true;}
            Check(stopped&&invalid,"Cancellation and invalid formant range");
            app.RememberLab(controls,null);
            var custom=controls.Clone();custom.Id=24;
            app.RememberLab(custom,new string('a',64));
            app.Shutdown();
            app=new Controller();app.Initialize(root,true);app.Settings.Language="en";
            var restored=app.RecallLab(22,null);
            Check(restored!=null&&restored.Pitch==3.5&&restored.Formant==-2.25&&restored.Studio&&restored.Lock&&
                app.RecallLab(24,new string('a',64))!=null&&app.RecallLab(24,new string('b',64))==null,
                "Preset persistence and model-specific separation");
            await new MainWindow(app).CheckLabUi();
            app.Start();
            await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"Dedicated synthetic audio host");
            Check(await app.ConnectAsync(),"Synthetic host connected");
            await app.PreviewCaller(trio[2]);
            await Wait(()=>app.State.Preview&&app.State.A1>.001&&!app.State.Armed&&app.State.Voice==0&&app.State.Playing==0,
                "Offline conversion reaches private monitor with live bus disarmed");
            app.StopPreview();
            app.Settings.Channel=1;app.ApplySettings();
            Check(await app.ArmAsync(true),"Arm simulated B1 from desktop");
            await Wait(()=>app.State.Armed,"Synthetic host armed");
            Check(app.ApplyLab(controls),"Apply requested controls to simulated host");
            await Wait(()=>app.State.Voice==22&&app.State.Neural==1,"New 9-field VOICE reaches isolated worker");
            Check(!await app.Send("VOICE",22,1,0,"0.5","0.5",1,1,7),"Native host rejects invalid formant");
            Check(await app.Send("VOICE",1,1,0,"0.5","0.5",1),"Legacy 7-field VOICE accepted");
            Check(await app.Send("VOICE",0,1,0,"0.5","0.5"),"Legacy 6-field VOICE accepted");
            Check(await app.ArmAsync(false),"Disarm simulated host");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<Button> LabButtons(DependencyObject root){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is Button)yield return (Button)child;
                foreach(var b in LabButtons(child))yield return b;
            }
        }
        internal async Task CheckLabUi(){
            Width=1080;Height=740;Layout();RefreshBoard(true);
            Action frame=()=>{
                chrome.Measure(new Size(1080,740));chrome.Arrange(new Rect(0,0,1080,740));chrome.UpdateLayout();Layout();UpdateStatus(false);
            };
            Func<string,Button> button=label=>LabButtons(openPanel).FirstOrDefault(b=>AutomationProperties.GetName(b)==label);
            Action<string> press=label=>{
                var b=button(label);
                if(b==null||!b.IsEnabled)throw new Exception("Missing lab action "+label);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };
            OpenTraining();frame();press("Voice lab");frame();
            press("Render");
            await VoiceLabTests.Wait(()=>{frame();return button("Blind test")!=null;},"Offscreen WPF renders comparison");
            press("Blind test");frame();press("Reveal voices");frame();
            press("Render");
            await VoiceLabTests.Wait(()=>{frame();return button("Blind test")!=null;},"Reveal and rerender without stale buttons");
            var bmp=new RenderTargetBitmap(1080,740,96,96,PixelFormats.Pbgra32);
            bmp.Render(chrome);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-lab.png")))encoder.Save(file);
            ClosePanel();
            foreach(var language in new[]{"en","de","fr","es"}){
                Loc.Select(this,language);
                ShowVoiceLab(new LabControls{Id=21,Pitch=4,Studio=true},app.Pads.First(x=>x.Id==2));frame();
                string title=Loc.Text("Detailed pitch")+" · ";
                press(title+Loc.Text("On"));frame();
                press(Loc.Text("Render"));
                await VoiceLabTests.Wait(()=>{frame();return button(Loc.Text("Blind test"))!=null;},
                    "Existing fast pitch comparison "+language);
                press(title+Loc.Text("Off"));frame();
                VoiceLabTests.Check(button(Loc.Text("Blind test"))==null&&button(title+Loc.Text("On"))!=null,
                    "Changing pitch renderer clears stale variants "+language);
                ClosePanel();
            }
            foreach(var language in new[]{"de","fr","es"}){
                Loc.Select(this,language);OpenVoiceLab();frame();
                VoiceLabTests.Check(Loc.Text("Voice lab")!="Voice lab"&&openPanel.ActualWidth>300,"Localized voice lab "+language);
                ClosePanel();
            }
            Loc.Select(this,"en");
            Close();
        }
    }
}
