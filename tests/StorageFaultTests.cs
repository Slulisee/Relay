using System;
using System.IO;
using System.Linq;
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
                var linked=packed.Clone();linked.Hash=new string('b',64);
                Check(packed.Deferred&&packed.Hash==digest&&linked.Hash!=packed.Hash&&packed.Deferred,
                    "packed digest preserves every hex digit including high bits and leading zeroes, independently of clone edits");
                var a=rows.Last();
                var b=a.Clone();
                Check(rows.Count(x=>x.Deferred)==472&&a.Deferred&&b.Deferred,"warm library defers cold shapes and the clone stays lazy");
                var sql=typeof(Storage).GetMethod("Sql",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                sql.Invoke(db,new object[]{"UPDATE pad_view_1 SET payload=zeroblob(45) WHERE id=600",new string[0]});
                Check(b.Peaks[319]==600/1024f&&!a.Deferred&&a.Peaks==b.Peaks,"a damaged view falls back to one shared canonical shape");
                sql.Invoke(db,new object[]{"DELETE FROM pad_view_1 WHERE id=599",new string[0]});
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
            await c.BackupLibrary(backup);
            string hash=Media.Digest(backup);
            var field=typeof(Controller).GetField("db",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var con=field.GetValue(c);
            var sql=typeof(Storage).GetMethod("Sql",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            Func<string,List<string>> run=stmt=>(List<string>)sql.Invoke(con,new object[]{stmt,new string[0]});
            // Limit the database, never fill the physical disk.
            int pages=int.Parse(run("PRAGMA page_count")[0]);
            run("PRAGMA max_page_count="+pages);
            string notice="";
            c.Notify+=msg=>notice=msg;
            var tooBig=c.Pads[0].Clone();tooBig.Transcript=new string('x',65535);tooBig.Name="Never committed";
            Check(!c.TrySavePad(tooBig),"full database reports a failed pad save to the editor");
            Check(c.Pads[0].Name==old&&notice.Contains("full"),"simulated SQLite full-volume failure rolls back pad, index and in-memory edit");
            run("PRAGMA max_page_count=1000000");
            run("PRAGMA query_only=ON");
            bool stopped=false;
            try{await c.BackupLibrary(backup);}catch(IOException){stopped=true;}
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
