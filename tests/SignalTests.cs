using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation.Peers;
using System.Windows.Automation;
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
        static System.Collections.Generic.IEnumerable<T> Descendants<T>(DependencyObject root) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var item=VisualTreeHelper.GetChild(root,i);
                if(item is T child)yield return child;
                foreach(var next in Descendants<T>(item))yield return next;
            }
        }
        static void TestLevels(){
            var raw="OK 3 1000 10 100 200 0 0 0 1 0 -1 0 48000 512 1000 200 350 .5 .25 .125 .0625 1 1 7 11 13 17 1".Split(' ');
            var s=SignalHealth.Parse(raw);
            Assert(s.HasSignal&&s.Valid&&s.Windows&&s.PacketIssue&&s.Gaps==1&&s.MicMissing==7&&s.SendMissing==11&&s.MicDiscarded==13&&s.SendDiscarded==17,
                "version 3 timing, peaks and Windows packet counters are independent");
            Assert(!s.Late&&!s.NearBudget&&s.Summary().Contains("pads 0.25"),"queue events do not fabricate timing misses");
            foreach(int i in new[]{18,19,20,21,22,23,24,25,26,27,28}){
                var broken=(string[])raw.Clone();broken[i]=i==22?"0":i==28?"2":i==19?"NaN":"-1";
                try{SignalHealth.Parse(broken);throw new Exception("accepted invalid field "+i);}catch(InvalidDataException){}
            }
            Assert(true,"reject invalid peaks, stale samples, flags and counters");
            var extended=raw.Concat(new[]{".9",".8",".7",".6"}).ToArray();
            extended[1]="4";
            var held=SignalHealth.Parse(extended);
            Assert(held.HasHold&&held.Valid&&held.Speech==s.Speech&&held.SpeechHold==.9&&held.PadsHold==.8&&held.MixHold==.7&&held.MonitorHold==.6&&
                held.Summary(true).Contains("1 s maxima")&&!held.Summary().Contains("1 s maxima"),"v4 retains current peaks and reports optional independent maxima");
            foreach(int i in new[]{29,30,31,32}){
                var invalid=(string[])extended.Clone();invalid[i]=i==30?"NaN":"0";
                try{SignalHealth.Parse(invalid);throw new Exception("accepted impossible maximum "+i);}catch(InvalidDataException){}
            }
            Assert(true,"reject invalid hold readings and maxima below the matching instantaneous peak");
            foreach(string language in new[]{"en","de","fr","es"}){
                Loc.Init(null,language);
                foreach(bool windows in new[]{false,true}){
                    var panel=new SignalLevels(windows);panel.Update(s);
                    var width=320d;
                    panel.View.Measure(new Size(width,double.PositiveInfinity));
                    panel.View.Arrange(new Rect(0,0,width,panel.View.DesiredSize.Height));
                    panel.View.UpdateLayout();
                    var labels=Descendants<TextBlock>(panel.View).ToArray();
                    var meters=Descendants<LevelMeter>(panel.View).ToArray();
                    Assert(meters.Length==4&&meters.All(x=>x.ActualWidth>50)&&
                        new[]{"-6.0","-12.0","-18.1","-24.1"}.All(x=>labels.Any(t=>t.Text==x))&&
                        labels.Any(x=>x.Text==Loc.Text(windows?"Monitor":"Monitor · A1")),
                        language+" four distinct meter values at 320 px on "+(windows?"Windows":"Potato"));
                    Assert(meters.All(x=>UIElementAutomationPeer.CreatePeerForElement(x).GetItemStatus().Contains("dBFS")),
                        language+" accessible numeric readings");
                    panel.Clear();
                    Assert(labels.Count(x=>x.Text=="—")==4&&meters.All(x=>UIElementAutomationPeer.CreatePeerForElement(x).GetItemStatus()==Loc.Text("No signal")),
                        language+" route loss clears every value and bar");
                    panel.Update(held);
                    Assert(!panel.Holding,"peak hold starts off");
                    panel.SetHold(true);
                    panel.View.Measure(new Size(width,double.PositiveInfinity));
                    panel.View.Arrange(new Rect(0,0,width,panel.View.DesiredSize.Height));
                    panel.View.UpdateLayout();
                    var visible=labels.Where(x=>x.Visibility==Visibility.Visible).ToArray();
                    Assert(panel.Holding&&meters.All(x=>x.ActualWidth>50)&&
                        new[]{"-6.0","-12.0","-18.1","-24.1","-0.9","-1.9","-3.1","-4.4"}.All(x=>visible.Any(t=>t.Text==x))&&
                        visible.Count(x=>AutomationProperties.GetName(x).Contains(Loc.Text("1 s peak")))==4,
                        language+" current and held readings fit 320 px with four accessible peak labels");
                    panel.Clear();
                    Assert(labels.Count(x=>x.Text=="—")==8&&!labels.Any(x=>AutomationProperties.GetName(x).Contains("dBFS")),
                        language+" loss also clears held numbers and accessible descriptions");
                    panel.Update(s);
                    Assert(!panel.Holding&&panel.View.Visibility==Visibility.Visible,"v3 keeps instantaneous readings and hides peak hold");
                    panel.Update(new SignalHealth());
                    Assert(panel.View.Visibility==Visibility.Collapsed,"older protocol hides unavailable meters");
                }
                if(language!="en")Assert(Loc.Text("Mixer levels")!="Mixer levels"&&!s.PacketLine.Contains("Missing frames"),language+" localized signal headings and counters");
            }
            Loc.Init(null,"en");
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
            TestLevels();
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
            Assert(h.Valid&&!h.Windows&&h.Speech>0&&h.Pads==0&&h.Speech==h.Mix&&!h.PacketIssue,"clean pre-master speech and no live pads");
            Assert((await c.Probe("HEALTH")).Length==15&&(await c.Probe("HEALTH","PERIOD")).Length==18&&
                (await c.Probe("HEALTH","SIGNAL")).Length==29,"unchanged v1, v2 and v3 health responses");
            var tone=c.Pads.First();
            await c.Probe("LOAD",5001,tone.File);
            await c.Probe("PLAY",5001,60001,1,1,.6,0,0,0,3,6,0,2);
            await Wait(()=>c.State.Preview&&c.State.A1>0,"private simulation reaches monitor");
            h=await c.ReadHealth();
            Assert(h.Valid&&h.Pads==0&&h.Speech==h.Mix&&h.Monitor>0,"private preview is absent from both live meters");
            await c.Probe("STOP");await Wait(()=>!c.State.Preview,"preview released");
            h=await c.ReadHealth(requestHold:true);
            Assert(h.Valid&&h.HasHold&&h.MonitorHold>0&&h.PadsHold==0&&h.SpeechHold==h.MixHold,
                "private preview held only in the monitor");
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
            string burst=Path.Combine(root,"burst.f32");
            using(var output=new BinaryWriter(File.Create(burst)))for(int i=0;i<256;i++)output.Write(.625f);
            await c.Probe("LOAD",5002,burst);
            await c.Probe("PLAY",5002,60003,0,0,1,0,0,0,0,0,0,1);
            await Task.Delay(150);
            h=await c.ReadHealth(requestHold:true);
            Assert(h.Valid&&h.Pads==0&&h.PadsHold>.1&&h.MixHold>h.Mix,"128-frame burst caught between polls while instantaneous pad meter is quiet");
            await Task.Delay(1000);
            h=await c.ReadHealth(requestHold:true);
            Assert(h.Valid&&h.Pads==0&&h.PadsHold==0,"held peak expires after one second");
            await c.Probe("LOAD",5001,tone.File);
            await c.Probe("PLAY",5001,60002,0,1,.7,0,0,0,3,6,0,2);
            await Wait(()=>c.State.Playing==1,"simulation pad admitted");
            bool mixed=false;
            for(int i=0;i<20&&!mixed;i++){
                h=await c.ReadHealth();
                mixed=h.Valid&&h.Speech>0&&h.Pads>0&&h.Mix>0&&h.Speech!=h.Mix;
                if(!mixed)await Task.Delay(20);
            }
            Assert(mixed,"simultaneous mic and pad reach individual and summed peaks");
            c.Settings.Replay=5;c.ApplySettings();await Task.Delay(300);
            Assert(await c.MuteWithStalledControl(),"mute clears replay and disarms while ordinary controls are blocked");
            await Wait(()=>c.State.Muted&&!c.State.Armed,"muted state synchronizes");
            h=await c.ReadHealth();
            Assert(h.Valid&&h.Speech==0&&h.Pads==0&&h.Mix==0,"muted return has no stale speech, pad or mix peak");
            h=await c.ReadHealth(requestHold:true);
            Assert(h.Valid&&h.SpeechHold==0&&h.PadsHold==0&&h.MixHold==0,"mute clears previous peak history");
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
