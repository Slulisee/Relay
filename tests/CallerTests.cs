// Isolated synthetic media and the fake 64-plane host. No audio devices.
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    internal static class CallerTests
    {
        static Controller app;
        static int result=1;
        static CancellationToken none=CancellationToken.None;
        static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label+" / "+app.State.Phase+" / "+app.State.Note);
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<5500)await Task.Delay(20);
            Check(ready(),label);
        }
        [STAThread] public static int Main(string[] args){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run(args.Contains("--require-opus"));result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();
            return result;
        }
        static float[] Stimulus(int frames,double level=.28,double fixedHz=0,bool opposite=false,double color=.09){
            var pcm=new float[frames*2];
            double phase=0;
            for(int i=0;i<frames;i++){
                double t=i/48000d;
                phase+=Math.PI*2*(fixedHz>0?fixedHz:160+32*Math.Sin(t*5.2))/48000;
                double x=Math.Sin(phase);
                if(fixedHz==0){
                    for(int h=2;h<26;h++)x+=color*Math.Sin(h*phase+Math.Sin(4*t+h))/(1+h*.08);
                    x*=.22+.78*Math.Abs(Math.Sin(7.7*t));
                }
                pcm[2*i]=(float)(level*x);
                pcm[2*i+1]=opposite?-pcm[2*i]:pcm[2*i];
            }
            return pcm;
        }
        static double Rms(float[] samples){return Math.Sqrt(samples.Average(x=>(double)x*x));}
        static bool Valid(CallerResult r,int frames){
            if(r.Samples.Length!=2*frames||Math.Abs(r.Variant.Duration-frames/48000d)>1e-8)return false;
            for(int i=0;i<frames;i++)if(!(r.Samples[2*i]==r.Samples[2*i+1]&&Math.Abs(r.Samples[2*i])<=1))return false;
            return r.Variant.Peaks.Length==320;
        }
        static void Train(Media media){
            var a=media.Store(Stimulus(190000),"Input","Favorites","");
            var b=media.Store(Stimulus(190000,.25,0,false,.24),"Ref","Favorites","");
            var src=media.Temp(".wav");var reference=media.Temp(".wav");media.Export(a,src);media.Export(b,reference);
            string profile=Path.Combine(media.Root,"Profiles","Active.rvcprofile");
            Directory.CreateDirectory(Path.GetDirectoryName(profile));
            string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayNeural.exe");
            using(var train=Process.Start(new ProcessStartInfo(exe,"--train \""+src+"\" \""+reference+"\" \""+profile+"\""){UseShellExecute=false,CreateNoWindow=true})){
                if(!train.WaitForExit(30000)){train.Kill();throw new TimeoutException("Profile training timed out");}
                Check(train.ExitCode==0&&File.Exists(profile),"Generated a local test profile");
            }
        }
        static async Task ImportFailures(Media media,Pad pad){
            var damaged=Path.Combine(media.Root,"Short.wav");
            var missing=Path.Combine(media.Root,"Gone.wav");
            media.Export(pad,damaged);
            using(var file=File.OpenWrite(damaged))file.SetLength(104);
            int before=app.Pads.Count;
            var files=Directory.GetFiles(media.Files).OrderBy(x=>x).ToArray();
            app.Import(new[]{damaged,missing});
            await Wait(()=>!app.State.Busy&&app.ImportFailures.Count==2,"Both failed paths are reported");
            Check(app.ImportFailures.Any(e=>e.Contains("Short.wav")&&e.Contains("Incomplete or damaged"))&&
                  app.ImportFailures.Any(e=>e.Contains("Gone.wav")&&e.Contains("Unsupported or missing")),
                  "Truncated WAV blocked even when a permissive external decoder is present");
            Check(app.Pads.Count==before&&files.SequenceEqual(Directory.GetFiles(media.Files).OrderBy(x=>x)),
                  "Bad batch preserves every stored file and pad");
        }
        static async Task Run(bool requireOpus){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"caller-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);
            var media=new Media(root);
            const int frames=84219;
            var input=Stimulus(frames+480);
            var src=media.Store(input,"Synthetic","Favorites","");
            src.Start=.01;src.GainDb=-5;src.SceneVoice=13;src.Pan=.85;src.Transcript="fixture";
            src.FadeInMs=40;src.FadeOutMs=25;src.Group="source";src.Mode="Hold";src.Key="F6";
            if(File.Exists(CallerRenderer.Codec))await ImportFailures(media,src);
            var mono=await app.RenderCaller(src,0,-36,0,none);
            Check(Valid(mono,frames)&&Math.Abs(mono.FoldLoss)<1e-6&&mono.Samples[0]==0&&mono.Samples.Last()==0&&
                Math.Abs(mono.Samples[12000]-input[12000+960]*Media.Ratio(-5))<1e-6,"Mono trim, gain, fades, monitor-only pan and partial frame");
            var reversed=src.Clone();reversed.Reverse=true;reversed.Speed=1.5;reversed.Pitch=5;
            Check(Valid(await app.RenderCaller(reversed,0,-36,0,none),frames*2/3),"Baked reverse, duration and pitch controls");
            var anti=media.Store(Stimulus(10000,.25,300,true),"Cancellation","Favorites","");
            var cancelled=await app.RenderCaller(anti,0,-36,0,none);
            Check(cancelled.FoldLoss<=-100&&Rms(cancelled.Samples)==0,"Detect channels which cancel completely");
            foreach(double hz in new[]{65d,760,8000}){
                var tone=media.Store(Stimulus(16000,.2,hz),"Tone","Favorites","");
                double ratio=Rms((await app.RenderCaller(tone,1,-36,0,none)).Samples)/Rms((await app.RenderCaller(tone,0,-36,0,none)).Samples);
                Check(hz==760?ratio>.86:ratio<.26,"Phone filter at "+hz+" Hz, RMS ratio "+ratio.ToString("F3"));
            }
            var quiet=media.Store(Stimulus(30000,.001),"Quiet","Favorites","");
            var closed=await app.RenderCaller(quiet,2,-36,0,none);
            var open=await app.RenderCaller(src,2,-36,0,none);
            Check(closed.GateClosed==1&&Rms(closed.Samples)==0&&open.GateClosed<.1&&Rms(open.Samples)>.04,"Speech gate opens and closes");
            string oldPath=Environment.GetEnvironmentVariable("PATH");
            try{
                Environment.SetEnvironmentVariable("PATH","");
                if(File.Exists(CallerRenderer.Codec)){
                    Check(CallerRenderer.FindFfmpeg()==null,"No external FFmpeg on the test path");
                    foreach(int n in new[]{1,23,479,647,648,649,959,960,961,1920,1921}){
                        var output=CallerRenderer.Pipe(CallerRenderer.Codec,"--caller-opus 24",new byte[4*n],4*n+4,none);
                        Check(output.Length==4*n+4&&BitConverter.ToInt32(output,4*n)>0,"Exact Opus tail "+n);
                    }
                    for(int mode=3;mode<=6;mode++){
                        var local=await app.RenderCaller(src,mode,-36,0,none);
                        Check(Valid(local,frames)&&local.UsedOpus&&local.EncodedBytes>500&&Rms(local.Samples)>.025&&
                            !local.Samples.SequenceEqual(mono.Samples),"Built-in "+CallerRenderer.Modes[mode]+" without FFmpeg");
                    }
                }else{
                    bool missing=false;
                    try{await app.RenderCaller(src,4,-36,0,none);}catch(IOException e){missing=e.Message.Contains("FFmpeg");}
                    Check(missing&&Valid(await app.RenderCaller(src,0,-36,0,none),frames),"No silent codec substitution without FFmpeg");
                }
            }finally{Environment.SetEnvironmentVariable("PATH",oldPath);}
            if(CallerRenderer.HasOpus||requireOpus){
                for(int mode=3;mode<=6;mode++){
                    var r=await app.RenderCaller(src,mode,-36,0,none);
                    Check(Valid(r,frames)&&r.UsedOpus&&r.EncodedBytes>500&&Rms(r.Samples)>.025&&!r.Samples.SequenceEqual(mono.Samples),
                        CallerRenderer.Modes[mode]+" round trip, "+r.EncodedBytes+" bytes");
                }
            }else Console.WriteLine("SKIP Opus requires RelayCodec or FFmpeg with libopus");
            bool stopped=false;
            try{await app.RenderCaller(src,0,-36,0,new CancellationToken(true));}catch(OperationCanceledException){stopped=true;}
            Check(stopped,"Cancelled render does no work");
            bool missingProfile=false;
            try{await app.RenderCaller(src,0,-36,24,none);}catch(InvalidDataException e){missingProfile=e.Message.Contains("My timbre");}
            Check(missingProfile,"Missing profile rejects rendering");
            Train(media);
            var timer=Stopwatch.StartNew();
            for(int id=1;id<=24;id++){
                var r=await app.RenderCaller(src,0,-36,id,none);
                if(!Valid(r,frames)||Rms(r.Samples)<.001||r.Samples.SequenceEqual(mono.Samples))throw new Exception("Bad voice render "+id);
            }
            Check(true,"All 24 offline voice effects with exact length in "+timer.ElapsedMilliseconds+" ms");
            var caller=await app.RenderCaller(src,1,-36,7,none);
            bool disconnected=false;
            try{await app.PreviewCaller(caller);}catch(InvalidOperationException){disconnected=true;}
            Check(disconnected&&!app.State.Attached,"Disconnected preview never connects automatically");
            app.Start();
            await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"Dedicated synthetic audio host");
            Check(await app.ConnectAsync(),"Connected to isolated simulation");
            await app.PreviewCaller(caller);
            await Wait(()=>app.State.Preview&&app.State.A1>.001,"Caller audition reaches A1 while disarmed");
            Check(!app.State.Armed&&app.State.Playing==0&&app.State.Voice==0,"Preview does not arm, send or activate a scene");
            app.StopPreview();
            await Wait(()=>!app.State.Preview,"Stop private audition");
            app.Settings.Channel=1;app.ApplySettings();
            Check(await app.ArmAsync(true),"Arm simulated B1");
            await Wait(()=>app.State.Armed,"Synthetic host armed");
            await app.PreviewCaller(caller);
            await Wait(()=>app.State.Preview&&app.State.A1>.001,"Private audition during live operation");
            for(int i=0;i<12;i++){
                await Task.Delay(22);
                if(!app.State.Preview||app.State.Playing!=0||app.State.Voice!=0||Math.Abs(app.State.Left-app.State.B1)>1e-5)
                    throw new Exception("Simulated live bus changed during preview");
            }
            Check(true,"B1 peak matches its synthetic input, with zero live clips or voice changes");
            app.StopPreview();await Wait(()=>!app.State.Preview,"Stop while armed");
            var pending=app.PreviewCaller(caller);app.StopPreview();await pending;await Task.Delay(120);
            Check(!app.State.Preview&&app.State.Playing==0&&!Directory.EnumerateFiles(media.Work,"*.f32").Any(),"Stop cancels pending preview and cleans up its temporary file");
            int count=app.Pads.Count;
            var saved=await app.SaveCaller(caller);
            Check(saved!=null&&app.Pads.Count==count+1&&saved.Key==""&&saved.Group==""&&saved.SceneVoice==-1&&saved.Mode=="Restart"&&
                saved.Hash!=src.Hash&&saved.Transcript==src.Transcript&&media.Render(saved).SequenceEqual(caller.Samples)&&
                app.State.Playing==0&&!app.State.Preview&&Media.Digest(src.File)==src.Hash,
                "Save creates a new independent pad without a send or source change");
            Check(await app.ArmAsync(false),"Disarm simulated host");
        }
    }
}
