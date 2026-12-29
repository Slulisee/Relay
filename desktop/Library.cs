using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Speech.Synthesis;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.IO.Compression;

namespace Relay
{
    public partial class Controller
    {
        int nextId=1;
        sealed class Snapshot { public List<string> Boards; public List<Pad> Pads; public string Current; }
        readonly List<Snapshot> history=new List<Snapshot>();
        static bool Virtual(string b){return b=="All sounds"||b=="Starred"||b=="Recent";}
        string Destination(){return Virtual(Board)?Boards[0]:Board;}
        Snapshot SnapshotNow(){return new Snapshot{Boards=Boards.ToList(),Pads=Pads.ToList(),Current=Board};}
        void WriteOrder(){
            db.Set("boards",Wire.Json(Boards));db.Set("order",Wire.Json(Pads.Select(p=>p.Id).ToArray()));
            Settings.SelectedBoard=Board;db.Set("settings",Wire.Json(Settings));
        }
        void Restore(Snapshot s){Boards=s.Boards;Pads=s.Pads;Board=Settings.SelectedBoard=s.Current;}
        void Edit(Action change,bool undo=false){
            var before=SnapshotNow();
            try{
                change();
                var old=before.Pads.ToDictionary(p=>p.Id);
                db.Tx(()=>{
                    foreach(var p in Pads){
                        Pad prev;
                        if(!old.TryGetValue(p.Id,out prev)||prev!=p)db.Put(p);
                        old.Remove(p.Id);
                    }
                    foreach(int id in old.Keys)db.Delete(id);
                    WriteOrder();
                });
                if(!undo){history.Add(before);if(history.Count>25)history.RemoveAt(0);}
                bag.Clear();HotkeysChanged?.Invoke();Refresh();Preload();
            }catch(Exception e){Restore(before);Message("Library unchanged · "+e.Message);}
        }
        public void Bulk(List<Pad> replacements,List<int> deletes){
            try{
                var byId=(replacements??new List<Pad>()).Select(x=>x.Clone()).ToDictionary(x=>x.Id);
                var remove=new HashSet<int>(deletes??new List<int>());
                foreach(var item in byId.Values){
                    Sanitize(item);
                    if(!Boards.Contains(item.Board))throw new InvalidDataException("Choose a destination board.");
                }
                var revised=Pads.Where(x=>!remove.Contains(x.Id)).Select(x=>byId.ContainsKey(x.Id)?byId[x.Id]:x).ToList();
                if(revised.Where(x=>!String.IsNullOrEmpty(x.Key)).GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))
                    throw new InvalidDataException("Two pads would share a shortcut.");
                foreach(var pad in Pads.Where(x=>remove.Contains(x.Id)))StopPad(pad);
                Edit(()=>Pads=revised);
            }catch(Exception e){Message(e.Message);}
        }
        public void Undo(){
            if(history.Count==0){Message("No pending library edit.");return;}
            var s=history.Last();history.RemoveAt(history.Count-1);Edit(()=>Restore(s),true);
        }
        public void SetBoard(string name){
            if(!Virtual(name)&&!Boards.Contains(name))return;
            Board=Settings.SelectedBoard=name;bag.Clear();if(db!=null)SaveSettings();Refresh();Preload();
        }
        public void SaveBoard(string name){
            var n=Media.SafeName(name);
            if(Virtual(n)||Boards.Any(x=>String.Equals(x,n,StringComparison.OrdinalIgnoreCase))){Message("That board name is in use.");return;}
            Edit(()=>{Boards.Add(n);Board=n;});
        }
        public void RenameBoard(string from,string to){
            var n=Media.SafeName(to);
            if(!Boards.Contains(from)||Virtual(n)||Boards.Exists(x=>x!=from&&x.Equals(n,StringComparison.OrdinalIgnoreCase))){Message("Choose a unique board name.");return;}
            Edit(()=>{
                Boards[Boards.IndexOf(from)]=n;
                for(int i=0;i<Pads.Count;i++)if(Pads[i].Board==from){var p=Pads[i].Clone();p.Board=n;Pads[i]=p;}
                if(Board==from)Board=n;
            });
        }
        public void DeleteBoard(string name){
            if(!Boards.Contains(name)||Boards.Count==1){Message("Keep at least one board.");return;}
            foreach(var p in Pads.Where(p=>p.Board==name))StopPad(p);
            Edit(()=>{Pads.RemoveAll(p=>p.Board==name);Boards.Remove(name);if(Board==name)Board=Boards[0];});
        }
        public void Move(Pad pad,int offset){
            var list=Pads.Where(p=>p.Board==pad.Board).ToList();int index=list.FindIndex(p=>p.Id==pad.Id);
            if(index<0)return;
            int dest=Math.Max(0,Math.Min(list.Count-1,index+offset));
            if(dest!=index)Edit(()=>{int i=Pads.IndexOf(list[dest]);Pads.Remove(list[index]);Pads.Insert(i,list[index]);});
        }
        internal static void Sanitize(Pad p){
            if(p.Duration<=0||p.Duration>14400||!Controller.Modes.Contains(p.Mode))throw new InvalidDataException("Invalid pad format.");
            p.Name=Media.SafeName(p.Name);p.Board=Media.SafeName(p.Board);
            p.Tags=p.Tags??"";p.Key=(p.Key??"").Trim();p.Group=(p.Group??"").Trim();p.Transcript=p.Transcript??"";
            if(p.Group.Length>128||p.Name.Length>128||p.Key.Length>80||p.Transcript.Length>65536||p.Tags.Length>1024)throw new InvalidDataException("Pad description exceeds text limits.");
            if(!Regex.IsMatch(p.Color??"","^#[a-fA-F0-9]{6}$"))p.Color=Media.Palette[0];
            p.GainDb=Wire.Clamp(p.GainDb,-60,12);p.Pan=Wire.Clamp(p.Pan,-1,1);
            p.FadeInMs=Wire.Clamp(p.FadeInMs,0,5000);p.FadeOutMs=Wire.Clamp(p.FadeOutMs,0,5000);
            p.Speed=Wire.Clamp(p.Speed,.25,4);p.Pitch=Wire.Clamp(p.Pitch,-12,12);
            p.CooldownMs=Wire.Clamp(p.CooldownMs,0,60000);
            p.MaxCopies=Math.Max(1,Math.Min(16,p.MaxCopies));
            if(p.SceneVoice<-1||p.SceneVoice>=Voices.Length)p.SceneVoice=-1;
            p.Start=Wire.Clamp(p.Start,0,p.Duration);p.End=Wire.Clamp(p.End,0,p.Duration);
            if(Media.Seconds(p)<1.0/48000)throw new InvalidDataException("Check the selected trim range and speed.");
            if(Media.Baked(p)&&Math.Max(Media.Seconds(p),Media.Seconds(p)*p.Speed)>Media.MaxBytes/384000d)throw new InvalidDataException("Trim pitch, speed and reverse edits to under 349 seconds.");
        }
        public void Save(Pad input){
            var p=input.Clone();var idx=Pads.FindIndex(x=>x.Id==p.Id);if(idx<0)return;
            try{
                Sanitize(p);
                if(!Boards.Contains(p.Board))throw new InvalidDataException("Choose a board.");
                if(p.Key!=""&&Pads.Any(x=>x.Id!=p.Id&&x.Key.Equals(p.Key,StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Another pad already uses this key.");
            }catch(Exception e){Message(e.Message);return;}
            Edit(()=>Pads[idx]=p);
        }
        public void Duplicate(Pad p){
            var n=p.Clone();n.Id=nextId++;n.Name=Media.SafeName(n.Name+" copy");n.Key="";n.Uses=0;n.LastUsed=0;
            Edit(()=>Pads.Insert(Pads.FindIndex(x=>x.Id==p.Id)+1,n));
        }
        public void Delete(Pad p){StopPad(p);Edit(()=>Pads.RemoveAll(x=>x.Id==p.Id));}
        public IEnumerable<Pad> Search(string query){
            query=(query??"").Trim();
            IEnumerable<Pad> items=Pads;
            if(query.Length==0){
                switch(Board){
                    case "All sounds":return Pads;
                    case "Starred":return Pads.Where(p=>p.Favorite);
                    case "Recent":return Pads.Where(p=>p.LastUsed>0).OrderByDescending(p=>p.LastUsed).Take(100);
                    default:return Pads.Where(p=>p.Board==Board);
                }
            }
            foreach(Match hit in Regex.Matches(query,"(?:[^\\s\"]+|\"[^\"]*\")+")){
                string term=hit.Value.Replace("\"","").ToLowerInvariant();
                string[] f=term.Split(new[]{':'},2);
                Func<string,bool> match=s=>s!=null&&s.IndexOf(f[1],StringComparison.OrdinalIgnoreCase)>=0;
                if(f.Length==2){
                    if(f[0]=="tag"){items=items.Where(p=>match(p.Tags));continue;}
                    if(f[0]=="board"){items=items.Where(p=>match(p.Board));continue;}
                    if(f[0]=="key"){items=items.Where(p=>String.Equals(p.Key,f[1],StringComparison.OrdinalIgnoreCase));continue;}
                    if(f[0]=="loop"){items=items.Where(p=>p.Mode.ToLowerInvariant().Contains("loop")==(f[1]=="true"));continue;}
                }
                double seconds;
                if(term.Length>1&&(term[0]=='<'||term[0]=='>')&&double.TryParse(term.Substring(1).TrimEnd('s'),NumberStyles.Float,CultureInfo.InvariantCulture,out seconds)){
                    items=items.Where(p=>term[0]=='<'?Media.Seconds(p)<seconds:Media.Seconds(p)>seconds);continue;
                }
                var ids=db!=null&&Pads.Count>500?db.Find(term):null;
                if(ids!=null)items=items.Where(p=>ids.Contains(p.Id));
                else items=items.Where(p=>Storage.Words(p).IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);
            }
            return items.OrderByDescending(p=>p.Favorite).ThenByDescending(p=>p.Name.Equals(query,StringComparison.OrdinalIgnoreCase)).ThenByDescending(p=>p.LastUsed).ThenByDescending(p=>p.Uses);
        }
        async void Job(string title,Func<Task> run){
            await jobs.WaitAsync();
            if(closing){jobs.Release();return;}
            State.Busy=true;State.Activity=title;Refresh();
            try{await run();}
            catch(Exception e){Message(e.GetBaseException().Message);}
            finally{State.Busy=false;State.Activity="";jobs.Release();Refresh();}
        }
        static IEnumerable<string> Expand(string root){
            if(File.Exists(root)){yield return root;yield break;}
            if(!Directory.Exists(root))yield break;
            var dirs=new Stack<string>();dirs.Push(root);
            while(dirs.Count>0){
                var current=dirs.Pop();
                string[] files;
                try{
                    files=Directory.GetFiles(current);
                    foreach(var d in Directory.EnumerateDirectories(current))
                        if((File.GetAttributes(d)&FileAttributes.ReparsePoint)==0)dirs.Push(d);
                }catch(UnauthorizedAccessException){continue;}
                foreach(var f in files)if(Media.Extensions.Contains(Path.GetExtension(f).ToLowerInvariant()))yield return f;
            }
        }
        public void Import(string[] paths){
            if(paths.Length==1&&paths[0].EndsWith(".relaypack",StringComparison.OrdinalIgnoreCase)){ImportPack(paths[0]);return;}
            string board=Destination();
            Job("Importing audio",async ()=>{
                var files=await Task.Run(()=>paths.SelectMany(Expand).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
                var batch=new List<Pad>();var errors=new List<string>();
                int at=0;
                foreach(string file in files){
                    if(closing)return;
                    State.Activity="Importing "+(++at)+" / "+files.Length;Meters?.Invoke();
                    try{
                        var p=await Task.Run(()=>media.Import(file,board));
                        p.Color=Media.Palette[(at-1)%Media.Palette.Length];
                        if(!Pads.Concat(batch).Any(x=>x.Board==board&&x.Hash==p.Hash&&x.Name==p.Name))batch.Add(p);
                    }catch(Exception e){errors.Add(Path.GetFileName(file)+" · "+e.Message);}
                }
                Append(batch,board);
                if(errors.Count>0)File.WriteAllLines(Path.Combine(Root,"Last import.txt"),errors);
                Message(batch.Count+" added · "+(files.Length-batch.Count-errors.Count)+" duplicates · "+errors.Count+" failed"+(errors.Count>0?" · "+errors[0]:""));
            });
        }
        void Append(List<Pad> list,string board){
            if(closing||list.Count==0)return;
            Edit(()=>{
                if(!Boards.Contains(board))Boards.Add(board);
                Board=board;
                foreach(var p in list){p.Id=nextId++;p.Board=board;Pads.Add(p);}
            });
        }
        public void Generate(string name){
            int id=Array.IndexOf(Effects,name);
            if(id<0)return;
            int seed=rng.Next();string board=Destination();
            Job("Synthesizing "+name,async ()=>{var p=await Task.Run(()=>media.Generate(id,board,seed));Append(new List<Pad>{p},board);});
        }
        public void Speak(string text,string voice,int rate){
            if(String.IsNullOrWhiteSpace(text)||text.Length>3000){Message("Use 1 to 3,000 characters for speech.");return;}
            string board=Destination();
            Job("Rendering speech",async ()=>{
                var p=await Task.Run(()=>{
                    string wav=media.Temp(".wav");
                    try{
                        using(var t=new SpeechSynthesizer()){
                            if(!String.IsNullOrWhiteSpace(voice))t.SelectVoice(voice);
                            t.Rate=Math.Max(-10,Math.Min(10,rate));t.SetOutputToWaveFile(wav);t.Speak(text);
                        }
                        return media.Import(wav,board);
                    }finally{if(File.Exists(wav))File.Delete(wav);}
                });
                p.Transcript=text;p.Name=Media.SafeName(text.Substring(0,Math.Min(40,text.Length)));p.Tags="speech";p.Source="";
                Append(new List<Pad>{p},board);
            });
        }
        public void Relink(Pad p,string path){
            Job("Checking replacement",async ()=>{
                var replacement=await Task.Run(()=>media.Import(path,p.Board));
                var copy=p.Clone();
                copy.Hash=replacement.Hash;copy.Peaks=replacement.Peaks;copy.File=replacement.File;
                copy.Missing=false;copy.Source=path;copy.Duration=replacement.Duration;
                copy.PeakDb=replacement.PeakDb;copy.Loudness=replacement.Loudness;
                if(copy.Start>=copy.Duration)copy.Start=0;if(copy.End>copy.Duration)copy.End=0;
                Save(copy);
            });
        }
        public void ExportClip(Pad p,string path){
            Job("Exporting WAV",async ()=>{await Task.Run(()=>media.Export(p,path));Message("Saved "+Path.GetFileName(path));});
        }
        sealed class Pack
        {
            public int Version;
            public string Board;
            public List<Pad> Pads;
            public Pack(){}
        }
        public void ExportPack(string path){
            var selected=Search("").Select(p=>p.Clone()).ToList();
            if(selected.Count==0){Message("This board is empty.");return;}
            string board=Board;
            Job("Packing board",async ()=>{
                await Task.Run(()=>WritePack(path,board,selected));
                Message("Board exported with embedded media.");
            });
        }
        internal void WritePack(string path,string board,List<Pad> selected){
            string temp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),".relay-"+Guid.NewGuid().ToString("N")+".tmp");
            try{
                var clean=new List<Pad>();
                foreach(var src in selected){
                    var p=src.Clone();p.File=p.Source=p.Key="";if(p.Artwork<0)p.Artwork=(p.Id-1)%8;p.Uses=0;p.LastUsed=0;p.Peaks=new float[0];clean.Add(p);
                }
                using(var fs=File.Open(temp,FileMode.CreateNew))
                using(var zip=new ZipArchive(fs,ZipArchiveMode.Create)){
                    var manifest=zip.CreateEntry("manifest.json");
                    using(var w=new StreamWriter(manifest.Open(),new UTF8Encoding(false)))w.Write(Wire.Json(new Pack{Version=1,Board=board,Pads=clean}));
                    foreach(string hash in clean.Select(p=>p.Hash).Distinct()){
                        using(var dest=zip.CreateEntry("Media/"+hash+".f32",CompressionLevel.Fastest).Open())
                        using(var src=File.OpenRead(media.Content(hash)))src.CopyTo(dest);
                    }
                }
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        public void ImportPack(string path){
            Job("Checking board",async ()=>{
                var contents=await Task.Run(()=>ReadPack(path));string board=contents.First().Board;
                int index=2;string name=board;
                while(Boards.Contains(name)||Virtual(name))name=board+" "+index++;
                Append(contents,name);
                Message("Imported "+contents.Count+" sounds · Assign hotkeys in the editor.");
            });
        }
        internal List<Pad> ReadPack(string path){
            using(var zip=ZipFile.OpenRead(path)){
                var entry=zip.GetEntry("manifest.json");
                if(entry==null||entry.Length>16*1024*1024||zip.Entries.Count>5001)throw new InvalidDataException("Invalid board manifest.");
                Pack pack;
                using(var reader=new StreamReader(entry.Open(),Encoding.UTF8))pack=Wire.Read<Pack>(reader.ReadToEnd());
                if(pack==null||pack.Version!=1||pack.Pads==null||pack.Pads.Count==0||pack.Pads.Count>5000)
                    throw new InvalidDataException("This board needs a compatible Relay version.");
                var valid=new HashSet<string>{"manifest.json"};long bytes=0;
                foreach(var p in pack.Pads) {media.Content(p.Hash);valid.Add("Media/"+p.Hash+".f32");}
                foreach(var e in zip.Entries){
                    if(!valid.Remove(e.FullName)||e.Length<=0||e.Length>Media.MaxAsset||(bytes+=e.Length)>8L*1024*1024*1024)
                        throw new InvalidDataException("Unsafe, duplicate or oversized board content.");
                }
                if(valid.Count!=0||pack.Pads.Select(p=>p.Id).Distinct().Count()!=pack.Pads.Count)throw new InvalidDataException("Incomplete board or duplicate pad identifiers.");
                var staged=new List<string>();
                try{
                    foreach(var g in pack.Pads.GroupBy(p=>p.Hash)){
                        var raw=zip.GetEntry("Media/"+g.Key+".f32");
                        string tmp=media.Temp(".f32");staged.Add(tmp);
                        using(var input=raw.Open())using(var output=File.Open(tmp,FileMode.CreateNew)){
                            var buffer=new byte[65536];int n;long written=0;
                            while((n=input.Read(buffer,0,buffer.Length))>0){if((written+=n)>raw.Length)throw new InvalidDataException("Invalid entry size.");output.Write(buffer,0,n);}
                        }
                        if(Media.Digest(tmp)!=g.Key||raw.Length%8!=0)throw new InvalidDataException("Damaged board media.");
                        var analysis=new Pad();Media.AnalyseFile(analysis,tmp);
                        foreach(var p in g){
                            p.Source="";p.Missing=false;p.File=media.Content(g.Key);p.Key="";p.Uses=0;p.LastUsed=0;
                            p.Board=Media.SafeName(pack.Board);p.Peaks=analysis.Peaks;p.Duration=analysis.Duration;
                            p.PeakDb=analysis.PeakDb;p.Loudness=analysis.Loudness;Sanitize(p);
                        }
                    }
                    foreach(string tmp in staged){
                        var hash=Media.Digest(tmp);var dest=media.Content(hash);
                        if(!File.Exists(dest))File.Move(tmp,dest);else if(Media.Digest(dest)!=hash)throw new IOException("Asset failed verification.");
                    }
                    return pack.Pads;
                }finally{foreach(string s in staged)if(File.Exists(s))File.Delete(s);}
            }
        }
    }
}
