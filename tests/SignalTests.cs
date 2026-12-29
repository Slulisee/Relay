using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using System.IO.Compression;

namespace Relay
{
    public partial class Controller
    {
        internal Task<string[]> Probe(params object[] command){return loader.Send(command);}
        internal async Task<bool> MuteWithStalledControl(){
            if(!simulated)throw new Exception();
            clock.Stop();
            while(polling)await Task.Delay(10);
            var active=engine;
            using(var stall=new Link("-absent-"+Guid.NewGuid().ToString("N"))){
                engine=stall;
                try{
                    var blocked=stall.Send("STATUS");
                    Mute(true);
                    var v=await emergency.Send("STATUS");
                    return !blocked.IsCompleted&&v[6]=="1"&&v[5]=="0"&&v[23]=="0";
                }finally{engine=active;clock.Start();}
            }
        }
    }
    internal static class SignalTests
    {
        static Controller c;
        static int result=1;
        static void Assert(bool ok,string label){
            if(!ok)throw new Exception("FAIL "+label+" / "+c.State.Phase+" / "+c.State.Note);
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label,int ms=4500){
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
            var good="OK 1 2000 48 104 220 0 0 0 .99 1 1 .90 48000 512".Split(' ');
            var h=SignalHealth.Parse(good);
            Assert(!h.Late&&!h.NearBudget&&h.Eq==1&&h.Master==1&&h.Period>10666&&h.Period<10667,"timing bounds at 48 kHz");
            good[5]="3900";good[7]="1";
            h=SignalHealth.Parse(good);
            Assert(h.Late&&h.NearBudget,"busy block and dropped work");
            foreach(int i in new[]{0,1,2,6,9,10,11,12,13,14}){
                var item=(string[])good.Clone();item[i]=i==11?"2":"NaN";
                try{SignalHealth.Parse(item);throw new Exception("accepted bad field "+i);}catch(InvalidDataException){}
            }
            Assert(true,"reject malformed signal reports");
            h=SignalHealth.Parse("OK 2 1000 400 400 400 0 0 0 1 0 0 0 48000 512 1000 300 300".Split(' '));
            Assert(h.NearBudget&&h.BudgetLine.Contains("30.0%"),"last long block cannot hide an expensive short-block history");
            h=SignalHealth.Parse("OK 2 1000 400 400 400 0 0 0 1 0 0 0 48000 64 1000 38 38".Split(' '));
            Assert(!h.NearBudget&&h.Summary().Contains("3.8%"),"last short block cannot create a false warning for long blocks");
            h=SignalHealth.Parse("OK 2 1000 10 100 200 0 0 0 1 0 0 0 48000 512 1000 200 350".Split(' '));
            Assert(!h.NearBudget&&!h.Collecting,"exact 20% and 35% edges are within budget");
            h.Period999=351;Assert(h.NearBudget,"p99.9 over budget");
            h.PeriodSamples=999;Assert(!h.NearBudget&&h.Collecting,"wait for 1,000 period samples");
            foreach(var bad in new[]{"1 200 199","1 0 1002","0 0 1","-1 0 0","2000 0"}){
                try{SignalHealth.Parse(("OK 2 1000 10 100 200 0 0 0 1 0 0 0 48000 512 "+bad).Split(' '));throw new Exception("accepted bad period data");}
                catch(InvalidDataException){}
            }
            c.Start();await Wait(()=>c.State.Phase=="ready","isolated simulation");
            Assert(await c.ConnectAsync(),"attach");await Task.Delay(400);
            h=await c.ReadHealth();
            Assert(h.Blocks>1&&h.Frames==512&&h.Rate==48000&&h.P99>=h.Median,"live simulator timing samples");
            Assert(h.PeriodSamples>1&&h.Period999>=h.Period99,"simulator returns independent period bounds");
            var save=new Gesture{Target="Save recent audio",Mode="Press",Key="Ctrl+F7"};
            int pads=c.Pads.Count;
            c.RunGesture(save);await Task.Delay(120);
            Assert(c.Pads.Count==pads&&c.Settings.Replay==0,"hotkey cannot enable replay");
            c.Settings.Replay=5;c.ApplySettings();await Task.Delay(560);
            Assert((await c.Probe("STATUS"))[23]=="5","user-enabled rolling capture");
            c.RunGesture(save);await Wait(()=>c.Pads.Count==pads+1,"one private draft");
            Assert(!c.State.Armed&&c.State.Playing==0&&!c.State.Preview&&c.Pads.Any(x=>x.Tags=="recording"&&File.Exists(x.File)),"no autoplay or live send");
            await c.Probe("LOCK");await c.Probe("UNLOCK");
            await Wait(()=>c.Settings.Replay==0,"lock clears replay even if unlocked between polls");
            c.Capture();await Wait(()=>c.State.Recording,"begin simulated capture");
            await c.Probe("SUSPEND");await Wait(()=>!c.State.Recording,"suspend discards active capture");
            c.Settings.Replay=5;c.ApplySettings();await Task.Delay(300);
            Assert(await c.ConnectAsync()&&c.Settings.Replay==0&&(await c.Probe("STATUS"))[23]=="0","reconnect keeps replay off");
            Assert(await c.ArmAsync(true),"arm simulation");await Wait(()=>c.State.Armed,"live simulator");
            c.Settings.Replay=5;c.ApplySettings();await Task.Delay(300);
            Assert(await c.MuteWithStalledControl(),"mute clears replay and disarms while ordinary controls are blocked");
            await Wait(()=>c.State.Muted&&!c.State.Armed,"muted state synchronizes");
            c.Mute(false);await Wait(()=>!c.State.Muted,"explicit unmute");
            Assert(!c.State.Armed&&c.Settings.Replay==0,"unmute does not rearm or restart history");
            Assert(await c.ArmAsync(true),"manual rearm");
            c.Settings.Replay=5;c.ApplySettings();await Task.Delay(400);
            Assert(await c.ArmAsync(false)&&c.Settings.Replay==0&&(await c.Probe("STATUS"))[23]=="0","manual disarm clears replay");
            c.ApplySettings();await Task.Delay(320);
            Assert((await c.Probe("STATUS"))[23]=="0"&&c.Pads.Count==pads+1,"settings do not revive history or abandoned drafts");
        }
    }
}
