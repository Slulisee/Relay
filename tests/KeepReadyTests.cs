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
        internal Task<string[]> CacheRequest(params object[] command){return loader.Send(command);}
        internal bool PinIdle=>preloading==null;
        internal bool RetryPending=>retryReady;
        internal async Task SimulateLostPinReply(Pad p){
            // Simulate cancellation after the pipe wrote the request but
            // before the desktop accepted the acknowledgement.
            Settings.ReadyPads.Add(p.Id);
            pinRequests.Add(p.Id);
            string[] reply=await loader.Send("PIN",p.Id);
            if(I(reply[1])<=0||ReadyBytes(p.Id)!=0)throw new Exception("No unacknowledged reservation");
        }
        internal Task BlockPin()=>loading.WaitAsync();
        internal void UnblockPin(){loading.Release();}
        internal Pad LongReadyClip(){
            var samples=new float[48000*2*10];
            for(int i=0;i<samples.Length;i++)samples[i]=.03125f;
            var pad=media.Store(samples,"Long marker",Boards[0],"");
            pad.Start=9.95;pad.DuckUnderSpeech=false;
            Append(new List<Pad>{pad},Boards[0]);
            return pad;
        }
    }

    internal static class KeepReadyTests
    {
        static Controller app;
        static int result=1;
        internal static void Check(bool success,string label){
            if(!success)throw new InvalidOperationException("FAIL "+label+" / "+app.State.Phase+" / "+app.State.Note);
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            var watch=Stopwatch.StartNew();
            while(!ready()&&watch.ElapsedMilliseconds<8000)await Task.Delay(15);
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
        static async Task Run(){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);
            app.Notify+=s=>Console.WriteLine("notice | "+s);
            var view=new MainWindow(app);
            var stars=app.Pads.Where(p=>p.Favorite).ToList();
            var first=stars.First();var p2=stars.Last();
            Check(stars.Count==2,"two starter favorites");
            view.ReadyLayout();
            Check(app.ReadyList().SequenceEqual(stars)&&app.ReadyBytes(first.Id)==0,"offline selection is local intent only");
            app.Start();
            await Wait(()=>app.State.Phase=="ready","isolated synthetic engine");
            Check(await app.ConnectAsync(),"simulated connection");
            await Wait(()=>app.PinIdle,"all initial loads settled");
            Check(app.ReadyBytes(first.Id)>0&&app.ReadyBytes(p2.Id)>0&&!app.State.Armed&&!app.State.Preview&&app.State.Playing==0,
                "resident favorites and no automatic playback");
            view.ReadyScreenshot();
            var picks=app.Pads.Take(5).ToArray();
            var plan=new Scene{Name="Radio dispatch",Id=35,Hold=true,ReleasePadId=picks[4].Id,Cues=new List<SceneCue>{
                new SceneCue{Id=picks[0].Id},new SceneCue{Kind="Voice",Id=1},
                new SceneCue{Kind="Pick",Choices=new[]{picks[1].Id,picks[2].Id,picks[3].Id}},
                new SceneCue{Kind="Stop",Id=picks[0].Id},new SceneCue{Id=picks[0].Id}}};
            int next=app.SceneForAudition(plan).Cues[2].Id;
            var expected=new SoundPlan(plan);
            var prior=app.ReadyList().ToArray();
            var review=app.CheckSounds(expected);
            Check(review.Lines.Count==5&&review.CanAdd&&review.Missing==0&&expected.Ids.SequenceEqual(picks.Select(x=>x.Id)),
                "all takes, repeated cue counted once, no voice ID or duplicate stop, release included");
            var list=new Setlist{Name="Review",Tracks=new List<SetTrack>{
                new SetTrack{Pad=picks[1].Id,Role="Bed"},new SetTrack{Pad=picks[2].Id,Alternates=new List<int>{picks[3].Id,picks[4].Id}},
                new SetTrack{Pad=picks[0].Id,Role="Outro"}}};
            Check(new SoundPlan(list).Ids.OrderBy(x=>x).SequenceEqual(expected.Ids.OrderBy(x=>x)),"setlist includes bed, alternates and ending");
            view.CheckSoundLayout(plan,list);
            Check(app.ReadyList().SequenceEqual(prior)&&app.SceneForAudition(plan).Cues[2].Id==next&&
                app.State.Playing==0&&!app.State.Armed&&!app.State.Preview&&app.RunningScene==null,"sound checks leave reservations, next draw and audio untouched");
            var broken=plan.Copy();broken.Cues.Add(new SceneCue{Kind="Stop",Id=999});
            Check(app.CheckSounds(new SoundPlan(broken)).Missing==1&&!app.AddSounds(new SoundPlan(broken)),"missing stop target blocks batch");
            broken.ReleasePadId=998;
            Check(app.CheckSounds(new SoundPlan(broken)).Missing==2&&!app.AddSounds(new SoundPlan(broken)),"missing ending cannot be reserved");
            var sizes=new Pad{Duration=9,Start=8.95};
            Check(SoundReview.Estimate(sizes,48000)==19200&&SoundReview.Estimate(sizes,96000)==38400&&
                SoundReview.Estimate(sizes,44100)==17640,"trimmed stream tail forecasts at all three rates");
            sizes.Start=3;sizes.Speed=2;
            Check(SoundReview.Estimate(sizes,48000)==1152000,"speed edit forecast uses prepared length");
            app.ProfileActive=true;await Wait(()=>app.PinIdle,"pause before sound check");
            Check(app.AddSounds(expected),"save plan while paused");
            await Wait(()=>app.PinIdle,"pause retained");
            Check(app.CheckSounds(expected).Ready==review.Ready&&prior.All(x=>app.WantsReady(x.Id)),"no load or prior removal while paused");
            app.ProfileActive=false;await Wait(()=>app.PinIdle&&app.CheckSounds(expected).Ready==5,"all confirmed on resume");
            Check(review.Projected==app.ReadyList().Sum(x=>app.ReadyBytes(x.Id))&&!app.State.Armed&&!app.State.Preview&&
                app.State.Playing==0&&app.SceneForAudition(plan).Cues[2].Id==next,"predicted bytes match engine, preparation is silent");
            view.ConfirmedSounds(expected);
            app.SetReady(review.Additions,false);
            await Wait(()=>app.PinIdle&&app.ReadyList().SequenceEqual(prior),"remove only additions");
            string archive=Path.Combine(root,"rescue.relaypack");
            app.WritePack(archive,first.Board,new List<Pad>{first});
            File.Move(first.File,Path.Combine(root,"hidden-test-copy.f32"));
            var rescue=await app.InspectRecovery(archive,CancellationToken.None);
            await Wait(()=>app.PinIdle&&first.Missing&&app.ReadyBytes(first.Id)==0,"missing media loses its ready status");
            Check(await app.RestoreMissing(rescue,CancellationToken.None)==1,"one exact source restored");
            await Wait(()=>app.PinIdle&&!first.Missing&&app.ReadyBytes(first.Id)>0,"recovery prepares audio automatically");
            app.SetBoard("Recent");
            await Wait(()=>app.PinIdle,"board change settled");
            Check(app.ReadyBytes(first.Id)>0,"ready state survives changing boards");
            app.SetBoard(app.Boards[0]);
            await Wait(()=>app.PinIdle,"return to main board");
            var warm=app.Pads.Last();
            Check((await app.CacheRequest("CACHED",warm.Id))[1]=="1","speculative load exists");
            await app.CacheRequest("UNLOAD",warm.Id);
            Check(app.SetReady(new[]{warm},true),"request a now-evicted warm pad");
            await Wait(()=>app.PinIdle,"evicted pad reloaded");
            Check(app.ReadyBytes(warm.Id)>0&&(await app.CacheRequest("CACHED",warm.Id))[1]=="1","stale load hint repaired");
            var pending=app.Pads[3];
            await app.SimulateLostPinReply(pending);
            app.ProfileActive=true;
            await Wait(()=>app.PinIdle,"pause cleans up an unacknowledged reservation");
            Check((await app.CacheRequest("PINNED",pending.Id))[1]=="0","unconfirmed pin released during game pause");
            app.SetReady(new[]{pending},true);
            await Task.Delay(80);
            Check(app.ReadyBytes(pending.Id)==0&&app.ReadyBytes(first.Id)>0,"game pause skips new work and retains current pins");
            app.SetReady(new[]{first},false);
            await Wait(()=>app.PinIdle&&app.ReadyBytes(first.Id)==0,"unpin while paused");
            app.ProfileActive=false;
            await Wait(()=>app.PinIdle&&app.ReadyBytes(pending.Id)>0,"game pause ended");
            await app.BlockPin();
            try{
                app.SetReady(new[]{first},true);
                app.SetReady(new[]{first},false);
                app.SetReady(new[]{first},true);
                app.SetReady(new[]{first},false);
            }finally{app.UnblockPin();}
            await Wait(()=>app.PinIdle,"stale load cancellation");
            Check(!app.WantsReady(first.Id)&&app.ReadyBytes(first.Id)==0,"no pin leaked from a cancelled request");
            var pad=app.LongReadyClip();
            app.SetReady(new[]{pad},true);
            await Wait(()=>app.PinIdle&&app.ReadyBytes(pad.Id)==19200,"streamed 50 ms tail");
            var shifted=pad.Clone();shifted.Start=2;
            app.Save(shifted);
            await Wait(()=>app.PinIdle&&app.ReadyBytes(pad.Id)==96000,"edited head refreshed at 250 ms");
            app.ProfileActive=true;
            var reversed=app.Pads.Single(p=>p.Id==pad.Id).Clone();
            reversed.Start=9.9;reversed.Reverse=true;
            app.Save(reversed);
            await Wait(()=>app.PinIdle&&app.ReadyBytes(pad.Id)==0,"changed version is no longer advertised while paused");
            app.ProfileActive=false;
            await Wait(()=>app.PinIdle&&app.ReadyBytes(pad.Id)==38400,"baked edit prepared after resume");
            Check(await app.ArmAsync(true),"synthetic arm");
            await Wait(()=>app.State.Armed,"armed");
            app.Play(pending);
            await Wait(()=>app.State.Playing>0&&pending.Uses==1,"ready pad played once");
            app.Mute(true);
            await Wait(()=>app.State.Muted&&!app.State.Armed&&app.State.Playing==0,"mute stops playback");
            Check(app.ReadyBytes(pending.Id)>0&&app.ReadyBytes(pad.Id)>0,"mute preserved cache only");
            await app.BlockPin();
            try{
                app.SetReady(new[]{first},true);
                app.Mute(true);
            }finally{app.UnblockPin();}
            await Wait(()=>app.State.Muted&&app.PinIdle&&app.ReadyBytes(first.Id)>0,"repeated mute resumes pending preparation without unmuting");
            await app.BlockPin();
            try{
                app.SetReady(new[]{first},false);
                app.Mute(true);
            }finally{app.UnblockPin();}
            await Wait(()=>app.State.Muted&&app.PinIdle&&app.ReadyBytes(first.Id)==0,"repeated mute reconciles unpin");
            await Wait(()=>app.PinIdle&&!app.RetryPending,"repeat mute cleanup settled");
            Check((await app.CacheRequest("PINNED",first.Id))[1]=="0","repeated mute released native pin");
            app.Mute(false);
            await Wait(()=>!app.State.Muted&&app.PinIdle,"unmuted and idle");
            Check(!app.State.Armed&&app.State.Playing==0,"no implicit rearm");
            app.Disconnect();
            await Wait(()=>!app.State.Attached,"disconnected");
            Check(app.ReadyBytes(pending.Id)==0,"offline clears ready badge");
            Check(await app.ConnectAsync(),"reconnect");
            await Wait(()=>app.PinIdle&&app.ReadyBytes(pending.Id)>0&&!app.State.Armed,"reconnection prepares silently");
            app.Delete(reversed);
            await Wait(()=>app.PinIdle&&app.ReadyBytes(pad.Id)==0,"delete removes reservation");
            app.Undo();
            await Wait(()=>app.PinIdle&&app.ReadyBytes(pad.Id)==38400,"undo restores reservation");
            app.Delete(reversed);
            await Wait(()=>app.PinIdle,"settled after deletion");
            var wanted=app.ReadyList().Select(p=>p.Id).ToArray();
            app.Shutdown();
            app=new Controller();app.Initialize(root,true);
            Check(app.Settings.ReadyPads.SequenceEqual(wanted)&&app.ReadyBytes(pending.Id)==0,"restart retains IDs without claiming stale audio");
            var added=app.LongReadyClip();
            Check(!app.WantsReady(added.Id),"deleted pad ID cannot pin a future import");
            var tooMany=Enumerable.Range(5000,65).Select(i=>new Pad{Id=i}).ToList();
            app.Pads.AddRange(tooMany);
            var large=new Scene{Name="Maximum"};
            for(int j=0;j<64;j++)large.Cues.Add(new SceneCue{Kind="Pick",Choices=Enumerable.Range(5000+j*12,12).ToArray()});
            var big=new SoundPlan(large);
            Check(big.Ids.Length==768&&app.CheckSounds(big).Missing==703&&!app.AddSounds(big),"all 768 references audited");
            var many=new Setlist{Name="Many",Tracks=tooMany.Take(64).Select(p=>new SetTrack{Pad=p.Id}).ToList()};
            var full=new SoundPlan(many);
            Check(app.CheckSounds(full).Slots>64&&!app.AddSounds(full),"saved choices count toward total slots");
            foreach(var p in tooMany)p.Duration=8;
            many.Tracks.RemoveRange(22,many.Tracks.Count-22);full=new SoundPlan(many);
            Check(app.CheckSounds(full).Projected>64*1024*1024&&!app.AddSounds(full)&&app.Settings.ReadyPads.SequenceEqual(wanted),
                "over-budget plan leaves prior requests intact");
            Check(!app.SetReady(tooMany,true)&&app.Settings.ReadyPads.SequenceEqual(wanted),"oversized batch rejected atomically");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<Button> ReadyButtons(DependencyObject root){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is Button b)yield return b;
                foreach(var sub in ReadyButtons(child))yield return sub;
            }
        }
        void ReadyFrame(){
            chrome.Measure(new Size(Width,Height));chrome.Arrange(new Rect(0,0,Width,Height));chrome.UpdateLayout();
            Layout();UpdateStatus(false);UpdateTiles();panelTick?.Invoke();chrome.UpdateLayout();
        }
        Button ReadyButton(string key)=>ReadyButtons(openPanel).Single(x=>AutomationProperties.GetName(x)==Loc.Text(key));
        internal void ReadyLayout(){
            foreach(var language in new[]{"de","fr","es","en"}){
                Width=language=="en"?1140:700;Height=830;
                Layout();RefreshBoard(true);Loc.Select(this,language);OpenLibrary();ReadyFrame();
                ReadyButton("Ready list").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ReadyFrame();
                var button=ReadyButton("Add favorites");
                KeepReadyTests.Check(button.IsEnabled&&button.ActualWidth>120&&!ReadyButton("Prepare again").IsEnabled&&
                    (language=="en"||Loc.Text("Ready list")!="Ready list"),"ready list layout offscreen in "+language);
                if(language!="en")ClosePanel();
                else {
                    find.Text="doesnotexist9917";filtering.Stop();RefreshBoard(false);ReadyFrame();
                    KeepReadyTests.Check(!button.IsEnabled,"empty search disables add favorites");
                    find.Clear();filtering.Stop();RefreshBoard(false);ReadyFrame();
                    KeepReadyTests.Check(button.IsEnabled,"clearing search updates add favorites");
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ReadyFrame();
                }
            }
        }
        internal void CheckSoundLayout(Scene plan,Setlist list){
            S.Scenes.Add(plan);S.Setlists.Add(list);
            foreach(string lang in new[]{"de","fr","es","en"}){
                Width=lang=="en"?1140:700;Height=830;
                Loc.Select(this,lang);Layout();RefreshBoard(true);OpenScenes();ReadyFrame();
                ReadyButton("Check sounds").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ReadyFrame();
                KeepReadyTests.Check(ReadyButton("Keep ready").IsEnabled&&ReadyButton("Keep ready").ActualWidth>100&&
                    (lang=="en"||Loc.Text("Check sounds")!="Check sounds"),"sound check layout "+lang);
                ClosePanel();OpenSetlists();ReadyFrame();
                ReadyButton("Check sounds").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ReadyFrame();
                KeepReadyTests.Check(ReadyButton("Keep ready").IsEnabled,"setlist sound check "+lang);
                ClosePanel();
            }
            S.Scenes.Remove(plan);S.Setlists.Remove(list);
        }
        internal void ConfirmedSounds(SoundPlan plan){
            OpenSoundCheck(plan,OpenScenes);ReadyFrame();
            KeepReadyTests.Check(!ReadyButton("Prepare again").IsEnabled,"complete plans do not need retry");
            var bmp=new RenderTargetBitmap((int)Width,(int)Height,96,96,PixelFormats.Pbgra32);
            bmp.Render(chrome);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"check-sounds.png")))png.Save(f);
            ClosePanel();
        }
        internal void ReadyScreenshot(){
            OpenReady();ReadyFrame();
            KeepReadyTests.Check(ReadyButton("Prepare again").IsEnabled&&
                cells.Values.Count(c=>c.Key.Text.StartsWith("● "))==2,"two confirmed board markers");
            var bmp=new RenderTargetBitmap((int)Width,(int)Height,96,96,PixelFormats.Pbgra32);
            bmp.Render(chrome);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ready-list.png")))png.Save(f);
            ClosePanel();
        }
    }
}
