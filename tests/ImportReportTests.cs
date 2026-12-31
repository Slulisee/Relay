// Real desktop importer, private disposable library and synthetic impulses.
// Do not start the audio host, attach to a mixer or open a window.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    internal static class ImportReportTests
    {
        static Controller app;
        static readonly string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"trial-"+Guid.NewGuid().ToString("N"));
        static string Input(string name)=>Path.Combine(root,"fixtures",name);
        static readonly string data=Path.Combine(root,"data");
        static int result=1;
        static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label+" / "+app.State.Activity);
            Console.WriteLine("PASS "+label);
        }
        [STAThread] public static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}
                catch(Exception e){Console.Error.WriteLine(e);}
                finally{
                    app?.Shutdown();
                    if(Directory.Exists(root))Directory.Delete(root,true);
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            }));
            Dispatcher.Run();
            return result;
        }
        static string Wav(string name,int level){
            string path=Input(name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(var w=new BinaryWriter(File.Create(path))){
                const int frames=1200;
                w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+4*frames);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);w.Write((short)1);w.Write((short)2);w.Write(48000);w.Write(192000);w.Write((short)4);w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));w.Write(4*frames);
                for(int f=0;f<frames;f++){w.Write((short)(f==237?level:0));w.Write((short)(f==840?-level:0));}
            }
            return path;
        }
        static string Broken(string name){
            string path=Input(name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path,Encoding.ASCII.GetBytes("RIFF"));
            return path;
        }
        static bool Silent(){
            var s=app.State;
            return s.Simulated&&!s.Attached&&!s.Armed&&!s.Recording&&!s.Preview&&s.Playing==0&&
                app.Pads.All(p=>!app.IsPlaying(p)&&!app.IsPreview(p)&&p.Uses==0);
        }
        static async Task<ImportReport> Batch(Action start,Action during=null){
            var before=app.LastImport;
            var clock=Stopwatch.StartNew();
            bool fired=false,quiet=Silent();
            Action meter=()=>{
                quiet&=Silent();
                if(during!=null&&app.State.Busy&&!fired){fired=true;during();}
            };
            app.Meters+=meter;
            try{
                start();
                while(app.State.Busy&&clock.ElapsedMilliseconds<15000)await Task.Delay(10);
            }finally{app.Meters-=meter;}
            if(app.State.Busy||app.LastImport==null||app.LastImport==before)
                throw new Exception("Import never completed with a new report");
            if(during!=null&&!fired)throw new Exception("Concurrent edit never ran");
            if(!quiet||!Silent())throw new Exception("Unexpected audio activity");
            return app.LastImport;
        }
        static void Ignored(Action attempt,string label){
            var before=app.LastImport;
            int count=app.Pads.Count;
            attempt();
            Check(!app.State.Busy&&before==app.LastImport&&app.Pads.Count==count,label);
        }
        static async Task Mixed(){
            string board=app.Board;
            int prior=app.Pads.Count;
            string seed=Wav("seed.wav",1000),locked=Wav("locked.wav",2000);
            string first=Broken(@"one\same.wav"),other=Broken(@"two\same.wav");
            string missing=Input("gone.wav"),text=Broken("info.txt");
            var failures=new[]{first,other,missing,locked,text};
            ImportReport initial;
            using(File.Open(locked,FileMode.Open,FileAccess.Read,FileShare.None))
                initial=await Batch(()=>app.Import(new[]{seed,first,other,missing,locked,text,seed}));
            Check(initial.Board==board&&initial.Added==1&&initial.Duplicates==0&&initial.Skipped==0&&
                app.Pads.Count==prior+1&&failures.OrderBy(x=>x).SequenceEqual(initial.Issues.Select(i=>i.Path).OrderBy(x=>x))&&
                initial.Issues.All(i=>!i.Folder&&!String.IsNullOrWhiteSpace(i.Reason)),
                "Distinct paths survive identical names, locked, missing and unsupported files");
            int id=app.Pads.Single(p=>p.Source==seed).Id;
            File.Delete(seed);
            app.SaveBoard("Elsewhere");
            var bad=Broken("wrong.wav");
            var failed=await Batch(()=>app.RetryImport(initial,initial.Issues.Single(i=>i.Path==first),bad));
            Check(failed.Added==1&&failed.Issues.Length==5&&failed.Issues.Any(i=>i.Path==bad)&&
                failed.Issues.All(i=>i.Path!=first),"Failed replacement identifies the attempted file");
            var good=Wav("repaired ü.wav",3000);
            var single=await Batch(()=>app.RetryImport(failed,failed.Issues.Single(i=>i.Path==bad),good));
            Check(single.Added==2&&single.Board==board&&app.Board=="Elsewhere"&&app.Pads.Single(p=>p.Source==good).Board==board&&
                single.Issues.Length==4&&failures.Skip(1).All(path=>single.Issues.Any(i=>i.Path==path)),
                "One replacement keeps other issues and the active view");
            Ignored(()=>app.RetryImport(initial),"Stale report ignored");
            Ignored(()=>app.RetryImport(single,failed.Issues.Single(i=>i.Path==bad)),"Foreign issue ignored");
            File.Delete(good);
            Wav(@"two\same.wav",4000);Wav("gone.wav",5000);
            var retry=await Batch(()=>app.RetryImport(single));
            Check(retry.Added==5&&retry.Duplicates==0&&retry.Issues.Single().Path==text&&app.Board=="Elsewhere"&&
                app.Pads.Count==prior+5&&app.Pads[prior].Id==id&&app.Pads.Skip(prior).All(p=>p.Board==board&&File.Exists(p.File)),
                "Retry all reads only unresolved paths and keeps successful copies");
            var done=await Batch(()=>app.RetryImport(retry,retry.Issues.Single(),locked));
            Check(done.Issues.Length==0&&done.Added==5&&done.Duplicates==1&&app.Pads.Count==prior+5,
                "Replacing with an existing sound counts one duplicate");
            Ignored(()=>app.RetryImport(done),"Completed report cannot run twice");
        }
        static async Task Folders(){
            string folder=Input("folder");
            Broken(@"folder\readme.txt");
            var empty=await Batch(()=>app.Import(new[]{folder}));
            Check(empty.Issues.Single().Folder&&empty.Issues.Single().Path==folder&&empty.Skipped==1&&empty.Added==0,
                "Unsupported-only folder can be retried");
            Wav(@"folder\nested\child.WAV",6000);
            string broken=Broken(@"folder\torn.wav");
            var found=await Batch(()=>app.RetryImport(empty));
            Check(found.Added==1&&found.Skipped==2&&found.Issues.Single().Path==broken&&!found.Issues.Single().Folder,
                "Folder retry discovers nested audio and identifies a damaged file");
            Wav(@"folder\torn.wav",7000);Wav(@"folder\unexpected.wav",8000);
            var fixedFile=await Batch(()=>app.RetryImport(found));
            Check(fixedFile.Added==2&&fixedFile.Duplicates==0&&fixedFile.Issues.Length==0&&!app.Pads.Any(p=>p.Name=="unexpected"),
                "A failed file retry never rescans a successful folder");
            string parent=Directory.CreateDirectory(Input("overlap")).FullName;
            string child=Path.Combine(parent,"sub");
            Wav(@"overlap\sub\ordered.wav",7650);
            var overlaps=await Batch(()=>app.Import(new[]{child,parent,child}));
            Check(overlaps.Added==1&&overlaps.Duplicates==0&&overlaps.Issues.Length==0,
                "Overlapping selected folders do not produce a false empty folder error");
            string bare=Directory.CreateDirectory(Input("empty")).FullName;
            var vacant=await Batch(()=>app.Import(new[]{bare}));
            Check(vacant.Issues.Single().Folder&&vacant.Skipped==0&&vacant.Added==0,"Empty folder has a fresh report");
            Ignored(()=>app.RetryImport(found),"New manual batch invalidates old retries");
            app.DismissImport(vacant);
            Check(app.LastImport==null,"Dismiss removes the report");
            Ignored(()=>app.RetryImport(vacant),"Dismissed report cannot change the library");
        }
        static async Task Scope(){
            var media=new Media(data);
            string staged=Wav("unpublished.wav",8500);
            File.Copy(staged,Path.Combine(media.Work,"working.wav"));
            int count=app.Pads.Count;
            var internalDirs=await Batch(()=>app.Import(new[]{media.Files,media.Work}));
            Check(internalDirs.Added==0&&internalDirs.Duplicates==0&&internalDirs.Skipped>=2&&app.Pads.Count==count,
                "Scanning Relay media and cache folders never imports internal files");
            string[] missing=Enumerable.Range(1,260).Select(n=>Input("lost-"+n+".wav")).ToArray();
            var many=await Batch(()=>app.Import(missing));
            Check(many.Added==0&&many.Issues.Length==missing.Length&&
                missing.OrderBy(p=>p).SequenceEqual(many.Issues.Select(i=>i.Path).OrderBy(p=>p)),
                "All failed paths remain available beyond the history file limit");
            var history=File.ReadAllText(Path.Combine(data,"Last import.txt"));
            Check(history.Contains("lost-1.wav")&&history.IndexOf(root,StringComparison.OrdinalIgnoreCase)<0,
                "Failure history lists names without full paths");
            var last=many.Issues.Single(i=>i.Path==missing.Last());
            var retry=await Batch(()=>app.RetryImport(many,last,staged));
            Check(retry.Added==1&&retry.Issues.Length==missing.Length-1&&retry.Issues.All(i=>i.Path!=last.Path),
                "A failure beyond the history file limit can be repaired individually");
        }
        static async Task Races(){
            string original=app.Board;
            app.SaveBoard("Target");
            string source=Wav("late.wav",9000);
            var switched=await Batch(()=>app.Import(new[]{source}),()=>app.SetBoard(original));
            Check(switched.Board=="Target"&&app.Board==original&&app.Pads.Single(p=>p.Source==source).Board=="Target",
                "Switching views during import preserves both view and destination");
            app.SetBoard("Target");
            var pad=app.Pads.Single(p=>p.Source==source);
            var copy=Wav("late copy.wav",9000);
            int count=app.Pads.Count;
            var collision=await Batch(()=>app.Import(new[]{copy}),()=>app.Duplicate(pad));
            Check(collision.Added==0&&collision.Duplicates==1&&app.Pads.Count==count+1&&app.Pads.Count(p=>p.Name=="late copy")==1,
                "Concurrent duplicate counted once at commit");
            foreach(bool rename in new[]{false,true}){
                string target=rename?"Rename":"Remove";
                app.SaveBoard(target);
                string file=Wav(target+".wav",rename?10000:11000);
                var media=new Media(data);
                var before=Directory.GetFiles(media.Files).OrderBy(p=>p).ToArray();
                var lost=await Batch(()=>app.Import(new[]{file}),()=>{
                    if(rename)app.RenameBoard(target,"Different");else app.DeleteBoard(target);
                });
                Check(!app.Boards.Contains(target)&&lost.Added==0&&lost.Issues.Single().Path==file&&!app.CanRetryHere(lost)&&
                    before.SequenceEqual(Directory.GetFiles(media.Files).OrderBy(p=>p)),target+" during import leaves no pad or orphan");
                app.SaveBoard(target);
                Ignored(()=>app.RetryImport(lost),"Reusing a removed board name does not redirect retries");
                var recovered=await Batch(()=>app.RetryImport(lost,board:original));
                Check(recovered.Added==1&&recovered.Issues.Length==0&&app.Pads.Single(p=>p.Source==file).Board==original&&app.Board==target,
                    "Explicit retry destination works without redirecting the view");
            }
        }
        static async Task Run(){
            Environment.SetEnvironmentVariable("RELAY_DATA",data);
            app=new Controller();app.Initialize(data,true);
            Check(app.LastImport==null&&Silent(),"Fresh simulated library");
            await Mixed();await Folders();await Scope();await Races();
            var ids=app.Pads.Select(p=>p.Id).ToArray();
            app.Shutdown();
            app=new Controller();app.Initialize(data,true);
            Check(app.LastImport==null&&ids.SequenceEqual(app.Pads.Select(p=>p.Id))&&app.Pads.All(p=>!p.Missing&&File.Exists(p.File))&&Silent(),
                "Saved pads reopen without retry paths or playback");
        }
    }
}
