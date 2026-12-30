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
    public partial class Controller
    {
        internal Pad RampTone(){
            var x=new float[4*48000*2];
            for(int i=0;i<x.Length/2;i++)x[2*i]=x[2*i+1]=(float)(.08*Math.Sin(2*Math.PI*i/48));
            var pad=media.Store(x,"Radio bed",Boards[0],"");
            pad.Mode="Overlap";pad.MaxCopies=8;pad.DuckUnderSpeech=false;
            pad.Normalize=false;pad.FadeInMs=pad.FadeOutMs=0;
            Append(new List<Pad>{pad},Boards[0]);return pad;
        }
        internal float[] RampAudition(Scene plan){
            var mix=new SceneAudition(SceneForAudition(plan),3000,0,Pads,Settings,media);
            return mix.Render(new float[PhraseAudio.Frames],CancellationToken.None);
        }
        internal bool RampIdle=>preloading==null;
        internal async Task BlockRamp(Pad p){
            await loading.WaitAsync();loaded.Remove(p.Id);
        }
        internal void UnblockRamp(){loading.Release();}
        internal int QueuedRamps=>activeScenes.Sum(s=>s.PendingRamps?.Count??0);
    }

    internal static class SceneRampTests
    {
        static Controller app;
        static int result=1;
        [STAThread] static int Main(string[] args){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run(args.Contains("--ui-only"));result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        internal static void Check(bool success,string label){
            if(!success)throw new InvalidOperationException("FAIL "+label+" / "+app.State.Phase+" / "+app.State.Note);
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<5500)await Task.Delay(13);
            Check(ready(),label);
        }
        static void Profile(float[] samples,int stride,string label){
            // A 1 kHz marker in the right output plane, isolated from the
            // simulator's left-channel microphone. Find the first attack.
            int offset=stride-1;
            while(offset<samples.Length&&Math.Abs(samples[offset])<.003)offset+=stride;
            Check(offset+1700*48*stride<samples.Length,label+" complete marker");
            Func<int,double> rms=ms=>{
                double sum=0;
                for(int i=0;i<48*50;i++){
                    float v=samples[offset+(ms*48+i)*stride];sum+=v*v;
                }
                return Math.Sqrt(sum/(48*50));
            };
            double reference=rms(100);
            double falling=rms(575)/reference,quiet=rms(1050)/reference,rising=rms(1375)/reference,restored=rms(1650)/reference;
            Console.WriteLine(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0} relative RMS falling={1:F4} quiet={2:F4} rising={3:F4} restored={4:F4}",label,falling,quiet,rising,restored));
            Check(reference>.005&&falling>.31&&falling<.69&&quiet<.01&&rising>.22&&rising<.78&&
                restored>.94&&restored<1.06,label+" fades through silence then returns without restarting");
        }
        static async Task Run(bool uiOnly){
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);app.Settings.Language="en";
            app.Notify+=s=>Console.WriteLine("notice | "+s);
            var pad=app.RampTone();
            Func<int,SceneCue> play=t=>new SceneCue{At=t,Id=pad.Id};
            Func<int,int,int,SceneCue> ramp=(at,level,duration)=>new SceneCue{
                Kind="Ramp",At=at,Id=pad.Id,LevelPermille=level,RampMs=duration};
            var plan=new Scene{Name="Radio handoff",Duration=3100,Cues={play(0),ramp(300,0,600),ramp(1250,1000,300)}};
            Check(app.SaveScene(plan),"save volume fades");
            var stored=app.Settings.Scenes.Single(s=>s.Id==plan.Id);
            var invalid=stored.Copy();
            foreach(var bad in new[]{ramp(350,-1,50),ramp(0,2001,10),ramp(0,1000,0),ramp(0,10,180001),
                new SceneCue{Kind="Ramp",Id=int.MaxValue,RampMs=10},new SceneCue{Id=pad.Id,RampMs=1},
                new SceneCue{Id=pad.Id,LevelPermille=1},new SceneCue{Kind="Ramp",Id=pad.Id,Prompt="x",RampMs=100}}){
                invalid.Cues[1]=bad;
                if(app.SceneIssue(invalid)==null)throw new Exception("accepted invalid fade metadata");
            }
            Check(stored.Cues[1].RampMs==600,"malformed fades rejected and saved plan unchanged");
            invalid.Cues[1]=ramp(0,2000,180000);
            Check(app.SceneIssue(invalid)==null,"maximum target and duration accepted");
            pad.VolumeLocked=true;
            Check(app.SceneIssue(stored)!=null,"reject volume-locked source");
            pad.VolumeLocked=false;
            var unstarted=new Scene{Name="No restart",Cues={ramp(0,0,1),play(0)}};
            var review=new SoundPlan(unstarted);
            Check(review.Ids.SequenceEqual(new[]{pad.Id})&&review.Stops.Length==0,"fade adds no extra ready slot");
            var refs=new SoundPlan(new Scene{Cues={ramp(0,0,5)}});
            Check(refs.Ids.Length==0&&refs.Stops.Single()==pad.Id,"reference-only cue does not load a sound");
            app.LaunchScene(plan.Id);
            Check(app.RunningScene==null&&app.QueuedRamps==0,"disconnected launch stays idle");
            new MainWindow(app).RampEditor(stored);
            if(uiOnly)return;
            Profile(app.RampAudition(stored),1,"offline");
            app.Start();
            await Wait(()=>app.Fake&&app.State.Phase=="ready"&&app.State.Simulated,"isolated simulator");
            Check(await app.ConnectAsync(),"connected disarmed");
            await Wait(()=>app.RampIdle,"library warm");
            var immediate=new Scene{Id=75,Name="Two copies",Hold=true,Duration=5000,
                Cues={play(0),play(0),ramp(0,500,40)}};
            app.StartScene(immediate,false);
            Check(app.RunningScene==null,"disarmed live launch stays idle");
            app.StartScene(immediate,true);
            await Wait(()=>app.TransportRows().Any(t=>t.Preview&&t.Level==500)&&app.State.Preview&&
                !app.State.Armed&&app.State.Playing==0,"same-time fade reaches the private instance only");
            app.CancelScene();
            await Wait(()=>!app.State.Preview,"preview released");
            app.StartScene(stored,true);
            await Wait(()=>app.State.Preview&&app.State.A1>.001,"private marker reaches monitor");
            await Wait(()=>app.State.Preview&&app.TransportRows().Any(t=>t.Preview&&t.Level==0)&&
                app.State.A1<.00001,"private audio fades to silence while preview keeps running");
            await Wait(()=>app.State.Preview&&app.TransportRows().Any(t=>t.Preview&&t.Level==1000)&&
                app.State.A1>.001&&!app.State.Armed&&app.State.Playing==0,"private audio returns without a live send");
            app.CancelScene();await Wait(()=>!app.State.Preview,"timed rehearsal released");
            app.ConfirmInputChannel(1,false,true);app.ApplySettings();
            Check(await app.ArmAsync(true),"enable synthetic output");
            await Wait(()=>app.State.Armed,"armed");
            var capture=app.CheckMix(ReviewTap.Mix,3);
            await Wait(()=>app.CheckSeconds>.15,"start simulated output measurement");
            app.LaunchScene(plan.Id);
            var take=await capture;
            try{Profile(take.Mix.Samples,2,"live");}finally{take.Clear();}
            app.CancelScene();
            await Wait(()=>app.State.Playing==0,"live release");
            var other=new Scene{Id=76,Name="Independent",Hold=true,Duration=5000,Cues={play(0)}};
            app.StartScene(other,false);
            await Wait(()=>app.TransportRows().Any(t=>!t.Preview&&t.Level==1000),"independent instance active");
            int solo=app.TransportRows().Single(t=>!t.Preview&&t.Level==1000).Token;
            await app.BlockRamp(pad);
            try{
                app.StartScene(immediate,false);
                Check(app.QueuedRamps==2,"two in-flight plays have independent fades");
            }finally{app.UnblockRamp();}
            await Wait(()=>app.TransportRows().Count(t=>!t.Preview&&t.Level==500)==2&&
                app.TransportRows().Any(t=>t.Token==solo&&t.Level==1000),"both copies changed and other scene untouched");
            app.Voice(0);
            Check(app.HasScene(75)&&app.HasScene(76),"Clean leaves sound automation alone");
            app.CancelScene(75);
            await Wait(()=>app.State.Playing==1&&app.TransportRows().Single().Token==solo,"release exact owner");
            app.CancelScene();
            await Wait(()=>app.State.Playing==0,"both layers released");
            await app.BlockRamp(pad);
            try{
                app.StartScene(immediate,false);
                app.CancelScene();
                Check(app.QueuedRamps==0,"cancel in-flight play and fades");
                app.StartScene(unstarted,false);
            }finally{app.UnblockRamp();}
            await Wait(()=>app.State.Playing==1&&app.TransportRows().Single().Level==1000,"same pad restarted without old or earlier fades");
            app.Stop();
            await Wait(()=>app.State.Playing==0,"Stop clears scene sounds");
            var lateLock=new Scene{Name="Late lock",Duration=2000,Cues={play(0),ramp(250,0,50)}};
            app.StartScene(lateLock,false);
            pad.VolumeLocked=true;
            await Task.Delay(450);
            Check(app.State.Playing==1&&app.TransportRows().Single().Level==1000,"lock enabled before fade blocks it");
            pad.VolumeLocked=false;
            app.Mute(true);
            await Wait(()=>app.State.Muted&&app.RunningScene==null&&app.State.Playing==0,"mute clears scene and playback");
            app.Shutdown();app=new Controller();app.Initialize(root,true);
            var saved=app.Settings.Scenes.Single(x=>x.Id==stored.Id);
            Check(saved.Cues[1].Kind=="Ramp"&&saved.Cues[1].LevelPermille==0&&saved.Cues[1].RampMs==600&&
                saved.Cues[2].LevelPermille==1000&&app.QueuedRamps==0,"restart retains data only");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<T> RampTree<T>(DependencyObject root) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is T)yield return (T)child;
                foreach(var c in RampTree<T>(child))yield return c;
            }
        }
        internal void RampEditor(Scene plan){
            Width=1140;Height=930;Live.Note="";Layout();RefreshBoard(true);
            Action frame=()=>{
                chrome.Measure(new Size(Width,Height));chrome.Arrange(new Rect(0,0,Width,Height));
                chrome.UpdateLayout();Layout();UpdateStatus(false);panelTick?.Invoke();chrome.UpdateLayout();
            };
            Action<string> press=label=>{
                var button=RampTree<Button>(openPanel).First(b=>AutomationProperties.GetName(b).StartsWith(label,StringComparison.Ordinal));
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));frame();
            };
            foreach(var language in new[]{"de","fr","es","en"}){
                Loc.Select(this,language);
                var draft=plan.Copy();OpenSequence(draft);frame();
                press(Loc.Text("Edit cue")+" · "+Loc.Text("Fade level"));
                var field=RampTree<TextBox>(openPanel).Single(x=>AutomationProperties.GetName(x)==Loc.Text("Fade time · ms"));
                var slider=RampTree<Slider>(openPanel).Single(x=>AutomationProperties.GetName(x)==Loc.Text("Target level"));
                SceneRampTests.Check(field.Text=="600"&&slider.Value==0&&(language=="en"||Loc.Text("Fade level")!="Fade level"),
                    "editor loads localized values in "+language);
                press("50%");field.Text="350";
                dismiss.Stop();NoteStatus();frame();
                var bmp=new RenderTargetBitmap((int)Width,(int)Height,96,96,PixelFormats.Pbgra32);
                bmp.Render(chrome);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                using(var f=File.Create(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fade-"+language+".png")))png.Save(f);
                field.Text="0";press(Loc.Text("Update cue"));
                SceneRampTests.Check(draft.Cues[1].RampMs==600,"invalid edit leaves draft unchanged "+language);
                field.Text="350";press(Loc.Text("Update cue"));
                SceneRampTests.Check(draft.Cues[1].LevelPermille==500&&draft.Cues[1].RampMs==350&&plan.Cues[1].RampMs==600,
                    "quick target updates draft only "+language);
                ClosePanel();
            }
        }
    }
}
