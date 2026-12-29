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
    internal static class StemTests
    {
        internal static readonly string Output=AppDomain.CurrentDomain.BaseDirectory;
        static readonly string root=Path.Combine(Output,"fixture-"+Guid.NewGuid().ToString("N"));
        static readonly CancellationToken None=CancellationToken.None;
        static Controller app;
        static int checks,models;
        static void Check(bool success,string detail){
            if(!success)throw new InvalidOperationException(detail+" / "+app?.State.Note);
            checks++;
        }
        static async Task Wait(Func<bool> done,string name){
            for(int i=0;i<320&&!done();++i)await Task.Delay(20);
            Check(done(),name);
        }
        static double Snr(float[] clean,float[] mix){
            double signal=0,error=0;
            for(int i=0;i<clean.Length;i++){
                double a=clean[i],b=mix[i];
                signal+=a*a;error+=(a-b)*(a-b);
            }
            return 10*Math.Log10(signal/Math.Max(1e-16,error));
        }
        static float[] SpacedSpeech()
        {
            // A deterministic synthetic vocal tract with a glottal pulse train and moving formants.
            // No installed voice or system audio output is required.
            var clean=new float[3*96000];
            var vowels=new[]{new[]{690,1200,2400},new[]{315,2180,3010},new[]{420,950,2300},new[]{570,1740,2480},new[]{355,780,2160}};
            double phase=0;
            var older=new double[3];var last=new double[3];
            for(int i=0;i<clean.Length/2;i++){
                double time=i/48000d,t=time*4.2;
                int index=(int)t;
                double slot=t-index;
                double envelope=Math.Min(1,Math.Min(slot/.12,(1-slot)/.25));
                if(index==0||index==6||index==12)envelope=0;
                phase+=(138+15*Math.Sin(time*4)+7*Math.Cos(time*11))/48000;
                phase-=Math.Floor(phase);
                double pulse=phase<.27?Math.Sin(2*Math.PI*phase/.27):0;
                double sample=0;
                for(int k=0;k<3;k++){
                    double freq=vowels[index%vowels.Length][k]+20*Math.Sin(t*5);
                    double r=Math.Exp(-Math.PI*(75+45*k)/48000);
                    double y=pulse+2*r*Math.Cos(2*Math.PI*freq/48000)*last[k]-r*r*older[k];
                    older[k]=last[k];last[k]=y;sample+=y;
                }
                clean[2*i]=clean[2*i+1]=(float)(envelope*Math.Tanh(sample*.002)*.45);
            }
            return clean;
        }
        static void NullTest(StemResult result)
        {
            var a=result.Mix(1,0,0,None);
            var b=result.Mix(2,0,0,None);
            var stereo=result.Input.Pcm;
            Check(a.Samples.Length==stereo.Length&&b.Samples.Length==stereo.Length,"Exact output length");
            double error=0;
            for(int i=0;i<stereo.Length;i++)error=Math.Max(error,Math.Abs(a.Samples[i]+b.Samples[i]-stereo[i]*result.PairGain));
            Check(error<1e-6,"Primary and residual null at common gain");
            Check(a.Samples.All(x=>Math.Abs(x)<=1)&&b.Samples.All(x=>Math.Abs(x)<=1),"Both outputs finite");
            var sum=result.Mix(3,0,0,None);
            Check(Snr(stereo,sum.Samples)>105,"Unity blend reconstructs input");
            var muted=result.Mix(3,-60,-60,None);Check(muted.Samples.All(x=>x==0),"Fader mute");
            var boost=result.Mix(3,12,12,None);Check(boost.Samples.All(x=>Math.Abs(x)<=1),"Boost peak guard");
        }
        static async Task Neural(string folder)
        {
            string modelA=Path.Combine(folder,"model_1.onnx"),modelB=Path.Combine(folder,"Kim_Vocal_2.onnx");
            if(!File.Exists(modelA)&&!File.Exists(modelB)){
                Console.WriteLine("Optional neural checks skipped. No local weights supplied.");return;
            }
            float[] clean=SpacedSpeech();
            Check(clean.Any(x=>Math.Abs(x)>.01),"Fresh synthetic speech");
            var noisy=(float[])clean.Clone();var random=new Random(412);
            for(int i=0;i<noisy.Length;i+=2){
                double hum=.041*Math.Sin(i*Math.PI*180/48000);
                noisy[i]+=(float)(hum+.038*(random.NextDouble()*2-1));
                noisy[i+1]+=(float)(hum+.038*(random.NextDouble()*2-1));
            }
            var p=app.StemFixture(noisy,"Synthetic speech");
            var input=await app.LoadStems(p,None);
            foreach(int k in new[]{2,3}){
                string model=k==2?modelA:modelB;
                if(!File.Exists(model))continue;
                var clock=Stopwatch.StartNew();
                var result=await app.SplitStems(new StemRunner(),input,k,model,0,0,None);
                clock.Stop();
                NullTest(result);
                double baseline=Snr(clean,noisy),after=Snr(clean,result.Estimate);
                Console.WriteLine("{0}: {1:0.00}s synthetic speech, {2} ms CPU. SNR {3:0.00} to {4:0.00} dB. Peak {5:0.0} dBFS",
                    k==2?"DTLN":"Kim Vocal 2",input.Frames/48000d,clock.ElapsedMilliseconds,baseline,after,result.Primary.PeakDb);
                Check(result.Primary.PeakDb> -60&&result.Residual.PeakDb> -60,"Non-silent stem pair");
                if(k==2)Check(Enumerable.Range(0,input.Frames).All(i=>result.Estimate[i*2]==result.Estimate[i*2+1]),"Dual mono speech");
                Check(after>baseline,"Source estimate improves synthetic speech SNR");
                if(k==3){
                    var extended=noisy.Concat(noisy).ToArray();
                    var longInput=await app.LoadStems(app.StemFixture(extended,"Two chunks"),None);
                    var two=await app.SplitStems(new StemRunner(),longInput,3,model,0,0,None);
                    Check(two.Estimate.Length==extended.Length,"Second MDX block returned");
                    var region=two.Estimate.Skip(260000*2).Take(24000*2).ToArray();
                    var expected=clean.Concat(clean).Skip(260000*2).Take(24000*2).ToArray();
                    Check(Snr(expected,region)>5,"MDX block boundary stays aligned");
                }
                models++;
            }
        }
        static async Task Run(string folder,bool fake)
        {
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);app.Settings.Language="en";
            var random=new Random(801);
            var tonal=new float[3*96000];var blend=new float[tonal.Length];var noisy=new float[tonal.Length];
            for(int i=0;i<tonal.Length;i+=2){
                double s=i/96000d;
                float baseTone=(float)(.15*Math.Sin(2*Math.PI*237*s));
                tonal[i]=tonal[i+1]=baseTone;
                float pulse=(float)(s%.55<.026?.4*(2*random.NextDouble()-1):0);
                blend[i]=baseTone+pulse;blend[i+1]=baseTone-pulse;
                float background=(float)(.032*Math.Sin(2*Math.PI*918*s)+.006*(2*random.NextDouble()-1));
                noisy[i]=noisy[i+1]=(s<.5f?0:baseTone)+background;
            }
            var pad=app.StemFixture(blend,"Isolated fixture ☀");
            var original=pad.Hash;
            var input=await app.LoadStems(pad,None);
            var runner=new StemRunner{Manual=true};
            var queued=app.SplitStems(runner,input,0,null,0,0,None);
            await Task.Delay(290);
            Check(!queued.IsCompleted&&runner.Paused,"Paused job stays pending");
            runner.Manual=false;
            var sounds=await queued;
            NullTest(sounds);
            double a=Snr(tonal,blend),b=Snr(tonal,sounds.Estimate);
            Console.WriteLine("Time-frequency separation: SNR {0:0.00} to {1:0.00} dB",a,b);
            Check(b>a+3,"Sustained signal improves over percussive noise");
            Check(runner.Progress==100,"Progress complete");
            var dirty=await app.LoadStems(app.StemFixture(noisy,"Noise profile"),None);
            var cleaned=await app.SplitStems(new StemRunner(),dirty,1,null,0,16000,None);
            NullTest(cleaned);
            var clean=(float[])tonal.Clone();Array.Clear(clean,0,48000);
            a=Snr(clean,noisy);b=Snr(clean,cleaned.Estimate);
            Console.WriteLine("Learned noise: SNR {0:0.00} to {1:0.00} dB",a,b);
            Check(b>a+3,"Profile suppresses contaminating signal");
            bool refused=false;
            try{await app.SplitStems(new StemRunner(),input,1,null,0,100,None);}catch(InvalidDataException){refused=true;}
            Check(refused,"Short noise reference blocked");
            string unverified=Path.Combine(root,"other.onnx");File.WriteAllText(unverified,"fixture");
            refused=false;
            try{await app.SplitStems(new StemRunner(),input,2,unverified,0,0,None);}catch(InvalidDataException){refused=true;}
            Check(refused,"Unverified model blocked before helper");
            var huge=pad.Clone();huge.Duration=14400;
            refused=false;
            try{await app.LoadStems(huge,None);}catch(InvalidDataException){refused=true;}
            Check(refused,"Long source rejected before allocation");
            using(var cancel=new CancellationTokenSource(220)){
                bool canceled=false;
                try{await app.SplitStems(new StemRunner{Game=true},input,0,null,0,0,cancel.Token);}catch(OperationCanceledException){canceled=true;}
                Check(canceled,"Paused worker cancellation");
            }
            Check(!Directory.EnumerateFiles(Path.Combine(root,"Cache")).Any(),"Temporary cache cleaned");
            var sample=sounds.Mix(1,0,0,None,1000,4000);
            Check(sample.Samples.Length==6000&&sample.Samples[0]==0&&sample.Samples.Last()==0,"Preview selection and safety fades");
            string wav=Path.Combine(root,"Result ☀.wav");
            StemResult.Export(sample,wav,None);
            byte[] wave=File.ReadAllBytes(wav);
            Check(wave.Length==58+sample.Samples.Length*4&&BitConverter.ToInt32(wave,4)==wave.Length-8&&BitConverter.ToInt16(wave,20)==3&&BitConverter.ToInt32(wave,24)==48000,"Stereo float WAV header");
            Check(BitConverter.ToSingle(wave,58+125*4)==sample.Samples[125],"Float WAV preserves samples");
            try{StemResult.Export(sample,wav,new CancellationToken(true));}catch(OperationCanceledException){}
            Check(wave.SequenceEqual(File.ReadAllBytes(wav)),"Canceled overwrite preserves old file");
            await Neural(folder);
            foreach(string language in new[]{"de","fr","es"}){
                app.Settings.Language=language;
                var localized=new MainWindow(app);
                var view=new MainWindow.StemPane(localized,pad);
                await view.Load();
                view.Select(1);
                localized.StemDraw("noise-"+language);
                Check(localized.StemVisible("Separate")&&Loc.Text("Separate")!="Separate","Translated separation action "+language);
                view.Close();
            }
            app.Settings.Language="en";
            var window=new MainWindow(app);
            var pane=new MainWindow.StemPane(window,pad);
            await pane.Load();
            window.StemDraw("stems");
            Check(!app.State.Preview&&app.State.Playing==0&&pane.Result==null,"No auto run or playback");
            pane.Select(1);window.StemDraw("noise");
            pane.Select(2);window.StemDraw("speech");
            pane.Select(3);window.StemDraw("vocal");
            pane.Select(0);await pane.Separate();
            Check(pane.Result!=null&&!app.State.Preview,"Explicit separation, silent review");
            window.StemDraw("review",true);
            int before=app.Pads.Count;
            await pane.Save(4);
            Check(app.Pads.Count==before+2&&app.Pads.Last().Key==""&&app.Pads.Last().SceneVoice<0,"Save both as independent pads");
            app.Undo();Check(app.Pads.Count==before,"Undo pair atomically");
            await pane.Save(3);Check(app.Pads.Count==before+1,"Save blended variant");
            Check(Media.Digest(pad.File)==original&&app.Pads.Any(x=>x.Id==pad.Id),"Original unchanged");
            var edit=pad.Clone();edit.GainDb=-5;app.Save(edit);
            refused=false;
            try{await app.StoreStems(pane.Result,1,0,0,None);}catch(InvalidOperationException){refused=true;}
            Check(refused,"Stale source edit blocked");app.Undo();
            if(!fake){pane.Close();return;}
            app.Start();await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"Only synthetic engine");
            Check(await app.ConnectAsync(),"Synthetic attachment");
            for(int kind=0;kind<=3;kind++){
                await pane.Listen(kind);
                await Wait(()=>app.State.Preview&&!app.State.Armed&&app.State.Playing==0&&app.State.A1>0,"Monitor-only preview "+kind);
                if(kind==3){
                    long epoch=app.StemEpoch;
                    window.StemAdjust();
                    await Wait(()=>epoch!=app.StemEpoch&&app.State.Preview&&!pane.Working,"Active blend refresh");
                    window.StemAdjust();app.Stop();
                    await Task.Delay(500);Check(!app.State.Preview,"Global stop cancels pending re-audition");
                }else{pane.Cancel();await Wait(()=>!app.State.Preview,"Preview stop");}
            }
            await pane.Listen(1);pane.Close();await Wait(()=>!app.State.Preview,"Close releases preview");
            Console.WriteLine("Isolated private monitor checks passed.");
        }
        [STAThread] static int Main(string[] args)
        {
            var runtime=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            int result=1;
            dispatcher.BeginInvoke((Action)(async()=>{
                try{
                    await Run(args[0],!args.Contains("--offline"));
                    Console.WriteLine(checks+" stem checks passed, "+models+" neural model tests, 8 offscreen views.");result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
    }

    public partial class Controller
    {
        internal Pad StemFixture(float[] signal,string name){
            var pad=media.Store(signal,name,Boards[0],"");
            pad.FadeInMs=pad.FadeOutMs=0;Append(new List<Pad>{pad},Boards[0]);
            return pad;
        }
    }
    public sealed partial class MainWindow
    {
        static IEnumerable<T> StemVisuals<T>(DependencyObject root) where T:DependencyObject
        {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is T)yield return (T)child;
                foreach(var e in StemVisuals<T>(child))yield return e;
            }
        }
        internal bool StemVisible(string label){
            return StemVisuals<Button>(openPanel).Any(x=>AutomationProperties.GetName(x)==Loc.Text(label));
        }
        internal void StemAdjust(){
            var slider=StemVisuals<Slider>(openPanel).First();
            slider.Value-=2;
        }
        internal void StemDraw(string name,bool last=false)
        {
            int w=1130,h=800;Width=w;Height=h;
            Layout();RefreshBoard(true);
            for(int i=0;i<4;i++){chrome.Measure(new Size(w,h));chrome.Arrange(new Rect(0,0,w,h));chrome.UpdateLayout();Layout();if(last)panelScroll.ScrollToEnd();}
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bmp.Render(chrome);var writer=new PngBitmapEncoder();writer.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create(Path.Combine(StemTests.Output,name+".png")))writer.Save(file);
        }
    }
}
