using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Relay
{
    // Full paths are held by the local desktop for one manual batch. Never send
    // them to the phone, settings, activity log, pack or anonymous report.
    internal sealed class ImportIssue
    {
        internal readonly string Path, Reason;
        internal readonly bool Folder;
        internal ImportIssue(string path,string reason,bool folder=false){
            Path=path??"";Reason=reason;Folder=folder;
        }
        internal string Name{
            get{
                try{return System.IO.Path.GetFileName(Path.TrimEnd('\\','/'))??"";}
                catch(ArgumentException){return "";}
            }
        }
        internal string Line=>Name+" · "+Reason;
    }

    internal sealed class ImportReport
    {
        internal string Board;
        internal object Destination;
        internal int Added,Duplicates,Skipped;
        internal ImportIssue[] Issues;
    }

    public partial class Controller
    {
        internal ImportReport LastImport {get;private set;}
        readonly Dictionary<string,object> importDestinations=new Dictionary<string,object>();
        object ImportTarget(string board){
            if(!Boards.Contains(board))return null;
            object token;
            if(!importDestinations.TryGetValue(board,out token))importDestinations[board]=token=new object();
            return token;
        }
        void ForgetRemovedBoards(List<string> before){
            if(importDestinations.Count==0||before.SequenceEqual(Boards))return;
            foreach(string name in before.Except(Boards))importDestinations.Remove(name);
        }
        internal bool CanRetryHere(ImportReport report){
            return report!=null&&report.Destination!=null&&report.Destination==ImportTarget(report.Board);
        }
        internal void DismissImport(ImportReport report){
            if(LastImport!=report||State.Busy)return;
            LastImport=null;Refresh();
        }

        sealed class ImportScan
        {
            internal readonly List<string> Files=new List<string>();
            internal readonly List<ImportIssue> Errors=new List<ImportIssue>();
            internal readonly HashSet<string> Seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            internal int Skipped;
        }
        static bool PathProblem(Exception e){
            return e is IOException||e is UnauthorizedAccessException||e is ArgumentException||
                e is NotSupportedException||e is System.Security.SecurityException;
        }
        ImportScan ScanSelection(string[] selection){
            var scan=new ImportScan();
            foreach(string original in selection){
                Offline.Checkpoint();
                string path=original;
                try{
                    if(String.IsNullOrWhiteSpace(path))throw new ArgumentException();
                    path=Path.GetFullPath(path);
                    if(path.StartsWith(@"\\",StringComparison.Ordinal)||
                       new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network){
                        if(scan.Seen.Add(path))scan.Errors.Add(new ImportIssue(path,"Choose a file on a local disk."));
                        continue;
                    }
                    if(!scan.Seen.Add(path))continue;
                    if(!Directory.Exists(path)){
                        if(!Media.Extensions.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase)){
                            scan.Errors.Add(new ImportIssue(path,"Unsupported file type. Choose an audio or video file."));continue;
                        }
                        scan.Files.Add(path);
                        continue;
                    }
                }catch(Exception e)when(PathProblem(e)){
                    scan.Errors.Add(new ImportIssue(path,"Unsupported or missing media."));continue;
                }
                var dirs=new Stack<string>();dirs.Push(path);
                int errors=scan.Errors.Count;
                bool found=false;
                while(dirs.Count>0){
                    Offline.Checkpoint();
                    string dir=dirs.Pop();
                    try{
                        if(Below(dir,media.Files)||Below(dir,media.Work)||
                           (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0){
                            scan.Skipped++;continue;
                        }
                        foreach(var entry in new DirectoryInfo(dir).EnumerateFileSystemInfos()){
                            Offline.Checkpoint();
                            string full=entry.FullName;
                            try{
                                var attrs=entry.Attributes;
                                if((attrs&FileAttributes.ReparsePoint)!=0){scan.Skipped++;continue;}
                                if((attrs&FileAttributes.Directory)!=0){
                                    if(scan.Seen.Add(full))dirs.Push(full);
                                    else found=true; // Already covered by an explicitly selected subtree.
                                }else if(Media.Extensions.Contains(entry.Extension,StringComparer.OrdinalIgnoreCase)){
                                    found=true;
                                    if(scan.Seen.Add(full))scan.Files.Add(full);
                                }else scan.Skipped++;
                            }catch(Exception e)when(PathProblem(e)){
                                scan.Errors.Add(new ImportIssue(full,"Cannot read this file. Check access or close other editors."));
                            }
                        }
                    }catch(Exception e)when(PathProblem(e)){
                        scan.Errors.Add(new ImportIssue(dir,"Cannot read this folder. Check access and retry.",true));
                    }
                }
                if(!found&&scan.Errors.Count==errors)
                    scan.Errors.Add(new ImportIssue(path,"No supported audio found. Add files and retry.",true));
            }
            return scan;
        }

        public void Import(string[] paths){
            if(paths==null||paths.Length==0)return;
            if(paths.Length==1&&paths[0]!=null&&paths[0].EndsWith(".relaypack",StringComparison.OrdinalIgnoreCase)){
                ImportPack(paths[0]);return;
            }
            ImportSelection(paths.ToArray(),Destination(),null,null);
        }
        internal void RetryImport(ImportReport report,ImportIssue only=null,string replacement=null,string board=null){
            if(report==null||report!=LastImport||State.Busy||report.Issues.Length==0)return;
            if(only!=null&&!report.Issues.Contains(only))return;
            if(replacement!=null&&(only==null||only.Folder))return;
            if((board==null&&!CanRetryHere(report))||(board!=null&&!Boards.Contains(board))){
                Message("The destination changed. Choose a board and retry.");return;
            }
            string target=board??report.Board;
            if(only!=null&&report.Issues.Length>1&&(target!=report.Board||!CanRetryHere(report))){
                Message("Choose a destination for all remaining files.");return;
            }
            var paths=only==null?report.Issues.Select(x=>x.Path).ToArray():new[]{replacement??only.Path};
            ImportSelection(paths,target,report,only);
        }

        void ImportSelection(string[] paths,string board,ImportReport previous,ImportIssue only){
            var target=ImportTarget(board);
            string view=Board;
            ImportJob("Importing audio",async created=>{
                if(previous!=null&&previous!=LastImport)return;
                var scan=await Task.Run(()=>ScanSelection(paths));
                var decoded=new List<Pad>();
                int at=0;
                foreach(string file in scan.Files){
                    await Offline.Ready();
                    State.Activity="Importing "+(++at)+" / "+scan.Files.Count;Meters?.Invoke();
                    try{
                        var pad=await Task.Run(()=>media.Import(file,board,created));
                        pad.Color=Media.Palette[(at-1)%Media.Palette.Length];
                        decoded.Add(pad);
                    }catch(Exception e)when(PathProblem(e)||e is InvalidDataException||e is TimeoutException||e is System.ComponentModel.Win32Exception){
                        string reason=e.Message;
                        if(e is TimeoutException)reason="Audio decoder timed out.";
                        else if(e is System.ComponentModel.Win32Exception)reason="Restore RelayCodec.exe from the download.";
                        else if(!(e is InvalidDataException)&&reason!="Unsupported or missing media."&&
                            reason!="Could not save decoded audio. Check free space and folder access."&&
                            reason!="Asset failed verification."&&reason!="Cannot read this file. Check access or close other editors.")
                            reason="Check file access and available storage.";
                        scan.Errors.Add(new ImportIssue(file,reason));
                    }
                }
                if(closing)return;
                // Resolve races after the last await. A concurrent edit can
                // remove a board, introduce a duplicate, or change the view.
                int added=0,duplicates=0;
                bool writeFailed=false;
                if(target==null||target!=ImportTarget(board)){
                    foreach(var pad in decoded)scan.Errors.Add(new ImportIssue(pad.Source,"The destination changed. Choose a board and retry."));
                }else if(decoded.Count!=0){
                    var seen=new HashSet<string>(Pads.Where(x=>x.Board==board).Select(x=>x.Hash+"\n"+x.Name));
                    var batch=decoded.Where(p=>seen.Add(p.Hash+"\n"+p.Name)).ToList();
                    duplicates=decoded.Count-batch.Count;
                    if(batch.Count!=0){
                        if(Edit(()=>{
                            if(Board==view&&previous==null)Board=board;
                            foreach(var pad in batch){pad.Id=AllocatePadId();Pads.Add(pad);}
                        }))added=batch.Count;
                        else{
                            writeFailed=true;
                            foreach(var pad in batch)scan.Errors.Add(new ImportIssue(pad.Source,"Library unchanged. Check available storage and retry."));
                        }
                    }
                }
                var issues=scan.Errors;
                if(only!=null)issues.AddRange(previous.Issues.Where(x=>x!=only));
                // Totals describe one destination. Explicit recovery to a
                // different board starts fresh counts for that board.
                if(previous!=null&&target!=previous.Destination)previous=null;
                LastImport=new ImportReport{
                    Board=board,Destination=target,Added=added+(previous?.Added??0),
                    Duplicates=duplicates+(previous?.Duplicates??0),Skipped=scan.Skipped+(previous?.Skipped??0),
                    Issues=issues.ToArray()
                };
                RememberErrors(issues.Select(x=>x.Line));
                // Edit already posted the specific database fault. Keep it
                // visible and make the failed rows retriable in the report.
                if(writeFailed)return;
                Message(added+" added · "+duplicates+" duplicates · "+issues.Count+" failed"+(issues.Count>0?" · "+issues[0].Line:""));
            });
        }
    }
}
