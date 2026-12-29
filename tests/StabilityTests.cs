// Isolated synthetic timers and desktop controllers. No system devices or user library.
using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {
        async Task BeginPressure(int firstId=5000)
        {
            if(!Fake)throw new Exception("Simulation required");
            Settings.Channel=1;Settings.DuckDb=6;Settings.Monitor=true;
            if(!await ConnectAsync()||!await ArmAsync(true))throw new Exception("Simulated connection failed");
            await Task.Delay(350);
            if(!State.Armed||!State.Simulated)throw new Exception("Simulation did not arm");
            await engine.Send("OPTIONS",1,1,0,1,.25,6,0);
            await engine.Send("VOICE",1,1,0,.5,.5);
            for(int i=0;i<16;++i){
                var p=media.Generate(i,"Probe",700+i);
                await loader.Send("LOAD",firstId+i,p.File);
                await engine.Send("PLAY",firstId+i,60000+i,0,1,.2,0,0,0,3,6,0,2);
            }
        }
        internal async Task MeasureStability(string name,int seconds)
        {
            bool active=name=="active";
            using(var me=Process.GetCurrentProcess()){
                for(int i=0;State.Phase!="ready"&&i<100;i++)await Task.Delay(100);
                if(!Fake||State.Phase!="ready")throw new Exception("No simulated host");
                if(active)await BeginPressure();
                await Task.Delay(2000);
                var stamp=Stopwatch.StartNew();
                var first=me.TotalProcessorTime+audio.TotalProcessorTime;
                var pid=audio.Id;
                double peak=0,baseMiB=0,lastMiB=0,last=0;
                long total=0;
                double report=0;
                Console.WriteLine("mode,seconds,cpuPercent,privateMiB,blocks,medianUs,p99Us,p999Us,peakUs,misses,drops,overflows");
                while(stamp.Elapsed.TotalSeconds<seconds){
                    await Task.Delay(1000);
                    if(audio.HasExited||audio.Id!=pid||!Fake||!State.Simulated)throw new Exception("Host stopped or replaced");
                    if(active&&(State.Playing!=16||State.Voice!=1||!State.Armed))throw new Exception("Loop or voice interrupted");
                    if(!active&&State.Attached)throw new Exception("Unexpected attachment");
                    double t=stamp.Elapsed.TotalSeconds;
                    if(t-last>5)throw new Exception("Long interruption or sleep. Repeat with an uninterrupted clock.");
                    last=t;
                    me.Refresh();audio.Refresh();
                    lastMiB=(me.PrivateMemorySize64+audio.PrivateMemorySize64)/1048576d;
                    peak=Math.Max(peak,lastMiB);
                    if(t>=Math.Min(120,seconds/3d)&&baseMiB==0)baseMiB=lastMiB;
                    if(t<report&&t<seconds)continue;
                    var m=SignalHealth.Parse(await engine.Send("HEALTH"));
                    var sample=await engine.Send("STATUS");
                    double use=(me.TotalProcessorTime+audio.TotalProcessorTime-first).TotalSeconds*100/t/Environment.ProcessorCount;
                    Console.WriteLine("{0},{1:F2},{2:F3},{3:F2},{4},{5},{6},{7},{8},{9},{10},{11}",
                        name,t,use,lastMiB,m.Blocks,m.Median,m.P99,m.P999,sample[22],m.Misses,m.Drops,m.Overflows);
                    Console.Out.Flush();
                    if(active&&m.Blocks<=total)throw new Exception("Audio clock did not advance");
                    if(m.Late)throw new Exception("Missed deadline, drop or overflow");
                    if(m.NearBudget)throw new Exception("Callback timing budget exceeded");
                    if(t>=seconds&&seconds>=300&&(use>(active?3:.5)||peak>(active?300:120)))
                        throw new Exception("CPU or memory budget exceeded");
                    total=m.Blocks;report=t+Math.Min(60,seconds/6d);
                }
                Console.WriteLine("Peak private {0:F2} MiB, change since warm-up {1:F2} MiB",peak,lastMiB-baseMiB);
                if(seconds>=28800&&lastMiB-baseMiB>=10)throw new Exception("Memory rose by at least 10 MiB");
                if(active){
                    await emergency.Send("MUTE",1);
                    await Task.Delay(120);
                    var stopped=await engine.Send("STATUS");
                    if(stopped[5]!="0"||stopped[6]!="1"||stopped[11]!="0")
                        throw new Exception("End-of-run emergency mute failed");
                }
                Console.WriteLine("PASS {0} synthetic {1} s",name,seconds);
            }
        }
    }

    static class StabilityTests
    {
        [STAThread] static int Main(string[] args)
        {
            if(args.Length!=2||(args[0]!="idle"&&args[0]!="active")||!int.TryParse(args[1],out int seconds)||
               seconds<10||seconds>28800)return 2;
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",dir);
            var c=new Controller();c.Initialize(dir,true);c.Hidden=true;
            var window=new MainWindow(c);
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
            int result=1;
            app.Dispatcher.BeginInvoke(new Action(async()=>{
                try{c.Start();await c.MeasureStability(args[0],seconds);result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{c.Shutdown();window.Close();app.Shutdown();}
            }));
            app.Run();return result;
        }
    }
}
