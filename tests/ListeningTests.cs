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

namespace Relay
{
    internal static class ListeningTests
    {
        static Controller app;
        static readonly CancellationToken none=CancellationToken.None;
        internal static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label);Console.WriteLine("PASS "+label);
        }
        internal static async Task Wait(Func<bool> ready,string label){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<8000)await Task.Delay(20);
            Check(ready(),label);
        }
        [STAThread] public static int Main(string[] args){
            int rc=1;
            var runtime=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run(args.Contains("--offline"));rc=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return rc;
        }
        static float[] Vowel(double pitch,bool anti=false){
            var samples=new float[2*48000*2];var rng=new Random(56);
            for(int i=0;i<samples.Length/2;i++){
                double t=i/48000d,a=2*Math.PI*pitch*t;
                double env=Math.Min(1,Math.Max(0,Math.Min(t-.1,1.9-t)*40));
                float x=(float)(env*(.16*Math.Sin(a)+.11*Math.Sin(2*a)+.06*Math.Sin(5*a)+.04*Math.Sin(8*a)+.001*(2*rng.NextDouble()-1)));
                if(t>1.3&&t<1.6)x=(float)(.092*(2*rng.NextDouble()-1));
                samples[2*i]=x;samples[2*i+1]=anti?-x:x;
            }
            return samples;
        }
        static void Profile(){
            foreach(double target in new[]{80d,110,180,240,319,420}){
                var speech=SpeechProbe.Scan(Vowel(target),none);
                Check(Math.Abs(speech.Median-target)<1&&speech.Voiced>.60&&speech.Voiced<.90,"Known F0 "+target+" Hz, measured "+speech.Median.ToString("0.00")+" Hz");
            }
            var anti=SpeechProbe.Scan(Vowel(190,true),none);
            Check(anti.StrongerSide&&anti.FoldDb< -90&&Math.Abs(anti.Median-190)<1,"Opposite polarity falls back to one side");
            var noise=Vowel(130);var rng=new Random(191);
            for(int i=0;i<noise.Length;i++)noise[i]=(float)(rng.NextDouble()*.1);
            Check(SpeechProbe.Scan(noise,none).Median==0,"Unvoiced noise has no saved pitch");
            bool quiet=false,invalid=false,cancelled=false;
            try{SpeechProbe.Scan(new float[96000],none);}catch(InvalidDataException){quiet=true;}
            noise[3]=Single.NaN;
            try{SpeechProbe.Scan(noise,none);}catch(InvalidDataException){invalid=true;}
            try{SpeechProbe.Scan(noise,new CancellationToken(true));}catch(OperationCanceledException){cancelled=true;}
            Check(quiet&&invalid&&cancelled&&SpeechProbe.ShiftTo(100,200)==12&&SpeechProbe.ShiftTo(100,400)==12,"Reject silence, NaN and cancelled input, bounded semitone target");
        }
        static void Timing(LabControls controls){
            var signal=DelayProbe.Markers();
            Func<int,float[]> shifted=n=>{
                var path=new float[signal.Length];Array.Copy(signal,0,path,n,path.Length-n);return path;
            };
            var first=DelayProbe.Measure(signal,shifted(839),none);
            var last=DelayProbe.Measure(signal,shifted(1533),none);
            var delta=DelaySeries.Subtract(first,last);
            Check(first.Correlated==100&&last.Correlated==100&&Math.Abs(delta.P95-694/48d)<.00001,"100 synchronized markers recover +694 samples at 48 kHz");
            var skew=shifted(1500);Array.Copy(signal,signal.Length/2,skew,signal.Length/2+1860,signal.Length/2-1860);
            var drift=DelayProbe.Measure(signal,skew,none);
            bool rejected=false;try{DelaySeries.Subtract(first,drift);}catch(InvalidDataException){rejected=true;}
            Check(rejected&&!drift.Stable,"Refuse drifted baseline subtraction");
            var broken=(float[])signal.Clone();Array.Clear(broken,0,8000);bool missing=false;
            try{DelayProbe.Measure(signal,broken,none);}catch(InvalidDataException){missing=true;}
            Check(missing,"Missing event rejected");
            var result=DelayProbe.Run(controls,none);
            var labels=new[]{"Clean","Dispatch","Broadcast","Automaton","Pitch","Timbre"};
            for(int i=0;i<result.Length;i++){
                var r=result[i];Check(r.Values.Length==100&&r.P95<50,labels[i]+" 100 offline attacks p50 "+r.P50.ToString("0.00")+" p95 "+r.P95.ToString("0.00")+" p99 "+r.P99.ToString("0.00")+" max "+r.Worst.ToString("0.00")+" ms, correlation "+r.Correlated);
            }
            Check(result[0].Worst==0&&result[4].P50>4&&result[5].P50>4,"Pitch adds delay, Clean adds zero frames");
            // The picker checks the first changed samples. A carrier near
            // zero can still suppress the next few milliseconds of a word.
            foreach(int id in new[]{4,16,17}){
                DelaySeries measured;
                if(id==4)measured=result[3];
                else{
                    var processed=(float[])signal.Clone();
                    CallerRenderer.Voice(processed,id,new Settings(),none);
                    measured=DelayProbe.Measure(signal,processed,none);
                }
                Check(measured.P95<=5&&measured.Values.Length==100,
                    Controller.Voices[id]+" sustained attack p95 "+measured.P95.ToString("0.00")+" ms");
            }
        }
        static void Ballots(LabControls controls){
            var random=new Random(249);
            var book=new BlindBook();
            for(int listener=1;listener<=5;listener++){
                var order=BlindTrial.Plan(10,0,1,random);
                if(order.Count!=30||order.GroupBy(x=>x.Phrase).Any(g=>g.Count()!=3))throw new Exception("Unbalanced phrase plan");
                foreach(var test in order){
                    if(test.Index(2)!=test.Index(test.Answer)||test.A==test.B)throw new Exception("Wrong X mapping");
                    test.Heard=7;
                    var values=new[]{4,5,3,2,3,2,5,1};
                    book.Picks.Add(test.Pick(listener,listener,test.Answer,1,controls,values,new[]{1,3},.02));
                }
            }
            book.Listener=5;book.LastRun=5;
            Check(book.Valid()&&book.Picks.Count==150&&book.Picks.All(x=>x.Preferred()==x.B&&x.Answer==x.Guess)&&book.Picks.Count(x=>x.Answer==1)>50&&book.Picks.Count(x=>x.Answer==1)<100,
                "Simulated ballots only, 5 slots × 10 phrases × 3 pairs, masked identities and correct mapping");
            var trial=BlindTrial.Plan(1,0,1,random).First();bool missing=false;
            try{trial.Pick(1,1,0,1,controls,new int[8],new int[2],.01);}catch(InvalidOperationException){missing=true;}
            Check(missing,"No vote before playback");
        }
        static async Task Run(bool offline){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);app.Settings.Language="en";
            var controls=new LabControls{Id=22,Studio=true,Amount=1,Pitch=3,Tone=.5,Room=.5};
            Profile();Ballots(controls);Timing(controls);
            var media=new Media(root);
            var pulses=DelayProbe.Markers();var capture=new float[pulses.Length*2];
            for(int i=0;i<pulses.Length;i++){capture[i*2]=pulses[i];capture[i*2+1]=i<1231?0:-.61f*pulses[i-1231];}
            var stereo=media.Store(capture,"Simulated aligned taps","Favorites","");
            var measured=await app.MeasureReturn(stereo,none);
            Check(measured.Correlated==100&&Math.Abs(measured.P95-1231/48d)<1e-6,
                "Saved stereo taps recover polarity-inverted return with 1,231 samples of delay");
            stereo.Speed=1.05;Check(!DelayProbe.Eligible(stereo),"Timing refuses speed-adjusted material");
            var source=media.Store(Vowel(166,true),"NOT-FOR-STORAGE","Favorites","");source.Transcript="PRIVATE WORDS";
            var scan=await app.ScanSpeaker(source,none);
            var trio=await app.ListenRender(source,controls,none);
            Console.WriteLine("F0 medians "+String.Join(", ",trio.Analysis.Select(x=>x.Median.ToString("0.00")))+" Hz");
            Check(trio.Span<.30&&trio.Audio.All(x=>x.Variant.PeakDb<=-1.99)&&trio.Onsets[1]>trio.Onsets[0],"Loudness span "+trio.Span.ToString("0.000")+" LU, common onset and peak limit");
            Check(trio.Analysis[1].ErrorCents(trio.Analysis[0],3)<10,"Voiced DSP pitch within 10 cents on synthetic speech");
            var trial=BlindTrial.Plan(1,0,1,new Random(443)).First();
            var masked=trio.BlindSample(trial.Index(2),2);
            Check(masked.Variant.Name=="ABX X"&&String.IsNullOrEmpty(masked.Variant.Transcript)&&masked.Samples==trio.Audio[trial.Index(trial.Answer)].Samples,"Masked private metadata with identical X audio");
            var book=app.ListeningBook();book.Reference=SpeakerReference.From(scan);
            trial.Heard=7;
            app.RecordListening(book,trial.Pick(1,1,trial.Answer,0,controls,new[]{4,4,5,1,2,1,3,4},new[]{2,3},trio.Span));
            app.Shutdown();app=new Controller();app.Initialize(root,true);app.Settings.Language="en";
            var restored=app.ListeningBook();var json=Wire.Json(restored);
            Check(restored.Picks.Count==1&&restored.Reference.Median>165&&restored.Reference.Median<167&&
                !json.Contains("NOT-FOR-STORAGE")&&!json.Contains("PRIVATE WORDS")&&!json.Contains(source.Hash)&&!json.Contains(source.File)&&!json.Contains("Samples"),
                "Numeric calibration and trial persist without audio, names, transcript, file or pad ID");
            string path=Path.Combine(root,"Écoute.csv");
            BlindCsv.Save(path,restored.Picks);BlindCsv.Save(path,restored.Picks);
            Check(File.ReadAllLines(path).Length==2&&File.ReadAllLines(path)[1].Split(',').Length==26&&
                !File.ReadAllText(path).Contains("NOT-FOR-STORAGE"),"Explicit CSV contains numeric votes only");
            source.Id=87234;source.Name="Synthetic vowel";app.Pads.Add(source);
            if(offline)return;
            app.Start();
            await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"Dedicated synthetic audio host");
            Check(await app.ConnectAsync(),"Synthetic host connected");
            using(var cancel=new CancellationTokenSource(50)){
                Check(!await app.HearTest(masked,cancel.Token),"Interrupted audio cannot satisfy the blind playback requirement");
            }
            Check(await app.HearTest(masked,none)&&app.State.Preview&&!app.State.Armed&&app.State.Playing==0,
                "Private preview token reaches only disarmed monitor");
            await Wait(()=>app.State.A1>.001&&app.State.Preview,"Masked voice activity on the monitor");
            app.StopListening();
            await new MainWindow(app).TestListeningPages();
            Check(await app.ArmAsync(true),"Arm synthetic host");
            await Wait(()=>app.State.Armed,"Simulator armed");
            Check(!await app.HearTest(masked,none),"Reject trial playback while armed");
            Check(await app.ArmAsync(false),"Disarm simulated host");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<Button> ListeningButtons(DependencyObject root){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is Button)yield return (Button)child;
                foreach(var b in ListeningButtons(child))yield return b;
            }
        }
        internal async Task TestListeningPages(){
            Width=1080;Height=740;Layout();RefreshBoard(true);
            Action frame=()=>{
                chrome.Measure(new Size(1080,740));chrome.Arrange(new Rect(0,0,1080,740));chrome.UpdateLayout();Layout();UpdateStatus(false);panelTick?.Invoke();
            };
            Func<string,Button> button=label=>ListeningButtons(openPanel).FirstOrDefault(b=>AutomationProperties.GetName(b)==label);
            Action<string> press=label=>{
                var b=button(label);if(b==null||!b.IsEnabled)throw new Exception("Missing listening action "+label);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));frame();
            };
            Action<string> screenshot=suffix=>{
                var bmp=new RenderTargetBitmap(1080,740,96,96,PixelFormats.Pbgra32);
                bmp.Render(chrome);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
                using(var file=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"listening-"+suffix+".png")))encoder.Save(file);
            };
            OpenListening();frame();press("Analyze voice");
            await ListeningTests.Wait(()=>{frame();return button("Save reference")!=null;},"Offscreen calibration from a saved recording");
            press("Set pitch");press("Save reference");frame();
            press("New listener");press("Start blind test");
            await ListeningTests.Wait(()=>{frame();return button("ABX A")!=null;},"Offscreen blind session prepared");
            screenshot("trial");
            int previous=app.ListeningBook().Picks.Count;
            for(int i=0;i<3;i++){
                ListeningTests.Check(!button("Save vote").IsEnabled,"No vote before all samples in trial "+(i+1));
                foreach(char id in "ABX"){
                    string key="ABX "+id;press(key);
                    await ListeningTests.Wait(()=>{frame();return button(key).IsEnabled;},"Private token "+id+" in trial "+(i+1));
                }
                press("X = A");press("Tie");press("Save vote");
            }
            frame();screenshot("results");
            var saved=app.ListeningBook();
            ListeningTests.Check(saved.Picks.Count==previous+3&&saved.Listener==2&&saved.Picks.Last().Favorite==2&&
                button("Save CSV")!=null&&!Live.Armed&&Live.Voice==0,"All three anonymous votes persisted, disarmed, no voice changes");
            press("Latency");press("Measure offline");
            await ListeningTests.Wait(()=>{frame();return button("Measure offline").IsEnabled;},"Offscreen timing report");
            screenshot("timing");
            foreach(var language in new[]{"en","de","fr","es"}){
                ClosePanel();Loc.Select(this,language);OpenListening();frame();
                ListeningTests.Check((language=="en"||Loc.Text("Listening test")!="Listening test")&&openPanel.ActualWidth>300,"Offscreen listening test "+language);
                screenshot(language);
            }
            ClosePanel();Loc.Select(this,"en");Close();
        }
    }
}
