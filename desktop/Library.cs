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
        // Deleted IDs can still be saved by a scene, controller or Stream Deck.
        // Keep the sequence outside undo snapshots, in the same commit as the rows.
        int nextId=1;
        int AllocatePadId(){
            if(nextId<1)throw new InvalidDataException("Invalid pad counter. Restore a known-good library backup.");
            if(nextId>=Storage.FirstPreviewId)throw new InvalidDataException("This library has no more pad identifiers.");
            return nextId++;
        }
        void LoadPadSequence(){
            var stored=db.ReadPadSequence();
            int floor=1;
            if(stored!=null&&(!int.TryParse(stored,NumberStyles.None,CultureInfo.InvariantCulture,out floor)||
                floor<1||floor>Storage.FirstPreviewId)){
                // Keep existing pads available. Never guess a lower counter.
                nextId=0;return;
            }
            nextId=Math.Max(floor,db.HighestPadId+1);
            // Old releases kept just the surviving rows. Count missing references
            // before NormalizeReady or any subsequent edit can discard them.
            void Reserve(int id){if(id>=nextId&&id<Storage.FirstPreviewId)nextId=id+1;}
            foreach(var scene in Settings.Scenes){
                Reserve(scene.ReleasePadId);
                foreach(var cue in scene.Cues){
                    if(cue.Kind=="Play"||cue.Kind=="Stop"||cue.Kind=="Ramp")Reserve(cue.Id);
                    if(cue.Kind=="Pick"&&cue.Choices!=null)foreach(int id in cue.Choices)Reserve(id);
                }
            }
            if(Settings.Setlists!=null)foreach(var list in Settings.Setlists){
                if(list?.Tracks==null)continue;
                foreach(var row in list.Tracks){
                    if(row==null)continue;
                    Reserve(row.Pad);
                    if(row.Alternates!=null)foreach(int id in row.Alternates)Reserve(id);
                }
            }
            foreach(var g in Settings.Gestures)if(g.Target=="Play pad"||g.Target=="Preview pad")Reserve(g.Id);
            if(Settings.ControlMap!=null)foreach(var value in Settings.ControlMap.Values){
                if(value!=null&&(value.StartsWith("pad/",StringComparison.Ordinal)||value.StartsWith("preview/",StringComparison.Ordinal))&&
                    int.TryParse(value.Substring(value.IndexOf('/')+1),out var id))Reserve(id);
            }
            if(Settings.ReadyPads!=null)foreach(int id in Settings.ReadyPads)Reserve(id);
            if(nextId>floor)SavePadSequence();
        }
        void SavePadSequence(){if(nextId>0)db.Set("nextPadId",nextId.ToString(CultureInfo.InvariantCulture));}
        sealed class Snapshot {
            public List<string> Boards;
            public List<Pad> Pads;
            public string Current;
            public Dictionary<string,string> Smart,Folders;
            public List<FolderImport> Watches;
            public Dictionary<string,string> Profiles;
        }
        readonly List<Snapshot> history=new List<Snapshot>();
        bool Virtual(string b){return IsSmart(b)||b=="All sounds"||b=="Starred"||b=="Recent";}
        string Destination(){return Virtual(Board)?Boards[0]:Board;}
        Snapshot SnapshotNow(){return new Snapshot{
            Boards=Boards.ToList(),Pads=Pads.ToList(),Current=Board,
            Smart=new Dictionary<string,string>(Settings.SmartBoards),Folders=new Dictionary<string,string>(Settings.BoardFolders),
            Watches=Settings.WatchedFolders.Select(x=>x.Clone()).ToList(),Profiles=new Dictionary<string,string>(Settings.AppBoards)
        };}
        void WriteOrder(){
            SavePadSequence();
            db.Set("boards",Wire.Json(Boards));db.Set("order",Wire.Json(Pads.Select(p=>p.Id).ToArray()));
            Settings.SelectedBoard=Board;db.Set("settings",Wire.Json(Settings));
        }
        void Restore(Snapshot s){
            Boards=s.Boards;Pads=s.Pads;Board=Settings.SelectedBoard=s.Current;
            Settings.SmartBoards=s.Smart;Settings.BoardFolders=s.Folders;
        }
        bool Edit(Action change,bool undo=false,Action commit=null){
            var before=SnapshotNow();
            int previousId=nextId;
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
                    WriteOrder();commit?.Invoke();
                });
                if(!undo){history.Add(before);if(history.Count>25)history.RemoveAt(0);}
            }catch(Exception e){
                nextId=previousId;
                Restore(before);Settings.WatchedFolders=before.Watches;Settings.AppBoards=before.Profiles;
                Message("Library unchanged · "+e.Message);return false;
            }
            // A scheduled fade must never run after its pad has been locked
            // or replaced. Keep unrelated scenes and failed edits untouched.
            if(activeScenes.Count!=0)CancelChangedAudioPlans();
            bag.Clear();HotkeysChanged?.Invoke();Refresh();Preload();
            return true;
        }
        public void Bulk(List<Pad> replacements,List<int> deletes){
            try{
                var byId=(replacements??new List<Pad>()).Select(x=>x.Clone()).ToDictionary(x=>x.Id);
                var remove=new HashSet<int>(deletes??new List<int>());
                var originals=Pads.ToDictionary(p=>p.Id);
                foreach(var item in byId.Values){
                    Pad prior;if(originals.TryGetValue(item.Id,out prior))KeepLockedMix(prior,item);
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
            var s=history.Last();
            bool boardChange=!Boards.SequenceEqual(s.Boards);
            var missing=new HashSet<string>(s.Boards.Concat(s.Smart.Keys).Except(BoardViews()));
            if(Edit(()=>{
                Restore(s);
                if(boardChange){
                    foreach(var f in Settings.WatchedFolders){
                        var old=s.Watches.FirstOrDefault(x=>x.Folder==f.Folder);
                        if(!Boards.Contains(f.Board)&&old!=null)f.Board=old.Board;
                    }
                    Settings.WatchedFolders.RemoveAll(x=>!Boards.Contains(x.Board));
                    foreach(var f in s.Watches.Where(x=>missing.Contains(x.Board))){
                        if(Settings.WatchedFolders.Count>=Limit||Settings.WatchedFolders.Any(x=>Below(f.Folder,x.Folder)||Below(x.Folder,f.Folder)))continue;
                        Settings.WatchedFolders.Add(f.Clone());
                    }
                }
                foreach(var kv in s.Profiles)
                    if(missing.Contains(kv.Value)&&!Settings.AppBoards.ContainsKey(kv.Key))Settings.AppBoards.Add(kv.Key,kv.Value);
                foreach(var k in Settings.AppBoards.Keys.ToArray()){
                    string prev;
                    if(!Boards.Contains(Settings.AppBoards[k])&&!Virtual(Settings.AppBoards[k])){
                        if(s.Profiles.TryGetValue(k,out prev)&&(Boards.Contains(prev)||Virtual(prev)))Settings.AppBoards[k]=prev;
                        else Settings.AppBoards.Remove(k);
                    }
                }
            },true)){
                history.RemoveAt(history.Count-1);
                if(boardChange)StartWatching();
            }
        }
        public void SetBoard(string name){
            if(!Virtual(name)&&!Boards.Contains(name))return;
            Board=Settings.SelectedBoard=name;bag.Clear();if(db!=null)SaveSettings();Refresh();Preload();
        }
        public void SaveBoard(string name){
            var n=Media.SafeName(name);
            if(ReservedName(n)){Message("That board name is in use.");return;}
            Edit(()=>{Boards.Add(n);Board=n;});
        }
        public void RenameBoard(string from,string to){
            var n=Media.SafeName(to);
            if(!Boards.Contains(from)||(from!=n&&ReservedName(n))){Message("Choose a unique board name.");return;}
            Edit(()=>{
                Boards[Boards.IndexOf(from)]=n;
                for(int i=0;i<Pads.Count;i++)if(Pads[i].Board==from){var p=Pads[i].Clone();p.Board=n;Pads[i]=p;}
                if(Board==from)Board=n;
                if(Settings.BoardFolders.ContainsKey(from)){
                    string folder=Settings.BoardFolders[from];Settings.BoardFolders.Remove(from);Settings.BoardFolders[n]=folder;
                }
                foreach(var f in Settings.WatchedFolders)if(f.Board==from)f.Board=n;
                foreach(var key in Settings.AppBoards.Keys.ToArray())if(Settings.AppBoards[key]==from)Settings.AppBoards[key]=n;
            });
            StartWatching();
        }
        public void DeleteBoard(string name){
            if(!Boards.Contains(name)||Boards.Count==1){Message("Keep at least one board.");return;}
            foreach(var p in Pads.Where(p=>p.Board==name))StopPad(p);
            Edit(()=>{
                Pads.RemoveAll(p=>p.Board==name);Boards.Remove(name);if(Board==name)Board=Boards[0];
                Settings.BoardFolders.Remove(name);Settings.WatchedFolders.RemoveAll(x=>x.Board==name);
                foreach(var key in Settings.AppBoards.Keys.ToArray())if(Settings.AppBoards[key]==name)Settings.AppBoards.Remove(key);
            });
            StartWatching();
        }
        public void Move(Pad pad,int offset){
            var list=Pads.Where(p=>p.Board==pad.Board).ToList();int index=list.FindIndex(p=>p.Id==pad.Id);
            if(index<0)return;
            int dest=Math.Max(0,Math.Min(list.Count-1,index+offset));
            if(dest!=index)Edit(()=>{int i=Pads.IndexOf(list[dest]);Pads.Remove(list[index]);Pads.Insert(i,list[index]);});
        }
        internal static void Sanitize(Pad p){
            SanitizePadMix(p);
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
        public void Save(Pad input){TrySavePad(input);}
        internal bool TrySavePad(Pad input){
            var p=input.Clone();var idx=Pads.FindIndex(x=>x.Id==p.Id);
            if(idx<0){Message("Missing pad");return false;}
            try{
                Sanitize(p);
                if(!Boards.Contains(p.Board))throw new InvalidDataException("Choose a board.");
                if(p.Key!=""&&Pads.Any(x=>x.Id!=p.Id&&x.Key.Equals(p.Key,StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Another pad already uses this key.");
            }catch(Exception e){Message(e.Message);return false;}
            return Edit(()=>Pads[idx]=p);
        }
        public void Duplicate(Pad p){
            var n=p.Clone();n.Name=Media.SafeName(n.Name+" copy");n.Key="";n.Uses=0;n.LastUsed=0;
            Edit(()=>{n.Id=AllocatePadId();Pads.Insert(Pads.FindIndex(x=>x.Id==p.Id)+1,n);});
        }
        public void Delete(Pad p){StopPad(p);Edit(()=>Pads.RemoveAll(x=>x.Id==p.Id));}
        // A missing three-character run rules a field out. A bit collision
        // only costs a normal substring check. Keep four small maps per row
        // instead of retaining duplicate filenames or a posting list per tag.
        static uint Runs(string s,int start=0){
            if(s==null)return 0;
            uint mask=0;
            for(int i=start+2;i<s.Length;i++){
                int key=((s[i-2]|32)*31+(s[i-1]|32))*17+(s[i]|32);
                mask|=1u<<(key^(key>>5));
            }
            return mask;
        }
        // The parser already lowercases each term. Compare its two ASCII forms
        // directly for short metadata rather than asking the runtime to fold
        // each field on every keystroke. Keep ordinal casing for all Unicode.
        sealed class SearchPattern
        {
            public readonly string Text;
            readonly string upper;
            public readonly bool Phrase;
            readonly uint required;
            static readonly string alphabet=new string(Enumerable.Range(0,128).Select(n=>(char)n).ToArray());
            readonly bool needsUnicode;
            internal SearchPattern(string text){
                Text=text;Phrase=text.IndexOf(' ')>=0;
                if(text.Length>64)return;
                if(text.All(c=>c<128)){upper=text.ToUpperInvariant();required=Runs(text);}
                // Ask the same runtime comparer about unusual case pairs.
                // Do this once per term and keep surrogate pairs on the full path.
                else if(!text.Any(char.IsSurrogate))
                    needsUnicode=text.Any(c=>c>=128&&alphabet.IndexOf(c.ToString(),StringComparison.OrdinalIgnoreCase)<0);
            }
            internal bool ExcludesAscii=>needsUnicode;
            internal bool Possible(uint mask)=>(mask&required)==required;
            internal bool CanVerify=>upper!=null&&Text.IndexOf('\0')<0;
            internal bool In(string field,bool ascii,int start=0){
                if(field==null)return false;
                if(ascii&&needsUnicode)return false;
                int last=field.Length-Text.Length;
                if(start>last)return false;
                if(Text.Length==0)return true;
                if(!ascii||upper==null)return field.IndexOf(Text,start,StringComparison.OrdinalIgnoreCase)>=0;
                char first=Text[0],cap=upper[0];
                for(int i=start;i<=last;i++){
                    char c=field[i];
                    if(c!=first&&c!=cap)continue;
                    int k=1;
                    while(k<Text.Length&&(field[i+k]==Text[k]||field[i+k]==upper[k]))k++;
                    if(k==Text.Length)return true;
                }
                return false;
            }
        }
        // Keep stable search rank separate from board order. The original pad
        // list and the score rows share immutable metadata until each edit.
        sealed class SearchRow
        {
            public Pad Pad;
            public int Position,Uses;
            public long Last;
            readonly int fileStart;
            internal readonly uint Tags,Board,Group,File;
            public readonly bool Loop,Ascii,LabelsAscii;
            public bool Favorite;
            public void ReadScore(){
                Last=Pad.LastUsed;Uses=Pad.Uses;Favorite=Pad.Favorite;
            }
            static bool ShortAscii(string value,int start=0){
                if(value==null)return true;
                if(value.Length-start>256)return false;
                for(int i=start;i<value.Length;i++)if(value[i]>=128||value[i]==0)return false;
                return true;
            }
            internal bool FileContains(SearchPattern term){
                if(!term.Possible(File))return false;
                var path=Pad.Source??"";
                return term.In(path,Ascii,Math.Min(fileStart,path.Length));
            }
            internal bool Contains(SearchPattern term){
                if(Ascii&&term.ExcludesAscii)return false;
                if(term.Phrase)return term.In(Storage.Words(Pad),false);
                return term.In(Pad.Board,Ascii)||term.In(Pad.Name,Ascii)||term.In(Pad.Transcript,Ascii)||
                    term.In(Pad.Tags,Ascii)||term.In(Pad.Key,Ascii)||FileContains(term);
            }
            public SearchRow(Pad p,int n){
                Pad=p;Position=n;
                // The path already owns the filename. A search must exclude
                // parent folders even when a quoted phrase spans fields.
                fileStart=(p.Source??"").Length-Storage.FileLabel(p.Source).Length;
                LabelsAscii=ShortAscii(p.Name)&&ShortAscii(p.Tags);
                Ascii=LabelsAscii&&ShortAscii(p.Transcript)&&ShortAscii(p.Board)&&
                    ShortAscii(p.Key)&&ShortAscii(p.Group)&&ShortAscii(p.Mode)&&ShortAscii(p.Source,fileStart);
                if(Ascii){
                    Tags=Runs(p.Tags);Board=Runs(p.Board);Group=Runs(p.Group);File=Runs(p.Source,fileStart);
                }else Tags=Board=Group=File=uint.MaxValue;
                Loop=(p.Mode??"").IndexOf("loop",StringComparison.OrdinalIgnoreCase)>=0;
                ReadScore();
            }
        }
        SearchRow[] catalog,rank;
        // A three-character prefix proven absent from every non-ASCII row
        // remains absent while refining a phrase on this catalog.
        string excludedPrefix;
        static int CompareSearch(SearchRow a,SearchRow b){
            int d=b.Favorite.CompareTo(a.Favorite);
            if(d==0)d=b.Last.CompareTo(a.Last);
            if(d==0)d=b.Uses.CompareTo(a.Uses);
            return d==0?a.Position.CompareTo(b.Position):d;
        }
        static readonly Comparer<SearchRow> SearchOrder=Comparer<SearchRow>.Create(CompareSearch);
        void MoveScore(SearchRow row){
            // Locate the old score before reading the new one. Position breaks
            // all ties, including several pads triggered on the same frame.
            int from=Array.BinarySearch(rank,row,SearchOrder);
            row.ReadScore();
            // Search the other rows as if the old entry had been removed.
            int lo=0,hi=rank.Length-1;
            while(lo<hi){
                int mid=lo+(hi-lo)/2;
                if(CompareSearch(rank[mid<from?mid:mid+1],row)<0)lo=mid+1;
                else hi=mid;
            }
            if(lo<from)Array.Copy(rank,lo,rank,lo+1,from-lo);
            else if(lo>from)Array.Copy(rank,from+1,rank,from,lo-from);
            rank[lo]=row;
        }
        void IndexSearch(){
            // Live counters can change after a pad has been triggered or a
            // setlist has run. Validate them even when metadata did not change.
            bool reorder=rank==null||catalog==null||catalog.Length!=Pads.Count;
            int moved=0;
            if(catalog==null||catalog.Length!=Pads.Count)Array.Resize(ref catalog,Pads.Count);
            for(int i=0;i<Pads.Count;i++){
                var p=Pads[i];var r=catalog[i];
                if(r==null||r.Pad!=p){catalog[i]=new SearchRow(p,i);reorder=true;}
                else if(r.Last!=p.LastUsed||r.Uses!=p.Uses||r.Favorite!=p.Favorite){
                    // Bound array shifts during a burst. Structural edits or a
                    // large batch still rebuild the complete order once.
                    if(!reorder&&moved++<64)MoveScore(r);
                    else{r.ReadScore();reorder=true;}
                }
            }
            if(reorder){
                excludedPrefix=null;
                rank=(SearchRow[])catalog.Clone();
                Array.Sort(rank,CompareSearch);
            }
        }
        internal void PrimeSearch(){
            if(Pads.Count<500)return;
            var owner=System.Windows.Threading.Dispatcher.CurrentDispatcher;
            var snapshot=Pads.ToArray();
            Task.Run(()=>{
                    var rows=new SearchRow[snapshot.Length];
                    for(int i=0;i<snapshot.Length;i++){
                        if((i&255)==0)Offline.Checkpoint();
                        rows[i]=new SearchRow(snapshot[i],i);
                    }
                    Offline.Checkpoint();
                    var sorted=(SearchRow[])rows.Clone();
                    Array.Sort(sorted,CompareSearch);
                    // The initial window may not yet have a synchronization context.
                    // Foreground searches can always build a current index first.
                    owner.BeginInvoke((Action)(()=>{
                        if(!closing&&rank==null){catalog=rows;rank=sorted;}
                    }));
            });
        }
        // Frequent words can force the trigram index to intersect many
        // common runs. Try a short, necessary substring, then verify each
        // candidate. Keep exact SQLite folding for all ambiguous text.
        Storage.SearchIds FindIndexed(string term){
            if(term.Length<6||term.Length>64||!db.Fts||char.IsDigit(term[0]))return db.Find(term);
            var pattern=new SearchPattern(term);
            if(!pattern.CanVerify||(pattern.Phrase&&term.Length<10))return db.Find(term);
            var candidates=db.Find(pattern.Phrase?term.Substring(term.Length-5):term.Substring(0,3));
            if(candidates==null)return db.Find(term);
            if(candidates.Count==0)return candidates;
            var result=new Storage.SearchIds();
            Storage.SearchIds prefix=null;
            string start=pattern.Phrase?term.Substring(0,3):null;
            bool excluded=start!=null&&excludedPrefix==start;
            int joined=0;
            foreach(var r in catalog){
                var p=r.Pad;
                if(!candidates.Contains(p.Id))continue;
                // A definite ASCII hit in the first two fields also counts
                // for rows with accents or long transcripts further along.
                if(r.LabelsAscii&&(pattern.In(p.Name,true)||pattern.In(p.Tags,true))){
                    result.Add(p.Id);continue;
                }
                if(!r.Ascii){
                    if(!pattern.Phrase)return db.Find(term);
                    if(excluded)continue;
                    if(prefix==null){
                        prefix=db.Find(start);
                        if(prefix==null||prefix.Contains(p.Id))return db.Find(term);
                        excluded=!catalog.Any(other=>!other.Ascii&&prefix.Contains(other.Pad.Id));
                        if(excluded)excludedPrefix=start;
                    }else if(prefix.Contains(p.Id))return db.Find(term);
                    continue;
                }
                if(pattern.In(p.Transcript,true)||pattern.In(p.Board,true)||pattern.In(p.Key,true)||
                    r.FileContains(pattern)){result.Add(p.Id);continue;}
                // A phrase can span fields. Bound temporary strings if the
                // suffix happens to be much more common than the phrase.
                if(pattern.Phrase){
                    if(++joined>128)return db.Find(term);
                    if(pattern.In(Storage.Words(p),true))result.Add(p.Id);
                }
            }
            return result;
        }
        public IEnumerable<Pad> Search(string query){
            query=(query??"").Trim();
            if(query.Length==0&&IsSmart(Board))query=Settings.SmartBoards[Board];
            if(query.Length==0){
                switch(Board){
                    case "All sounds":return Pads;
                    case "Starred":return Pads.Where(p=>p.Favorite);
                    case "Recent":return Pads.Where(p=>p.LastUsed>0).OrderByDescending(p=>p.LastUsed).Take(100);
                    default:return Pads.Where(p=>p.Board==Board);
                }
            }
            IndexSearch();
            IEnumerable<SearchRow> items=rank;
            int capacity=0;
            foreach(Match hit in Regex.Matches(query,"(?:[^\\s\"]+|\"[^\"]*\")+")){
                string term=hit.Value.Replace("\"","").ToLowerInvariant();
                string[] f=term.Split(new[]{':'},2);
                if(f.Length==2){
                    var value=new SearchPattern(f[1]);
                    if(f[0]=="tag"){items=items.Where(r=>value.Possible(r.Tags)&&value.In(r.Pad.Tags,r.Ascii));continue;}
                    if(f[0]=="board"){items=items.Where(r=>value.Possible(r.Board)&&value.In(r.Pad.Board,r.Ascii));continue;}
                    if(f[0]=="key"){items=items.Where(r=>String.Equals(r.Pad.Key,f[1],StringComparison.OrdinalIgnoreCase));continue;}
                    if(f[0]=="loop"){items=items.Where(r=>r.Loop==(f[1]=="true"));continue;}
                    if(f[0]=="star"){items=items.Where(r=>r.Pad.Favorite==(f[1]=="true"));continue;}
                    if(f[0]=="missing"){items=items.Where(r=>r.Pad.Missing==(f[1]=="true"));continue;}
                    if(f[0]=="group"){items=items.Where(r=>value.Possible(r.Group)&&value.In(r.Pad.Group,r.Ascii));continue;}
                    if(f[0]=="file"){items=items.Where(r=>r.FileContains(value));continue;}
                    if(f[0]=="folder"){items=items.Where(r=>value.In(FolderFor(r.Pad.Board),false));continue;}
                    if(f[0]=="mode"){items=items.Where(r=>value.In(r.Pad.Mode,r.Ascii));continue;}
                }
                double seconds;
                if(term.Length>1&&(term[0]=='<'||term[0]=='>')&&double.TryParse(term.Substring(1).TrimEnd('s'),NumberStyles.Float,CultureInfo.InvariantCulture,out seconds)){
                    items=items.Where(r=>term[0]=='<'?Media.Seconds(r.Pad)<seconds:Media.Seconds(r.Pad)>seconds);continue;
                }
                var ids=db!=null&&Pads.Count>500?FindIndexed(term):null;
                if(ids!=null){
                    // A single indexed term gives the exact answer size. Avoid
                    // repeatedly growing a large result buffer on the UI thread.
                    if(hit.Length==query.Length)capacity=Math.Min(ids.Count,rank.Length);
                    items=items.Where(r=>ids.Contains(r.Pad.Id));
                }
                else {
                    var pattern=new SearchPattern(term);
                    if(hit.Length==query.Length&&term.Length<3&&!pattern.ExcludesAscii&&
                        catalog.Length>500&&catalog.Length<=65536){
                        // Short terms bypass SQLite and may match every pad.
                        // Walk metadata in catalog order, then use an 8 KiB
                        // position map to allocate the ranked result just once.
                        var positions=new Storage.SearchIds();
                        foreach(var row in catalog)if(row.Contains(pattern))positions.Add(row.Position);
                        capacity=positions.Count;
                        items=items.Where(r=>positions.Contains(r.Position));
                    }else items=items.Where(r=>r.Contains(pattern));
                }
            }
            var matches=new List<Pad>(capacity);List<Pad> favorite=null,ordinary=null;
            int split=0;
            foreach(var r in items){
                var p=r.Pad;
                if(String.Equals(p.Name,query,StringComparison.OrdinalIgnoreCase)){
                    if(p.Favorite)(favorite??(favorite=new List<Pad>())).Add(p);
                    else (ordinary??(ordinary=new List<Pad>())).Add(p);
                }else{matches.Add(p);if(p.Favorite)split++;}
            }
            if(ordinary!=null)matches.InsertRange(split,ordinary);
            if(favorite!=null)matches.InsertRange(0,favorite);
            return matches;
        }
        async void Job(string title,Func<Task> run){
            await jobs.WaitAsync();
            if(closing){jobs.Release();return;}
            State.Busy=true;State.Activity=title;Refresh();
            try{await Offline.Ready();await run();}
            catch(OperationCanceledException)when(closing){}
            catch(Exception e){Message(e.GetBaseException().Message);}
            finally{State.Busy=false;State.Activity="";jobs.Release();Refresh();}
        }
        // Track only files this job actually moved. The same content may
        // already belong to a different board, a missing pad or an undo entry.
        void ReleaseUnusedImports(HashSet<string> created){
            if(created.Count==0)return;
            foreach(var pad in Pads){
                created.Remove(pad.Hash);
                if(created.Count==0)return;
            }
            foreach(var snapshot in history)foreach(var pad in snapshot.Pads){
                created.Remove(pad.Hash);
                if(created.Count==0)return;
            }
            foreach(string hash in created){
                try{File.Delete(media.Content(hash));}
                catch(Exception e)when(e is IOException||e is UnauthorizedAccessException){
                    if(!closing)Message("Could not remove unused audio · "+e.Message);
                }
            }
        }
        void ImportJob(string title,Func<HashSet<string>,Task> run){
            Job(title,async ()=>{
                var created=new HashSet<string>();
                try{await run(created);}
                finally{ReleaseUnusedImports(created);}
            });
        }
        IEnumerable<string> Expand(string root){
            Offline.Checkpoint();
            if(File.Exists(root)){yield return root;yield break;}
            if(!Directory.Exists(root))yield break;
            var dirs=new Stack<string>();dirs.Push(root);
            while(dirs.Count>0){
                Offline.Checkpoint();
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
            ImportJob("Importing audio",async created=>{
                var files=await Task.Run(()=>paths.SelectMany(Expand).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
                var batch=new List<Pad>();var errors=new List<string>();
                int at=0;var seen=new HashSet<string>(Pads.Where(x=>x.Board==board).Select(x=>x.Hash+"\n"+x.Name));
                foreach(string file in files){
                    await Offline.Ready();
                    State.Activity="Importing "+(++at)+" / "+files.Length;Meters?.Invoke();
                    try{
                        var p=await Task.Run(()=>media.Import(file,board,created));
                        p.Color=Media.Palette[(at-1)%Media.Palette.Length];
                        if(seen.Add(p.Hash+"\n"+p.Name))batch.Add(p);
                    }catch(Exception e){errors.Add(Path.GetFileName(file)+" · "+e.Message);}
                }
                if(batch.Count!=0&&!Append(batch,board))return;
                RememberErrors(errors);
                Message(batch.Count+" added · "+(files.Length-batch.Count-errors.Count)+" duplicates · "+errors.Count+" failed"+(errors.Count>0?" · "+errors[0]:""));
            });
        }
        bool Append(List<Pad> list,string board){
            if(closing||list.Count==0)return false;
            return Edit(()=>{
                if(!Boards.Contains(board))Boards.Add(board);
                Board=board;
                foreach(var p in list){p.Id=AllocatePadId();p.Board=board;Pads.Add(p);}
            });
        }
        public void Generate(string name){
            int id=Array.IndexOf(Effects,name);
            if(id<0)return;
            int seed=rng.Next();string board=Destination();
            ImportJob("Synthesizing "+name,async created=>{var p=await Task.Run(()=>media.Generate(id,board,seed,created));Append(new List<Pad>{p},board);});
        }
        public void Speak(string text,string voice,int rate){
            if(String.IsNullOrWhiteSpace(text)||text.Length>3000){Message("Use 1 to 3,000 characters for speech.");return;}
            string board=Destination();
            ImportJob("Rendering speech",async created=>{
                var p=await Task.Run(()=>{
                    string wav=media.Temp(".wav");
                    try{
                        using(var t=new SpeechSynthesizer()){
                            if(!String.IsNullOrWhiteSpace(voice))t.SelectVoice(voice);
                            t.Rate=Math.Max(-10,Math.Min(10,rate));t.SetOutputToWaveFile(wav);t.Speak(text);
                        }
                        return media.Import(wav,board,created);
                    }finally{if(File.Exists(wav))File.Delete(wav);}
                });
                p.Transcript=text;p.Name=Media.SafeName(text.Substring(0,Math.Min(40,text.Length)));p.Tags="speech";p.Source="";
                Append(new List<Pad>{p},board);
            });
        }
        public void Relink(Pad p,string path){
            ImportJob("Checking replacement",async created=>{
                var replacement=await Task.Run(()=>media.Import(path,p.Board,created));
                var copy=p.Clone();
                copy.Hash=replacement.Hash;copy.Peaks=replacement.Peaks;copy.File=replacement.File;
                copy.Missing=false;copy.Source=path;copy.Duration=replacement.Duration;
                copy.PeakDb=replacement.PeakDb;copy.Loudness=replacement.Loudness;
                if(copy.Start>=copy.Duration)copy.Start=0;if(copy.End>copy.Duration)copy.End=0;
                Save(copy);
            });
        }
        public void ExportClip(Pad p,string path){
            Job("Exporting WAV",async ()=>{await Offline.Track(Task.Run(()=>media.Export(p,path,Offline)));Message("Saved "+Path.GetFileName(path));});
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
                await Offline.Track(Task.Run(()=>WritePack(path,board,selected)));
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
                byte[] json=Encoding.UTF8.GetBytes(Wire.Json(new Pack{Version=1,Board=board,Pads=clean}));
                if(clean.Count==0||clean.Count>5000||json.Length>16*1024*1024||
                   clean.Select(x=>x.Hash).Distinct().Sum(hash=>new FileInfo(media.Content(hash)).Length)+json.Length>8L*1024*1024*1024)
                    throw new InvalidDataException("Split this board into smaller packs.");
                using(var fs=File.Open(temp,FileMode.CreateNew))
                using(var zip=new ZipArchive(fs,ZipArchiveMode.Create)){
                    var manifest=zip.CreateEntry("manifest.json");
                    using(var w=manifest.Open())w.Write(json,0,json.Length);
                    foreach(string hash in clean.Select(p=>p.Hash).Distinct()){
                        Offline.Checkpoint();
                        using(var dest=zip.CreateEntry("Media/"+hash+".f32",CompressionLevel.Fastest).Open())
                        using(var src=File.OpenRead(media.Content(hash))){
                            if(src.Length<=0||src.Length>Media.MaxAsset||Media.Digest(media.Content(hash))!=hash)
                                throw new IOException("Asset failed verification.");
                            src.CopyTo(dest);
                        }
                    }
                }
                Offline.Checkpoint();
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        internal Func<string,List<Pad>,bool> ReviewPack;
        public void ImportPack(string path){
            Job("Checking board",async ()=>{await ReviewImport(path);});
        }
        internal async Task<bool> ReviewImport(string path){
            var files=new Dictionary<string,string>();
            var created=new HashSet<string>();
            try{
                var contents=await Task.Run(()=>ReadPack(path,files));
                string name=UniqueName(contents.First().Board);
                if(closing||ReviewPack==null||!ReviewPack(name,contents))return false;
                await Task.Run(()=>CommitMedia(files,created));
                if(closing||ReservedName(name))return false;
                if(!Append(contents,name))return false;
                Message("Imported "+contents.Count+" sounds · Assign hotkeys in the editor.");
                return true;
            }finally{
                ReleaseUnusedImports(created);
                foreach(var tmp in files.Keys)if(File.Exists(tmp))File.Delete(tmp);
            }
        }
        void CommitMedia(Dictionary<string,string> files,HashSet<string> created=null){
            foreach(var pair in files){
                Offline.Checkpoint();
                string dest=media.Content(pair.Value);
                if(Media.Digest(pair.Key)!=pair.Value)throw new IOException("Asset changed during review.");
                if(!File.Exists(dest)){File.Move(pair.Key,dest);created?.Add(pair.Value);}
                else if(Media.Digest(dest)!=pair.Value)throw new IOException("Asset failed verification.");
            }
        }
        internal List<Pad> ReadPack(string path,Dictionary<string,string> prepared=null){
            using(var zip=ZipFile.OpenRead(path)){
                var entry=zip.GetEntry("manifest.json");
                if(entry==null||entry.Length>16*1024*1024||zip.Entries.Count>5001)throw new InvalidDataException("Invalid board manifest.");
                Pack pack;
                using(var input=entry.Open()){
                    byte[] data=new byte[(int)entry.Length];int read=0,n;
                    while(read<data.Length&&(n=input.Read(data,read,data.Length-read))!=0)read+=n;
                    if(read!=data.Length||input.ReadByte()!=-1)throw new InvalidDataException("Invalid manifest size.");
                    pack=Wire.Read<Pack>(new UTF8Encoding(false,true).GetString(data).TrimStart('\ufeff'));
                }
                if(pack==null||pack.Version!=1||pack.Pads==null||pack.Pads.Count==0||pack.Pads.Count>5000)
                    throw new InvalidDataException("This board needs a compatible Relay version.");
                var valid=new HashSet<string>{"manifest.json"};long bytes=0;
                foreach(var p in pack.Pads) {media.Content(p.Hash);valid.Add("Media/"+p.Hash+".f32");}
                foreach(var e in zip.Entries){
                    if(!valid.Remove(e.FullName)||e.Length<=0||e.Length>Media.MaxAsset||(bytes+=e.Length)>8L*1024*1024*1024)
                        throw new InvalidDataException("Unsafe, duplicate or oversized board content.");
                }
                if(valid.Count!=0||pack.Pads.Select(p=>p.Id).Distinct().Count()!=pack.Pads.Count)throw new InvalidDataException("Incomplete board or duplicate pad identifiers.");
                var staged=new Dictionary<string,string>();
                try{
                    foreach(var g in pack.Pads.GroupBy(p=>p.Hash)){
                        Offline.Checkpoint();
                        var raw=zip.GetEntry("Media/"+g.Key+".f32");
                        string tmp=media.Temp(".f32");staged.Add(tmp,g.Key);
                        using(var input=raw.Open())using(var output=File.Open(tmp,FileMode.CreateNew)){
                            var buffer=new byte[65536];int n;long written=0;
                            while((n=input.Read(buffer,0,buffer.Length))>0){if((written+=n)>raw.Length)throw new InvalidDataException("Invalid entry size.");output.Write(buffer,0,n);}
                        }
                        if(new FileInfo(tmp).Length!=raw.Length||Media.Digest(tmp)!=g.Key||raw.Length%8!=0)throw new InvalidDataException("Damaged board media.");
                        var analysis=new Pad();Media.AnalyseFile(analysis,tmp);
                        foreach(var p in g){
                            p.Source="";p.Missing=false;p.File=media.Content(g.Key);p.Key="";p.Uses=0;p.LastUsed=0;
                            p.Board=Media.SafeName(pack.Board);p.Peaks=analysis.Peaks;p.Duration=analysis.Duration;
                            p.PeakDb=analysis.PeakDb;p.Loudness=analysis.Loudness;Sanitize(p);
                        }
                    }
                    if(prepared==null)CommitMedia(staged);
                    else{
                        foreach(var pair in staged)prepared.Add(pair.Key,pair.Value);
                        staged.Clear();
                    }
                    return pack.Pads;
                }finally{foreach(string s in staged.Keys)if(File.Exists(s))File.Delete(s);}
            }
        }
    }
}
