using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {
        internal bool AddRelinkFixture(Pad p)=>Append(new List<Pad>{p},p.Board);
        internal async Task WaitRelinks(){
            if(!await jobs.WaitAsync(20000))throw new TimeoutException("Relink queue timed out");
            jobs.Release();
        }
        internal void RelinkReadOnly(bool readOnly){
            typeof(Storage).GetMethod("Sql",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(db,new object[]{"PRAGMA query_only="+(readOnly?"ON":"OFF"),Array.Empty<string>()});
        }
    }

    // Isolated SQLite, real decoder and generated PCM. No windows, engine or devices.
    internal static class RelinkTests
    {
        static readonly string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
        static readonly List<string> messages=new List<string>();
        static Controller app;
        static Media media;
        static int id,result=1;
        static Pad Current=>app.Pads.Single(p=>p.Id==id);
        [STAThread] public static int Main(){
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static void Open(){
            app?.Shutdown();
            app=new Controller();app.Notify+=messages.Add;
            app.Initialize(root,true);media=new Media(root);
            Loc.Init(null,"en");
        }
        static void Check(bool success,string label){
            if(!success)throw new InvalidOperationException("FAIL "+label+" / "+String.Join(" · ",messages));
            Console.WriteLine("PASS "+label);
        }
        static string Wave(string name,int frames,int value){
            string path=Path.Combine(root,name+".wav");
            using(var f=new BinaryWriter(File.Create(path))){
                f.Write(0x46464952);f.Write(36+frames*2);f.Write(0x45564157);f.Write(0x20746d66);
                f.Write(16);f.Write((short)1);f.Write((short)1);f.Write(48000);f.Write(96000);
                f.Write((short)2);f.Write((short)16);f.Write(0x61746164);f.Write(frames*2);
                for(int i=0;i<frames;i++)f.Write((short)(i%101==0?value:0));
            }
            return path;
        }
        static async Task Link(string source){
            messages.Clear();
            app.Relink(Current,source);
            await app.WaitRelinks();
        }
        static async Task Run(){
            Open();
            string original=Wave("original",48000,8000),end=Wave("exact end",36000,10000),
                shortFile=Wave("short",35999,9000),empty=Wave("ends at start",12000,5000),
                replacement=Wave("other",48000,7000),unused=Wave("unused",96000,6000);
            var p=media.Import(original,app.Board);
            p.Start=.25;p.End=.75;p.Key="F9";p.Transcript="old text";p.GainDb=-5;p.VolumeLocked=true;
            Check(app.AddRelinkFixture(p),"Generated source imported");
            id=p.Id;
            var assets=media.ListAssets();
            await Link(shortFile);
            Check(Current==p&&media.ListAssets().SetEquals(assets)&&messages.Any(x=>x.Contains("saved cut")),
                "A one-frame overrun cannot silently reset the trim or leave media");
            await Link(end);
            Check(Current.Source==end&&Current.Hash!=p.Hash&&Current.Start==.25&&Current.End==.75&&
                Current.VolumeLocked&&Current.GainDb==-5&&Current.Key=="F9"&&Current.Transcript==""&&
                media.Render(Current).Length==48000,"Exact boundary preserves mix and hotkey, clears obsolete speech");
            app.Undo();
            Check(Current==p&&Current.Transcript=="old text"&&Media.Digest(Current.File)==p.Hash,"Undo restores original audio and transcript");
            var open=p.Clone();open.End=0;app.Save(open);
            var prior=Current;
            await Link(empty);
            Check(Current==prior,"An open cut must start before EOF");
            await Link(shortFile);
            Check(Current.Source==shortFile&&Current.End==0&&Current.Start==.25,"An open cut follows a shorter source");
            app.Undo();app.Undo();
            Check(Current==p,"Undo both cut changes");

            assets=media.ListAssets();
            app.Relink(Current,unused);
            var edit=Current.Clone();edit.Name="Edited";edit.GainDb=-9;edit.Tags="kept";app.Save(edit);
            await app.WaitRelinks();
            Check(Current.Hash==p.Hash&&Current.Tags=="kept"&&Current.GainDb==-9&&media.ListAssets().SetEquals(assets),
                "Edit during decode wins without storing the rejected file");
            app.Relink(Current,unused);app.Delete(Current);
            await app.WaitRelinks();
            Check(!app.Pads.Any(x=>x.Id==id)&&media.ListAssets().SetEquals(assets),"Deletion during decode cannot resurrect a pad");
            app.Undo();
            app.Offline.SetPaused(true);
            app.Relink(Current,unused);app.Relink(Current,replacement);
            app.Offline.SetPaused(false);await app.WaitRelinks();
            Check(Current.Source==replacement&&Current.Tags=="kept"&&media.ListAssets().Count==assets.Count+1,
                "Only the latest queued replacement commits");
            app.Undo();
            Check(Current.Hash==p.Hash&&Current.Tags=="kept","One undo after competing requests restores the edited pad");

            assets=media.ListAssets();
            app.RelinkReadOnly(true);
            try{await Link(unused);}finally{app.RelinkReadOnly(false);}
            Check(Current.Hash==p.Hash&&media.ListAssets().SetEquals(assets)&&messages.Any(x=>x.Contains("Library unchanged")),
                "Failed SQL commit removes only the newly staged asset");
            app.Duplicate(Current);
            var rows=app.Pads.Where(x=>x.Hash==p.Hash).ToArray();
            byte[] broken={1,4,0,3,7};
            var baked=Current.Clone();baked.Reverse=true;
            string cached=media.Prepared(baked);
            var clean=Media.Digest(cached);
            File.WriteAllBytes(cached,broken);
            File.SetLastWriteTimeUtc(cached,DateTime.UtcNow.AddMinutes(-1));
            File.WriteAllBytes(p.File,broken);
            bool failed=false;
            try{media.Import(original,p.Board);}catch(IOException){failed=true;}
            Check(failed&&File.ReadAllBytes(p.File).SequenceEqual(broken),"Ordinary import never overwrites a damaged library copy");
            app.Relink(app.Pads.First(x=>x.Hash!=p.Hash),original);await app.WaitRelinks();
            Check(File.ReadAllBytes(p.File).SequenceEqual(broken),"Unrelated relink cannot repair a different hash");
            await Link(original);
            var backup=Directory.GetFiles(Path.Combine(root,"Damaged")).Single();
            Check(rows.Length==2&&rows.All(x=>Media.Digest(x.File)==p.Hash)&&File.ReadAllBytes(backup).SequenceEqual(broken)&&
                Current.Transcript=="old text","Exact relink preserves damaged bytes and restores shared audio and transcript");
            Check(Media.Digest(media.Prepared(baked))==clean,"A processed clip from before repair is regenerated");
            app.Undo();
            Check(Media.Digest(Current.File)==p.Hash,"Undo cannot revert a repair to broken bytes");
            File.WriteAllBytes(p.File,broken);
            app.RelinkReadOnly(true);
            try{await Link(original);}finally{app.RelinkReadOnly(false);}
            Check(Media.Digest(p.File)==p.Hash&&Directory.GetFiles(Path.Combine(root,"Damaged")).Length==2&&
                messages.Any(x=>x.Contains("Library unchanged")),"Rejected metadata commit keeps the repaired file and both backups");
            File.Delete(p.File);foreach(var row in rows)row.Missing=true;
            await Link(original);
            Check(rows.All(x=>!x.Missing)&&Current.Hash==p.Hash&&Media.Digest(p.File)==p.Hash,
                "Missing linked copies are restored together");
            app.Undo();Open();
            Check(app.Pads.Count(x=>x.Hash==p.Hash&&!x.Missing)==2&&Media.Digest(Current.File)==p.Hash&&
                Directory.EnumerateFiles(media.Work,"*.f32").Single()==cached,"Restart retains linked sounds without staging leftovers");
            foreach(string code in new[]{"de","fr","es"}){
                Loc.Init(null,code);
                foreach(string line in Loc.RelinkTables().Single().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
                    var fields=line.Split('|');
                    if(Loc.Text(fields[0])!=fields[Array.IndexOf(new[]{"en","de","fr","es"},code)])
                        throw new InvalidOperationException("Missing translation "+code+" "+fields[0]);
                }
            }
            Check(true,"All replacement messages localized in German, French and Spanish");
        }
    }
}
