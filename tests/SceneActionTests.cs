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
        internal Pad ToneFixture(int frequency){
            var stereo=new float[57600];
            for(int i=0;i<stereo.Length/2;i++)stereo[2*i]=stereo[2*i+1]=(float)(.22*Math.Sin(2*Math.PI*frequency*i/48000d));
            var pad=media.Store(stereo,"Probe "+frequency,Boards[0],"");
            pad.DuckUnderSpeech=false;
            Append(new List<Pad>{pad},Boards[0]);
            return pad;
        }
        internal Task WarmFixture(Pad pad){return Load(pad,pad.Id);}
        internal void LateFixture(){sequence.Start-=800;RunCues();}
        internal int DrawState(int id){DrawHistory h;return sceneDraws.TryGetValue(id,out h)?h.NextSeed:0;}
        internal void CheckDraws(Scene plan){
            int previous=0;
            var counts=new Dictionary<int,int>();
            for(int i=0;i<1000;i++){
                int[] nextSeeds;
                var heard=ResolveScene(plan,out nextSeeds).Cues[0].Id;
                var repeat=SceneForAudition(plan).Cues[0].Id;
                if(heard!=repeat||heard==previous||!plan.Cues[0].Choices.Contains(heard))throw new Exception("inconsistent draw");
                counts[heard]=(counts.ContainsKey(heard)?counts[heard]:0)+1;
                RememberDraw(plan.Id,0,heard,nextSeeds[0]);
                previous=heard;
            }
            if(counts.Count!=3||counts.Values.Any(n=>n<260||n>405))throw new Exception("unreasonable deterministic distribution");
            Console.WriteLine("PASS 1000 reproducible nonrepeating draws with counts "+String.Join(", ",counts.Values));
            sceneDraws.Remove(plan.Id);
        }
    }

    internal static class SceneActionTests
    {
        static Controller app;
        static int result=1;
        internal static void Check(bool success,string label){
            if(!success)throw new InvalidOperationException("FAIL "+label+" / "+app.State.Phase+" / "+app.State.Note);
            Console.WriteLine("PASS "+label);
        }
        internal static async Task Wait(Func<bool> ready,string label,int ms=4000){
            var watch=Stopwatch.StartNew();
            while(!ready()&&watch.ElapsedMilliseconds<ms)await Task.Delay(15);
            Check(ready(),label);
        }
        [STAThread] static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static double Strength(float[] stereo,int frequency){
            double x=0,y=0;
            for(int i=0;i<stereo.Length/2;i++){
                double phase=2*Math.PI*i*frequency/48000d;
                x+=Math.Sin(phase)*stereo[2*i+1];y+=Math.Cos(phase)*stereo[2*i+1];
            }
            return Math.Sqrt(x*x+y*y)*4/stereo.Length;
        }
        static async Task Run(){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);
            app.Notify+=message=>Console.WriteLine("notice | "+message);
            var frequencies=new[]{900,1470,2130};
            var markers=frequencies.Select(app.ToneFixture).ToArray();
            var ids=markers.Select(p=>p.Id).ToArray();
            var plan=new Scene{Name="Warm handoff",Duration=1700,Hold=true,PickSeed=76041};
            plan.Cues.Add(new SceneCue{Kind="Pick",Choices=ids});
            plan.Cues.Add(new SceneCue{Kind="Prompt",Prompt="Save",ShowMs=700});
            Check(app.SaveScene(plan),"save prompt and pool");
            var stored=app.Settings.Scenes.Single(s=>s.Id==plan.Id);
            Check(!ReferenceEquals(stored.Cues[0].Choices,ids),"saving isolates candidate IDs");
            foreach(var bad in new int[][]{null,new[]{1},new[]{1,1},new[]{1,-2},new[]{1,Int32.MaxValue},Enumerable.Range(1,13).ToArray()}){
                var draft=plan.Copy();draft.Cues[0].Choices=bad;
                if(app.SceneIssue(draft)==null)throw new Exception("accepted bad pool");
                try{app.SceneForAudition(draft);throw new Exception("audition accepted bad pool");}
                catch(InvalidOperationException){}
            }
            Check(true,"reject missing, duplicate, unavailable and oversized choices");
            foreach(var bad in new string[]{null,"","  ","\u200d","bad\ntext","bad\ttext","a\u202eb","\ud800",new string('x',65)}){
                var draft=plan.Copy();draft.Cues[1].Prompt=bad;
                if(app.SceneIssue(draft)==null)throw new Exception("accepted bad prompt");
            }
            Check(true,"reject malformed, multiline, invisible or oversized text");
            var invalid=plan.Copy();invalid.Cues[1].ShowMs=15001;
            Check(!app.SaveScene(invalid),"reject long display");
            invalid.Cues[1].ShowMs=249;
            Check(app.SceneIssue(invalid)!=null,"reject short display");
            invalid=plan.Copy();invalid.Cues[1].Choices=ids;
            Check(app.SceneIssue(invalid)!=null,"reject hidden fields");
            invalid=plan.Copy();invalid.Cues[1].Prompt="Prêt · bereit · señal 🎤";
            Check(app.SceneIssue(invalid)==null,"accept valid Unicode");
            app.CheckDraws(plan);
            var full=plan.Copy();full.Cues.Clear();
            for(int i=0;i<64;i++)full.Cues.Add(new SceneCue{Kind="Pick",At=i,Choices=new[]{ids[1],ids[2]}});
            var resolved=app.SceneForAudition(full);
            Check(resolved.Cues.Count==64&&resolved.Cues.All(x=>x.Kind=="Play"&&x.Choices==null)&&
                Enumerable.Range(1,63).All(i=>resolved.Cues[i].Id!=resolved.Cues[i-1].Id),"64 slots resolve to 64 single plays, no adjacent repeats");
            var first=app.SceneForAudition(stored);
            int selected=first.Cues[0].Id;
            Check(stored.Cues[0].Kind=="Pick"&&stored.Cues[0].Id==0&&first.Cues[1].Prompt=="Save"&&
                first.Cues[1].ShowMs==700,"audition preserves prompts and leaves stored data intact");
            app.Start();await Wait(()=>app.Fake&&app.State.Phase=="ready"&&app.State.Simulated,"isolated simulator");
            Check(await app.ConnectAsync(),"connected and disarmed");
            foreach(var marker in markers)await app.WarmFixture(marker);
            var window=new MainWindow(app);
            window.ActionEditor(stored);
            app.LaunchScene(plan.Id);
            Check(app.RunningScene==null&&app.ScenePrompt==null&&app.DrawState(plan.Id)==0,"disarmed live launch stays idle");
            app.LaunchScene(plan.Id,true);
            Check(app.ScenePrompt=="Save"&&app.RunningScene.Cues[0].Id==selected,"paired prompt and rehearsed choice");
            window.ReadSceneBanner("Save");
            await Wait(()=>app.State.Preview&&app.State.A1>.001&&!app.State.Armed&&app.State.Playing==0,"private audible preview");
            app.CancelScene();
            await Wait(()=>!app.State.Preview&&app.ScenePrompt==null,"cancel clears banner and preview");
            window.ReadSceneBanner(null);
            Check(app.SceneForAudition(plan).Cues[0].Id==selected&&app.DrawState(plan.Id)==0,"rehearsal does not consume draw");
            app.ConfirmInputChannel(1,false,true);app.ApplySettings();
            Check(await app.ArmAsync(true),"enable synthetic output");await Wait(()=>app.State.Armed,"armed");
            var capture=app.CheckMix(ReviewTap.Mix,2);
            await Wait(()=>app.CheckSeconds>.15,"start simulated mix measurement");
            var release=app.PressScene(plan.Id);
            Check(app.ScenePrompt=="Save"&&app.RunningScene.Cues[0].Id==selected,"live matches rehearsal");
            await Wait(()=>app.IsPlaying(markers.Single(p=>p.Id==selected)),"chosen pad actually playing");
            await Wait(()=>app.ScenePrompt==null&&app.HasScene(plan.Id),"prompt expires before scene end");
            var take=await capture;
            try{
                var levels=frequencies.Select(hz=>Strength(take.Mix.Samples,hz)).ToArray();
                Console.WriteLine("right-plane marker strengths "+String.Join(", ",levels.Select(x=>x.ToString("F6",System.Globalization.CultureInfo.InvariantCulture))));
                Check(levels.Select((x,i)=>ids[i]==selected?x>.02:x<.001).All(x=>x),
                    "processed mix contains the chosen frequency only");
            }finally{take.Clear();}
            release(true);
            int firstSeed=app.DrawState(plan.Id);
            Check(firstSeed!=0&&app.SceneForAudition(plan).Cues[0].Id!=selected,"next live draw avoids previous pick");
            var future=plan.Copy();future.Cues.ForEach(x=>x.At=400);
            app.StartScene(future,false);app.CancelScene();
            Check(app.ScenePrompt==null&&app.DrawState(plan.Id)==firstSeed,"canceled future cues consume nothing");
            app.StartScene(future,false);app.LateFixture();
            Check(app.RunningScene==null&&app.ScenePrompt==null&&app.DrawState(plan.Id)==firstSeed,"late cue aborts before draw or display");
            var older=new Scene{Name="Older",Hold=true,Duration=6000};
            older.Cues.Add(new SceneCue{Kind="Prompt",Prompt="Older",ShowMs=4000});
            var newer=new Scene{Name="Newer",Hold=true,Duration=6000};
            newer.Cues.Add(new SceneCue{Kind="Prompt",Prompt="Second",ShowMs=1000});
            newer.Cues.Add(new SceneCue{Kind="Prompt",Prompt="Newest",ShowMs=320});
            Check(app.SaveScene(older)&&app.SaveScene(newer),"prompt-only scenes valid");
            var popOld=app.PressScene(older.Id);var popNew=app.PressScene(newer.Id);
            Check(app.ScenePrompt=="Newest","newer hold and last simultaneous prompt win");
            app.Voice(0);Check(app.ScenePrompt=="Newest","Clean keeps visual timing");
            await Wait(()=>app.ScenePrompt=="Older","expired prompt reveals earlier hold");
            popNew(true);popNew=app.PressScene(newer.Id);popOld(true);
            Check(app.ScenePrompt=="Newest","out-of-order release preserves newer prompt");
            app.Stop();
            Check(app.ScenePrompt==null&&app.RunningScene==null,"Stop clears prompts synchronously");
            app.PressScene(older.Id);app.Mute(true);
            await Wait(()=>app.State.Muted&&app.ScenePrompt==null&&app.RunningScene==null,"mute invalidates every prompt");
            popNew(true);Check(app.ScenePrompt==null,"stale button up stays silent");
            app.Shutdown();app=new Controller();app.Initialize(root,true);
            var loaded=app.Settings.Scenes.Single(x=>x.Id==plan.Id);
            Check(loaded.Cues[0].Choices.SequenceEqual(ids)&&loaded.Cues[1].Prompt=="Save"&&loaded.PickSeed==plan.PickSeed&&
                app.ScenePrompt==null&&app.DrawState(plan.Id)==0&&app.SceneForAudition(loaded).Cues[0].Id==selected,
                "reopen restores choices, prompt and seed without a running scene or live history");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<T> SceneTree<T>(DependencyObject root) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is T)yield return (T)child;
                foreach(var c in SceneTree<T>(child))yield return c;
            }
        }
        void ActionFrame(){
            chrome.Measure(new Size(1000,720));chrome.Arrange(new Rect(0,0,1000,720));
            chrome.UpdateLayout();Layout();UpdateStatus(false);panelTick?.Invoke();
        }
        void ActionPicture(string name){
            ActionFrame();
            var bmp=new RenderTargetBitmap(1000,720,96,96,PixelFormats.Pbgra32);
            bmp.Render(chrome);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png")))png.Save(f);
        }
        internal void ActionEditor(Scene plan){
            Width=1000;Height=720;Layout();RefreshBoard(true);
            Func<string,Button> button=k=>SceneTree<Button>(openPanel).FirstOrDefault(b=>AutomationProperties.GetName(b).StartsWith(k,StringComparison.Ordinal));
            Action<string> press=k=>{
                var b=button(k);if(b==null||!b.IsEnabled)throw new Exception("Missing "+k);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ActionFrame();
            };
            foreach(string language in new[]{"en","de","fr","es"}){
                Loc.Select(this,language);
                var draft=plan.Copy();OpenSequence(draft);ActionFrame();
                string edit=Loc.Text("Edit cue")+" · ";
                press(edit+Loc.Text("Pick one"));
                ActionPicture("pick-"+language);
                SceneActionTests.Check(button(Loc.Text("Add a choice"))!=null&&
                    (language=="en"||Loc.Text("Pick one")!="Pick one"),"localized choice editor in "+language);
                press(Loc.Text("Remove choice"));press(Loc.Text("Update cue"));
                SceneActionTests.Check(draft.Cues[0].Choices.Length==2&&plan.Cues[0].Choices.Length==3,"edit choices without changing saved pool in "+language);
                press(edit+Loc.Text("Show prompt"));
                var field=SceneTree<TextBox>(openPanel).Single(t=>AutomationProperties.GetName(t)==Loc.Text("Prompt text"));
                field.Text="Speak now";
                press(Loc.Text("Update cue"));
                SceneActionTests.Check(draft.Cues[1].Prompt=="Speak now"&&plan.Cues[1].Prompt=="Save"&&
                    (language=="en"||Loc.Text("Show prompt")!="Show prompt"),"localized prompt editor in "+language);
                press(edit+Loc.Text("Show prompt"));ActionPicture("prompt-"+language);
                ClosePanel();
            }
        }
        internal void ReadSceneBanner(string expected){
            ActionFrame();
            var banner=chrome.Children.OfType<Border>().Single(x=>!x.IsHitTestVisible&&x.Child is TextBlock);
            var text=(TextBlock)banner.Child;
            SceneActionTests.Check(expected==null?banner.Visibility==Visibility.Collapsed:
                banner.Visibility==Visibility.Visible&&text.Text==expected&&text.ActualWidth>0,
                expected==null?"old banner removed":"visible user prompt preserved literally in Spanish");
            if(expected!=null)ActionPicture("banner");
        }
    }
}
