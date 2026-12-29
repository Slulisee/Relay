using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    internal static class SceneTests
    {
        static Controller app;
        static int result=1;
        static void Check(bool success,string label)
        {
            if(!success)throw new InvalidOperationException("FAIL "+label+" / "+app.State.Phase+" / "+app.State.Note);
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> done,string label,int ms=4000)
        {
            var clock=Stopwatch.StartNew();
            while(!done()&&clock.ElapsedMilliseconds<ms)await Task.Delay(20);
            Check(done(),label);
        }
        [STAThread] public static int Main()
        {
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static async Task Run()
        {
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"scene-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);
            app.Notify+=s=>Console.WriteLine("notice | "+s);
            var loop=app.Pads.Last();
            var scene=new Scene{Duration=2700,Hold=true,Name="Scene integration",Key="Ctrl+Alt+F8"};
            scene.Cues.Add(new SceneCue{Kind="Play",Id=loop.Id,At=0});
            scene.Cues.Add(new SceneCue{Kind="Voice",Id=3,At=0});
            scene.Cues.Add(new SceneCue{Kind="Restore",At=800});
            scene.Cues.Add(new SceneCue{Kind="Stop",Id=loop.Id,At=1600});
            Check(app.SaveScene(scene),"persist ordered cues");
            app.Start();
            await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"isolated simulated engine");
            Check(await app.ConnectAsync(),"connected simulated planes");
            app.LaunchScene(scene.Id);
            Check(app.RunningScene==null,"disarmed scenes blocked");
            app.LaunchScene(scene.Id,true);
            await Wait(()=>app.State.Preview&&app.State.A1>0&&app.State.Voice==0&&app.State.Playing==0,"private rehearsal skips voice and live send");
            app.Voice(0);await Task.Delay(100);
            Check(app.PrivateScene&&app.State.Preview&&!app.State.Armed&&app.State.Playing==0,"Clean keeps a disarmed rehearsal private and playing");
            app.StopPreview();
            await Wait(()=>app.RunningScene==null&&!app.State.Preview,"stop private sequence");
            app.Settings.Pronunciations["FX"]="effects";
            app.Settings.SpeechTemplates["Test"]=new SpeechTemplate{Text="Hello {name}",Rate=1};
            app.SaveSpeechOptions();
            if(app.SpeechVoices.Count>0)
            {
                var speech=await app.RenderSpeech("Hello. {pause:450} Relay FX.",app.SpeechVoices[0],1,CancellationToken.None);
                Check(speech.Samples.Length>48000&&speech.Samples.Max()>.01f,"installed Windows voice rendered audible stereo samples");
                await app.PreviewCaller(speech);
                await Wait(()=>app.State.Preview&&app.State.Playing==0&&!app.State.Armed,"speech private preview");
                app.StopPreview();
                await Wait(()=>!app.State.Preview,"stop speech preview");
                var speechPad=await app.SaveCaller(speech);
                Check(speechPad!=null&&speechPad.Transcript.EndsWith("Relay FX.")&&speechPad.Tags=="speech"&&File.Exists(speechPad.File),"speech pad and original transcript");
                using(var cancelled=new CancellationTokenSource())
                {
                    var longDraft=app.RenderSpeech(String.Concat(Enumerable.Repeat("Long text for cancellation. ",90)),app.SpeechVoices[0],-5,cancelled.Token);
                    cancelled.CancelAfter(10);
                    bool aborted=false;
                    try{await longDraft;}catch(OperationCanceledException){aborted=true;}
                    Check(aborted&&!app.State.Preview&&app.State.Playing==0,"cancelled speech never starts playback");
                }
            }
            else Console.WriteLine("SKIP installed speech voice unavailable");
            app.Settings.Channel=1;app.Settings.VoiceLock=true;app.ApplySettings();
            Check(await app.ArmAsync(true),"armed simulator with Voice lock");
            await Wait(()=>app.State.Armed,"live status");
            app.Voice(1);await Wait(()=>app.State.Voice==1,"baseline voice");
            app.LaunchScene(scene.Id);
            await Wait(()=>app.State.Voice==3&&app.IsPlaying(loop),"play and hold voice at time zero");
            await Wait(()=>app.State.Voice==1&&app.IsPlaying(loop),"restore baseline voice while loop continues");
            await Wait(()=>!app.IsPlaying(loop)&&app.RunningScene!=null,"stop a single scene-owned pad");
            await Wait(()=>app.RunningScene==null,"natural scene end");
            app.LaunchScene(scene.Id);await Wait(()=>app.IsPlaying(loop)&&app.State.Voice==3,"second scene run");
            app.ReleaseSceneKey(scene.Id);
            await Wait(()=>app.RunningScene==null&&!app.IsPlaying(loop)&&app.State.Voice==1,"held key release cancels pending cues");
            var layer=new Scene{Name="Layer B",Id=6543,Duration=5000,Hold=true};
            layer.Cues.Add(new SceneCue{Kind="Voice",Id=7,At=0});
            layer.Cues.Add(new SceneCue{Kind="Play",Id=app.Pads.First().Id,At=0});
            app.LaunchScene(scene.Id);
            await Wait(()=>app.IsPlaying(loop)&&app.State.Voice==3,"first held layer");
            app.StartScene(layer,false);
            await Wait(()=>app.State.Voice==7&&app.State.Playing==2,"two active held scenes");
            app.ReleaseSceneKey(scene.Id);
            await Wait(()=>app.HasScene(layer.Id)&&app.State.Voice==7&&!app.IsPlaying(loop),"older release preserves newer voice");
            app.ReleaseSceneKey(layer.Id);
            await Wait(()=>app.RunningScene==null&&app.State.Voice==1&&app.State.Playing==0,"layer cleanup restores baseline and stops both clips");
            // Exercise a future voice cue and a future sound with a linked
            // voice. Only the sound should run after an explicit Clean.
            var linked=app.Pads[1];
            var oldMode=linked.Mode;int oldVoice=linked.SceneVoice;
            linked.Mode="Loop";linked.SceneVoice=8;
            var keep=new Scene{Name="Keep the bed",Id=6544,Duration=5000,Hold=true};
            keep.Cues.Add(new SceneCue{Kind="Play",Id=loop.Id,At=0});
            keep.Cues.Add(new SceneCue{Kind="Voice",Id=3,At=0});
            keep.Cues.Add(new SceneCue{Kind="Voice",Id=6,At=450});
            keep.Cues.Add(new SceneCue{Kind="Play",Id=linked.Id,At=700});
            app.StartScene(keep,false);
            await Wait(()=>app.IsPlaying(loop)&&app.State.Voice==3,"voice and bed before Clean");
            app.Voice(0);
            await Wait(()=>app.State.Voice==0&&app.State.Playing==1&&app.HasScene(keep.Id),"Clean clears voice and keeps the held bed");
            await Wait(()=>app.State.Playing==2&&app.IsPlaying(linked),"future sound runs after Clean");
            await Task.Delay(100);
            Check(app.State.Voice==0&&app.IsPlaying(loop),"old scheduled and linked voice changes stay cancelled");
            app.Voice(2);await Wait(()=>app.State.Voice==2,"explicit fresh voice accepted during cleaned scene");
            app.ReleaseSceneKey(keep.Id);
            await Wait(()=>app.State.Playing==0&&app.State.Voice==2,"release still owns both sounds and preserves fresh voice");
            app.StartScene(keep,false);
            await Wait(()=>app.State.Playing==1&&app.State.Voice==3,"fresh run of same scene restores its voice cues");
            app.ReleaseSceneKey(keep.Id);
            await Wait(()=>app.State.Playing==0&&app.State.Voice==2,"fresh run releases normally");
            linked.Mode=oldMode;linked.SceneVoice=oldVoice;
            app.Voice(1);await Wait(()=>app.State.Voice==1,"baseline before panic");
            app.LaunchScene(scene.Id);app.Stop();
            await Task.Delay(900);
            Check(app.RunningScene==null&&!app.IsPlaying(loop)&&app.State.Voice==1,"panic during in-flight clip start");
            app.LaunchScene(scene.Id);await Wait(()=>app.IsPlaying(loop),"scene restarted");
            app.Mute(true);
            await Wait(()=>app.RunningScene==null&&!app.State.Armed&&!app.IsPlaying(loop)&&app.State.Muted,"mute cancels schedule");
            app.Shutdown();
            app=new Controller();app.Initialize(root,true);
            Check(app.Settings.Scenes.Single().Cues.Count==4&&app.Settings.Scenes[0].Key==scene.Key&&app.RunningScene==null,"restart restores data only");
            Check(app.Settings.SpeechTemplates["Test"].Text=="Hello {name}"&&app.Settings.Pronunciations["FX"]=="effects","template and pronunciation persist without field values");
        }
    }
}
