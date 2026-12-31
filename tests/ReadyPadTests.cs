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
        internal async Task<Pad> PrepareStimulus(){
            if(!simulated||!State.Armed)throw new Exception("Test needs its isolated simulation");
            var pulse=media.Store(Enumerable.Repeat(.56f,2304).ToArray(),"Measurement",Boards[0],"");
            pulse.FadeInMs=pulse.FadeOutMs=0;pulse.DuckUnderSpeech=false;pulse.Mode="Restart";
            Append(new List<Pad>{pulse},Boards[0]);
            Settings.ReadyPads.Add(pulse.Id);
            await Load(pulse,pulse.Id,pin:true);
            if(ReadyBytes(pulse.Id)==0)throw new Exception("Test pad not pinned");
            return pulse;
        }
        internal Task<string[]> Probe(params object[] command){return loader.Send(command);}
    }
    internal static class ReadyPadTests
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
            c=new Controller();
            c.Notify+=s=>Console.WriteLine("notice | "+s);
            var startup=Stopwatch.StartNew();c.Initialize(root,true);
            Console.WriteLine("Fresh library milliseconds "+startup.ElapsedMilliseconds);
            c.Start();await Wait(()=>c.State.Phase=="ready","isolated synthetic engine");
            Assert(await c.ConnectAsync(),"connect");await Task.Delay(350);
            Assert(await c.ArmAsync(true),"synthetic arm");await Wait(()=>c.State.Armed,"active");
            ValidateStatistics();
            Pad pulse=await c.PrepareStimulus();
            var g=new Gesture{Target="Play pad",Id=pulse.Id,Key="Ctrl+F7",Mode="Press"};
            var times=c.PadTimes;
            var rows=new List<string>{"index,gesture_qpc,desktop_qpc,render_qpc,observer_qpc,take_offset,observer_pause_ms"};
            var starts=new List<long>();
            var ends=new List<long>();
            var positions=new List<int>();
            var delays=new List<double>();
            var watch=Stopwatch.StartNew();
            var capture=c.CheckMix(ReviewTap.Mix,10);
            var random=new Random(8551);
            // The desktop cannot poll a short-lived meter reliably. Delay the
            // dispatcher on purpose after selected presses, then reconcile
            // the stored block time and take position with the exported PCM.
            for(int i=0;i<100&&!capture.IsCompleted;i++){
                await Task.Delay(random.Next(37,61));
                long prior=times.Revision;
                int pause=i%25==12?new[]{40,65,130,130}[i/25]:0;
                long gesture=Stopwatch.GetTimestamp();
                c.RunGesture(g);
                if(pause>0)Thread.Sleep(pause);
                while(prior==times.Revision&&!capture.IsCompleted&&
                      Stopwatch.GetTimestamp()-gesture<Stopwatch.Frequency/2)await Task.Delay(1);
                long observed=Stopwatch.GetTimestamp();
                bool confirmed=prior!=times.Revision&&times.Pressed>=gesture&&times.Rendered<=observed;
                long rendered=confirmed?times.Rendered:0;
                int frame=confirmed?times.TakeOffset:-1;
                starts.Add(gesture);ends.Add(rendered);positions.Add(frame);
                rows.Add(String.Join(",",i,gesture,confirmed?times.Pressed:0,rendered,observed,frame,pause));
                if(confirmed)delays.Add((rendered-gesture)*1000d/Stopwatch.Frequency);
                else Console.WriteLine("Missing confirmation "+i+" (finishing PCM check)");
            }
            var result=await capture;
            try{
                var data=result.Mix.Samples;
                var onsets=new List<int>();
                var lengths=new List<int>();
                bool on=false;
                for(int i=0;i<data.Length/2;i++){
                    bool high=data[i*2+1]>.32f;
                    if(high&&!on)onsets.Add(i);
                    if(!high&&on)lengths.Add(i-onsets.Last());
                    on=high;
                }
                string folder=AppDomain.CurrentDomain.BaseDirectory;
                File.WriteAllLines(Path.Combine(folder,"gesture-observations.csv"),rows);
                File.WriteAllLines(Path.Combine(folder,"gesture-onsets.csv"),
                    new[]{"first_frame,frames"}.Concat(onsets.Select((i,n)=>i+","+lengths.ElementAtOrDefault(n))));
                Console.WriteLine("Take with export "+watch.ElapsedMilliseconds+" ms, QPC Hz "+Stopwatch.Frequency+
                    ", gestures "+starts.Count+", receipts "+delays.Count+", plays "+pulse.Uses+", emitted "+onsets.Count);
                Assert(onsets.Count==100&&lengths.Count==100&&lengths.All(x=>x==1152),
                    "100 distinct complete 1,152-frame PCM pulses");
                Assert(pulse.Uses==100&&times.Count==100&&delays.Count==100&&starts.Count==100,
                    "100 confirmations including deliberately delayed observers");
                for(int i=0;i<100;i++){
                    if(onsets[i]%512!=0||onsets[i]!=positions[i]||ends[i]<starts[i]||(i>0&&ends[i-1]>=starts[i]))
                        throw new Exception("Unmatched receipt "+i+" onset "+onsets[i]+" block "+positions[i]);
                }
                Assert(c.ReadyBytes(pulse.Id)>0&&int.Parse((await c.Probe("PINNED",pulse.Id))[1])>0,
                    "pad remained pinned");
                delays.Sort();double budget=512000d/48000+3;
                Console.WriteLine(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "Gesture to first rendered block in ms, n=100 p50 {0:F3} p95 {1:F3} p99 {2:F3} max {3:F3}. Desktop starts p95 {4:F3}.",
                    delays[49],delays[94],delays[98],delays[99],times.P95));
                Assert(times.P95<=delays[94]+.0001&&delays[94]<=budget,
                    "simulated p95 upper bound, 512/48 + 3 ms. No physical input event or device capture.");
            }finally{result.Clear();}
            Assert(await c.ArmAsync(false),"disarm");
            Assert(times.Count==100,"inspect results while disarmed");
            c.Play(pulse,true);
            await Task.Delay(120);
            Assert(times.Count==100&&times.Rendered==ends.Last(),"preview excluded");
            c.Disconnect();
            await Wait(()=>!c.State.Attached&&times.Count==0,"disconnect clears timing");
        }
        static void ValidateStatistics(){
            var meter=new PadResponse();
            long now=Stopwatch.GetTimestamp();
            foreach(string tag in new[]{"0","2","3"} )meter.Observe(now-1,new[]{"OK",tag,now.ToString(),"0"});
            meter.Observe(now,new[]{"OK","1","0","2"});
            meter.Observe(now-1,new[]{"OK","1",now.ToString(),"-2"});
            meter.Observe(now-1,new[]{"OK","4"});
            Assert(meter.Count==0,"pending, skipped and invalid measurements ignored");
            for(int i=1;i<=200;i++){
                meter.Observe(now-i*Stopwatch.Frequency/1000,new[]{"OK",i%2==0?"1":"4",now.ToString(),"-1"});
                if(i==19)Assert(Double.IsNaN(meter.P95),"wait for 20 starts");
                if(i==20)Assert(Math.Abs(meter.P95-19)<.001,"nearest-rank p95");
            }
            Assert(meter.Count==100&&Math.Abs(meter.P95-195)<.001&&Math.Abs(meter.Last-200)<.001,
                "rolling window retains last 100 only");
            meter.Clear();Assert(meter.Count==0&&meter.Summary()==""&&meter.Rendered==0&&Double.IsNaN(meter.P95),"reset");
        }
    }
}
