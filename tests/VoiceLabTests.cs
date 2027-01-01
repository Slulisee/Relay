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
        static void TrainProfile(Media media){
            var files=new string[2];
            for(int j=0;j<2;j++){
                var samples=new float[4*48000*2];
                for(int i=0;i<samples.Length/2;i++){
                    double t=i/48000d,p=2*Math.PI*(144*t+1.7*Math.Sin(5.1*t));
                    samples[i*2]=samples[i*2+1]=(float)((.65+.22*Math.Sin(8.7*t))*
                        ((j==0?.36:.21)*Math.Sin(p)+.14*Math.Sin(3*p)+(j==0?.17:.38)*Math.Sin(12*p)+.09*Math.Sin(18*p)+.05*Math.Sin(29*p)));
                }
                files[j]=media.Temp(".wav");
                media.Export(media.Store(samples,"Phrase "+j,"Favorites",""),files[j]);
            }
            string profile=Path.Combine(media.Root,"Profiles","Active.rvcprofile");
            Directory.CreateDirectory(Path.GetDirectoryName(profile));
            string worker=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayNeural.exe");
            string args="--train \""+files[0]+"\" \""+files[1]+"\" \""+profile+"\"";
            using(var process=Process.Start(new ProcessStartInfo(worker,args){UseShellExecute=false,CreateNoWindow=true})){
                if(!process.WaitForExit(30000)){process.Kill();throw new TimeoutException("Profile training timed out");}
                Check(process.ExitCode==0&&File.Exists(profile),"Personal model trained from generated inputs in the isolated library");
            }
        }
        // Loudness matching changes the common gain. Compare waveform shape
        // after removing that one scalar, retaining polarity and sample timing.
        static bool Aligned(float[] a,float[] b){
            if(a.Length!=b.Length)return false;
            double aa=0,ab=0,bb=0;
            for(int i=0;i<a.Length;i++){aa+=(double)a[i]*a[i];ab+=(double)a[i]*b[i];bb+=(double)b[i]*b[i];}
            return aa>0&&bb>0&&ab/Math.Sqrt(aa*bb)>.99999999;
        }
        static async Task CheckRack(Media media,Pad pad,LabControls lab,CallerResult[] dry,CallerResult[] detail,bool cuda){
            var s=app.Settings;
            var token=CancellationToken.None;
            string patch=RackPatch.Recipe(2).Encode();
            s.RackData=patch;s.RackEnabled=true;
            var request=app.CompareVoices(pad,lab,false,token);
            s.RackData=RackPatch.Recipe(3).Encode();
            var wet=await request;
            var actual=media.Render(pad).Where((x,i)=>i%2==0).ToArray(); // Anti-phase fixture selects the left side.
            var settings=lab.Options();settings.RackEnabled=true;settings.RackData=patch;
            CallerRenderer.Voice(actual,lab.Id,settings,token,false,media.Root);
            Check(Aligned(wet[2].Samples,actual.SelectMany(x=>new[]{x,x}).ToArray())&&!Aligned(wet[2].Samples,dry[2].Samples),
                "Preview snapshots the selected pre/post rack before background rendering");
            Check(Aligned(wet[0].Samples,dry[0].Samples)&&Aligned(wet[1].Samples,dry[1].Samples)&&
                wet.Max(r=>r.Variant.Loudness)-wet.Min(r=>r.Variant.Loudness)<.20&&wet.All(r=>r.Variant.PeakDb<=-1.95),
                "Clean and pitch references stay rack-free and all three are level matched");
            s.RackData=patch;
            var offline=await app.CompareVoices(pad,lab,false,token,true);
            Check(offline.Zip(detail,(a,b)=>a.Samples.SequenceEqual(b.Samples)).All(x=>x),"Explicit detailed render bypasses the rack");
            var zero=lab.Clone();zero.Pitch=0;
            var plain=await app.CompareVoices(pad,zero,false,token,true);
            s.RackEnabled=false;
            var zeroDry=await app.CompareVoices(pad,zero,false,token);
            s.RackEnabled=true;
            Check(plain[0].Samples.SequenceEqual(plain[1].Samples)&&plain[2].Variant.Tags!="voice detail"&&
                !Aligned(plain[2].Samples,zeroDry[2].Samples)&&
                plain[2].Samples.SequenceEqual((await app.CompareVoices(pad,zero,false,token))[2].Samples),
                "Zero pitch keeps both references clean and uses the rack even after detailed comparison");
            if(cuda){
                var gpu=await app.CompareVoices(pad,lab,true,token);
                Check(Aligned(wet[2].Samples,gpu[2].Samples),"CUDA offline render includes the same rack");
            }
            s.RackData=null;
            var implicitRack=await app.CompareVoices(pad,lab,false,token);
            s.RackData=RackPatch.Recipe(0).Encode();
            Check(implicitRack[2].Samples.SequenceEqual((await app.CompareVoices(pad,lab,false,token))[2].Samples),
                "Empty enabled rack uses the same default as live");
            s.RackData="1,0";
            bool refused=false;
            try{await app.CompareVoices(pad,lab,false,token);}catch(InvalidDataException e){refused=e.Message==LabRack.Error;}
            Check(refused&&s.RackData=="1,0","Malformed active rack refused without changing settings");
            s.RackEnabled=false;
            Check(dry[2].Samples.SequenceEqual((await app.CompareVoices(pad,lab,false,token))[2].Samples),
                "Disabled rack ignores stored data");
            TrainProfile(media);
            var personal=lab.Clone();personal.Id=24;
            var custom=await app.CompareVoices(pad,personal,false,token);
            s.RackData=patch;s.RackEnabled=true;
            var customRack=await app.CompareVoices(pad,personal,false,token);
            Check(!Aligned(custom[2].Samples,customRack[2].Samples)&&Aligned(custom[0].Samples,customRack[0].Samples)&&
                Aligned(custom[1].Samples,customRack[1].Samples),"My timbre applies the rack only to the converted sample");
            s.RackEnabled=false;s.RackData=null;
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
            await CheckRack(media,p,controls,trio,studio,cuda);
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
            app.Settings.RackEnabled=true;app.Settings.RackData="1,0";
            Check(!app.ApplyLab(controls)&&app.State.Voice==0,"Invalid rack cannot apply a live voice");
            app.Settings.RackData=RackPatch.Recipe(2).Encode();
            Check(app.ApplyLab(controls),"Apply requested controls to simulated host");
            await Wait(()=>app.State.Voice==22&&app.State.Neural==1,"Live VOICE with rack reaches isolated worker");
            Check(!await app.Send("VOICE",22,1,0,"0.5","0.5",1,1,7),"Native host rejects invalid formant");
            Check(await app.Send("VOICE",1,1,0,"0.5","0.5",1),"Legacy 7-field VOICE accepted");
            Check(await app.Send("VOICE",0,1,0,"0.5","0.5"),"Legacy 6-field VOICE accepted");
            Check(await app.ArmAsync(false),"Disarm simulated host");
        }
    }

    public sealed partial class MainWindow
    {
        static bool LabCaption(DependencyObject root,string label){
            if(root is TextBlock text&&text.Text==label)return true;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
                if(LabCaption(VisualTreeHelper.GetChild(root,i),label))return true;
            return false;
        }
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
                S.RackEnabled=true;S.RackData=RackPatch.Recipe(2).Encode();
                ShowVoiceLab(new LabControls{Id=21,Pitch=4,Studio=true},app.Pads.First(x=>x.Id==2));frame();
                string title=Loc.Text("Detailed pitch")+" · ";
                string wet="Timbre uses the live voice and rack. Clean and Pitch skip the rack.";
                string offline="Offline only. Detailed pitch preserves short endings and skips the rack.";
                string dry="Timbre uses the live voice settings. The rack is off.";
                foreach(string caption in new[]{wet,offline,dry,LabRack.Error,"The rack changed. Render again to hear it.",
                    "Live uses fast pitch and your current rack settings."})
                    if(language!="en"&&Loc.Text(caption)==caption)throw new Exception("Untranslated "+language+" "+caption);
                VoiceLabTests.Check(button(title+Loc.Text("Off"))!=null&&LabCaption(openPanel,Loc.Text(wet)),
                    "Voice lab opens in live mode with rack "+language);
                press(Loc.Text("Render"));
                await VoiceLabTests.Wait(()=>{frame();return button(Loc.Text("Blind test"))!=null;},
                    "Live pitch comparison "+language);
                press(title+Loc.Text("Off"));frame();
                VoiceLabTests.Check(button(Loc.Text("Blind test"))==null&&button(title+Loc.Text("On"))!=null&&LabCaption(openPanel,Loc.Text(offline)),
                    "Explicit offline pitch clears stale variants and explains rack exclusion "+language);
                press(title+Loc.Text("On"));frame();
                press(Loc.Text("Render"));
                await VoiceLabTests.Wait(()=>{frame();return button(Loc.Text("Blind test"))!=null;},"Return to live rendering "+language);
                S.RackEnabled=false;panelTick();frame();
                VoiceLabTests.Check(button(Loc.Text("Blind test"))==null&&LabCaption(openPanel,Loc.Text(dry)),
                    "Rack change clears stale variants "+language);
                press(Loc.Text("Render"));
                S.RackEnabled=true;panelTick();frame();
                await VoiceLabTests.Wait(()=>{frame();return button(Loc.Text("Render")).IsEnabled;},
                    "Render completes after a rack change "+language);
                VoiceLabTests.Check(button(Loc.Text("Blind test"))==null&&LabCaption(openPanel,Loc.Text(wet)),
                    "A superseded render cannot replace the new rack preview "+language);
                S.RackEnabled=true;S.RackData="1,0";panelTick();frame();
                VoiceLabTests.Check(!button(Loc.Text("Render")).IsEnabled&&LabCaption(openPanel,Loc.Text(LabRack.Error)),
                    "Invalid rack blocks rendering with explanation "+language);
                ClosePanel();
                S.RackEnabled=false;S.RackData=null;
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
