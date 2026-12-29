using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.IO.Compression;
using System.Collections.Generic;

namespace Relay
{
    internal static class LibraryTests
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
            string root=Path.Combine(home,"library"),folder=Path.Combine(home,"inbox"),source=Path.Combine(folder,"sub");
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            Directory.CreateDirectory(source);
            Open(root);var m=new Media(root);
            c.SaveBoard("FX");c.PlaceBoard("FX","Game");c.SaveSmart("Quick","star:true board:Favorites <5s");
            Check(c.Search("").Count()==2&&c.Board=="Quick"&&c.ReservedName("all SOUNDS"),"saved query with AND terms and reserved names");
            c.SaveSmart("Quick","board:FX",true);Check(!c.Search("").Any(),"edit saved search");c.Undo();
            Check(c.Search("").Count()==2,"undo restores query");
            Check(!c.Watch(root,"FX",true)&&!c.Watch(home,"FX",true),"block recursive imports of Relay data");
            Check(c.Watch(folder,"FX",true)&&!c.Watch(source,"FX",false),"reject overlapping watches");
            c.RenameBoard("FX","Ambience");Check(c.Settings.WatchedFolders[0].Board=="Ambience"&&c.FolderFor("Ambience")=="Game","rename keeps folder and target");
            c.Undo();Check(c.Settings.WatchedFolders.Single().Board=="FX","undo remaps watched board");
            c.Settings.AppBoards["test.exe"]="FX";c.Settings.AppBoards["other.exe"]="Quick";
            c.DeleteBoard("FX");c.Undo();c.RemoveSmart("Quick");c.Undo();
            Check(c.Settings.WatchedFolders.Single().Board=="FX"&&c.Settings.AppBoards["test.exe"]=="FX"&&c.Settings.AppBoards["other.exe"]=="Quick","undo board or search removal restores watch and profile links");
            var wav=Path.Combine(source,"first.wav");m.Export(c.Pads[0],wav);
            c.ProfileActive=true;Check(await c.ScanFolders()==0,"pause on game profile");c.ProfileActive=false;
            c.State.Armed=true;Check(await c.ScanFolders()==0,"pause when live");c.State.Armed=false;
            using(File.Open(wav,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                Check(await c.ScanFolders()==0&&c.ImportFailures.Count>0,"locked file deferred");
            File.Copy(wav,Path.Combine(folder,"second.wav"));
            Check(await c.ScanFolders()==1&&c.Board=="Quick"&&c.Pads.Count==9,"one imported, same audio deduplicated and selection stays put");
            Check(c.Search("folder:game mode:restart").Count()==1,"folder and mode filters");
            c.Undo();Check(await c.ScanFolders()==0&&c.Pads.Count==8,"undo does not instantly reimport");
            c.Shutdown();Open(root);
            Check(c.Board=="Quick"&&c.Search("").Count()==2&&c.FolderFor("FX")=="Game"&&await c.ScanFolders()==0,"saved views, folders and file history survive restart");
            m.Export(c.Pads[2],wav);
            Check(await c.ScanFolders()==1&&c.Search("file:first.wav").Count()==1,"changed content reimported");
            var p=c.Pads.Last().Clone();p.Group="test";p.LiveSend=.45;p.VolumeLocked=true;c.Save(p);
            p.LiveSend=1;p.Pan=.7;p.Tags="metal";c.Bulk(new List<Pad>{p},null);
            Check(c.Search("tag:metal group:test").Single().LiveSend==.45&&c.Pads.Last().Pan==0,"locked level survives batch while metadata changes");
            string backlog=Directory.CreateDirectory(Path.Combine(home,"backlog")).FullName;
            for(int i=0;i<129;i++)File.WriteAllText(Path.Combine(backlog,i.ToString("D3")+".wav"),"busy");
            var locked=Directory.GetFiles(backlog).Select(x=>File.Open(x,FileMode.Open,FileAccess.Read,FileShare.None)).ToList();
            try{
                m.Export(c.Pads[6],Path.Combine(backlog,"zzz.wav"));c.Watch(backlog,"FX",false);
                int added=await c.ScanFolders()+await c.ScanFolders();
                Check(added==1,"locked batch does not starve a later valid WAV");
            }finally{foreach(var f in locked)f.Dispose();}
            c.Undo();c.Settings.WatchedFolders.RemoveAll(rule=>rule.Folder==backlog);c.SaveWatchers();
            string[] clips=c.RenderBatch(new[]{p,p},Directory.CreateDirectory(Path.Combine(home,"Export")).FullName);
            Check(clips.Length==2&&clips[0]!=clips[1]&&Media.Digest(clips[0])==Media.Digest(clips[1]),"ordered batch WAV render keeps same-named variants");
            bool blocked=false;
            try{c.RenderBatch(new[]{p},folder);}catch(IOException){blocked=true;}
            Check(blocked,"batch excludes watched folders");
            string backup=Path.Combine(home,"private.zip");await c.BackupLibrary(backup);
            var restore=Path.Combine(home,"restore");ZipFile.ExtractToDirectory(backup,restore);
            var restored=new Controller();restored.Initialize(restore,true);
            Check(restored.Pads.Count==9&&restored.Pads.All(x=>!x.Missing&&Media.Digest(x.File)==x.Hash)&&restored.Settings.SmartBoards.ContainsKey("Quick"),"verified ZIP opens with independent database, settings and all referenced media");
            restored.Shutdown();
            var other=new Media(Path.Combine(home,"other"));
            var foreign=new Controller();foreign.Initialize(other.Root,true);
            var unique=other.Generate(15,"Quick",890);unique.Id=52;unique.Key="F6";unique.Transcript="hello";unique.SceneVoice=3;
            var pack=Path.Combine(home,"sample.relaypack");foreign.WritePack(pack,"Quick",new List<Pad>{unique});
            string digest=Media.Digest(pack);bool damaged=false;
            using(var output=File.OpenWrite(unique.File))output.Write(new byte[]{1,2,3,4},0,4);
            try{foreign.WritePack(pack,"Broken",new List<Pad>{unique});}catch(IOException){damaged=true;}
            Check(damaged&&digest==Media.Digest(pack),"damaged source cannot replace a known-good pack");
            foreign.Shutdown();
            bool called=false;
            c.ReviewPack=(name,items)=>{called=true;return false;};
            Check(!await c.ReviewImport(pack)&&called&&!File.Exists(m.Content(unique.Hash))&&c.Pads.Count==9,"cancelled pack review leaves media and boards untouched");
            c.ReviewPack=(name,items)=>name=="Quick 2"&&items[0].Key==""&&items[0].Source==""&&items[0].Transcript=="hello"&&items[0].SceneVoice==3;
            Check(await c.ReviewImport(pack)&&c.Pads.Count==10&&c.Board=="Quick 2","accepted new pack resolves saved-name conflict, strips bindings and original paths");
            using(var zip=ZipFile.Open(pack,ZipArchiveMode.Update)){using(var x=zip.CreateEntry("../bogus").Open())x.WriteByte(1);}
            bool bad=false;called=false;c.ReviewPack=(name,items)=>{called=true;return true;};
            try{await c.ReviewImport(pack);}catch(InvalidDataException){bad=true;}
            Check(bad&&!called&&c.Pads.Count==10,"invalid pack blocked before review");
            c.State.Note="private";c.State.Phase="private";c.Settings.MicDevice="private";
            Check(!c.SupportReport().Contains("private")&&!c.SupportReport().Contains("Quick"),"report excludes private text and library names");
            c.Shutdown();
            using(var db=new Storage(Path.Combine(root,"Relay.db")))db.Set("release","");
            Open(root);Check(Directory.GetFiles(Path.Combine(root,"Backups"),"Before*.db").Length==1,"automatic pre-upgrade snapshot");Check(c.Pads.Count==10&&c.Settings.SmartBoards.Count==1,"reopen library after imports");c.Shutdown();
        }
    }
}
