using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Collections.Generic;

namespace Relay
{
    internal static class StorageFaultTests
    {
        static Controller c;
        static int result=1;
        static void Check(bool ok,string s){
            if(!ok)throw new Exception("FAIL "+s);
            Console.WriteLine("PASS "+s);
        }
        [STAThread] public static int Main(string[] args){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}catch(Exception e){Console.Error.WriteLine(e);}
                finally{c?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static void Open(string root){
            c=new Controller();c.Notify+=s=>Console.WriteLine("notice | "+s);c.Initialize(root,true);
        }
        static List<string> Sql(Storage db,string statement){
            var sql=typeof(Storage).GetMethod("Sql",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            return (List<string>)sql.Invoke(db,new object[]{statement,new string[0]});
        }
        // Independent 0.8.6 checksum, including any final unaligned bytes.
        static uint LegacyStamp(byte[] blob){
            unchecked{
                uint a=101,b=73;int i=0,end=blob.Length-4;
                for(;i<=end-4;i+=4){a+=BitConverter.ToUInt32(blob,i);b+=a;}
                for(;i<end;i++){a+=blob[i];b+=a;}
                return a^(b<<15|b>>17);
            }
        }
        static byte[] Payload(Storage db,int id){
            string hex=Sql(db,"SELECT hex(payload) FROM pad_view_1 WHERE id="+id).Single();
            var bytes=new byte[hex.Length/2];
            for(int i=0;i<bytes.Length;i++)bytes[i]=Convert.ToByte(hex.Substring(i*2,2),16);
            return bytes;
        }
        static void Restamp(Storage db,int id,byte[] blob){
            BitConverter.GetBytes(LegacyStamp(blob)).CopyTo(blob,blob.Length-4);
            Sql(db,"UPDATE pad_view_1 SET payload=X'"+BitConverter.ToString(blob).Replace("-","")+"' WHERE id="+id);
        }
        static void CheckViewFormat(string home){
            string path=Path.Combine(home,"format.db");
            const string multilingual="é東京🎤العربية";
            int[] lengths={0,1,125,126,127,128,129,130,131,16383,16384,16385};
            var pads=new List<Pad>();
            using(var db=new Storage(path)){
                db.Load();db.EnablePadView();
                for(int i=0;i<lengths.Length;i++){
                    int n=lengths[i];
                    string end=n<2?"":multilingual;
                    string name=new string('x',n-Encoding.UTF8.GetByteCount(end))+end;
                    // Vary each flag independently and give each numeric field a distinct value.
                    pads.Add(new Pad{
                        Id=i+1,Name=name,Board="Stage 裏",Tags="grüße مرحبا",Source=@"C:\音\声.wav",
                        Hash=(i+1).ToString("x64"),Key="Alt+7",Group="吹替",Mode="Hold loop",Color="#8040FF",Transcript="e\u0301 한국어 🎧",
                        Duration=17.25,Start=.125,End=15.75,GainDb=-2.5,Pan=-.625,FadeInMs=16,FadeOutMs=48,
                        Speed=.875,Pitch=-3,CooldownMs=227,PeakDb=-1.25,Loudness=-21.5,
                        Favorite=i==0,Reverse=i==1,Normalize=i==2,Missing=i==3,LiveSend=.375,MonitorSend=1.5,
                        LoopCrossfadeMs=24,DuckUnderSpeech=i==4,VolumeLocked=i==5,Priority=2,ProtectPlayback=i==6,
                        OtherPads=1,MaxCopies=7,Uses=234,LastUsed=638700000000000123L,SceneVoice=9,Artwork=4,
                        Peaks=new float[]{0,.125f,.75f,.5f}
                    });
                }
                db.Tx(()=>{foreach(var p in pads)db.Put(p);});
                var blobs=pads.Select(p=>Payload(db,p.Id)).ToList();
                Check(blobs.Select(b=>(b.Length-4)%4).Distinct().Count()==4&&
                    blobs.All(b=>LegacyStamp(b)==BitConverter.ToUInt32(b,b.Length-4)),
                    "cache stamps match the 0.8.6 word and tail algorithm with zero through three trailing bytes");
            }
            using(var db=new Storage(path)){
                var loaded=db.Load().OrderBy(x=>x.Id).ToArray();
                Check(db.CachedRows==pads.Count&&loaded.Select(p=>Encoding.UTF8.GetByteCount(p.Name)).SequenceEqual(lengths)&&
                    loaded.Select(Wire.Json).SequenceEqual(pads.Select(Wire.Json)),
                    "cached multilingual labels across 127/128 and 16383/16384 UTF-8 bytes preserve all 29 mix fields and peaks");
            }
        }
        static void CheckBadLabels(string home){
            using(var db=new Storage(Path.Combine(home,"labels.db"))){
                db.Load();db.EnablePadView();
                var row=new Pad{Id=1,Name="Original",Hash=new string('b',64),Peaks=new float[]{.125f,.75f}};
                var other=row.Clone();other.Id=2;other.Name="Valid";
                db.Tx(()=>{db.Put(row);db.Put(other);});
                var original=Payload(db,1);
                void Damaged(string reason,params byte[] prefix){
                    // Offset four is the first BinaryWriter length (Name).
                    // Repair the stamp so the parser itself must reject the input.
                    var bad=(byte[])original.Clone();
                    prefix.CopyTo(bad,4);
                    Restamp(db,1,bad);
                    var rows=db.Load().OrderBy(x=>x.Id).ToArray();
                    Check(db.CachedRows==1&&rows.Length==2&&Wire.Json(rows[0])==Wire.Json(row)&&Wire.Json(rows[1])==Wire.Json(other),
                        reason+" falls back to one canonical record, preserving the neighboring cache hit");
                }
                Damaged("invalid UTF-8 in a stamped label",8,0xc0,0x80);
                Damaged("UTF-8 sequence cut by its byte count",8,65,66,67,68,69,70,71,0xe2);
                Damaged("length past the stamped payload",0xff,0xff,0x7f);
                Damaged("unterminated 7-bit length",0x80,0x80,0x80);
                db.EnablePadView();
                Check(db.Load().Count==2&&db.CachedRows==2,"the next cache fill repairs only the malformed entry");
            }
        }
        static void CheckBadDigests(string home){
            using(var db=new Storage(Path.Combine(home,"digests.db"))){
                db.Load();db.EnablePadView();
                db.Tx(()=>{
                    for(int i=1;i<=130;i++)db.Put(new Pad{Id=i,Hash=i.ToString("x64"),Peaks=new float[320]});
                });
                foreach(int id in new[]{130,1}){
                    var blob=Payload(db,id);
                    // The generated hashes are the only runs of 64 hex digits.
                    int hash=Encoding.ASCII.GetString(blob).IndexOf(id.ToString("x64"),StringComparison.Ordinal);
                    blob[hash]=(byte)'/';
                    Restamp(db,id,blob);
                    var rows=db.Load(true);
                    Check(db.CachedRows==129&&rows.Count==130&&rows.Single(p=>p.Id==id).Hash==id.ToString("x64"),
                        "an invalid stamped "+(id==1?"immediate":"deferred")+" media ID recovers from the original record");
                    db.EnablePadView();
                }
            }
        }
        static void CheckPadKeys(string home){
            using(var db=new Storage(Path.Combine(home,"keys.db"))){
                db.Load();db.EnablePadView();
                var first=new Pad{Id=1,Name="Valid",Hash=new string('a',64)};
                var last=first.Clone();last.Id=Storage.FirstPreviewId-1;
                db.Tx(()=>{db.Put(first);db.Put(last);});
                bool Intact(){
                    var ids=db.Load(true).Select(p=>p.Id).OrderBy(i=>i);
                    return ids.SequenceEqual(new[]{1,last.Id})&&db.HighestPadId==last.Id;
                }
                // Both 64-bit keys would truncate to the valid ID 1.
                foreach(string id in new[]{"4294967297","-4294967295"})
                    Sql(db,"INSERT INTO pad_view_1 SELECT "+id+",payload FROM pad_view_1 WHERE id=1");
                Check(Intact()&&db.CachedRows==2,"out-of-range cache keys cannot collide with a valid pad");
                Sql(db,"DELETE FROM pad_view_1 WHERE id=1");
                Check(Intact()&&db.CachedRows==1,"a 64-bit cache key cannot stand in for a missing valid entry");
                foreach(string id in new[]{"-4294967295","0","999999997","2147483648","4294967297","9223372036854775807"}){
                    Sql(db,"INSERT INTO pads SELECT "+id+",item FROM pads WHERE id=1");
                    bool rejected=false;
                    try{db.Load(true);}catch(InvalidDataException){rejected=true;}
                    Sql(db,"DELETE FROM pads WHERE id="+id);
                    Check(rejected&&Intact(),"canonical ID "+id+" is rejected before narrowing to an int");
                }
            }
        }
        static void CheckOptionalIndex(string home){
            string path=Path.Combine(home,"index.db");
            using(var db=new Storage(path)){
                db.Tx(()=>db.Put(new Pad{Id=5,Name="Sample",Hash=new string('c',64)}));
                Check(db.Load().Single().Id==5&&Sql(db,"PRAGMA index_info(relay_pad_ids)").Count==0,
                    "a fresh library loads before installing the optional index");
                db.EnablePadView();
                Check(Sql(db,"PRAGMA index_info(relay_pad_ids)").Count==1&&db.Load().Count==1,
                    "a successful open adds the optional ID index");
                Sql(db,"DROP INDEX relay_pad_ids");
                Sql(db,"PRAGMA query_only=ON");
                db.EnablePadView();
                Check(db.Load().Single().Name=="Sample"&&Sql(db,"PRAGMA index_info(relay_pad_ids)").Count==0,
                    "failure to create an optional index does not prevent reading a library");
                Sql(db,"PRAGMA query_only=OFF");
                Sql(db,"CREATE TABLE relay_pad_ids(note TEXT)");
                Sql(db,"INSERT INTO relay_pad_ids VALUES('preserve')");
            }
            using(var db=new Storage(path)){
                var row=db.Load().Single();
                db.EnablePadView();
                row.Name="Revised";
                db.Tx(()=>db.Put(row));
                Check(db.Load().Single().Name==row.Name&&db.CachedRows==1&&
                    Sql(db,"SELECT note FROM relay_pad_ids").Single()=="preserve",
                    "an index name collision preserves the existing table and allows cached edits");
                if(db.Fts){
                    Sql(db,"DELETE FROM terms WHERE rowid=5");
                    Check(db.Load().Single().Id==5&&db.Find("Revised")==null,
                        "partial full-text coverage still requests a complete search without the optional ID index");
                }
            }
        }
        static void CheckLibraryMemory(string home){
            var ids=new Storage.SearchIds();
            int[] yes={int.MinValue,-1,0,1,63,64,127,1023,32768,65535,65536,65599,int.MaxValue};
            foreach(int id in yes){ids.Add(id);ids.Add(id);}
            var expected=new HashSet<int>(yes);
            Check(ids.Count==expected.Count,"duplicate dense and sparse IDs do not inflate search capacity");
            Check(yes.All(ids.Contains)&&Enumerable.Range(-3,70000).All(i=>ids.Contains(i)==expected.Contains(i)),
                "dense search page and sparse fallback agree at word and page boundaries");
            string path=Path.Combine(home,"sharing.db");
            var a=new Pad{Id=1,Board="Stage",Hash=new string('a',64),Peaks=new float[320],Transcript="Unique 日本語"};
            a.Peaks[42]=.125f;
            var b=a.Clone();b.Id=2;b.Name="Other trim";b.Start=.05;
            var d=a.Clone();d.Id=3;d.Peaks=(float[])a.Peaks.Clone();d.Peaks[319]=.25f;
            var alt=a.Clone();alt.Id=4;alt.Peaks=new float[]{0,.25f};
            var large=a.Clone();large.Id=5;large.Peaks=new float[321];large.Peaks[320]=.875f;
            using(var db=new Storage(path)){
                db.Tx(()=>{foreach(var p in new[]{a,b,d,alt,large})db.Put(p);});
                var legacy=db.Load().OrderBy(x=>x.Id).ToArray();
                Check(legacy[0].Peaks==legacy[1].Peaks&&legacy[0].Peaks!=legacy[2].Peaks,
                    "uncached rows reuse only identical shapes");
                db.EnablePadView();
                var rows=db.Load().OrderBy(x=>x.Id).ToArray();
                Check(db.CachedRows==5&&rows[0].Peaks==rows[1].Peaks&&rows[0]!=rows[1]&&rows[1].Start==.05&&
                    object.ReferenceEquals(rows[0].Transcript,rows[1].Transcript)&&rows[2].Peaks[319]==.25f&&
                    rows[0].Peaks[319]==0&&rows[3].Peaks.Length==2&&rows[4].Peaks[320]==.875f,
                    "warm rows preserve trim, Unicode and distinct final bins or lengths under the same media id");
                Media.Analyse(rows[0],Enumerable.Repeat(.1f,640).ToArray());
                Check(rows[1].Peaks[42]==.125f&&rows[0].Peaks[42]==1,
                    "new analysis detaches the waveform without changing another pad");
                db.Tx(()=>db.Put(rows[0]));
                var again=db.Load().OrderBy(x=>x.Id).ToArray();
                Check(again[0].Peaks[42]==1&&again[1].Peaks[42]==.125f&&again[2].Peaks[319]==.25f,
                    "re-opening after a single edit preserves other shapes");
            }
        }
        static void CheckDeferredShapes(string home){
            var initial=Wire.Read<Pad>("{\"Name\":\"Legacy\"}");
            Check(initial.FadeInMs==4&&initial.FadeOutMs==8&&initial.Speed==1&&initial.LiveSend==1&&initial.MonitorSend==1&&
                initial.Priority==1&&initial.SceneVoice==-1&&initial.MaxCopies==2&&initial.DuckUnderSpeech,"legacy default mix remains intact");
            var tuned=initial.Clone();
            tuned.Start=.03;tuned.End=.17;tuned.Pan=-.3;tuned.FadeInMs=6;tuned.FadeOutMs=12;tuned.Speed=.75;
            tuned.Pitch=7;tuned.CooldownMs=150;tuned.LiveSend=.45;tuned.MonitorSend=0;tuned.LoopCrossfadeMs=12;tuned.Priority=2;
            tuned.OtherPads=2;tuned.MaxCopies=4;tuned.SceneVoice=3;
            var independent=tuned.Clone();independent.Start=1;independent.LiveSend=0;independent.Priority=0;
            Check(initial.Start==0&&initial.LiveSend==1&&initial.Priority==1&&tuned.Start==.03&&tuned.LiveSend==.45&&tuned.Priority==2&&
                Wire.Json(tuned)==Wire.Json(Wire.Read<Pad>(Wire.Json(tuned))),"default and edited clones isolate every mix parameter across JSON round trips");
            string folder=Path.Combine(home,"waveforms");
            Directory.CreateDirectory(folder);
            using(var db=new Storage(Path.Combine(folder,"Relay.db"))){
                db.Load();
                db.EnablePadView();
                db.Tx(()=>{
                    db.Set("seed","1");
                    for(int i=1;i<=600;i++){
                        var p=new Pad{Id=i,Hash=i.ToString("x64"),Name="Row "+i,Tags="check",Source=@"C:\elsewhere\Cut.wav",Peaks=new float[320]};
                        if(i==593)p.Hash="0123456789abcdef"+"ffffffffffffffff"+"fedcba9876543210"+"0000000000000000";
                        p.Peaks[319]=i/1024f;
                        db.Put(p);
                    }
                });
                var rows=db.Load(true).OrderBy(x=>x.Id).ToArray();
                var packed=rows[592];
                string digest="0123456789abcdeffffffffffffffffffedcba98765432100000000000000000";
                var media=new Media(folder);
                packed.BindMedia(media);
                Check(packed.Deferred&&packed.Hash==digest&&packed.File==media.Content(digest)&&packed.Deferred,
                    "binding the packed digest preserves leading zeroes, high bits and the deferred waveform");
                var linked=packed.Clone();linked.Hash=new string('b',64);
                Check(packed.Deferred&&packed.Hash==digest&&linked.Hash!=packed.Hash&&packed.Deferred,
                    "packed digest preserves every hex digit including high bits and leading zeroes, independently of clone edits");
                var a=rows.Last();
                var b=a.Clone();
                Check(rows.Count(x=>x.Deferred)==472&&a.Deferred&&b.Deferred,"warm library defers cold shapes and the clone stays lazy");
                Sql(db,"UPDATE pad_view_1 SET payload=zeroblob(45) WHERE id=600");
                Check(b.Peaks[319]==600/1024f&&!a.Deferred&&a.Peaks==b.Peaks,"a damaged view falls back to one shared canonical shape");
                Sql(db,"DELETE FROM pad_view_1 WHERE id=599");
                Check(rows[598].Peaks[319]==599/1024f,"a missing view falls back to canonical peaks");
                Check(packed.Peaks[319]==593/1024f&&packed.Hash==digest&&linked.Peaks==packed.Peaks,
                    "loading a shape leaves the full asset identifier unchanged");
                var old=rows[597];
                var next=old.Clone();next.Hash=new string('a',64);next.Peaks=new float[]{.25f};
                db.Tx(()=>db.Put(next));
                Check(old.Peaks[319]==598/1024f&&next.Peaks.Single()==.25f,"replacing a sound retains its unread waveform for undo");
                var restore=rows[596].Clone();
                db.Tx(()=>db.Delete(restore.Id));
                db.Tx(()=>{db.Put(restore);db.Put(old);});
                Check(restore.Peaks[319]==597/1024f,"delete and undo preserve an unread waveform");
            }
            var owner=new Controller();
            try{
                owner.Initialize(folder,true);
                var pad=owner.Pads.Single(x=>x.Id==596);
                var copy=pad.Clone();copy.File="preview.f32";
                Check(pad.Deferred&&pad.Missing&&pad.File.EndsWith(pad.Hash+".f32")&&copy.File=="preview.f32",
                    "lazy path preserves missing flags and an explicit clone path");
                Check(owner.Search("file:cut").Count()==600&&!owner.Search("file:elsewhere").Any()&&
                    owner.Search("FILE:CUT.WAV").Count()==600&&!owner.Search("file:elsewhere\\cut").Any()&&
                    owner.Search("\"596 check\"").Single().Id==596&&pad.Deferred,"filters and phrases preserve results without loading waveform buffers");
                owner.Bulk(null,new List<int>{596});
                owner.Undo();
                var restored=owner.Pads.Single(x=>x.Id==596);
                var parsed=Wire.Read<Pad>(Wire.Json(restored));
                Check(parsed.Peaks[319]==596/1024f&&parsed.File==pad.File,"controller undo and serialized pads retain original peaks and file");
            }finally{owner.Shutdown();}
            bool invalid=false;
            try{Media.ValidateHash(new string('a',63)+"/");}catch(InvalidDataException){invalid=true;}
            Check(invalid,"an invalid digest fails even before a large library builds any path");
        }
        static void CheckTransitions(string home){
            var root=Path.Combine(home,"Transition");
            var media=new Media(root);
            var pad=media.Store(Enumerable.Repeat(.0625f,1920).ToArray(),"Original","Archive","");
            pad.Id=7;
            string path=Path.Combine(root,"Relay.db"),folder=Path.Combine(root,"Backups");
            string[] Copies()=>Directory.GetFiles(folder,"Before*.db");
            string Schema(Storage db)=>String.Join("\n",Sql(db,"SELECT sql FROM sqlite_master ORDER BY name"));
            string settings="{\"Language\":\"de\",\"SelectedBoard\":\"Archive\",\"Pins\":[4,3,7,1,10]}";
            bool Launch(Action shell=null){
                var app=new Controller();
                try{app.Initialize(root,true,shell);}
                catch(IOException){return false;}
                finally{app.Shutdown();}
                return app.Pads.Single().Id==7&&!app.Pads[0].Missing&&app.Settings.Language=="de";
            }
            // Hold a connection so committed WAL pages cannot disappear on close.
            using(var owner=new Storage(path)){
                owner.Set("release","0.3.0");owner.Set("seed","1");owner.Set("boards","[\"Archive\"]");
                owner.Tx(()=>owner.Put(pad));
                Sql(owner,"PRAGMA wal_autocheckpoint=0");
                Sql(owner,"PRAGMA wal_checkpoint(TRUNCATE)");
                owner.Set("settings",settings);
                bool Original(Storage db,string schema)=>db.Read("release")=="0.3.0"&&db.Read("settings")==settings&&
                    db.Read("nextPadId")==null&&Schema(db)==schema&&Sql(db,"SELECT item FROM pads").Single()==Wire.Json(pad);
                var original=Schema(owner);
                File.WriteAllText(folder,"unavailable");
                Check(!Launch()&&Original(owner,original),"blocked tagged upgrade leaves original schema and settings");
                File.Delete(folder);
                Check(new FileInfo(path+"-wal").Length>32&&!Launch(()=>{throw new IOException("shell");})&&Original(owner,original),
                    "failed shell validation rolls back schema, release and pad counter");
                using(var copy=new Storage(Copies().Single()))
                    Check(Original(copy,original),"tagged snapshot contains prior schema and settings committed only to WAL");
                Sql(owner,"CREATE TRIGGER fail_release BEFORE INSERT ON meta WHEN new.k='release' BEGIN SELECT RAISE(ABORT,'release'); END");
                var blocked=Schema(owner);
                Check(!Launch()&&Original(owner,blocked),"failed release write rolls back earlier schema and ID writes");
                Sql(owner,"DROP TRIGGER fail_release");
                Sql(owner,"CREATE TABLE pad_view_1(id INTEGER PRIMARY KEY, payload BLOB NOT NULL)");
                Sql(owner,"CREATE TRIGGER fail_view BEFORE INSERT ON pad_view_1 BEGIN SELECT RAISE(ROLLBACK,'cache'); END");
                var rolled=Schema(owner);
                Check(!Launch()&&Original(owner,rolled),"automatic rollback in optional cache cannot commit later migration writes");
                Sql(owner,"DROP TRIGGER fail_view");
                Check(Launch()&&owner.Read("nextPadId")=="8"&&owner.Read("release")!="0.3.0"&&
                    Media.Digest(pad.File)==pad.Hash,"tagged retry opens with original media and reserved identifiers");
                int count=Copies().Length;
                owner.Set("release","0.9.3");
                Check(Launch()&&Launch()&&Copies().Length==count,"same-format update and ordinary reopen take no extra snapshot");
            }
        }
        static void CheckPresetFailures(string home){
            var folder=Path.Combine(home,"ExplicitSaves");
            var app=new Controller();
            try{
                app.Initialize(folder,true);
                var field=typeof(Controller).GetField("db",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                var db=(Storage)field.GetValue(app);
                string notice="";
                app.Notify+=s=>notice=s;
                app.SavePreset("Original");
                var controls=new LabControls{Id=21,Pitch=2};
                app.RememberLab(controls,null);
                var show=new Setlist{Name="Original",Tracks={new SetTrack{Pad=app.Pads[0].Id}}};
                Check(app.SaveSetlist(show),"seed setlist for storage failure");
                var scene=new Scene{Name="Keep",Cues={new SceneCue{Id=app.Pads[0].Id}}};
                Check(app.SaveScene(scene),"seed scene for failed edit");
                string binding="scene/"+scene.Id;
                app.Settings.ControlMap["test-key"]=binding;
                app.SavePreset("Original");
                string before=db.Read("settings");
                var prior=Wire.Read<Settings>(before);
                Sql(db,"PRAGMA query_only=ON");
                app.Settings.Pitch=7;
                app.SavePreset("Original");app.DeletePreset("Original");app.SavePreset("Unexpected");
                Check(notice.Length!=0&&Wire.Json(app.Settings.Presets)==Wire.Json(prior.Presets),
                    "failed voice preset creation, overwrite and deletion retain original list");
                controls.Pitch=6;
                bool rejected=false;
                try{app.RememberLab(controls,null);}catch(IOException){rejected=true;}
                Check(rejected&&app.RecallLab(21,null).Pitch==2,"failed lab setup throws before success report and restores prior controls");
                var revised=show.Copy();revised.Name="Revised";
                Check(!app.SaveSetlist(revised,"Original")&&!app.SaveSetlist(revised),"setlist save returns failure");
                app.RemoveSetlist("Original");
                Check(app.Settings.SelectedSetlist=="Original"&&app.Settings.Setlists.Single().Name=="Original"&&db.Read("settings")==before,
                    "failed setlist rename, creation and removal retain original and selection");
                var edit=scene.Copy();edit.Name="Rejected";
                var added=scene.Copy();added.Name="New";added.Id=0;
                bool edited=app.SaveScene(edit),created=app.SaveScene(added);
                app.DeleteScene(scene.Id);
                Check(!edited&&!created&&added.Id==0&&app.Settings.NextSceneId==prior.NextSceneId&&
                    Wire.Json(app.Settings.Scenes)==Wire.Json(prior.Scenes)&&app.Settings.ControlMap["test-key"]==binding&&
                    db.Read("settings")==before,"failed scene edits keep the original cues, bindings and next ID");
                Sql(db,"PRAGMA query_only=OFF");
                Sql(db,"PRAGMA max_page_count="+Sql(db,"PRAGMA page_count").Single());
                string failed=null;
                for(int i=1;i<=200&&failed==null;i++){
                    string key="Preset "+i+new string('p',108);notice="";
                    app.SavePreset(key);
                    if(notice.Contains("full"))failed=key;
                }
                Check(failed!=null&&!app.Settings.Presets.ContainsKey(failed),"a full database cannot leave a rejected preset in memory");
                Sql(db,"PRAGMA max_page_count=1000000");
                app.SaveBoard("Recovered");app.Shutdown();
                app=new Controller();app.Initialize(folder,true);
                Check(!app.Settings.Presets.ContainsKey(failed)&&app.Settings.Presets["Original"].SequenceEqual(prior.Presets["Original"])&&
                    app.RecallLab(21,null).Pitch==2&&app.Settings.Setlists.Single().Name=="Original"&&app.Settings.SelectedSetlist=="Original",
                    "later unrelated save and reopen cannot commit rejected preset, setup or setlist edits");
                Check(app.Settings.Scenes.Single().Name=="Keep"&&app.Settings.ControlMap["test-key"]==binding&&
                    app.SaveScene(added)&&added.Id==prior.NextSceneId,"scene retry keeps shortcut and allocates its original ID");
                app.DeleteScene(scene.Id);
                Check(app.Settings.Scenes.Single().Name=="New"&&!app.Settings.ControlMap.ContainsKey("test-key"),
                    "successful scene deletion releases its binding");
            }finally{app.Shutdown();}
        }
        static void CheckContendedSettings(string home){
            string folder=Path.Combine(home,"Contended");
            string first=Directory.CreateDirectory(Path.Combine(home,"FirstWatch")).FullName;
            string second=Directory.CreateDirectory(Path.Combine(home,"SecondWatch")).FullName;
            string original=RackPatch.Recipe(0).Encode(),next=RackPatch.Recipe(1).Encode();
            string Snapshot(Settings s)=>Wire.Json(new {s.RackSets,s.SpeechTemplates,s.Pronunciations,s.WatchedFolders,s.PauseDuringGames});
            var app=new Controller();
            try{
                app.Initialize(folder,true);
                app.RememberRack("Keep",original);
                var template=new SpeechTemplate{Text="Hello {name}",Rate=1};
                var edited=new SpeechTemplate{Text="Edited {name}",Rate=-1};
                Check(app.SaveSpeechTemplate("Greeting",template)&&app.SavePronunciation("Écho","Eko")&&
                    app.Watch(first,app.Board,true)&&app.Watch(second,app.Board,false),"seed templates, rules, rack and ordered watch list");
                var watch=app.Settings.WatchedFolders[0];
                var before=Snapshot(app.Settings);
                var field=typeof(Controller).GetField("db",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                var writer=(Storage)field.GetValue(app);
                app.ProfileActive=true;
                using(var other=new Storage(Path.Combine(folder,"Relay.db"))){
                    // Force a real competing writer without a one-second wait per operation.
                    Sql(writer,"PRAGMA busy_timeout=20");
                    string stored=other.Read("settings");
                    Sql(other,"BEGIN IMMEDIATE");
                    try{
                        bool Reject(string key,string value){
                            try{app.RememberRack(key,value);return false;}catch(IOException e){return e.Message==Storage.LibraryError(5);}
                        }
                        Check(Reject("Keep",next)&&Reject("Extra",next)&&Reject("Keep",null)&&Snapshot(app.Settings)==before,
                            "locked rack create, overwrite and deletion leave the saved bank unchanged");
                        Check(!app.SaveSpeechTemplate("New",edited)&&!app.SaveSpeechTemplate("Greeting",edited)&&
                            !app.SaveSpeechTemplate("Greeting",null)&&Snapshot(app.Settings)==before,
                            "locked speech template edits retain original text and rate");
                        Check(!app.SavePronunciation("Added","New")&&!app.SavePronunciation("ÉCHO","Other")&&
                            !app.SavePronunciation("Écho",null)&&Snapshot(app.Settings)==before,
                            "locked pronunciation edits keep the prior spelling and replacement");
                        Check(!app.UpdateWatch(watch,true)&&!app.UpdateWatch(watch,null)&&
                            app.Settings.WatchedFolders[0]==watch&&Snapshot(app.Settings)==before,
                            "locked pause and unwatch preserve subscription order and the retry target");
                        Check(!app.SetProfilePause(false)&&app.Offline.Paused&&Snapshot(app.Settings)==before&&other.Read("settings")==stored,
                            "locked policy change keeps background work paused and all stored settings intact");
                    }finally{Sql(other,"ROLLBACK");}
                }
                app.ProfileActive=false;
                app.SaveBoard("Recovered");app.Shutdown();
                app=new Controller();app.Initialize(folder,true);
                Check(app.Board=="Recovered"&&Snapshot(app.Settings)==before,"unrelated save and reopen cannot publish rejected changes");
                app.RememberRack("Keep",next);
                watch=app.Settings.WatchedFolders[0];
                Check(app.SaveSpeechTemplate("Greeting",edited)&&app.SavePronunciation("ÉCHO","Other")&&
                    app.UpdateWatch(watch,true)&&watch.Paused&&app.UpdateWatch(watch,false)&&!watch.Paused&&
                    app.UpdateWatch(watch,null)&&app.SetProfilePause(false),"retry changes after the other writer releases its lock");
                app.Shutdown();app=new Controller();app.Initialize(folder,true);
                var s=app.Settings;
                Check(s.RackSets["Keep"]==next&&s.SpeechTemplates["Greeting"].Text==edited.Text&&s.SpeechTemplates["Greeting"].Rate==-1&&
                    s.Pronunciations.Count==1&&s.Pronunciations["ÉCHO"]=="Other"&&s.WatchedFolders.Single().Folder==second&&!s.PauseDuringGames,
                    "reopen contains only the intended updates, including case-only spelling changes");
                for(int i=1;i<128;i++)s.Pronunciations.Add("word"+i,"sample");
                Check(!app.SavePronunciation("Extra","Overflow")&&app.SavePronunciation("écho","Updated")&&
                    s.Pronunciations.Count==128&&s.Pronunciations["écho"]=="Updated","full rule list permits an existing spelling change only");
                app.RememberRack("Keep",null);
                Check(app.SaveSpeechTemplate("Greeting",null)&&app.SavePronunciation("écho",null)&&s.RackSets.Count==0&&
                    s.SpeechTemplates.Count==0&&s.Pronunciations.Count==127,"successful rack, template and pronunciation removal");
            }finally{app.Shutdown();}
        }
        static async Task Run(){
            string home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            string folder=Path.Combine(home,"Profile"),backup=Path.Combine(home,"known-good.zip");
            Environment.SetEnvironmentVariable("RELAY_DATA",folder);
            Open(folder);string old=c.Pads[0].Name;
            // The previous suffix made the SQL target 253 characters and
            // left no room for the Windows SQLite journal in a standard app.
            string longPath=Path.Combine(home,new string('d',Math.Max(8,216-home.Length-4))+".db");
            using(var src=new Storage(Path.Combine(home,"long-backup.db"))){
                src.Set("test","old");src.Backup(longPath);
                src.Set("test","new");src.Backup(longPath);
                using(var restored=new Storage(longPath))
                    Check(restored.Read("test")=="new","long database filename can be backed up, replaced and reopened");
            }
            CheckLibraryMemory(home);
            CheckDeferredShapes(home);
            CheckViewFormat(home);
            CheckBadLabels(home);
            CheckPadKeys(home);
            CheckOptionalIndex(home);
            CheckBadDigests(home);
            CheckTransitions(home);
            CheckPresetFailures(home);
            CheckContendedSettings(home);
            Check(Storage.LibraryError(5)==Storage.LibraryError(6)&&Storage.LibraryError(5)==Storage.LibraryError(517)&&
                Storage.LibraryError(8)==Storage.LibraryError(1032)&&Storage.LibraryError(10)==null,
                "extended SQLite errors use the primary code and keep unknown details");
            await c.BackupLibrary(backup);
            string hash=Media.Digest(backup);
            var field=typeof(Controller).GetField("db",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var con=(Storage)field.GetValue(c);
            Func<string,List<string>> run=stmt=>Sql(con,stmt);
            // Limit the database, never fill the physical disk.
            int pages=int.Parse(run("PRAGMA page_count")[0]);
            run("PRAGMA max_page_count="+pages);
            string notice="";
            c.Notify+=msg=>notice=msg;
            var tooBig=c.Pads[0].Clone();tooBig.Transcript=new string('x',65535);tooBig.Name="Never committed";
            Check(!c.TrySavePad(tooBig),"full database reports a failed pad save to the editor");
            Check(c.Pads[0].Name==old&&notice=="Library unchanged · "+Storage.LibraryError(13),"simulated SQLite full-volume failure rolls back pad, index and in-memory edit");
            run("PRAGMA max_page_count=1000000");
            run("PRAGMA query_only=ON");
            bool stopped=false;
            try{await c.BackupLibrary(backup);}catch(IOException e){stopped=e.Message==Storage.LibraryError(8);}
            Check(stopped&&Media.Digest(backup)==hash,"read-only DB cannot report a successful backup or overwrite a known-good archive");
            var watch=Directory.CreateDirectory(Path.Combine(home,"Import")).FullName;
            Check(!c.Watch(watch,c.Board,false)&&!c.Settings.WatchedFolders.Any(),"failed watch save cannot leave an invisible subscription");
            run("PRAGMA query_only=OFF");
            c.SaveBoard("Recovered");c.Shutdown();Open(folder);
            Check(c.Pads[0].Name==old&&c.Board=="Recovered"&&c.Pads.Count==8,"normal edit and reopen after write failures");
            string asset=c.Pads[0].File;
            c.Shutdown();File.Move(asset,asset+".held");Open(folder);
            Check(c.Pads.Count==8&&c.Pads[0].Missing&&c.Search("missing:true").Single().Name==old,"missing media preserves all pads and is searchable");
            stopped=false;
            try{await c.BackupLibrary(backup);}catch(IOException){stopped=true;}
            Check(stopped&&Media.Digest(backup)==hash,"missing file cannot replace valid backup");
            c.Shutdown();File.Move(asset+".held",asset);
            using(var db=new Storage(Path.Combine(folder,"Relay.db")))db.Set("release","");
            string recovery=Path.Combine(folder,"Backups");
            string settings;
            using(var db=new Storage(Path.Combine(folder,"Relay.db")))settings=db.Read("settings");
            File.WriteAllText(recovery,"simulate unavailable backup directory");
            bool aborted=false;
            try{Open(folder);}catch(IOException){aborted=true;}
            c.Shutdown();c=null;
            File.Delete(recovery);
            using(var db=new Storage(Path.Combine(folder,"Relay.db")))
                Check(aborted&&db.Read("settings")==settings&&db.Read("release")==""&&db.Load().Count==8,"interrupted pre-upgrade backup leaves version marker and source data unchanged");
            Open(folder);
            Check(c.Pads.All(p=>File.Exists(p.File)&&!p.Missing)&&Directory.GetFiles(recovery,"Before*.db").Length==1,"retry upgrades once and recovers all media");
            c.Shutdown();
            foreach(string invalid in new[]{"{broken","null"}){
                using(var db=new Storage(Path.Combine(folder,"Relay.db")))db.Set("settings",invalid);
                aborted=false;
                try{Open(folder);}catch(Exception){aborted=true;}finally{c.Shutdown();}
                using(var db=new Storage(Path.Combine(folder,"Relay.db"))){
                    Check(aborted&&db.Read("settings")==invalid&&db.Load().Count==8,"startup failure preserves unreadable settings for recovery instead of saving defaults");
                    db.Set("settings",settings);
                }
            }
            Open(folder);Check(c.Board=="Recovered"&&c.Pads.Count==8,"restored settings reopen normally");

        }
    }
}
