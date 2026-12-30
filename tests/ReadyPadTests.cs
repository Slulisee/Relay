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
            await Load(pulse,pulse.Id);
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
            Pad pulse=await c.PrepareStimulus();
            var g=new Gesture{Target="Play pad",Id=pulse.Id,Key="Ctrl+F7",Mode="Press"};
            var rows=new List<string>{"index,gesture_ms,peak_observed_ms,first_sample,frames_published,first_mix_status,peak_callback"};
            var starts=new List<double>();var seen=new List<double>();var published=new List<int>();
            var early=new List<int>();var callbacks=new List<long>();
            var watch=Stopwatch.StartNew();
            var capture=c.CheckMix(ReviewTap.Mix,10);
            var random=new Random(8551);
            // Use the ordinary gesture, playback, cache lookup, command queue,
            // simulation clock and emitted PCM. Poll the independent loader
            // channel to put an upper bound on when the first samples existed.
            for(int i=0;i<100;i++){
                await Task.Delay(random.Next(37,64));
                var before=await c.Probe("STATUS");
                if(before[11]!="0"||D(before[9])>.15||capture.IsCompleted)throw new Exception("Unclear baseline for pulse "+i);
                starts.Add(watch.Elapsed.TotalMilliseconds);
                c.RunGesture(g);
                while(true){
                    var peak=await c.Probe("STATUS");
                    if(D(peak[9])>.32){seen.Add(watch.Elapsed.TotalMilliseconds);callbacks.Add(long.Parse(peak[21]));break;}
                    if(watch.Elapsed.TotalMilliseconds-starts[i]>100)throw new Exception("Missing timed pulse "+i);
                }
                // The meter is published during render. The same callback appends
                // its samples to the take only after render returns. Keep the
                // first observation for timing, then verify the committed block.
                early.Add(int.Parse((await c.Probe("MIX","STATUS"))[2]));
                while(long.Parse((await c.Probe("HEALTH"))[2])<callbacks[i]){
                    if(watch.Elapsed.TotalMilliseconds-seen[i]>100)
                        throw new Exception("Unfinished callback "+callbacks[i]+" for pulse "+i);
                }
                var head=await c.Probe("MIX","STATUS");
                published.Add(int.Parse(head[2]));
            }
            var result=await capture;
            Console.WriteLine("Simulated 10-second take elapsed ms including export "+watch.Elapsed.TotalMilliseconds.ToString("F1",System.Globalization.CultureInfo.InvariantCulture));
            var data=result.Mix.Samples;
            var onsets=new List<int>();
            bool on=false;
            for(int i=0;i<data.Length/2;i++){
                bool high=data[i*2+1]>.32f;
                if(high&&!on)onsets.Add(i);
                on=high;
            }
            Assert(onsets.Count==100&&pulse.Uses==100,"all 100 gestures produced distinct emitted pulses and play counts");
            var delays=new List<double>();int crossed=0,pending=0;
            for(int i=0;i<100;i++){
                if(onsets[i]%512!=0||onsets[i]>=published[i]||early[i]<onsets[i]||published[i]<early[i])
                    throw new Exception("Unexpected sample offset "+i+" onset "+onsets[i]+" immediate "+early[i]+
                        " committed "+published[i]+" callback "+callbacks[i]);
                if(early[i]==onsets[i])pending++;
                if(published[i]-onsets[i]>512)crossed++;
                rows.Add(String.Format(System.Globalization.CultureInfo.InvariantCulture,"{0},{1:F4},{2:F4},{3},{4},{5},{6}",i,starts[i],seen[i],onsets[i],published[i],early[i],callbacks[i]));
                delays.Add(seen[i]-starts[i]);
            }
            File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"gesture-observations.csv"),rows);
            Console.WriteLine("Initial progress reads before the metered block committed: "+pending);
            delays.Sort();double budget=512000d/48000+3;
            Console.WriteLine(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                "Simulated gesture to first observed peak in ms, n=100 p50 {0:F3} p95 {1:F3} p99 {2:F3} max {3:F3}, {4} later-block observations.",
                delays[49],delays[94],delays[98],delays[99],crossed));
            Console.WriteLine((delays[94]<=budget?"PASS":"OUTSIDE TARGET")+" simulated p95 upper bound, 512/48 + 3 ms. No physical input event or device capture.");
            result.Clear();Assert(await c.ArmAsync(false),"disarm");
        }
        static double D(string s){return double.Parse(s,System.Globalization.CultureInfo.InvariantCulture);}
    }
}
