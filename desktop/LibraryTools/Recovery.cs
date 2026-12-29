using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using static Relay.Ui;

namespace Relay
{
    // Recover exact decoded audio only. Never open an archive's database or
    // apply its manifests, paths, keyboard shortcuts, or controller settings.
    internal sealed class RecoveryPlan
    {
        internal readonly string Archive;
        internal readonly Dictionary<string,long> Files=new Dictionary<string,long>(StringComparer.Ordinal);
        internal readonly List<Pad> Affected=new List<Pad>();
        internal int Missing=>Absent.Count;
        internal readonly List<Pad> Absent=new List<Pad>();
        internal RecoveryPlan(string path){Archive=path;}
        static Dictionary<string,ZipArchiveEntry> Index(ZipArchive zip,CancellationToken cancel){
            var audio=new Dictionary<string,ZipArchiveEntry>(StringComparer.Ordinal);
            bool header=false;
            foreach(var entry in zip.Entries){
                cancel.ThrowIfCancellationRequested();
                var name=entry.FullName;
                if(!header&&(name=="Relay.db"||name=="manifest.json")&&entry.Length>0){header=true;continue;}
                if(name.Length!=74||!name.StartsWith("Media/",StringComparison.Ordinal)||
                    !name.EndsWith(".f32",StringComparison.Ordinal)||entry.Length<=0||
                    entry.Length%8!=0||entry.Length>Media.MaxAsset)throw Invalid();
                var id=name.Substring(6,64);
                Media.ValidateHash(id);
                if(audio.ContainsKey(id))throw Invalid();
                audio.Add(id,entry);
            }
            if(!header)throw Invalid();
            return audio;
        }
        static InvalidDataException Invalid()=>new InvalidDataException("This backup or board pack is incomplete or damaged.");
        internal static RecoveryPlan Inspect(string path,Media media,Pad[] pads,CancellationToken cancel){
            var plan=new RecoveryPlan(path);
            using(var zip=ZipFile.OpenRead(path)){
                var audio=Index(zip,cancel);
                var present=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var file in Directory.EnumerateFiles(media.Files,"*.f32")){
                    cancel.ThrowIfCancellationRequested();
                    if(file.EndsWith(".f32",StringComparison.OrdinalIgnoreCase))present.Add(Path.GetFileNameWithoutExtension(file));
                }
                foreach(var pad in pads){
                    cancel.ThrowIfCancellationRequested();
                    var id=pad.Hash;
                    if(present.Contains(id))continue;
                    plan.Absent.Add(pad);
                    if(!audio.TryGetValue(id,out var entry))continue;
                    plan.Files[id]=entry.Length;
                    plan.Affected.Add(pad);
                }
            }
            return plan;
        }

        // All bytes are checked before the first move. Work in a private cache
        // next to Media. A late destination collision never replaces a file.
        internal void Restore(Media media,HashSet<string> restored,CancellationToken cancel){
            var staged=new Dictionary<string,string>();
            try{
                using(var zip=ZipFile.OpenRead(Archive)){
                    var audio=Index(zip,cancel);
                    var block=new byte[65536];
                    foreach(var item in Files){
                        cancel.ThrowIfCancellationRequested();
                        if(!audio.TryGetValue(item.Key,out var entry)||entry.Length!=item.Value)throw Invalid();
                        if(File.Exists(media.Content(item.Key)))throw new IOException("The library changed. Scan again.");
                        var tmp=media.Temp(".repair");
                        using(var dest=File.Open(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                            staged.Add(item.Key,tmp);
                            using(var input=entry.Open()){
                                long remaining=entry.Length;
                                while(remaining>0){
                                    cancel.ThrowIfCancellationRequested();
                                    int n=input.Read(block,0,(int)Math.Min(remaining,block.Length));
                                    if(n==0)throw Invalid();
                                    dest.Write(block,0,n);remaining-=n;
                                }
                                if(input.ReadByte()!=-1)throw Invalid();
                            }
                        }
                        if(Media.Digest(tmp)!=item.Key)throw Invalid();
                    }
                }
                foreach(var pair in staged){
                    cancel.ThrowIfCancellationRequested();
                    File.Move(pair.Value,media.Content(pair.Key));
                    restored.Add(pair.Key);
                }
            }finally{
                foreach(var pair in staged)if(!restored.Contains(pair.Key)){
                    try{File.Delete(pair.Value);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
            }
        }
    }

    public partial class Controller
    {
        internal async Task<RecoveryPlan> InspectRecovery(string path,CancellationToken cancel){
            var snapshot=Pads.ToArray();
            var plan=await Task.Run(()=>RecoveryPlan.Inspect(path,media,snapshot,cancel),cancel);
            cancel.ThrowIfCancellationRequested();
            if(closing)throw new OperationCanceledException();
            // The folder may have changed since launch. Refresh the missing
            // filter even if the user decides to choose a different archive.
            foreach(var p in plan.Absent)p.Missing=true;
            if(plan.Absent.Any(p=>WantsReady(p.Id)))PrepareReady();
            Refresh();
            return plan;
        }
        internal async Task<int> RestoreMissing(RecoveryPlan plan,CancellationToken cancel){
            if(plan==null||plan.Files.Count==0)return 0;
            if(!jobs.Wait(0))throw new InvalidOperationException("Wait for the current job to finish.");
            var restored=new HashSet<string>(StringComparer.Ordinal);
            try{
                cancel.ThrowIfCancellationRequested();
                if(closing||State.Armed||State.Recording)throw new InvalidOperationException("Stop recording and disarm before recovery.");
                var current=new HashSet<Pad>(Pads);
                if(plan.Affected.Any(p=>!current.Contains(p)||!plan.Files.ContainsKey(p.Hash)))
                    throw new InvalidOperationException("The library changed. Scan again.");
                State.Busy=true;State.Activity="Recover missing audio";Refresh();
                await Task.Run(()=>plan.Restore(media,restored,cancel),cancel);
                return restored.Count;
            }finally{
                // Missing is derived on startup. A restored file must remain
                // available when undo brings back an earlier pad description.
                if(restored.Count!=0&&!closing){
                    var changed=new HashSet<Pad>(plan.Affected);
                    foreach(var row in Pads)if(row.Missing)changed.Add(row);
                    foreach(var snapshot in history)foreach(var row in snapshot.Pads)if(row.Missing)changed.Add(row);
                    foreach(var row in changed)if(restored.Contains(row.Hash))row.Missing=false;
                    if(changed.Any(p=>!p.Missing&&WantsReady(p.Id)))PrepareReady();
                }
                State.Busy=false;State.Activity="";jobs.Release();Refresh();
            }
        }
    }

    public sealed partial class MainWindow
    {
        void OpenRecovery(){
            var panel=PanelView("Recover missing audio");
            Add(panel,Note("Choose a Relay backup or board pack. Only missing audio with an exact match will be copied. Your settings and edits stay as they are."),0);
            var choose=Btn("Choose archive",null,"plus");
            Add(panel,choose);
            var details=Col();Add(panel,details);
            var missing=app.Pads.Where(p=>p.Missing).ToList();
            if(missing.Count==0)Add(details,Note("No missing sounds.",Muted));
            else{
                Add(details,Note(Loc.Text("Missing pads")+"   "+missing.Count,Ink,14));
                foreach(var item in missing.Take(5))Add(details,Loc.Raw(item.Name+"   ·   "+item.Board,13,Muted),6);
            }
            var status=Note("",Muted,12);
            var apply=Btn("Recover missing audio",null,"undo",Ink,Bg);
            var stop=Btn("Cancel",ClosePanel);
            Footer(Col(status,Space(Pair(stop,apply),0,8)));
            var cancel=new CancellationTokenSource();
            bool closed=false;
            RecoveryPlan plan=null;
            panelCleanup=()=>{closed=true;cancel.Cancel();};
            apply.IsEnabled=false;
            Action<string> report=text=>{if(!closed){status.Text=text;Ui.Announce(status);}};
            choose.Click+=async(s,e)=>{
                var dialog=new OpenFileDialog{Title=Loc.Text("Choose archive"),Filter="Relay|*.zip;*.relaypack",CheckFileExists=true};
                if(dialog.ShowDialog(this)!=true||closed)return;
                choose.IsEnabled=apply.IsEnabled=false;plan=null;details.Children.Clear();
                report("Checking archive…");
                try{
                    var found=await app.InspectRecovery(dialog.FileName,cancel.Token);
                    if(closed)return;
                    plan=found;
                    Add(details,Loc.Raw(Path.GetFileName(found.Archive),14,Ink,true),0);
                    Add(details,Note(Loc.Text("Missing pads")+"   "+found.Missing+"\n"+
                        Loc.Text("Exact matches")+"   "+found.Affected.Count+"\n"+
                        Loc.Text("Files to copy")+"   "+found.Files.Count+"   ·   "+(found.Files.Values.Sum()/1048576d).ToString("0.##")+" MiB"));
                    foreach(var p in found.Affected.Take(8))Add(details,Loc.Raw(p.Name+"   ·   "+p.Board,13,Muted),6);
                    if(found.Affected.Count>8)Add(details,Note("+ "+(found.Affected.Count-8)));
                    apply.IsEnabled=found.Files.Count>0;
                    report(found.Missing==0?"No missing sounds.":found.Files.Count==0?"No matching audio in this archive.":"Review the matches before copying.");
                }catch(OperationCanceledException){}
                catch(Exception ex){report(ex.GetBaseException().Message);}
                finally{if(!closed)choose.IsEnabled=true;}
            };
            apply.Click+=async(s,e)=>{
                if(plan==null||closed||!apply.IsEnabled)return;
                choose.IsEnabled=apply.IsEnabled=false;
                report("Checking and copying audio…");
                try{
                    int count=await app.RestoreMissing(plan,cancel.Token);
                    if(closed)return;
                    details.Children.Clear();
                    report(Loc.Text("Files recovered")+"   "+count);
                    Add(details,Btn("Show missing sounds",()=>{SelectBoard("All sounds");find.Text="missing:true";ClosePanel();},"search"));
                }catch(OperationCanceledException){}
                catch(Exception ex){report(ex.GetBaseException().Message);}
                finally{if(!closed)choose.IsEnabled=true;}
            };
        }
    }
}
