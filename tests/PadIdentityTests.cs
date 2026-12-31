using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    // Use real SQLite transactions, a generated WAV and an in-memory capture.
    // The test never starts audio, connects a route or registers global keys.
    public partial class Controller
    {
        internal Storage IdentityDb=>db;
        internal void IdentityRecording(){
            CaptureReview=new CaptureTake(Enumerable.Repeat(.125f,19200).ToArray(),"Private take",Boards[0]);
        }
    }

    internal static class PadIdentityTests
    {
        static readonly string home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
        static readonly List<string> messages=new List<string>();
        static Controller app;
        static int result=1;
        [STAThread] public static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static void Check(bool success,string label){
            if(!success)throw new InvalidOperationException("FAIL "+label+" / "+String.Join(" · ",messages));
            Console.WriteLine("PASS "+label);
        }
        static void Open(string path){
            app?.Shutdown();messages.Clear();
            app=new Controller();app.Notify+=messages.Add;
            app.Initialize(path,true);
        }
        static void Sql(string sql){
            typeof(Storage).GetMethod("Sql",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(app.IdentityDb,new object[]{sql,Array.Empty<string>()});
        }
        static string Counter=>app.IdentityDb.Read("nextPadId");
        static int Last=>app.Pads.Max(p=>p.Id);
        static void Legacy(string path,Settings settings,string counter=null,int id=1,string order=null){
            app?.Shutdown();
            var pad=new Media(path).Store(Enumerable.Repeat(.0625f,1920).ToArray(),"First","Favorites","");
            pad.Id=id;
            using(var db=new Storage(Path.Combine(path,"Relay.db")))db.Tx(()=>{
                db.Set("release","0.8.5");db.Set("seed","1");
                if(counter!=null)db.Set("nextPadId",counter);
                if(order!=null)db.Set("order",order);
                db.Put(pad);db.Set("settings",Wire.Json(settings));
            });
        }
        static void Migration(string label,Action<Settings> setup,string order=null){
            string path=Path.Combine(home,label);
            var settings=new Settings();
            setup(settings);
            Legacy(path,settings,null,1,order);
            Open(path);
            if(Counter!="91")throw new Exception("Missing reference from "+label);
            // Remove all remaining references before the next save. A startup-only
            // maximum would now allow a stale ID to be handed to the next pad.
            var s=app.Settings;
            s.ReadyPads.Clear();s.Scenes.Clear();s.Setlists.Clear();s.ControlMap.Clear();s.Gestures.Clear();
            Open(path);
            app.Duplicate(app.Pads[0]);
            Check(Last==91&&Counter=="92","upgrade reserves missing "+label);
        }
        static async Task Import(string path){
            messages.Clear();
            app.Import(new[]{path});
            var timer=Stopwatch.StartNew();
            while(app.State.Busy&&timer.ElapsedMilliseconds<20000)await Task.Delay(10);
            if(app.State.Busy)throw new TimeoutException("Import timed out");
        }
        static async Task Run(){
            var path=Path.Combine(home,"standard");
            Open(path);
            Check(app.Pads.Count==8&&Last==8&&Counter=="9","factory sounds reserve their own identities");
            var old=app.Pads.Single(x=>x.Id==8);
            var scene=new Scene{Id=1,Name="Radio",Hold=true,ReleasePadId=8,Cues={new SceneCue{Id=8}}};
            if(app.SceneIssue(scene)!=null)throw new Exception("Invalid fixture scene");
            app.Settings.Scenes.Add(scene);
            app.Settings.ControlMap["button"]="pad/8";
            app.Delete(old);
            Open(path);
            app.IdentityRecording();
            Check(await app.SaveCaptureReview(app.CaptureReview)&&Last==9&&app.Pads.Last().Name=="Private take",
                "cold restart assigns a fresh ID to a saved recording");
            Check(app.SceneIssue(app.Settings.Scenes.Single())!=null&&app.Pads.All(p=>p.Id!=8)&&
                app.Settings.ControlMap["button"]=="pad/8","obsolete scene, release and controller targets stay missing");
            var take=app.Pads.Last();
            app.Delete(take);app.Undo();
            Check(app.Pads.Contains(take)&&Counter=="10","undo deletion recovers the original identity");
            app.Undo();
            Check(!app.Pads.Contains(take)&&Counter=="10","undo creation never rewinds the counter");
            Open(path);
            var first=app.Pads[0];
            app.Duplicate(first);
            Check(Last==10&&Counter=="11","retired IDs without bindings survive restart");
            app.Bulk(null,new List<int>{10,7});
            Open(path);
            Check(Counter=="11"&&Last==6,"bulk deletion retires high IDs");
            var before=app.Pads.Count;
            var audio=Path.Combine(home,"new.wav");
            new Media(path).Export(app.Pads[0],audio);
            Sql("PRAGMA query_only=ON");
            try{await Import(audio);}finally{Sql("PRAGMA query_only=OFF");}
            Check(app.Pads.Count==before&&Counter=="11"&&messages.Any(m=>m.Contains("Library unchanged"))&&
                !messages.Any(m=>m.Contains(" added")),"rejected import does not report phantom additions");
            Check(app.LastImport!=null&&app.LastImport.Added==0&&app.LastImport.Issues.Length==1&&
                app.LastImport.Issues[0].Path==audio,"failed write leaves the file available to retry");
            // Refuse the order after pads and counter were both written.
            Sql("CREATE TEMP TRIGGER reject_order BEFORE INSERT ON meta WHEN new.k='order' BEGIN SELECT RAISE(ABORT,'reject order'); END");
            try{app.Duplicate(app.Pads[0]);}finally{Sql("DROP TRIGGER reject_order");}
            Check(app.Pads.Count==before&&Last==6&&Counter=="11"&&messages.Any(m=>m.Contains("reject order")),
                "failed order write rolls back both rows and sequence");
            await Import(audio);
            Check(app.Pads.Count==before+1&&Last==11&&Counter=="12"&&messages.Any(m=>m.StartsWith("1 added")),
                "retry commits one import and advances exactly once");
            var pack=Path.Combine(home,"new.relaypack");
            app.WritePack(pack,"Extra",new List<Pad>{app.Pads[0]});
            app.ReviewPack=(name,rows)=>true;
            var media=new Media(path);
            var shared=app.Pads[0];
            var unique=media.Store(Enumerable.Repeat(.123456f,2048).ToArray(),"Guest","Extra","");
            unique.Id=27;
            var incoming=Path.Combine(home,"incoming.relaypack");
            app.WritePack(incoming,"Extra",new List<Pad>{unique,shared});
            File.Delete(unique.File); // Only the generated source for this fixture.
            var beforeFiles=media.ListAssets();
            Sql("PRAGMA query_only=ON");
            try{
                Check(!await app.ReviewImport(incoming)&&Counter=="12"&&app.Pads.All(p=>p.Id!=12),
                    "failed reviewed pack leaves row and next ID intact");
                Check(beforeFiles.SetEquals(media.ListAssets())&&Media.Digest(shared.File)==shared.Hash,
                    "failed reviewed pack removes only its own new audio");
                var generated=new Media(Path.Combine(home,"incoming-audio"));
                var voice=generated.Store(Enumerable.Repeat(.153f,4096).ToArray(),"New","Extra","");
                var wav=Path.Combine(home,"novel.wav");
                generated.Export(voice,wav);
                await Import(wav);
                Check(beforeFiles.SetEquals(media.ListAssets())&&Counter=="12"&&messages.Any(m=>m.Contains("Library unchanged")),
                    "failed individual import leaves no new media");
            }finally{Sql("PRAGMA query_only=OFF");}
            Open(path);
            Check(beforeFiles.SetEquals(media.ListAssets())&&Counter=="12","restart after failure preserves original assets and ID");
            app.ReviewPack=(name,rows)=>true;
            Check(await app.ReviewImport(pack)&&Last==12&&Counter=="13","pack import gets fresh local IDs");
            app.DeleteBoard("Extra");
            Open(path);
            Check(Last==11&&Counter=="13","deleting an entire board preserves high water");
            var drop=Directory.CreateDirectory(Path.Combine(home,"incoming")).FullName;
            new Media(path).Export(app.Pads[1],Path.Combine(drop,"watch.wav"));
            if(!app.Watch(drop,app.Boards[0],false))throw new Exception("Could not register generated folder");
            Sql("PRAGMA query_only=ON");
            try{Check(await app.ScanFolders()==0&&Counter=="13"&&app.IdentityDb.WatchHistory().Count==0,
                "failed scan does not advance history or IDs");}
            finally{Sql("PRAGMA query_only=OFF");}
            Check(await app.ScanFolders()==1&&Last==13&&Counter=="14"&&app.IdentityDb.WatchHistory().Count==1,
                "watch retry commits history and ID together");
            Open(path);
            Check(Last==13&&Counter=="14"&&app.Pads.All(p=>p.Id!=8&&p.Id!=9&&p.Id!=10&&p.Id!=12),
                "recording, undo, pack and watcher history survive reopen");
            // The import replaces a missing file belonging only to an undo entry.
            // A rejected transaction must still leave that older sound usable.
            var undoPath=Path.Combine(home,"undo-asset");
            Open(undoPath);
            var prior=app.Pads[0];
            app.WritePack(pack,"Recover",new List<Pad>{prior});
            app.Delete(prior);File.Delete(prior.File);
            app.ReviewPack=(name,rows)=>true;
            Sql("PRAGMA query_only=ON");
            try{Check(!await app.ReviewImport(pack)&&File.Exists(prior.File),"rejected import preserves audio needed by undo");}
            finally{Sql("PRAGMA query_only=OFF");}
            app.Undo();
            Check(app.Pads.Contains(prior)&&Media.Digest(prior.File)==prior.Hash,"undo restores playable prior sound");
            foreach(string kind in new[]{"Play","Ramp","Stop","Pick"}){
                Migration("scene "+kind,s=>s.Scenes.Add(new Scene{Id=1,Cues={new SceneCue{
                    Kind=kind,Id=kind=="Pick"?0:90,Choices=kind=="Pick"?new[]{1,90}:null}}}));
            }
            Migration("release",s=>s.Scenes.Add(new Scene{Id=1,Hold=true,ReleasePadId=90,Cues={new SceneCue{Id=1}}}));
            Migration("setlist",s=>s.Setlists.Add(new Setlist{Tracks={new SetTrack{Pad=90}}}));
            Migration("alternate",s=>s.Setlists.Add(new Setlist{Tracks={new SetTrack{Pad=1,Alternates={90}}}}));
            Migration("ready item",s=>s.ReadyPads.Add(90));
            Migration("order",s=>{},"[1,90]");
            foreach(string key in new[]{"pad","preview"})Migration("controller "+key,s=>s.ControlMap["button"]=key+"/90");
            foreach(string action in new[]{"Preview pad","Play pad"})
                Migration("gesture "+action,s=>s.Gestures.Add(new Gesture{Target=action,Id=90,Key="F8"}));
            var other=new Settings{ControlMap={{"MIDI","voice/7"},{"gamepad","scene/70"},{"invalid","pad/2147483647"}}};
            other.Scenes.Add(new Scene{Id=70,Cues={new SceneCue{Kind="Voice",Id=25}}});
            string legacy=Path.Combine(home,"sparse");
            Legacy(legacy,other,"3",18);Open(legacy);
            Check(Counter=="19","stale low counter is raised by real rows, unrelated and impossible targets ignored");
            foreach(string invalid in new[]{"0","-5","1e5","bad","999999998","2147483648"}){
                var broken=Path.Combine(home,"bad-"+invalid);
                Legacy(broken,new Settings(),invalid);Open(broken);
                app.Duplicate(app.Pads[0]);
                Check(app.Pads.Count==1&&Counter==invalid&&messages.Any(s=>s.Contains("Invalid pad counter")),
                    "damaged counter refuses allocation and leaves pads readable · "+invalid);
            }
            string limit=Path.Combine(home,"limit");
            Legacy(limit,new Settings(),"999999996");Open(limit);
            app.Duplicate(app.Pads[0]);Open(limit);app.Duplicate(app.Pads[0]);
            Check(Last==999999996&&app.Pads.Count==2&&Counter=="999999997"&&messages.Any(m=>m.Contains("no more pad identifiers")),
                "private preview IDs remain reserved at exhaustion");
            foreach(int id in new[]{0,-1,999999997,int.MaxValue}){
                var broken=Path.Combine(home,"row-"+id);
                Legacy(broken,new Settings(),null,id);
                bool rejected=false;
                try{Open(broken);}catch(InvalidDataException){rejected=true;}
                Check(rejected,"invalid persisted row ID refused · "+id);
            }
        }
    }
}
