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
    internal static class SceneAuditionTests
    {
        static Controller app;
        static int result=1;
        internal static void Check(bool state,string text){
            if(!state)throw new InvalidOperationException(text+" · "+app?.State.Note);
            Console.WriteLine("PASS "+text);
        }
        internal static async Task Until(Func<bool> done,string reason,int limit=6000){
            var watch=Stopwatch.StartNew();
            while(!done()&&watch.ElapsedMilliseconds<limit)await Task.Delay(20);
            Check(done(),reason);
        }
        [STAThread] static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke((Action)(async()=>{
                try {await Test();result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static float Peak(float[] pcm,int from,int to){
            float max=0;for(int i=from*48;i<to*48;i++)max=Math.Max(max,Math.Abs(pcm[i]));
            return max;
        }
        static void Offline(Media media){
            var input=new float[PhraseAudio.Frames];
            var wave=new float[4800*2];
            for(int i=0;i<2400;i++)wave[2*i]=wave[2*i+1]=.0125f;
            var pad=media.Store(wave,"two halves","Test","fixture");pad.Id=4;pad.Mode="Loop";
            pad.GainDb=0;pad.Normalize=false;pad.FadeInMs=pad.FadeOutMs=0;pad.Start=.01;pad.End=.09;
            var config=new Settings{DuckDb=0};
            var s=new Scene{Name="Test",Hold=true,Duration=5000,ReleasePadId=4};
            s.Cues.Add(new SceneCue{At=51,Id=4});
            Func<Scene,int,float[]> render=(plan,ms)=>new SceneAudition(plan,ms,0,new[]{pad},config,media).Render(input,CancellationToken.None);
            var expected=render(s,710);
            // The 10–90 ms trim of the two halves leaves 40 ms on and
            // 40 ms off. Check every frame up to the held release.
            for(int i=0;i<710*48;i++){
                bool audible=i>=51*48&&(i-51*48)%(80*48)<40*48;
                if(audible?expected[i]<=.011f:expected[i]!=0)
                    throw new InvalidOperationException("Trimmed loop mismatch at frame "+i);
            }
            Check(true,"trimmed loop at odd time, exactly frame 2448 and 80 ms cycles");
            Check(Peak(expected,714,740)>.011&&Peak(expected,756,3000)==0,"held release changes loop to exactly one ending");
            var snapshot=new SceneAudition(s,710,0,new[]{pad},config,media);
            pad.LiveSend=0;config.LiveDb=-60;s.Cues.Clear();
            Check(expected.SequenceEqual(snapshot.Render(input,CancellationToken.None)),"snapshot survives edits");
            try{snapshot.Render(input,new CancellationToken(true));throw new Exception("cancelled render accepted");}
            catch(OperationCanceledException){Check(true,"prelaunch cancellation");}
            config.LiveDb=0;s.Cues.Add(new SceneCue{At=0,Id=4});
            Check(Peak(render(s,710),0,3000)==0,"zero live send stays absent");
            pad.LiveSend=1;s.Duration=300;
            Check(Peak(render(s,900),305,3000)==0,"timeout skips ending");
            s.Duration=3000;pad.CooldownMs=1500;
            Check(Peak(render(s,710),715,3000)==0,"cooldown suppresses closing sound");
            pad.CooldownMs=0;pad.Reverse=true;
            var reverse=render(s,710);
            Check(Peak(reverse,0,39)==0&&Peak(reverse,45,77)>.01,"reverse playback from the trimmed region without a cache file");
            Check(!Directory.EnumerateFiles(media.Work).Any(),"audition never writes a transformed pad");
            pad.Reverse=false;
            for(int i=0;i<input.Length;i++)input[i]=(float)(.018*Math.Sin(2*Math.PI*180*i/48000));
            s.Hold=false;s.ReleasePadId=0;s.Cues.Clear();
            s.Cues.Add(new SceneCue{At=600,Kind="Voice",Id=1});
            s.Cues.Add(new SceneCue{At=1400,Kind="Restore"});
            s.Cues.Add(new SceneCue{At=1800,Kind="Voice",Id=21});
            var rendered=render(s,0);
            Check(Peak(rendered,100,500)>.017&&Peak(rendered,1480,1710)>.017&&
                rendered.Skip(48000).Take(10000).Zip(input.Skip(48000),(a,b)=>Math.Abs(a-b)).Average()>.001&&
                Peak(rendered,2000,2600)>.0001,"Clean, Dispatch, restore, CPU timbre");
            s.Cues.Clear();
            for(int i=0;i<64;i++)s.Cues.Add(new SceneCue{At=0,Kind="Voice",Id=i%2});
            Check(Peak(render(s,0),100,600)>0,"bounded 64-cue plan");
        }
        static async Task Test(){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            Directory.CreateDirectory(root);
            await Task.Run(()=>Offline(new Media(Path.Combine(root,"offline"))));
            app=new Controller();app.Initialize(root,true);app.Start();
            await Until(()=>app.Fake&&app.State.Phase=="ready","isolated synthetic engine");
            Check(await app.ConnectAsync(),"disarmed attachment");
            app.ConfirmInputChannel(1,false,true);app.ApplySettings();
            await Task.Delay(300);
            var plan=new Scene{Name="Night dispatch",Hold=true,Duration=4800,ReleasePadId=app.Pads[6].Id};
            plan.Cues.Add(new SceneCue{At=0,Id=app.Pads[7].Id});
            plan.Cues.Add(new SceneCue{At=100,Id=1,Kind="Voice"});
            plan.Cues.Add(new SceneCue{At=160,Kind="Pick",Choices=new[]{app.Pads[2].Id,app.Pads[1].Id}});
            plan.Cues.Add(new SceneCue{At=160,Kind="Prompt",Prompt="Stand by",ShowMs=900});
            plan.Cues.Add(new SceneCue{At=3500,Kind="Restore"});
            Check(app.SaveScene(plan),"valid scene with a loop, random pick, temporary voice and prompt");
            var values=app.Pads.Select(p=>p.Uses).ToArray();
            int choice=app.SceneForAudition(plan).Cues[2].Id;
            Func<string[]> media=()=>Directory.GetFiles(root,"*",SearchOption.AllDirectories)
                .Where(x=>x.EndsWith(".f32")||x.EndsWith(".wav")).OrderBy(x=>x).ToArray();
            string[] before=media();
            var view=new MainWindow(app);
            view.AuditionLayout();
            var session=app.RecordPhrase(1);
            await Until(()=>app.PhraseReady,"3 s ephemeral take",9000);
            Check(!app.State.Preview&&app.State.A1==0,"no automatic playback");
            Check((await app.HearScene(int.MaxValue,1000,false))!="","missing scene rejected");
            var abort=app.HearScene(plan.Id,1250,true);
            Check(app.PreparingSceneMix,"busy while rendering");
            await app.StopPhrase();await abort;
            await Task.Delay(200);
            Check(app.PhraseReady&&!app.State.Preview&&!app.PhrasePlaying,"stop cancels render without discarding dry phrase");
            view.AuditionClick();
            await Until(()=>app.State.Preview&&app.State.A1>.0001,"button audition reaches simulated monitor");
            int snapshots=0;
            for(int i=0;i<31;i++){
                await Task.Delay(85);
                if(app.State.Preview)snapshots++;
                if(app.State.Armed||app.State.Playing!=0||app.State.Voice!=0||app.RunningScene!=null||
                   app.ScenePrompt!=null||Math.Abs(app.State.Left-app.State.B1)>.00001)
                    throw new Exception($"Private mix touched live state at {i}: armed={app.State.Armed}, playing={app.State.Playing}, "+
                        $"voice={app.State.Voice}, scene={app.RunningScene!=null}, prompt={app.ScenePrompt!=null}, "+
                        $"left={app.State.Left:R}, B1={app.State.B1:R}, A1={app.State.A1:R}");
            }
            Check(snapshots>24,"private across speech, loop and ending with raw B1 unchanged");
            await Until(()=>!app.PhrasePlaying&&!app.State.Preview,"natural finish");
            Check(!await app.ArmAsync(true),"cannot arm with active take");
            Check(values.SequenceEqual(app.Pads.Select(p=>p.Uses))&&choice==app.SceneForAudition(plan).Cues[2].Id,"no saved use count or draw advance");
            Check(await app.HearScene(plan.Id,1111,true)=="","selected starting voice");
            await Until(()=>app.State.Preview,"second audition");
            await app.StopPhrase();await Until(()=>!app.State.Preview&&!app.PhrasePlaying,"early stop");
            var closing=app.HearScene(plan.Id,2200,false);view.EndAudition();await closing;await session;
            await Task.Delay(300);
            Check(!app.CheckingMix&&!app.InPhrase&&!app.State.Preview&&app.State.A1==0,"close during render discards take and blocks late playback");
            var muted=app.RecordPhrase(1);
            await Until(()=>app.PhraseReady,"new temporary session",9000);
            var pending=app.HearScene(plan.Id,1500,false);app.Mute(true);await pending;await muted;
            await Until(()=>!app.InPhrase&&app.State.Muted&&!app.State.Preview,"mute cancels both render and take");
            Check(media().SequenceEqual(before),"no new audio or recording file");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<Button> AuditionButtons(DependencyObject root){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is Button b)yield return b;
                foreach(var sub in AuditionButtons(child))yield return sub;
            }
        }
        void AuditionFrame(){
            chrome.Measure(new Size(Width,Height));chrome.Arrange(new Rect(0,0,Width,Height));chrome.UpdateLayout();
            Layout();UpdateStatus(false);panelTick?.Invoke();chrome.UpdateLayout();
        }
        Button AuditionButton()=>AuditionButtons(openPanel).Single(b=>AutomationProperties.GetName(b)==Loc.Text("Hear scene"));
        internal void AuditionLayout(){
            foreach(var language in new[]{"de","fr","es","en"}){
                Width=language=="en"?1140:700;Height=830;
                Layout();RefreshBoard(true);Loc.Select(this,language);OpenPhrase();AuditionFrame();
                var button=AuditionButton();
                SceneAuditionTests.Check(!button.IsEnabled&&button.Visibility==Visibility.Collapsed&&
                    (language=="en"||Loc.Text("Hear scene")!="Hear scene"),"localized audition disabled until recording in "+language);
                if(language!="en")ClosePanel();
            }
        }
        internal void AuditionClick(){
            AuditionFrame();
            var tab=AuditionButtons(openPanel).Single(x=>AutomationProperties.GetName(x)==Loc.Text("Scene mix"));
            tab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));AuditionFrame();
            var b=AuditionButton();SceneAuditionTests.Check(b.IsEnabled&&b.ActualWidth>120&&b.ActualHeight>=38,"scene mix enabled after take");
            var bmp=new RenderTargetBitmap((int)Width,(int)Height,96,96,PixelFormats.Pbgra32);
            bmp.Render(chrome);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"scene-mix.png")))png.Save(f);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        internal void EndAudition(){ClosePanel();}
    }
}
