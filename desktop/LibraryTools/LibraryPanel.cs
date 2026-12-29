using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.IO.Compression;
using Microsoft.Win32;
using static Relay.Ui;

namespace Relay
{
    public partial class Controller
    {
        public Pad[] PlayingPads(){
            return entries.Values.Select(x=>x.Pad).GroupBy(p=>p.Id).Select(x=>x.First()).ToArray();
        }
        public string SupportReport(){
            return String.Join("\n",new[]{
                "Relay 0.2.1 · Windows "+Environment.OSVersion.Version,
                simulated?"Simulation":Settings.Standalone?"Standalone":"Voicemeeter",
                State.Attached?"Attached":"Disconnected",
                State.Rate+" Hz · "+State.Frames+" frames · "+Wire.F(State.CallbackUs)+" µs",
                "Misses "+State.Misses+" · Playing "+State.Playing+" · Worker "+State.Neural,
                "Armed "+State.Armed+" · Muted "+State.Muted+" · Monitor "+Settings.Monitor,
                "Pads "+Pads.Count+" · Missing "+Pads.Count(x=>x.Missing)
            });
        }
        internal async Task BackupLibrary(string file){
            string dbCopy=media.Temp(".db"),temp=Path.GetFullPath(file)+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                if(Below(Path.GetDirectoryName(Path.GetFullPath(file)),Root))throw new IOException("Choose a folder outside the Relay data folder.");
                SaveSettings(true);
                db.Backup(dbCopy);
                var hashes=Pads.Select(x=>x.Hash).Distinct().ToArray();
                await Task.Run(()=>{
                    using(var output=File.Open(temp,FileMode.CreateNew))
                    using(var zip=new ZipArchive(output,ZipArchiveMode.Create)){
                        zip.CreateEntryFromFile(dbCopy,"Relay.db",CompressionLevel.Fastest);
                        foreach(var hash in hashes){
                            if(closing)throw new OperationCanceledException();
                            var path=media.Content(hash);
                            using(var input=File.OpenRead(path)){
                                if(Media.Digest(path)!=hash)throw new InvalidDataException("Asset failed verification.");
                                using(var dest=zip.CreateEntry("Media/"+hash+".f32",CompressionLevel.NoCompression).Open())input.CopyTo(dest);
                            }
                        }
                    }
                    if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
                });
            }finally{
                if(File.Exists(temp))File.Delete(temp);
                if(File.Exists(dbCopy))File.Delete(dbCopy);
            }
        }
        public void BackupTo(string file){
            Job("Backing up library",async ()=>{await BackupLibrary(file);Message("Backup complete.");});
        }
    }

    public sealed partial class MainWindow
    {
        bool ConfirmPack(string board,List<Pad> pads){
            var known=new HashSet<string>(app.Pads.Select(x=>x.Hash));
            string message=Loc.Text("Import as a new board?")+"\n\n"+board+"\n"+
                Loc.Text("Sounds")+"   "+pads.Count+"\n"+
                Loc.Text("Already in library")+"   "+pads.Count(x=>known.Contains(x.Hash))+"\n"+
                Loc.Text("Text transcripts")+"   "+pads.Count(x=>!String.IsNullOrEmpty(x.Transcript))+"\n"+
                Loc.Text("Voice changes")+"   "+pads.Count(x=>x.SceneVoice>=0)+"\n\n"+
                String.Join("\n",pads.Take(6).Select(x=>"•   "+x.Name))+(pads.Count>6?"\n…":"")+"\n\n"+
                Loc.Text("Keys are cleared. Nothing plays automatically.");
            return Confirm(message);
        }
        void SaveQuery(string query){
            Prompt("Save search","Board name","",name=>{
                app.SaveSmart(name,query);
                if(app.IsSmart(app.Board)&&S.SmartBoards[app.Board]==query.Trim()){SelectBoard(app.Board);ClosePanel();}
            });
        }
        void OpenLibrary(){
            var panel=PanelView("Library tools");
            string board=app.Boards.Contains(app.Board)?app.Board:app.Boards[0];
            string current=app.IsSmart(app.Board)?app.Board:null;
            string initial=find.Text.Trim();
            if(current!=null&&initial.Length==0)initial=S.SmartBoards[current];
            var query=Entry(initial,"Search all sounds");query.MaxLength=512;
            Add(panel,Labeled("Saved search",Field(query)),2);
            Add(panel,Note("tag:radio <3s    ·    star:true    ·    missing:true\nboard:\"Sound FX\"    ·    folder:Game    ·    mode:loop"),5);
            Add(panel,Pair(Btn("Show results",()=>{SelectBoard("All sounds");find.Text=query.Text;ClosePanel();},"search"),
                Btn("Save search",()=>SaveQuery(query.Text),"plus",Ink,Bg)));
            if(current!=null){
                Add(panel,Loc.Raw(current,15,Ink,true));
                Add(panel,Pair(Btn("Update search",()=>{app.SaveSmart(current,query.Text,true);SelectBoard(current);OpenLibrary();}),
                    Btn("Remove search",()=>{if(Confirm("Remove saved search?")){app.RemoveSmart(current);SelectBoard(app.Board);OpenLibrary();}})));
            }
            Section(panel,"Board folders");
            var folder=Entry(app.FolderFor(board),"Folder name");folder.MaxLength=80;
            Add(panel,Pick("Board",app.Boards.ToList(),board,v=>{board=v;folder.Text=app.FolderFor(board);}));
            Add(panel,Labeled("Folder name",Field(folder)));
            Add(panel,Pair(Btn("Clear folder",()=>{app.PlaceBoard(board,"");folder.Clear();}),
                Btn("Apply folder",()=>app.PlaceBoard(board,folder.Text),null,Ink,Bg)));
            Section(panel,"Watch folders");
            Add(panel,Note("New files go to the board selected above. Scans pause during recording and live sends."));
            bool nested=false;
            Add(panel,Switch("Include subfolders",nested,v=>nested=v));
            Add(panel,Btn("Choose folder to watch",()=>{
                using(var f=new System.Windows.Forms.FolderBrowserDialog{Description=Loc.Text("Choose a folder of sounds"),ShowNewFolderButton=false}){
                    if(f.ShowDialog()==System.Windows.Forms.DialogResult.OK&&app.Watch(f.SelectedPath,board,nested))OpenLibrary();
                }
            },"plus"));
            if(S.WatchedFolders.Count>0){
                Add(panel,Switch("Pause for app profiles",S.PauseDuringGames,v=>{S.PauseDuringGames=v;app.SaveWatchers();}));
                foreach(var binding in S.WatchedFolders.ToArray()){
                    Add(panel,Loc.Raw(binding.Board,14,Ink,true),17);
                    Add(panel,Note(binding.Folder+(binding.Subfolders?@"\*":"")),4);
                    Add(panel,Pair(Switch("Paused",binding.Paused,v=>{binding.Paused=v;app.SaveWatchers();}),
                        Btn("Unwatch",()=>{S.WatchedFolders.Remove(binding);app.SaveWatchers();OpenLibrary();})));
                }
                var last=Note(app.LastWatchResult);
                Add(panel,Btn("Scan now",()=>app.ScanSoon(),"undo"));Add(panel,last);
                panelTick=()=>{if(last.Text!=app.LastWatchResult)last.Text=app.LastWatchResult;};
            }
            if(app.ImportFailures.Count>0){
                Section(panel,"Import problems");
                foreach(var item in app.ImportFailures.Take(20))Add(panel,Note(item));
            }
            Section(panel,"Private backup");
            Add(panel,Note("Includes your library, media and settings, including local paths. Keep this archive private."));
            Add(panel,Btn("Back up to ZIP",()=>{
                var f=new SaveFileDialog{FileName="Relay-"+DateTime.Now.ToString("yyyyMMdd-HHmm"),Filter="ZIP|*.zip",AddExtension=true,OverwritePrompt=true,DefaultExt=".zip"};
                if(f.ShowDialog(this)==true)app.BackupTo(f.FileName);
            }));
        }
        void OpenPlaying(){
            var panel=PanelView("Now playing");
            var rows=Col();Add(panel,rows,0);
            string last=null;
            panelTick=()=>{
                var pads=app.PlayingPads();
                string key=String.Join(",",pads.Select(p=>p.Id+"/"+app.IsPlaying(p)+"/"+app.IsPreview(p)));
                if(key==last)return;
                last=key;rows.Children.Clear();
                if(pads.Length==0)Add(rows,Note("Nothing is playing."));
                foreach(var p in pads){
                    Add(rows,Loc.Raw(p.Name,16,Ink,true),14);
                    string target=app.IsPlaying(p)&&p.LiveSend>0?Loc.Text("Live"):"";
                    if(app.IsPreview(p)||(app.IsPlaying(p)&&p.MonitorSend>0&&S.Monitor))target+="   "+Loc.Text("Monitor");
                    Add(rows,Note(p.Board+"   "+target.Trim()),2);
                    var stop=Btn("Stop this sound",()=>app.StopPad(p),"stop");
                    if(!String.IsNullOrEmpty(p.Group))Add(rows,Pair(stop,Btn("Stop group",()=>app.StopGroup(p))));
                    else Add(rows,stop);
                }
            };
            panelTick();Footer(Btn("Stop sounds",app.Stop,"stop"));
        }
    }
}
