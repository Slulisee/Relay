using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    // Test assembly only. The normal MIX commands capture the simulated post-DSP bus.
    public partial class Controller
    {
        internal int SwitchHostPid=>audio.Id;
        internal Task<string[]> SwitchProbe(params object[] command){
            if(!Fake||!State.Simulated)throw new InvalidOperationException("Synthetic test engine required");
            return engine.Send(command);
        }
    }

    internal static class TimbreSwitch
    {
        const int Rate=48000,Hop=256,Selections=100,Settle=24*Hop,Window=8*Hop,Preceding=16*Hop;
        static readonly string Folder=AppDomain.CurrentDomain.BaseDirectory;
        static readonly string Root=Path.Combine(Folder,"generated-"+Guid.NewGuid().ToString("N"));
        static readonly LabControls Controls=new LabControls{Id=24,Amount=1,Room=0,Tone=.5,Pitch=0,Formant=0,Lock=true,Studio=false};
        static readonly float[][] Reference=new float[2][];
        static readonly string[] Names={"Bright","Soft"},Ids=new string[2],Profiles=new string[2];
        static Controller app;
        static void Check(bool ok,string detail){if(!ok)throw new InvalidOperationException(detail);}
        static async Task Wait(Func<bool> done,string label){
            var timer=Stopwatch.StartNew();
            while(!done()){
                if(timer.ElapsedMilliseconds>8000)throw new TimeoutException(label+" / "+app.State.Note);
                await Task.Delay(15);
            }
        }

        // Two independent pairs of generated harmonic sweeps. Never import user audio.
        static void WriteWave(string path,int model,bool target){
            double[] level=model==0
                ?new[]{target?.21:.36,.14,target?.38:.17,.09,.05}
                :target?new[]{.53,.17,.07,.045,.02}:new[]{.18,.16,.34,.11,.08};
            const int count=Rate*5;
            using(var file=new BinaryWriter(File.Create(path),Encoding.ASCII)){
                file.Write(Encoding.ASCII.GetBytes("RIFF"));file.Write(36+count*2);
                file.Write(Encoding.ASCII.GetBytes("WAVEfmt "));file.Write(16);file.Write((short)1);file.Write((short)1);
                file.Write(Rate);file.Write(Rate*2);file.Write((short)2);file.Write((short)16);
                file.Write(Encoding.ASCII.GetBytes("data"));file.Write(count*2);
                for(int i=0;i<count;i++){
                    double t=(double)i/Rate;
                    double a=2*Math.PI*(model==0?144*t+1.7*Math.Sin(5.1*t):169*t+1.35*Math.Sin(5.3*t));
                    double v=model==0?.65+.22*Math.Sin(8.7*t):.63+.2*Math.Sin(7.9*t);
                    double x=level[0]*Math.Sin(a)+level[1]*Math.Sin(3*a)+level[2]*Math.Sin(12*a)+
                        level[3]*Math.Sin(18*a)+level[4]*Math.Sin(29*a);
                    file.Write((short)Math.Round(v*x*32767));
                }
            }
        }
        static void Train(int model){
            string stem=Path.Combine(Root,Names[model]);
            string source=stem+"-source.wav",target=stem+"-target.wav";
            WriteWave(source,model,false);WriteWave(target,model,true);
            Profiles[model]=stem+".rvcprofile";
            var start=new ProcessStartInfo(Path.Combine(Folder,"RelayNeural.exe"),
                "--train \""+source+"\" \""+target+"\" \""+Profiles[model]+"\""){UseShellExecute=false,CreateNoWindow=true};
            using(var worker=Process.Start(start)){
                if(!worker.WaitForExit(30000)){worker.Kill();throw new TimeoutException("Profile training");}
                Check(worker.ExitCode==0,"Generated profile failed to train");
            }
        }
        static float[] OfflineReference(){
            // Vm::synth uses these frequencies only in RELAY_TIMBRE_FIXTURE.
            var mono=new float[Rate*3];
            for(int i=0;i<mono.Length;i++){
                double a=2*Math.PI*157*i/Rate;
                mono[i]=(float)(.2*Math.Sin(a)+.11*Math.Sin(4*a)+.06*Math.Sin(11*a)+.03*Math.Sin(19*a));
            }
            CallerRenderer.Voice(mono,24,Controls.Options(),CancellationToken.None);
            return mono;
        }
        static async Task Prepare(){
            Check(app.Fake&&!app.State.Attached&&!app.State.Armed,"Isolated simulation required");
            Directory.CreateDirectory(Path.GetDirectoryName(app.ActiveTimbrePath));
            for(int i=0;i<2;i++){
                Train(i);
                File.Copy(Profiles[i],app.ActiveTimbrePath,true);
                var entry=await app.SaveTimbreAsync(Names[i]);
                Ids[i]=entry.Id;
                app.RememberLab(Controls,entry.Id);
            }
            var list=await app.ListTimbresAsync();
            Check(Ids[0]!=Ids[1]&&list.Items.Length==2&&Ids.All(id=>list.Items.Any(x=>x.Id==id)),"Expected two library entries");
            for(int i=0;i<2;i++){
                await app.ActivateTimbreAsync(Ids[i]);
                Check((await app.ListTimbresAsync()).ActiveId==Ids[i]&&
                    File.ReadAllBytes(app.ActiveTimbrePath).SequenceEqual(File.ReadAllBytes(Profiles[i])),"Wrong disarmed profile");
                Reference[i]=OfflineReference();
            }
            double separation=Math.Sqrt(Reference[0].Zip(Reference[1],(x,y)=>(double)(x-y)*(x-y)).Average());
            Check(separation>.03,"Generated reference tones are not distinguishable");
            CheckDetector();
            Console.WriteLine("PASS saved, listed and activated two generated timbres, reference difference RMS {0:F5}",separation);
        }

        sealed class Observation
        {
            public int Number,Model,Start;
            public bool Accepted,Ready;
            public double Foreground,Elapsed;
            public string Status;
        }
        static async Task<int> Position(){
            var state=await app.SwitchProbe("MIX","STATUS");
            Check(state.Length==5&&state[1]=="capturing"&&state[4]=="48000","Mix canceled or its ten-second bound was exceeded");
            return int.Parse(state[2],CultureInfo.InvariantCulture);
        }
        static async Task<Observation> Select(int number){
            var o=new Observation{Number=number,Model=(number-1)%2};
            if(number==0){
                // Control after selection 1. File replacement alone must leave A sounding.
                o.Model=0;File.Copy(Profiles[1],app.ActiveTimbrePath,true);o.Accepted=true;
            }else{
                var sw=Stopwatch.StartNew();
                var change=app.UseLiveTimbreAsync(Ids[o.Model]);
                o.Foreground=sw.Elapsed.TotalMilliseconds;
                o.Accepted=await change;
                o.Elapsed=sw.Elapsed.TotalMilliseconds;
            }
            // Count rendered frames after acknowledgement. Do not change the engine clock.
            o.Start=await Position()+Settle;
            int remaining=Settle+Window;
            var bound=Stopwatch.StartNew();
            while(remaining>0){
                Check(bound.ElapsedMilliseconds<3000,"Synthetic clock stalled");
                await Task.Delay(Math.Max(2,remaining/48));
                remaining=o.Start+Window-await Position();
            }
            var s=await app.SwitchProbe("STATUS");
            o.Ready=s[1]=="attached"&&s[5]=="1"&&s[6]=="0"&&s[12]=="24"&&s[17]=="1"&&s[24]=="0";
            o.Status=String.Format("accepted={0} phase={1} voice={2} worker={3} waiting={4} callback_misses={5}",
                o.Accepted,s[1],s[12],s[17],s[24],s[14]);
            return o;
        }

        // The harmonic signal repeats every 48,000 frames. Its phase relative
        // to the 256-frame neural hop repeats every 96,000. Search one period
        // after offline warmup, without shifting individual samples or rescaling.
        static int Align(float[] audio,int start,float[] expected){
            int best=0;double error=double.MaxValue;
            for(int at=8192;at<8192+Rate*2;at+=Hop){
                double sum=0;
                for(int i=0;i<Window;i+=8){
                    double delta=audio[(start+i)*2]*32768-expected[at+i]*32767;
                    sum+=delta*delta;
                }
                if(sum<error){error=sum;best=at;}
            }
            return best;
        }
        static int CountMismatches(float[] audio,Observation o,out int maxError){
            float[] expected=Reference[o.Model];
            int at=Align(audio,o.Start,expected),misses=0;maxError=0;
            for(int i=0;i<Window;i++){
                int sample=(int)Math.Round(expected[at+i]*32767);
                int p=2*(o.Start+i);
                var error=(int)Math.Max(Math.Abs(sample-32768*audio[p]),Math.Abs(sample-32768*audio[p+1]));
                maxError=Math.Max(maxError,error);
                if(error>2)misses++;
            }
            return misses;
        }
        // A missed packet can mute a whole hop and then recover before STATUS.
        // This fixture plays a continuous generated signal, so a stereo zero
        // hop after the initial eight-hop warmup is an actual interruption.
        static int SilentHops(float[] audio,Observation o,out int first){
            int gaps=0;
            first=-1;
            for(int at=o.Start-Preceding;at<o.Start+Window;at+=Hop){
                int i=0;
                while(i<2*Hop&&audio[2*at+i]==0)i++;
                if(i==2*Hop){
                    if(first<0)first=at;
                    gaps++;
                }
            }
            return gaps;
        }
        static void ExplainFailure(float[] audio,Observation o,int batch,int gaps,int first){
            int silence=0,stale=0;
            var other=Reference[1-o.Model];
            int at=Align(audio,o.Start,other);
            for(int i=0;i<Window;i++){
                int p=(o.Start+i)*2;
                if(audio[p]==0&&audio[p+1]==0)silence++;
                if(Math.Abs(32768*audio[p]-32767*other[at+i])<=2.5)stale++;
            }
            Console.WriteLine("FAIL mix-{0}.wav at {1} {2} silent_frames={3} other_profile_matches={4}/{5} silent_hops={6} first_gap_frame={7}",
                batch,o.Start,o.Status,silence,stale,Window,gaps,first);
        }
        static void CheckDetector(){
            // Prove the comparator rejects a single wrong-profile sample on
            // one channel, even when the other 4,095 samples are correct.
            const int pos=96*Hop;
            var sample=new float[2*(Preceding+Window)];
            for(int i=-Preceding;i<Window;i++)
                sample[(i+Preceding)*2]=sample[(i+Preceding)*2+1]=(float)Math.Round(32767*Reference[0][pos+i])/32768;
            var test=new Observation{Model=0,Start=Preceding};
            Check(CountMismatches(sample,test,out _)==0&&SilentHops(sample,test,out _)==0,"Reference alignment");
            int stale=Enumerable.Range(Hop,Window-Hop).First(i=>Math.Abs(Reference[1][pos+i]-Reference[0][pos+i])>.03);
            sample[(Preceding+stale)*2+1]=(float)Math.Round(32767*Reference[1][pos+stale])/32768;
            Check(CountMismatches(sample,test,out _)==1,"Stale right-channel sample went undetected");
            Array.Clear(sample,2*(Preceding-6*Hop),2*Hop);
            Check(SilentHops(sample,test,out var first)==1&&first==Preceding-6*Hop,"Earlier silent hop went undetected");
            Console.WriteLine("PASS detected one stale right-channel sample and one earlier silent hop");
        }
        static double P95(IEnumerable<double> points){
            var sorted=points.OrderBy(x=>x).ToArray();
            return sorted[(int)Math.Ceiling(sorted.Length*.95)-1];
        }
        static async Task Exercise(){
            var records=new List<Observation>();
            int failures=0,mismatches=0,silentHops=0;
            using(var desktop=Process.GetCurrentProcess())
            using(var host=Process.GetProcessById(app.SwitchHostPid)){
                var startCpu=desktop.TotalProcessorTime;
                var startHost=host.TotalProcessorTime;
                var timer=Stopwatch.StartNew();
                Console.WriteLine("selection model foreground_ms completion_ms ready mismatched_frames max_pcm_error start_frame");
                for(int batch=0;batch<Selections/10;batch++){
                    var chunk=new List<Observation>();
                    await app.SwitchProbe("MIX","START",10);
                    for(int i=1;i<=10;i++){
                        int number=batch*10+i;
                        chunk.Add(await Select(number));
                        if(number==1)chunk.Add(await Select(0));
                    }
                    var path=Path.Combine(Root,"mix-"+batch+".wav");
                    var end=await app.SwitchProbe("MIX","END",path);
                    var samples=ReviewTake.Read(File.ReadAllBytes(path),"Generated",Rate,int.Parse(end[2],CultureInfo.InvariantCulture)).Samples;
                    foreach(var o in chunk){
                        int peak;
                        int errors=CountMismatches(samples,o,out peak);
                        int gaps=SilentHops(samples,o,out var first);
                        silentHops+=gaps;
                        mismatches+=errors;
                        if(o.Number!=0)records.Add(o);
                        Console.WriteLine("{0} {1} {2:F3} {3:F3} {4} {5} {6} {7}",
                            o.Number==0?"disk-only":o.Number.ToString(),Names[o.Model],o.Foreground,o.Elapsed,
                            o.Accepted&&o.Ready?"yes":"NO",errors,peak,o.Start);
                        if(!o.Accepted||!o.Ready||errors>0||gaps>0){
                            failures++;ExplainFailure(samples,o,batch,gaps,first);
                        }
                    }
                    Check(!host.HasExited&&host.Id==app.SwitchHostPid,"Engine changed during switch sequence");
                }
                timer.Stop();desktop.Refresh();host.Refresh();
                Console.WriteLine("Switch loop {0:F2}s, desktop/engine CPU {1:F2}/{2:F2}s, process peak working sets {3:F1}/{4:F1} MiB",
                    timer.Elapsed.TotalSeconds,(desktop.TotalProcessorTime-startCpu).TotalSeconds,(host.TotalProcessorTime-startHost).TotalSeconds,
                    desktop.PeakWorkingSet64/1048576d,host.PeakWorkingSet64/1048576d);
            }
            Console.WriteLine("Synchronous call p95 {0:F3} ms, selection completion p95 {1:F3} ms, maximum {2:F3} ms",
                P95(records.Select(x=>x.Foreground)),P95(records.Select(x=>x.Elapsed)),records.Max(x=>x.Elapsed));
            Console.WriteLine("{0} selections, 1 disk-only control, {1} sampled stereo frames, {2} mismatches, {3} failed observations",
                records.Count,(records.Count+1)*Window,mismatches,failures);
            Console.WriteLine("{0} fully silent hops across {1} stereo frames including pre-window checks",
                silentHops,(records.Count+1)*(Window+Preceding));
            Check(records.Count==Selections&&failures==0,"Timbre selection, worker state or settled output mismatch");
        }
        static async Task Run(){
            Directory.CreateDirectory(Root);Environment.SetEnvironmentVariable("RELAY_DATA",Root);
            Console.WriteLine("Generated fixture {0}",Path.GetFileName(Root));
            app=new Controller();app.Initialize(Root,true);app.Settings.Language="en";
            await Prepare();
            app.Start();
            await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"simulator startup");
            Check(await app.ConnectAsync(),"synthetic attach");
            app.Settings.Channel=1;app.ApplySettings();
            Check(await app.ArmAsync(true),"synthetic arm");
            await Wait(()=>app.State.Armed,"arm reflected");
            try{await Exercise();}
            finally{await app.ArmAsync(false);}
            await Wait(()=>!app.State.Armed,"disarm reflected");
            Check((await app.ListTimbresAsync()).ActiveId==Ids[1],"Final saved profile did not follow live switching");
            Console.WriteLine("PASS 100 alternating live selections and a disk-only control, same simulated session");
        }
        [STAThread] public static int Main(){
            Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            int result=1;
            dispatcher.BeginInvoke((Action)(async()=>{
                try{await Run();result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
    }
}
