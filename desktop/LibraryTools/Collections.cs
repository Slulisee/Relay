using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    public sealed class FolderImport
    {
        public string Folder="",Board="";
        public bool Subfolders,Paused;
        public FolderImport Clone(){return (FolderImport)MemberwiseClone();}
    }
    public sealed partial class Settings
    {
        public Dictionary<string,string> SmartBoards=new Dictionary<string,string>();
        public Dictionary<string,string> BoardFolders=new Dictionary<string,string>();
        public List<FolderImport> WatchedFolders=new List<FolderImport>();
        public bool PauseDuringGames=true;
    }
    public partial class Controller
    {
        public bool IsSmart(string name){return name!=null&&Settings.SmartBoards.ContainsKey(name);}
        public IEnumerable<string> BoardViews(){return Boards.Concat(Settings.SmartBoards.Keys);}
        public bool ReservedName(string name){return new[]{"All sounds","Starred","Recent"}.Contains(name,StringComparer.OrdinalIgnoreCase)||BoardViews().Any(s=>s.Equals(name,StringComparison.OrdinalIgnoreCase));}
        public string UniqueName(string proposed){
            string first=Media.SafeName(proposed), name=first;
            for(int i=2;ReservedName(name);++i){
                string tail=" "+i;
                name=first.Substring(0,Math.Min(128-tail.Length,first.Length))+tail;
            }
            return name;
        }
        public string FolderFor(string name){
            string f;return Settings.BoardFolders.TryGetValue(name,out f)?f:"";
        }
        public void PlaceBoard(string name,string folder){
            if(!Boards.Contains(name))return;
            Edit(()=>{
                if(string.IsNullOrWhiteSpace(folder))Settings.BoardFolders.Remove(name);
                else Settings.BoardFolders[name]=Media.SafeName(folder);
            });
        }
        public void SaveSmart(string name,string query,bool update=false){
            name=Media.SafeName(name);query=(query??"").Trim();
            if(query.Length==0||query.Length>512){Message("Enter a search of 1 to 512 characters.");return;}
            if(update?!IsSmart(name):ReservedName(name)){Message("Choose a unique board name.");return;}
            Edit(()=>{Settings.SmartBoards[name]=query;Board=name;});
        }
        public void RemoveSmart(string name){
            if(!IsSmart(name))return;
            Edit(()=>{Settings.SmartBoards.Remove(name);
                foreach(var k in Settings.AppBoards.Keys.ToArray())if(Settings.AppBoards[k]==name)Settings.AppBoards.Remove(k);
                if(Board==name)Board=Boards[0];});
        }
        void NormalizeCollections(){
            if(Settings.AppBoards==null)Settings.AppBoards=new Dictionary<string,string>();
            if(Settings.SmartBoards==null)Settings.SmartBoards=new Dictionary<string,string>();
            if(Settings.BoardFolders==null)Settings.BoardFolders=new Dictionary<string,string>();
            if(Settings.WatchedFolders==null)Settings.WatchedFolders=new List<FolderImport>();
            foreach(string k in Settings.SmartBoards.Keys.ToArray())
                if(new[]{"All sounds","Starred","Recent"}.Contains(k,StringComparer.OrdinalIgnoreCase)||Boards.Contains(k)||string.IsNullOrWhiteSpace(Settings.SmartBoards[k]))Settings.SmartBoards.Remove(k);
            Settings.WatchedFolders.RemoveAll(x=>x==null||string.IsNullOrEmpty(x.Folder)||!Boards.Contains(x.Board));
        }
        internal readonly List<string> ImportFailures=new List<string>();
        internal readonly List<string> WatchFailures=new List<string>();
        internal string LastWatchResult="";
        readonly List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
        DispatcherTimer watchTimer;
        long wakeAt,rescan;
        int watchEpoch;
        bool scanning;
        // Move transient failures behind the next batch without losing retry after a writer closes.
        readonly HashSet<string> retryLater=new HashSet<string>(StringComparer.Ordinal);
        const int Limit=12;
        static string CanonicalFolder(string path){
            if(string.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path)||path.StartsWith(@"\\",StringComparison.Ordinal))
                throw new IOException("Choose a local folder.");
            var d=new DirectoryInfo(Path.GetFullPath(path));
            if(d.Parent==null||!d.Exists||new DriveInfo(d.Root.FullName).DriveType==DriveType.Network)
                throw new IOException("Choose an existing folder on a local disk.");
            for(var item=d;item!=null;item=item.Parent)
                if((item.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Choose a folder without symbolic links.");
            return d.FullName.TrimEnd(Path.DirectorySeparatorChar);
        }
        static bool Below(string child,string parent){
            string c=Path.GetFullPath(child).TrimEnd('\\')+"\\";
            string p=Path.GetFullPath(parent).TrimEnd('\\')+"\\";
            return c.StartsWith(p,StringComparison.OrdinalIgnoreCase);
        }
        public bool Watch(string path,string board,bool recursive){
            try{
                string folder=CanonicalFolder(path);
                if(!Boards.Contains(board))throw new IOException("Choose a destination board.");
                if(Settings.WatchedFolders.Count>=Limit)throw new IOException("The limit is twelve watched folders.");
                if(Below(folder,Root)||Below(Root,folder))throw new IOException("Choose a folder outside the Relay data folder.");
                if(Settings.WatchedFolders.Any(x=>Below(folder,x.Folder)||Below(x.Folder,folder)))
                    throw new IOException("That folder overlaps another watched folder.");
                var item=new FolderImport{Folder=folder,Board=board,Subfolders=recursive};
                Settings.WatchedFolders.Add(item);
                try{SaveSettings(true);}catch{Settings.WatchedFolders.Remove(item);throw;}
                StartWatching();Refresh();return true;
            }catch(Exception e){Message(e.Message);return false;}
        }
        // A null pause request removes a watch. Keep existing filesystem
        // subscriptions and pending scans intact until the write commits.
        internal bool UpdateWatch(FolderImport binding,bool? paused){
            var folders=Settings.WatchedFolders;
            int index=folders.FindIndex(f=>f.Folder==binding.Folder&&f.Board==binding.Board&&f.Subfolders==binding.Subfolders);
            if(index<0)return false;
            var entry=folders[index];
            bool original=entry.Paused;
            if(paused.HasValue)entry.Paused=paused.Value;
            else folders.RemoveAt(index);
            try{SaveSettings(true);}
            catch(Exception e){
                if(paused.HasValue)entry.Paused=original;
                else folders.Insert(index,entry);
                Message(e.Message);return false;
            }
            StartWatching();Refresh();return true;
        }
        void SignalScan(){Interlocked.Exchange(ref wakeAt,time.ElapsedMilliseconds+1700);}
        public void ScanSoon(){Interlocked.Exchange(ref wakeAt,time.ElapsedMilliseconds+1);}
        void CloseWatchers(){
            ++watchEpoch;
            if(watchTimer!=null){watchTimer.Stop();watchTimer=null;}
            foreach(var w in watchers)w.Dispose();
            watchers.Clear();
        }
        void StartWatching(){
            CloseWatchers();
            if(!started||closing||Settings.WatchedFolders.All(x=>x.Paused))return;
            foreach(var binding in Settings.WatchedFolders.Where(x=>!x.Paused).Take(Limit)){
                try{
                    string dir=CanonicalFolder(binding.Folder);
                    if(Below(dir,Root)||Below(Root,dir))continue;
                    var w=new FileSystemWatcher(dir){IncludeSubdirectories=binding.Subfolders,
                        NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite|NotifyFilters.Size};
                    watchers.Add(w);
                    w.Changed+=(a,b)=>SignalScan();w.Created+=(a,b)=>SignalScan();
                    w.Renamed+=(a,b)=>SignalScan();w.Error+=(a,b)=>SignalScan();
                    w.EnableRaisingEvents=true;
                }catch(Exception e){LastWatchResult=e.Message;}
            }
            watchTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
            watchTimer.Tick+=(a,b)=>{if(ShouldScan())StartScan();};
            watchTimer.Start();SignalScan();rescan=time.ElapsedMilliseconds+60000;
        }
        bool ShouldScan(){
            long next=Interlocked.Read(ref wakeAt);
            return !scanning&&!Deferred()&&((next!=0&&time.ElapsedMilliseconds>=next)||time.ElapsedMilliseconds>=rescan);
        }
        bool Deferred(){return closing||State.Armed||State.Recording||State.Loopback||State.Busy||Offline.Paused;}
        async void StartScan(){try{await ScanFolders();}catch(Exception e){if(!closing)Message(e.Message);}}
        static string Stamp(FileInfo file){
            file.Refresh();
            return file.Length+"-"+file.LastWriteTimeUtc.Ticks;
        }
        sealed class PendingFile{public string File,Key,Stamp;public FolderImport Target;}
        static string WatchKey(string file,string board){
            return board+"\n"+file.ToUpperInvariant();
        }
        IEnumerable<string> WatchedFiles(string folder,bool nested){
            var pending=new Stack<string>();pending.Push(folder);
            while(pending.Count>0){
                if(Offline.Paused||closing)yield break;
                string dir=pending.Pop();
                if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
                foreach(var name in Directory.EnumerateFiles(dir)){
                    if(Offline.Paused||closing)yield break;
                    if(!Media.Extensions.Contains(Path.GetExtension(name).ToLowerInvariant()))continue;
                    if((File.GetAttributes(name)&(FileAttributes.ReparsePoint|FileAttributes.Temporary|FileAttributes.Hidden))==0)yield return name;
                }
                if(nested)foreach(var sub in Directory.EnumerateDirectories(dir))
                    if((File.GetAttributes(sub)&(FileAttributes.ReparsePoint|FileAttributes.Hidden))==0)pending.Push(sub);
            }
        }
        void RememberErrors(IEnumerable<string> lines){
            ImportFailures.Clear();ImportFailures.AddRange(lines.Take(250));
            try{File.WriteAllLines(Path.Combine(Root,"Last import.txt"),ImportFailures);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        internal async Task<int> ScanFolders(){
            if(scanning||Deferred()||!await jobs.WaitAsync(0))return 0;
            var created=new HashSet<string>();
            int epoch=watchEpoch;
            scanning=true;Interlocked.Exchange(ref wakeAt,0);
            rescan=time.ElapsedMilliseconds+60000;
            var failures=new List<string>();
            var batch=new List<Pad>();var done=new Dictionary<string,string>();
            try{
                var folders=Settings.WatchedFolders.Where(x=>!x.Paused&&Boards.Contains(x.Board)).Take(Limit).Select(x=>x.Clone()).ToArray();
                var known=db.WatchHistory();
                var candidates=await Task.Run(()=>{
                    var list=new List<PendingFile>();var delayed=new List<PendingFile>();
                    foreach(var rule in folders){
                        try{
                            string parent=CanonicalFolder(rule.Folder);
                            if(Below(parent,Root)||Below(Root,parent))continue;
                            foreach(string path in WatchedFiles(parent,rule.Subfolders)){
                                if(closing||Offline.Paused||epoch!=watchEpoch)return list;
                                string key=WatchKey(path,rule.Board),stamp=Stamp(new FileInfo(path)),previous;
                                if(known.TryGetValue(key,out previous)&&previous==stamp)continue;
                                var candidate=new PendingFile{File=path,Stamp=stamp,Key=key,Target=rule};
                                if(retryLater.Contains(key)){if(delayed.Count<128)delayed.Add(candidate);continue;}
                                list.Add(candidate);
                                if(list.Count>=129)return list;
                            }
                        }catch(Exception e){failures.Add(Path.GetFileName(rule.Folder)+" · "+e.Message);}
                    }
                    if(list.Count==0){
                        retryLater.Clear();
                        list.AddRange(delayed);
                    }else if(list.Count<128)list.AddRange(delayed.Take(128-list.Count));
                    return list;
                });
                if(candidates.Count>0)await Task.Delay(350);
                var seen=new HashSet<string>(Pads.Select(x=>x.Board+"\n"+x.Hash),StringComparer.Ordinal);
                foreach(var item in candidates.Take(128)){
                    if(Deferred()||epoch!=watchEpoch){SignalScan();return 0;}
                    try{
                        Pad pad=await Task.Run(()=>{
                            var f=new FileInfo(item.File);
                            if(!f.Exists||Stamp(f)!=item.Stamp)return null;
                            if((f.Attributes&FileAttributes.ReparsePoint)!=0)return null;
                            CanonicalFolder(f.DirectoryName);
                            using(var lease=File.Open(item.File,FileMode.Open,FileAccess.Read,FileShare.Read)){
                                if(Stamp(f)!=item.Stamp)return null;
                                var loaded=media.Import(item.File,item.Target.Board,created);
                                return Stamp(f)==item.Stamp?loaded:null;
                            }
                        });
                        if(pad==null){retryLater.Add(item.Key);SignalScan();continue;}
                        if(seen.Add(pad.Board+"\n"+pad.Hash)){
                            pad.Color=Media.Palette[(batch.Count+Pads.Count)%Media.Palette.Length];
                            batch.Add(pad);
                        }
                        retryLater.Remove(item.Key);done[item.Key]=item.Stamp;
                    }catch(Exception e){retryLater.Add(item.Key);failures.Add(Path.GetFileName(item.File)+" · "+e.Message);}
                }
                if(Deferred()||epoch!=watchEpoch){SignalScan();return 0;}
                if(done.Count>0){
                    bool ok=batch.Count>0?Edit(()=>{
                        foreach(var p in batch){p.Id=AllocatePadId();Pads.Add(p);}
                    },false,()=>db.RememberFiles(done)):true;
                    if(!ok)return 0;
                    if(batch.Count==0)db.Tx(()=>db.RememberFiles(done));
                }
                if(candidates.Count>=129)SignalScan();
                WatchFailures.Clear();WatchFailures.AddRange(failures.Take(250));
                if(failures.Count>0)RememberErrors(failures);
                LastWatchResult=DateTime.Now.ToString("HH:mm:ss")+"   +"+batch.Count+"   ·   "+failures.Count+" !";
                if(batch.Count>0||failures.Count>0)Message("Folder scan · "+LastWatchResult);
                return batch.Count;
            }finally{
                try{ReleaseUnusedImports(created);}
                finally{jobs.Release();scanning=false;}
            }
        }
    }
}
