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
        static async Task Run(){
            string home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            string folder=Path.Combine(home,"Profile"),backup=Path.Combine(home,"known-good.zip");
            Environment.SetEnvironmentVariable("RELAY_DATA",folder);
            Open(folder);string old=c.Pads[0].Name;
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
