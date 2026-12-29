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
        static async Task Run(){
            string home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            string folder=Path.Combine(home,"Profile"),backup=Path.Combine(home,"known-good.zip");
            Environment.SetEnvironmentVariable("RELAY_DATA",folder);
            Open(folder);string old=c.Pads[0].Name;
            CheckLibraryMemory(home);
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
            c.Save(tooBig);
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
