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
        internal int PreviewId {get{return previewToken;}}
        internal Task PauseLoader(){return loading.WaitAsync();}
        internal void ResumeLoader(){loading.Release();}
    }
    internal static class MatchingTests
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
            await Workflow(root);
            c.Start();await Wait(()=>c.State.Phase=="ready","isolated synthetic engine");
            Assert(await c.ConnectAsync(),"connect");await Task.Delay(250);
            await new MainWindow(c).MatchUi();
        }
        static float[] Tone(int frames,double db){
            var v=new float[frames*2];var mag=Media.Ratio(db);
            for(int i=0;i<frames;i++)v[2*i]=v[2*i+1]=(float)(Math.Sin(i*Math.PI/24)*mag);
            return v;
        }
        static async Task Workflow(string root){
            var library=new Media(root);
            var pair=Tone(48000,-2).Concat(Tone(48000,-22)).ToArray();
            var trim=library.Store(pair,"Trim","Favorites","");
            trim.Start=1;trim.FadeInMs=trim.FadeOutMs=0;
            var locked=trim.Clone();locked.VolumeLocked=true;
            var noSend=trim.Clone();noSend.LiveSend=0;
            var absent=trim.Clone();absent.Hash=new string('a',64);
            var silence=library.Store(new float[19200],"Silence","Favorites","");
            var shortCue=library.Store(Tone(4800,-20),"Pip","Favorites","");
            var pitch=trim.Clone();pitch.Speed=2;pitch.Pitch=3;pitch.Reverse=true;
            var high=library.Store(Tone(192000,-1),"High","Favorites","");
            var rows=await c.MeasureLevels(new[]{trim,locked,noSend,absent,silence,shortCue,pitch,high},null,CancellationToken.None);
            Assert(Math.Abs(rows[0].Audio.SamplePeak+22)<.01&&rows[0].Audio.Frames==48000,"trim excludes louder intro");
            Assert(rows[5].Audio.Frames==4800&&double.IsNegativeInfinity(rows[5].Audio.Integrated)&&!Double.IsInfinity(rows[5].Energy),"100 ms cue uses padded momentary level");
            Assert(rows[6].Audio.Frames==24000&&rows[6].Energy>-40&&Math.Abs(rows[6].Energy-Loudness.Measure(library.Render(pitch),CancellationToken.None).Integrated)<.00001,"speed, reverse and pitch match actual render");
            var target=new LevelPlan(rows,c.Settings,MatchMode.Target,-23);
            Assert(target.Rows[1].Reason=="Volume locked"&&target.Rows[2].Reason=="Live send is off"&&target.Rows[3].Reason=="Cannot read audio"&&target.Rows[4].Reason=="Too quiet to match","locked, silent, no-send and unreadable skipped");
            Assert(target.Rows[7].Selected&&target.Rows[7].After<=-23&&target.Rows[7].After> -23.51,"matches long clip to half-decibel step");
            Assert(target.Rows.Where(x=>x.Selected).All(x=>x.Peak<=-3.0+1e-6&&x.Gain<=6),"boost and peak bounds");
            var anchor=new LevelPlan(rows,c.Settings,MatchMode.Anchor,-23);
            Assert(anchor.Rows[0].Reason=="Reference sound"&&Math.Abs(anchor.Rows[7].After-anchor.Target)<.51,"first sound remains unchanged");
            var refSettings=new Settings{Channel=1,LiveDb=-3,LocalDb=-3,SpeechLevel=new SpeechReference{Channel=1,Input="Voicemeeter",PeakDb=-18}};
            foreach(var kind in new[]{MatchMode.Speech,MatchMode.Impact,MatchMode.Ambience}){
                var plan=new LevelPlan(rows,refSettings,kind,-23);
                double wanted=kind==MatchMode.Speech?-21:kind==MatchMode.Impact?-24:-30;
                Assert(plan.Available&&plan.Target==wanted&&plan.Rows[7].Peak<=wanted&&plan.Rows[7].Peak>wanted-.51,"matched live peak "+kind);
            }
            refSettings.Channel=2;
            Assert(!new LevelPlan(rows,refSettings,MatchMode.Speech,-23).Available,"stale speech channel rejected");
            var edge=trim.Clone();edge.Normalize=true;edge.LiveSend=.15;edge.MonitorSend=2;
            var one=await c.MeasureLevels(new[]{edge},null,CancellationToken.None);
            var bound=new LevelPlan(one,new Settings{LocalDb=6},MatchMode.Target,-14).Rows[0];
            Assert(bound.Limit&&bound.Gain+Media.AutoGain(edge)+one[0].Audio.TruePeak+6+Media.Db(2)<=-3,"normalization and monitor headroom");
            var cts=new CancellationTokenSource();cts.Cancel();
            try{await c.MeasureLevels(new[]{pitch},null,cts.Token);throw new Exception("accepted cancellation");}
            catch(OperationCanceledException){Assert(true,"cancellation");}
            var spike=Tone(4800,-60);spike[8000]=spike[8001]=.9f;
            var loop=library.Store(spike,"Loop","Favorites","");
            loop.FadeOutMs=2000;loop.FadeInMs=2000;loop.LoopCrossfadeMs=8;loop.Mode="Loop";
            var steady=MatchRow.Read(library,loop,CancellationToken.None);
            loop.Mode="Restart";
            var faded=MatchRow.Read(library,loop,CancellationToken.None);
            Assert(steady.Frames==144000&&steady.TruePeak> -1&&faded.TruePeak< -40,"crossfade covers steady repeat without initial and final fades");
            var tight=library.Store(Tone(32,-12),"Tiny","Favorites","");
            tight.FadeInMs=tight.FadeOutMs=0;tight.LoopCrossfadeMs=15;tight.Mode="Hold loop";
            var tiny=MatchRow.Read(library,tight,CancellationToken.None);
            Assert(tiny.Frames==144000&&tiny.SamplePeak> -13,"tiny crossfade clamps to half of loop and repeats in memory");
            var longLoop=high.Clone();longLoop.LoopCrossfadeMs=200;longLoop.Mode="Loop";
            var longRead=MatchRow.Read(library,longLoop,CancellationToken.None);
            Assert(longRead.Frames==192000*2-9600+64&&longRead.SamplePeak> -1.01,"streamed crossfade visits both seams and skips consumed head");
            var originals=c.Pads.Select(x=>x.GainDb).ToArray();
            var hashes=c.Pads.Select(x=>x.Hash).ToArray();
            var real=await c.MeasureLevels(c.Pads,null,CancellationToken.None);
            var changes=new LevelPlan(real,c.Settings,MatchMode.Target,-32);
            var active=changes.Rows.Where(x=>x.Selected).ToArray();
            Assert(active.Length>=2,"eligible sounds");
            active[0].Row.Included=false;
            var changed=c.Pads.Single(x=>x.Id==active[1].Row.Source.Id);
            changed.VolumeLocked=true;
            Assert(!c.CommitLevels(changes)&&c.Pads.Select(x=>x.GainDb).SequenceEqual(originals),"stale volume lock aborts whole transaction");
            changed.VolumeLocked=false;
            c.Settings.LiveDb=-4;Assert(!c.CommitLevels(changes),"stale master rejected");c.Settings.LiveDb=0;
            Assert(c.CommitLevels(changes),"apply reviewed gains");
            Assert(c.Pads.Single(x=>x.Id==active[0].Row.Source.Id).GainDb==active[0].Row.Source.GainDb&&c.Pads.Single(x=>x.Id==changed.Id).GainDb==active[1].Gain,"per-row exclusions");
            Assert(c.Pads.Select(x=>x.Hash).SequenceEqual(hashes)&&c.Pads.All(x=>Media.Digest(x.File)==x.Hash),"all originals retain hashes");
            c.Undo();Assert(c.Pads.Select(x=>x.GainDb).SequenceEqual(originals),"one-step undo");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<Button> MatchButtons(DependencyObject root){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is Button)yield return (Button)child;
                foreach(var b in MatchButtons(child))yield return b;
            }
        }
        internal async Task MatchUi(){
            Width=1080;Height=740;Layout();RefreshBoard(true);
            Action frame=()=>{
                chrome.Measure(new Size(1080,740));chrome.Arrange(new Rect(0,0,1080,740));
                chrome.UpdateLayout();Layout();UpdateStatus(false);panelTick?.Invoke();
            };
            Func<string,Button> button=key=>MatchButtons(openPanel).FirstOrDefault(b=>AutomationProperties.GetName(b)==key);
            Action<string> press=key=>{
                var b=button(key);if(b==null||!b.IsEnabled)throw new Exception("missing action "+key);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));frame();
            };
            Action<string> image=name=>{
                frame();var bmp=new RenderTargetBitmap(1080,740,96,96,PixelFormats.Pbgra32);
                bmp.Render(chrome);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
                using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png")))encoder.Save(f);
            };
            OpenStudio();frame();
            MatchingTests.Assert(PresetTime(0)=="<1 ms"&&PresetTime(7)=="24.3 ms"&&PresetTime(8)=="19.9 ms"&&PresetTime(20)=="<1 ms"&&PresetTime(21)==""&&PresetTime(25)=="","default synthetic onset label boundaries");
            MatchingTests.Assert(button("Giant · 24.3 ms")!=null&&button("Clean · <1 ms")!=null,"studio exposes onset before choosing a voice");
            panelScroll.ScrollToVerticalOffset(340);frame();image("studio-time");ClosePanel();
            foreach(string lang in new[]{"de","fr","es","en"}){
                Loc.Select(this,lang);MarkAll();BulkEditor();frame();
                press(Loc.Text("Match levels"));press(Loc.Text("Scan sounds"));
                await MatchingTests.Wait(()=>{frame();return MatchButtons(openPanel).Any(x=>AutomationProperties.GetName(x).StartsWith(Loc.Text("Preview matched")));},"results "+lang,7000);
                image("levels-"+lang);
                if(lang!="en"){ClosePanel();SelectionMode(false);}
            }
            string first=app.Pads[0].Name;
            press("Preview matched · "+first);
            await MatchingTests.Wait(()=>Live.Preview&&!Live.Armed&&Live.Playing==0,"private matched audition");
            await MatchingTests.Wait(()=>{frame();return button("Stop preview").IsEnabled;},"preview can stop");
            press("Stop preview");await MatchingTests.Wait(()=>!Live.Preview,"preview stopped");
            press("Next page");press("Previous page");
            var before=app.Pads.Select(p=>p.GainDb).ToArray();
            press("Apply gains");
            MatchingTests.Assert(!before.SequenceEqual(app.Pads.Select(p=>p.GainDb))&&!Live.Armed,"real UI applies without sending");
            app.Undo();MatchingTests.Assert(before.SequenceEqual(app.Pads.Select(p=>p.GainDb)),"UI undo");
            OpenLibrary();frame();press("Match levels");press("Scan sounds");ClosePanel();
            await Task.Delay(160);
            MatchingTests.Assert(openPanel==null&&before.SequenceEqual(app.Pads.Select(p=>p.GainDb)),"dismiss scan with no changes");
            await app.ArmAsync(true);await MatchingTests.Wait(()=>Live.Armed,"arm simulation");
            MatchLevels(app.Pads);frame();MatchingTests.Assert(!button("Scan sounds").IsEnabled,"disabled on live route");
            ClosePanel();await app.ArmAsync(false);
        }
    }
}
