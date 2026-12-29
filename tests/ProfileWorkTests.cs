// Generated audio, fake driver and in-memory foreground transitions only.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {
        internal async Task<Action> HoldLoader(){
            await loading.WaitAsync();
            loaded.Clear();
            return ()=>loading.Release();
        }
        internal bool Loaded(int id)=>loaded.ContainsKey(id);
    }
    internal static class ProfileWorkTests
    {
        static Controller app;
        static int result=1;
        static string home;
        static void Check(bool ok,string label){
            if(!ok)throw new Exception("FAIL "+label);
            Console.WriteLine("PASS "+label);
        }
        static async Task Until(Func<bool> done,string name){
            for(int i=0;i<500&&!done();i++)await Task.Delay(20);
            Check(done(),name);
        }
        static async Task Cancelled(Task task,string label){
            if(await Task.WhenAny(task,Task.Delay(3000))!=task)throw new Exception("Timeout "+label);
            try{await task;}catch(OperationCanceledException){Check(true,label);return;}
            throw new Exception("Completed unexpectedly "+label);
        }
        [STAThread] public static int Main(string[] args){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"trial-"+Guid.NewGuid().ToString("N"));
            string root=Path.Combine(home,"Profile");
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{
                    app=new Controller();app.Initialize(root,true);
                    await Exercise(args.Contains("--require-speech"));result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static async Task Cache(){
            using(var db=new Storage(Path.Combine(home,"legacy.db"))){
                var first=app.Pads.First().Clone();first.Peaks=new float[0];
                db.Tx(()=>{for(int i=1;i<=480;i++){first.Id=i;db.Put(first);}});
                var pads=db.Load();
                db.EnablePadView();db.PausePadView(true);
                await Dispatcher.Yield(DispatcherPriority.SystemIdle);
                Check(db.Warming&&pads.Count==480,"cache yields to a profile before idle rebuild");
                var edit=pads[0];edit.Name="Edited during pause";db.Tx(()=>db.Put(edit));
                db.PausePadView(false);db.PausePadView(true);
                await Dispatcher.Yield(DispatcherPriority.SystemIdle);
                Check(db.Warming,"second pause survives a queued dispatcher slice");
                db.PausePadView(false);
                await Until(()=>!db.Warming,"resume idle slices");
                Check(db.Load().Single(x=>x.Id==edit.Id).Name==edit.Name&&db.CachedRows==480,
                    "no stale cache after a pause-time edit");
            }
        }
        static async Task Restart(){
            var work=app.Offline;
            var attempt=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var discarded=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            int runs=0;
            var task=Task.Run(()=>work.Speech(CancellationToken.None,()=>{
                if(++runs==1){
                    try{
                        attempt.SetResult(true);
                        work.AwaitSpeech(new TaskCompletionSource<bool>().Task,3000,CancellationToken.None,"Did not interrupt");
                    }finally{discarded.SetResult(true);}
                }
                return "whole utterance";
            }));
            await attempt.Task;
            app.MatchProfile("Game.exe");
            await Until(()=>discarded.Task.IsCompleted,"unfinished speech attempt discarded");
            Check(!task.IsCompleted&&runs==1,"no retry while paused");
            app.MatchProfile(null);
            Check(await task=="whole utterance"&&runs==2,"restart the incomplete attempt once");
        }
        static async Task Speech(bool required){
            var info=OfflineSpeech.Installed().FirstOrDefault(x=>x.Culture.Name=="en-US");
            if(info==null||app.SpeechVoices.Count==0){
                Check(!required,"optional Windows speech unavailable");return;
            }
            var none=CancellationToken.None;
            var phrase="The quick brown fox jumps over the lazy dog. Please call me tomorrow morning.";
            app.MatchProfile("game.exe");
            var speaking=app.RenderSpeech(phrase,"",0,none);
            await Task.Delay(150);
            Check(!speaking.IsCompleted,"queued Windows speech");
            app.MatchProfile(null);
            var dry=await speaking;
            var pad=new Media(app.Root).Store(dry.Samples,"Generated",app.Board,"");
            var dictation=app.Transcribe(pad,info.Id,none);
            await Task.Delay(100);
            app.MatchProfile("game.exe");
            await Task.Delay(300);
            Check(!dictation.IsCompleted,"dictation waits without publishing partial words");
            app.MatchProfile(null);
            var heard=await dictation;
            Check(heard.Text.Length>0&&pad.Transcript=="","Windows dictation finishes after resume without changing the source");
        }
        static async Task BoardChange(){
            var original=app.Board;
            app.SaveBoard("Second board");
            var loop=app.Pads.Last().Clone();
            loop.Board="Second board";
            app.Save(loop);
            string second=app.Board;
            app.Settings.AppBoards["Other.exe"]=second;
            var release=await app.HoldLoader();
            int stops=0;
            Action endHolds=()=>stops++;
            try{
                app.SetBoard(original); // first speculative request is pending
                for(int i=0;i<8;i++){
                    app.FollowProfile("Other.exe",endHolds);
                    app.FollowProfile("Game.exe",endHolds);
                }
                Check(app.Board==original&&stops==16&&app.Offline.Paused,"two mapped boards use the hotkey policy and cancel previous holds");
                app.Play(loop);
            }finally{release();}
            await Until(()=>app.State.Playing==1&&app.Loaded(loop.Id),"cold foreground trigger bypasses suspended work");
            await Task.Delay(200);
            Check(app.Pads.Where(x=>x.Board==original).All(x=>!app.Loaded(x.Id)),"no obsolete speculative loads after releasing the loader");
            app.FollowProfile(null,endHolds);
            await Until(()=>app.Loaded(app.Pads.First().Id),"preload current board on resume");
            app.Stop();
            await Until(()=>app.State.Playing==0,"stop cross-board loop");
        }
        static async Task Exercise(bool required){
            await Cache();
            foreach(string lang in new[]{"de","fr","es"}){
                Loc.Init(null,lang);
                Check(Loc.Text("Background work paused")!="Background work paused"&&Loc.Text("Background work")!="Background work",lang+" pause labels");
            }
            Loc.Init(null,"en");
            app.Settings.AppBoards["game.exe"]=app.Board;
            app.Settings.AppBoards["Other.exe"]=app.Board;
            app.Settings.Channel=1;
            app.Start();
            await Until(()=>app.State.Phase=="ready"&&app.State.Simulated,"dedicated fake driver");
            Check(await app.ConnectAsync()&&await app.ArmAsync(true),"arm simulated route");
            await Restart();
            await BoardChange();
            var loop=app.Pads.Last();
            Check(app.MatchProfile("GAME.EXE")==app.Board&&app.Offline.Paused,"case-insensitive profile on current board");
            var wav=Directory.CreateDirectory(Path.Combine(home,"WAV")).FullName;
            int initial=app.Pads.Count;
            app.ExportBatch(app.Pads.Take(2).ToList(),wav);
            app.Generate(Controller.Effects[1]);
            var match=app.FindSimilar(app.Pads.First(),null,CancellationToken.None);
            using(var source=new CancellationTokenSource()){
                var draft=app.RenderSpeech("Never save this.","",0,source.Token);
                var training=app.Offline.Ready(source.Token);
                var levels=app.MeasureLevels(app.Pads,null,source.Token);
                await Task.Delay(150);
                source.Cancel();
                await Cancelled(draft,"cancel a parked speech request without waiting for focus");
                await Cancelled(training,"closing the training panel cancels a queued start");
                await Cancelled(levels,"cancel parked loudness scan");
            }
            app.Play(loop);
            await Until(()=>app.State.Playing==1,"loop starts during pause");
            for(int i=0;i<1000;i++)app.MatchProfile(i%2==0?"game.exe":"other.exe");
            Check(app.State.Busy&&!Directory.EnumerateFileSystemEntries(wav).Any()&&!match.IsCompleted&&app.Pads.Count==initial,
                "1000 mapped focus switches keep export, generator and scan parked");
            Check(app.Search(loop.Name).Any(x=>x.Id==loop.Id),"foreground search still works");
            app.Stop();
            await Until(()=>app.State.Playing==0,"Stop while jobs wait");
            app.Mute(true);
            await Until(()=>app.State.Muted,"mute while jobs wait");
            app.Mute(false);
            await Until(()=>!app.State.Muted,"explicit unmute");
            app.SetProfilePause(false);
            await Until(()=>!app.State.Busy&&app.Pads.Count==initial+1&&match.IsCompleted,"opt out without leaving mapped app");
            Check((await match).Scanned==initial-1&&Directory.GetFiles(wav,"*.wav",SearchOption.AllDirectories).Length==2&&
                Directory.GetDirectories(wav).Length==1,"single publication of WAVs and search results");
            app.SetProfilePause(true);
            Check(app.Offline.Paused,"opt back in while focused");
            app.MatchProfile("not-linked.exe");
            Check(!app.Offline.Paused&&!app.ProfileActive,"unmapped app releases workers");
            await Speech(required);
            app.MatchProfile("GAME.EXE");
            var parked=app.AnalyseEdits(app.Pads.First(),CancellationToken.None);
            app.Generate(Controller.Effects[1]);
            // Exercise the stage between the database snapshot and first asset.
            var target=Path.Combine(home,"backup.zip");
            File.WriteAllText(target,"previous");
            var backup=app.BackupLibrary(target);
            await Until(()=>Directory.GetFiles(home,"*.tmp").Length==1,"backup parked after staging the database");
            app.Shutdown();
            Check(backup.IsCompleted&&Directory.GetFiles(home,"*.tmp").Length==0&&
                Directory.GetFiles(Path.Combine(app.Root,"Cache"),"*.db").Length==0&&File.ReadAllText(target)=="previous",
                "shutdown removes both private temporary files before pumping UI and keeps the previous backup");
            await Cancelled(backup,"interrupted backup reports cancellation");
            await Cancelled(parked,"shutdown wakes a paused worker without saving");
            await Until(()=>!app.State.Busy,"shutdown drains pending UI job");
        }
    }
}
