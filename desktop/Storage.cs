using System;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.IO;

namespace Relay
{
    internal static class Wire
    {
        public static string Json(object o) {return new JavaScriptSerializer {MaxJsonLength=16*1024*1024}.Serialize(o);}
        public static T Read<T>(string text) {return new JavaScriptSerializer {MaxJsonLength=16*1024*1024}.Deserialize<T>(text);}
        public static string F(double v){return v.ToString("0.######",CultureInfo.InvariantCulture);}
        public static double Clamp(double x,double lo,double hi){return double.IsNaN(x)||double.IsInfinity(x)?lo:Math.Min(hi,Math.Max(lo,x));}
    }

    // Built into Windows 10 and 11. One owner at a time. Desktop startup may
    // lend the connection to Load until its worker has joined.
    internal sealed class Storage : IDisposable
    {
        const string Lib="winsqlite3.dll";
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open16([MarshalAs(UnmanagedType.LPWStr)]string path,out IntPtr db);
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close_v2(IntPtr db);
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_errmsg16(IntPtr db);
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare16_v2(IntPtr db,[MarshalAs(UnmanagedType.LPWStr)]string sql,int size,out IntPtr stmt,IntPtr tail);
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_text16(IntPtr stmt,int index,[MarshalAs(UnmanagedType.LPWStr)]string value,int size,IntPtr destroy);
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int index);
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_get_autocommit(IntPtr db);
        IntPtr db;
        readonly int version;
        bool upgrading;
        public bool Fts {get; private set;}
        bool indexComplete=true;
        // Use the primary SQLite result even if extended result codes are enabled.
        // Leave the wire text in English until it reaches the translated UI.
        internal static string LibraryError(int code){
            switch(code & 255){
                case 5: case 6: return "The library is locked. Wait a moment and try again.";
                case 8: return "The library is read-only. Check write access to its folder.";
                case 13: return "The database or disk is full. Check free space before retrying.";
                default: return null;
            }
        }
        void Check(int code){
            if(code!=0) throw new IOException(LibraryError(code)??("Relay library · "+Marshal.PtrToStringUni(sqlite3_errmsg16(db))));
        }
        List<string> Sql(string sql,params string[] values)
        {
            // A failed optional cache write can roll back the entire upgrade
            // (e.g. SQLITE_FULL). Never let later statements auto-commit.
            if(upgrading&&sqlite3_get_autocommit(db)!=0)throw new IOException("Library upgrade interrupted.");
            IntPtr st;
            Check(sqlite3_prepare16_v2(db,sql,-1,out st,IntPtr.Zero));
            try {
                for(int i=0;i<values.Length;i++) Check(sqlite3_bind_text16(st,i+1,values[i]??"",-1,new IntPtr(-1)));
                var rows=new List<string>();
                int r;
                while((r=sqlite3_step(st))==100)rows.Add(Marshal.PtrToStringUni(sqlite3_column_text16(st,0))??"");
                if(r!=101)Check(r);
                return rows;
            } finally {sqlite3_finalize(st);}
        }
        public Storage(string path):this(path,false){}
        internal Storage(string path,bool deferSchema)
        {
            try{
                Check(sqlite3_open16(path,out db));
                Sql("PRAGMA busy_timeout=1000");
                version=int.Parse(Sql("PRAGMA user_version")[0]);
                if(version>1)throw new IOException("This library requires a newer release of Relay.");
                if(!deferSchema){Configure();EnsureSchema();}
            }catch{Dispose();throw;}
        }
        internal void OpenLibrary(string root,string current,Action load){
            // Release names alone do not describe the on-disk format. Older
            // tagged libraries also predate the pad view, ID sequence and index.
            var schema=Sql("SELECT name FROM sqlite_master WHERE name IN ('meta','pads','relay_pad_ids')");
            string release=schema.Contains("meta")?Read("release"):null;
            bool legacy=String.IsNullOrEmpty(release);
            bool migrate=schema.Count!=0&&(version==0||legacy||!schema.Contains("pads")||Read("nextPadId")==null||
                release!=current&&(!schema.Contains("relay_pad_ids")||!Installed()));
            if(migrate){
                var folder=Directory.CreateDirectory(Path.Combine(root,"Backups"));
                string prefix=legacy?"Before-0.2-":"Before-library-";
                Backup(Path.Combine(folder.FullName,prefix+DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfffffff",CultureInfo.InvariantCulture)+".db"));
            }
            Configure();
            void Load(){
                EnsureSchema();
                load();
                if(release!=current)Set("release",current);
            }
            if(!migrate){Load();return;}
            // Keep the old format visible until validation and shell construction
            // have succeeded. SQLite also rolls this back on process termination.
            Transaction(()=>{
                upgrading=true;
                try{Load();}finally{upgrading=false;}
            });
        }
        void Configure(){
            Sql("PRAGMA journal_mode=WAL");
            Sql("PRAGMA synchronous=NORMAL");
        }
        void EnsureSchema(){
            Sql("CREATE TABLE IF NOT EXISTS meta(k TEXT PRIMARY KEY, v TEXT NOT NULL)");
            Sql("CREATE TABLE IF NOT EXISTS pads(id INTEGER PRIMARY KEY, item TEXT NOT NULL)");
            try {Sql("CREATE VIRTUAL TABLE IF NOT EXISTS terms USING fts5(content,tokenize='trigram')");Fts=true;}
            catch(IOException){Fts=false;}
            if(version==0)Sql("PRAGMA user_version=1");
        }
        public string Read(string k){return Sql("SELECT v FROM meta WHERE k=?",k).FirstOrDefault();}
        public void Set(string k,string v){Sql("INSERT OR REPLACE INTO meta(k,v) VALUES(?,?)",k,v);}
        // The last three cache keys below one billion belong to private previews.
        internal const int FirstPreviewId=999999997;
        internal int HighestPadId {get;private set;}
        internal string ReadPadSequence(){
            // A damaged value must not be truncated at a NUL and parsed as a lower ID.
            return Sql("SELECT CASE WHEN typeof(v)='text' AND length(v) BETWEEN 1 AND 9 AND instr(v,char(0))=0 THEN v ELSE '' END FROM meta WHERE k='nextPadId'").FirstOrDefault();
        }
        void Transaction(Action a){
            bool nested=upgrading;
            Sql(nested?"SAVEPOINT relay_part":"BEGIN IMMEDIATE");
            try{a();Sql(nested?"RELEASE relay_part":"COMMIT");}
            catch{
                // SQLITE_FULL and certain I/O failures can roll the transaction back
                // automatically. A second ROLLBACK would mask the original diagnostic.
                if(sqlite3_get_autocommit(db)==0){
                    if(nested){Sql("ROLLBACK TO relay_part");Sql("RELEASE relay_part");}
                    else Sql("ROLLBACK");
                }
                throw;
            }
        }
        readonly Dictionary<int,Pad> pendingView=new Dictionary<int,Pad>();
        public void Tx(Action a){
            // Pad JSON and the index commit first. A full volume, interruption
            // or rejected write in the optional view cannot roll back that edit.
            if(view&&Sql("PRAGMA schema_version")[0]!=viewSchema)CheckPadSchema();
            pendingView.Clear();
            try{
                Transaction(a);
                if(view&&pendingView.Count!=0){
                    try{Transaction(()=>{foreach(var p in pendingView.Values)WriteView(p);});}
                    catch(IOException){view=false;refill=null;}
                }
            }finally{pendingView.Clear();}
        }
        public Dictionary<string,string> WatchHistory(){
            var history=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(string record in Sql("SELECT substr(k,7)||char(10)||v FROM meta WHERE k GLOB 'watch:*'")){
                int i=record.LastIndexOf('\n');
                if(i>0)history[record.Substring(0,i)]=record.Substring(i+1);
            }
            return history;
        }
        public void RememberFiles(Dictionary<string,string> done){
            foreach(var pair in done)Set("watch:"+pair.Key,pair.Value);
        }
        // A temporary sibling allows an atomic replace without appending a
        // GUID to a potentially long filename. SQLite also needs journal space.
        internal static string BackupTemp(string path){
            string folder=Path.GetDirectoryName(Path.GetFullPath(path));
            return Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
        }
        public void Backup(string path){
            string temp=BackupTemp(path);
            try{
                Sql("VACUUM INTO ?",temp);
                // Verification must not install current tables or stamp the old copy.
                using(var copy=new Storage(temp,deferSchema:true)){
                    if(copy.Sql("PRAGMA quick_check").Single()!="ok")throw new IOException("Backup verification failed.");
                }
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        // JSON in pads remains authoritative. Old clients and direct SQL edits fire
        // these invalidators as well. No cache schema is installed until the full
        // library and app settings have been read successfully.
        const string ViewTable="CREATE TABLE pad_view_1(id INTEGER PRIMARY KEY, payload BLOB NOT NULL)";
        string viewSchema="";
        bool view;
        Queue<Pad> refill;
        readonly HashSet<int> changed=new HashSet<int>();
        static readonly string[] Hooks={
            "CREATE TRIGGER IF NOT EXISTS view_pad_insert AFTER INSERT ON pads BEGIN DELETE FROM pad_view_1 WHERE id=new.id; END",
            "CREATE TRIGGER IF NOT EXISTS view_pad_update AFTER UPDATE ON pads BEGIN DELETE FROM pad_view_1 WHERE id=old.id OR id=new.id; END",
            "CREATE TRIGGER IF NOT EXISTS view_pad_delete AFTER DELETE ON pads BEGIN DELETE FROM pad_view_1 WHERE id=old.id; END"
        };
        bool Installed(){
            var schema=Sql("SELECT sql FROM sqlite_master WHERE name IN ('pad_view_1','view_pad_insert','view_pad_update','view_pad_delete')");
            return schema.Contains(ViewTable)&&Hooks.All(s=>schema.Contains(s.Replace("IF NOT EXISTS ","")));
        }
        void CheckPadSchema(){
            view=Installed();viewSchema=Sql("PRAGMA schema_version")[0];
            if(view)return;
            // A damaged optional table must not leave a trigger pointing at a
            // missing column. Detach just our own cache hooks. Never drop data.
            Transaction(()=>{
                foreach(string name in new[]{"view_pad_insert","view_pad_update","view_pad_delete"})
                    Sql("DROP TRIGGER IF EXISTS "+name);
            });
        }
        internal bool Warming=>refill!=null&&refill.Count!=0;
        internal void EnablePadView(){
            // ID enumeration and the search coverage check need only the row
            // keys. Reading the pads table twice also visits the JSON and
            // waveform pages. A small covering index avoids both scans.
            // Install only after a successful load. Old writers maintain
            // this index automatically and a failed CREATE is non-fatal.
            try{Sql("CREATE INDEX IF NOT EXISTS relay_pad_ids ON pads(id)");}
            catch(IOException){/* The original table remains sufficient. */}
            if(!view){
                try{
                    CheckPadSchema();
                    var sql=Sql("SELECT sql FROM sqlite_master WHERE name='pad_view_1'").FirstOrDefault();
                    if(sql!=null&&sql!=ViewTable){refill=null;return;}
                    Transaction(()=>{
                        if(sql==null)Sql(ViewTable);
                        foreach(string hook in Hooks)Sql(hook);
                        // If any trigger was missing, an older writer could have left a stale row.
                        Sql("DELETE FROM pad_view_1");
                    });
                    view=Installed();viewSchema=Sql("PRAGMA schema_version")[0];
                }catch(IOException){refill=null;return;}
            }
            if(!Warming)return;
            if(refill.Count<=100)FillPadView();
            else SchedulePadView();
        }
        bool viewPaused,viewPending;
        internal void PausePadView(bool pause){
            viewPaused=pause;
            if(!pause&&viewPending){viewPending=false;SchedulePadView();}
        }
        void SchedulePadView(){
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,(Action)FillPadView);
        }
        void FillPadView(){
            if(db==IntPtr.Zero||!Warming)return;
            if(viewPaused){viewPending=true;return;}
            try{
                var timer=System.Diagnostics.Stopwatch.StartNew();
                Transaction(()=>{
                    int n=0;
                    while(refill.Count>0&&n++<200&&timer.ElapsedMilliseconds<5){
                        var p=refill.Dequeue();
                        if(!changed.Contains(p.Id))WriteView(p);
                    }
                });
            }catch(IOException){refill.Clear();}
            if(Warming)SchedulePadView();
            else{refill=null;changed.Clear();}
        }
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_blob(IntPtr stmt,int column);
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_bytes(IntPtr stmt,int column);
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_int(IntPtr stmt,int column);
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern long sqlite3_column_int64(IntPtr stmt,int column);
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_int(IntPtr stmt,int index,int value);
        [DllImport(Lib, CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_blob(IntPtr stmt,int index,byte[] buffer,int length,IntPtr destroy);
        readonly MemoryStream scratch=new MemoryStream(4096);
        byte[] peakBuffer=new byte[1280];
        // Catch torn or accidental changes to the optional read cache. This is
        // a data-integrity check. The canonical row is always the recovery path.
        uint[] checkWords=new uint[512];
        uint Checksum(byte[] bytes,int count){
            // The desktop and the existing binary format are little-endian.
            // Copy complete words once instead of calling BitConverter on
            // each unaligned value. Preserve the final 0 to 3 bytes exactly.
            int words=count/4;
            if(checkWords.Length<words)checkWords=new uint[words];
            Buffer.BlockCopy(bytes,0,checkWords,0,words*4);
            unchecked{
                uint a=101,b=73;
                for(int i=0;i<words;i++){a+=checkWords[i];b+=a;}
                for(int i=words*4;i<count;i++){a+=bytes[i];b+=a;}
                return a^(b<<15|b>>17);
            }
        }
        void WriteView(Pad p){
            if(!view||p.Peaks==null||p.Peaks.Length>8192)return;
            scratch.Position=0;scratch.SetLength(0);
            var w=new BinaryWriter(scratch,Encoding.UTF8,true);
            w.Write(p.Id);
            w.Write(p.Name??"");w.Write(p.Board??"");w.Write(p.Tags??"");w.Write(p.Source??"");w.Write(p.Hash??"");
            w.Write(p.Key??"");w.Write(p.Group??"");w.Write(p.Mode??"");w.Write(p.Color??"");w.Write(p.Transcript??"");
            w.Write(p.Duration);w.Write(p.Start);w.Write(p.End);w.Write(p.GainDb);w.Write(p.Pan);w.Write(p.FadeInMs);
            w.Write(p.FadeOutMs);w.Write(p.Speed);w.Write(p.Pitch);w.Write(p.CooldownMs);w.Write(p.PeakDb);w.Write(p.Loudness);
            w.Write(p.Favorite);w.Write(p.Reverse);w.Write(p.Normalize);w.Write(p.Missing);
            w.Write(p.LiveSend);w.Write(p.MonitorSend);w.Write(p.LoopCrossfadeMs);w.Write(p.DuckUnderSpeech);w.Write(p.VolumeLocked);
            w.Write(p.Priority);w.Write(p.ProtectPlayback);w.Write(p.OtherPads);w.Write(p.MaxCopies);w.Write(p.Uses);
            w.Write(p.LastUsed);w.Write(p.SceneVoice);w.Write(p.Artwork);
            int bytes=p.Peaks.Length*4;
            if(peakBuffer.Length<bytes)peakBuffer=new byte[bytes];
            Buffer.BlockCopy(p.Peaks,0,peakBuffer,0,bytes);
            w.Write(bytes);w.Write(peakBuffer,0,bytes);
            w.Write(Checksum(scratch.GetBuffer(),(int)scratch.Length));
            IntPtr st;
            Check(sqlite3_prepare16_v2(db,"INSERT OR REPLACE INTO pad_view_1(id,payload) VALUES(?,?)",-1,out st,IntPtr.Zero));
            try{
                Check(sqlite3_bind_int(st,1,p.Id));
                Check(sqlite3_bind_blob(st,2,scratch.GetBuffer(),(int)scratch.Length,new IntPtr(-1)));
                int r=sqlite3_step(st);if(r!=101)Check(r);
            }finally{sqlite3_finalize(st);}
        }
        // Scope sharing to one open. A library with unique assets must not
        // accumulate a second unbounded index or pin names for the process.
        sealed class LoadPool
        {
            readonly Dictionary<string,string> labels=new Dictionary<string,string>(StringComparer.Ordinal);
            readonly Dictionary<string,float[]> shapes=new Dictionary<string,float[]>(StringComparer.Ordinal);
            readonly byte[] compare=new byte[320*4];
            string Share(string value){
                if(String.IsNullOrEmpty(value)||value.Length>128)return value;
                string existing;
                if(labels.TryGetValue(value,out existing))return existing;
                if(labels.Count<4096)labels.Add(value,value);
                return value;
            }
            internal void Metadata(Pad p){
                p.Board=Share(p.Board);p.Tags=Share(p.Tags);p.Group=Share(p.Group);
                p.Hash=Share(p.Hash);p.Mode=Share(p.Mode);p.Color=Share(p.Color);
                p.Transcript=Share(p.Transcript);
            }
            internal bool Cold(string asset)=>shapes.Count>=128&&!shapes.ContainsKey(asset);
            internal float[] Peaks(string asset,byte[] source,int offset,int size,float[] decoded=null){
                if(size==0)return Array.Empty<float>();
                bool share=size<=compare.Length&&!String.IsNullOrEmpty(asset)&&asset.Length<=128;
                float[] old;
                // Two analyses of one asset can have different peaks. Compare
                // each byte, including the sign of zero, before reusing data.
                if(share&&shapes.TryGetValue(asset,out old)&&old.Length==size/4){
                    Buffer.BlockCopy(old,0,compare,0,size);
                    int i=0;
                    while(i<size&&source[offset+i]==compare[i])i++;
                    if(i==size)return old;
                }
                var result=decoded??new float[size/4];
                if(decoded==null)Buffer.BlockCopy(source,offset,result,0,size);
                if(share&&shapes.Count<4096)shapes[asset]=result;
                return result;
            }
        }
        // Only the desktop opts into this path. After startup, resolution
        // stays on the controller thread. A clone shares the handle until it gets a new
        // waveform. Preserve the old shape before a replace or delete so an
        // undo never depends on a row which no longer exists.
        internal sealed class DeferredShape
        {
            Storage storage;
            readonly int id;
            // The on-disk ID is 64 lowercase hex characters. Keep its exact
            // 32 bytes here so the large library only needs a single handle.
            readonly ulong a,b,c,d;
            static ulong Part(string text,int offset){
                ulong result=0;
                for(int i=offset;i<offset+16;i++){
                    var ch=text[i];
                    result=(result<<4)|(uint)(ch<='9'?ch-'0':ch-'a'+10);
                }
                return result;
            }
            internal string Hash=>a.ToString("x16")+b.ToString("x16")+c.ToString("x16")+d.ToString("x16");
            readonly uint stamp;
            float[] data;
            internal bool Loaded=>data!=null;
            internal DeferredShape(Storage owner,int key,string asset,uint check){
                Media.ValidateHash(asset);
                storage=owner;id=key;stamp=check;
                a=Part(asset,0);b=Part(asset,16);c=Part(asset,32);d=Part(asset,48);
            }
            internal float[] Resolve(){
                if(data==null){
                    data=storage.ReadShape(id,Hash,stamp);
                    storage.unread[id]=null;
                    storage=null;
                }
                return data;
            }
        }
        // Rows arrive in key order. Parallel arrays avoid a hash table per
        // library. Clear each resolved slot in place to keep lookups logarithmic.
        readonly SortedList<int,DeferredShape> unread=new SortedList<int,DeferredShape>();
        void KeepShape(int id){
            if(unread.TryGetValue(id,out var pending))pending?.Resolve();
        }
        float[] ReadShape(int id,string hash,uint stamp){
            if(db==IntPtr.Zero)throw new ObjectDisposedException(nameof(Storage));
            try{
                IntPtr st;
                Check(sqlite3_prepare16_v2(db,"SELECT id,payload FROM pad_view_1 WHERE id=?",-1,out st,IntPtr.Zero));
                try{
                    Check(sqlite3_bind_int(st,1,id));
                    if(sqlite3_step(st)==100){
                        var p=ReadView(st,id,new LoadPool(),false,stamp);
                        if(p!=null&&p.Hash==hash)return p.Peaks;
                    }
                }finally{sqlite3_finalize(st);}
            }catch(Exception e)when(e is IOException||e is FormatException||e is ArgumentException||e is InvalidDataException){}
            var json=Sql("SELECT item FROM pads WHERE id=?",id.ToString(CultureInfo.InvariantCulture)).SingleOrDefault();
            var row=json==null?null:ReadLegacy(json);
            if(row==null||row.Id!=id||row.Hash!=hash||row.Peaks==null)
                throw new InvalidDataException("This sound changed on disk. Reopen the library.");
            return row.Peaks;
        }
        // BinaryWriter prefixes each string with a 7-bit encoded UTF-8 byte
        // count. A cache entry is bounded to 512 KiB, so three bytes suffice.
        // Decode in place without BinaryReader's temporary text buffers.
        static readonly Encoding cacheText=new UTF8Encoding(false,true);
        static string ReadLabel(byte[] bytes,ref int offset,int end){
            int length=0;
            for(int shift=0;shift<=14&&offset<end;shift+=7){
                int octet=bytes[offset++];
                length|=(octet&127)<<shift;
                if((octet&128)!=0)continue;
                if(length>end-offset)break;
                if(length==0)return "";
                var value=cacheText.GetString(bytes,offset,length);
                offset+=length;
                return value;
            }
            throw new FormatException("Invalid cached label.");
        }
        BinaryReader viewReader;
        Pad ReadView(IntPtr st,int id,LoadPool pool,bool defer,uint? expected=null){
            int count=sqlite3_column_bytes(st,1);
            if(count<32||count>512*1024)return null;
            scratch.Position=0;scratch.SetLength(count);
            var bytes=scratch.GetBuffer();
            Marshal.Copy(sqlite3_column_blob(st,1),bytes,0,count);
            uint stamp=BitConverter.ToUInt32(bytes,count-4);
            if((expected.HasValue&&expected.Value!=stamp)||Checksum(bytes,count-4)!=stamp)return null;
            if(BitConverter.ToInt32(bytes,0)!=id)return null;
            int pos=4;
            var p=new Pad{
                Id=id,Name=ReadLabel(bytes,ref pos,count-4),Board=ReadLabel(bytes,ref pos,count-4),
                Tags=ReadLabel(bytes,ref pos,count-4),Source=ReadLabel(bytes,ref pos,count-4),
                Hash=ReadLabel(bytes,ref pos,count-4),Key=ReadLabel(bytes,ref pos,count-4),
                Group=ReadLabel(bytes,ref pos,count-4),Mode=ReadLabel(bytes,ref pos,count-4),
                Color=ReadLabel(bytes,ref pos,count-4),Transcript=ReadLabel(bytes,ref pos,count-4)
            };
            scratch.Position=pos;
            var r=viewReader??(viewReader=new BinaryReader(scratch,Encoding.UTF8,true));
            ReadMix(p,r);
            int n=r.ReadInt32();
            if(n<0||n>32768||n%4!=0||scratch.Position+n!=count-4)return null;
            pool.Metadata(p);
            if(defer&&n>=512&&pool.Cold(p.Hash)){
                var shape=new DeferredShape(this,id,p.Hash,stamp);
                unread.Add(id,shape);
                p.DeferShape(shape);
            }else{
                // A desktop open must reject a damaged media ID while the
                // authoritative JSON is still available as a per-row fallback.
                if(defer)Media.ValidateHash(p.Hash);
                p.Peaks=pool.Peaks(p.Hash,bytes,(int)scratch.Position,n);
            }
            return p;
        }
        static void ReadMix(Pad p,BinaryReader r){
            p.Duration=r.ReadDouble();p.Start=r.ReadDouble();p.End=r.ReadDouble();
            p.GainDb=r.ReadDouble();p.Pan=r.ReadDouble();p.FadeInMs=r.ReadDouble();
            p.FadeOutMs=r.ReadDouble();p.Speed=r.ReadDouble();p.Pitch=r.ReadDouble();
            p.CooldownMs=r.ReadDouble();p.PeakDb=r.ReadDouble();p.Loudness=r.ReadDouble();
            p.Favorite=r.ReadBoolean();p.Reverse=r.ReadBoolean();p.Normalize=r.ReadBoolean();
            p.Missing=r.ReadBoolean();p.LiveSend=r.ReadDouble();p.MonitorSend=r.ReadDouble();
            p.LoopCrossfadeMs=r.ReadDouble();p.DuckUnderSpeech=r.ReadBoolean();p.VolumeLocked=r.ReadBoolean();
            p.Priority=r.ReadInt32();p.ProtectPlayback=r.ReadBoolean();p.OtherPads=r.ReadInt32();
            p.MaxCopies=r.ReadInt32();p.Uses=r.ReadInt32();p.LastUsed=r.ReadInt64();
            p.SceneVoice=r.ReadInt32();p.Artwork=r.ReadInt32();
        }
        internal int CachedRows{get;private set;}
        static int[] Order(string json){
            if(String.IsNullOrEmpty(json))return new int[0];
            // The common case is a packed array of non-negative decimal IDs.
            if(json.Length>2&&json[0]=='['&&json[json.Length-1]==']'){
                var ids=new List<int>();int value=0;bool active=false;
                for(int pos=1;pos<json.Length;pos++){
                    char c=json[pos];
                    if(c>='0'&&c<='9'&&value<=214748363){value=value*10+c-'0';active=true;continue;}
                    if(active&&(c==','||pos==json.Length-1)){ids.Add(value);value=0;active=false;continue;}
                    return Wire.Read<int[]>(json);
                }
                return ids.ToArray();
            }
            return Wire.Read<int[]>(json);
        }
        // Avoid counting the whole table just to select a startup strategy.
        internal bool LargeLibrary()=>Sql("SELECT 1 FROM pads LIMIT 1 OFFSET 499").Count!=0;
        int[] PadIds(int capacity){
            var keys=new List<int>(capacity);
            IntPtr st;
            Check(sqlite3_prepare16_v2(db,"SELECT id FROM pads ORDER BY id",-1,out st,IntPtr.Zero));
            try{
                int code;
                while((code=sqlite3_step(st))==100){
                    long id=sqlite3_column_int64(st,0);
                    if(id<1||id>=FirstPreviewId)
                        throw new InvalidDataException("Invalid pad identifier. Restore a known-good library backup.");
                    keys.Add((int)id);
                }
                if(code!=101)Check(code);
            }finally{sqlite3_finalize(st);}
            return keys.ToArray();
        }
        public List<Pad> Load(bool deferShapes=false){
            foreach(var pending in unread.Values.ToArray())pending?.Resolve();
            unread.Clear();
            var ids=Order(Read("order"));
            view=Installed();viewSchema=Sql("PRAGMA schema_version")[0];CachedRows=0;
            var byId=new Dictionary<int,Pad>(ids.Length);
            var pool=new LoadPool();
            refill=new Queue<Pad>();changed.Clear();
            if(view){
                IntPtr st;
                Check(sqlite3_prepare16_v2(db,"SELECT id,payload FROM pad_view_1 ORDER BY id",-1,out st,IntPtr.Zero));
                try{
                    int r;
                    while((r=sqlite3_step(st))==100){
                        long key=sqlite3_column_int64(st,0);
                        if(key<1||key>=FirstPreviewId)continue;
                        int id=(int)key;
                        Pad p=null;
                        try{p=ReadView(st,id,pool,deferShapes);}catch(Exception e)when(e is IOException||e is FormatException||e is ArgumentException||e is InvalidDataException){}
                        if(p!=null)byId.Add(id,p);
                    }
                    if(r!=101)Check(r);
                }finally{sqlite3_finalize(st);}
            }
            // Read only row identities first. Never fetch the large JSON / waveform
            // bodies for warm hits. A corrupt or deleted side row misses individually.
            var allIds=PadIds(ids.Length);
            HighestPadId=allIds.Length==0?0:allIds[allIds.Length-1];
            // A library may move here from a Windows version without trigram
            // support. A newly created, empty index is not evidence of no hits.
            if(Fts){
                try{indexComplete=Sql("SELECT id FROM pads EXCEPT SELECT rowid FROM terms LIMIT 1").Count==0;}
                catch(IOException){indexComplete=false;}
            }
            var misses=new List<int>();
            foreach(int id in allIds)if(!byId.ContainsKey(id))misses.Add(id);
            if(byId.Count+misses.Count!=allIds.Length){
                var valid=new HashSet<int>(allIds);
                foreach(var id in byId.Keys.Where(i=>!valid.Contains(i)).ToArray()){byId.Remove(id);if(unread.ContainsKey(id))unread[id]=null;}
            }
            CachedRows=byId.Count;
            for(int offset=0;offset<misses.Count;offset+=1024){
                var group=misses.GetRange(offset,Math.Min(1024,misses.Count-offset));
                string csv=String.Join(",",group.Select(i=>i.ToString(CultureInfo.InvariantCulture)));
                var rows=Sql("SELECT item FROM pads WHERE id IN ("+csv+") ORDER BY id");
                var parsed=new Pad[rows.Count];
                if(rows.Count>=128)System.Threading.Tasks.Parallel.For(0,rows.Count,new System.Threading.Tasks.ParallelOptions{
                    MaxDegreeOfParallelism=Math.Min(8,Math.Max(1,Environment.ProcessorCount-2))
                },i=>parsed[i]=ReadLegacy(rows[i]));
                else for(int i=0;i<rows.Count;i++)parsed[i]=ReadLegacy(rows[i]);
                for(int i=0;i<parsed.Length;i++){
                    if(parsed[i]==null||parsed[i].Id!=group[i])throw new InvalidDataException("Invalid pad record.");
                    var row=parsed[i];
                    pool.Metadata(row);
                    if(row.Peaks!=null&&row.Peaks.Length<=320){
                        int size=row.Peaks.Length*4;
                        Buffer.BlockCopy(row.Peaks,0,peakBuffer,0,size);
                        row.Peaks=pool.Peaks(row.Hash,peakBuffer,0,size,row.Peaks);
                    }
                    byId.Add(parsed[i].Id,parsed[i]);
                    // Idle rebuild must not persist a later, as-yet-unsaved play count.
                    refill.Enqueue(parsed[i].Clone());
                }
            }
            var all=new List<Pad>(allIds.Length);
            foreach(int id in ids){
                if(id>HighestPadId&&id<FirstPreviewId)HighestPadId=id;
                Pad p;if(byId.TryGetValue(id,out p)){all.Add(p);byId.Remove(id);}
            }
            all.AddRange(byId.Values);
            return all;
        }
        static Pad ReadLegacy(string json){
            const string field="\"Peaks\":[";
            int key=json.IndexOf(field,StringComparison.Ordinal);
            if(key<0)return Wire.Read<Pad>(json);
            int at=key+field.Length,end=json.IndexOf(']',at);
            if(end<=at||end-at>131072||json[end-1]==',')return Wire.Read<Pad>(json);
            var pad=Wire.Read<Pad>(json.Remove(at,end-at));
            var values=new List<float>(320);
            for(int i=at;i<end;){
                int j=i;
                while(i<end&&json[i]!=',')i++;
                float value=float.Parse(json.Substring(j,i-j),NumberStyles.Float,CultureInfo.InvariantCulture);
                if(float.IsNaN(value)||float.IsInfinity(value))throw new InvalidDataException("Invalid pad peaks.");
                values.Add(value);
                i++;
            }
            pad.Peaks=values.ToArray();return pad;
        }
        public static string FileLabel(string path){
            try{return Path.GetFileName(path)??"";}catch(ArgumentException){return "";}
        }
        public static string Words(Pad p){return String.Join(" ",new[]{p.Name,p.Tags,p.Transcript,p.Board,p.Key,FileLabel(p.Source)});}
        public void Put(Pad p){
            KeepShape(p.Id);
            string id=p.Id.ToString(CultureInfo.InvariantCulture);
            Sql("INSERT OR REPLACE INTO pads(id,item) VALUES(?,?)",id,Wire.Json(p));
            if(Fts)Sql("INSERT OR REPLACE INTO terms(rowid,content) VALUES(?,?)",id,Words(p));
            if(Warming)changed.Add(p.Id);
            if(view)pendingView[p.Id]=p;
        }
        public void Delete(int id){
            KeepShape(id);
            if(Warming)changed.Add(id);
            pendingView.Remove(id);
            Sql("DELETE FROM pads WHERE id=?",id.ToString());
            if(Fts)Sql("DELETE FROM terms WHERE rowid=?",id.ToString());
        }
        // A broad term can match the entire board. One 8 KiB page holds
        // 65,536 consecutive ids. Keep unusual and sparse ids out of that page.
        internal sealed class SearchIds
        {
            readonly ulong[] first=new ulong[1024];
            HashSet<int> extra;
            internal int Count {get;private set;}
            internal void Add(int id){
                if((uint)id<65536){
                    int page=id>>6;
                    ulong bit=1UL<<(id&63);
                    if((first[page]&bit)!=0)return;
                    first[page]|=bit;
                }else if(!(extra??(extra=new HashSet<int>())).Add(id))return;
                Count++;
            }
            internal bool Contains(int id){
                return (uint)id<65536?(first[id>>6]&(1UL<<(id&63)))!=0:extra!=null&&extra.Contains(id);
            }
        }
        public SearchIds Find(string term){
            if(!Fts||!indexComplete||term.Length<3||term.Any(char.IsSurrogate))return null;
            IntPtr st;
            try{
                Check(sqlite3_prepare16_v2(db,"SELECT rowid FROM terms WHERE terms MATCH ?",-1,out st,IntPtr.Zero));
                try{
                    Check(sqlite3_bind_text16(st,1,"\""+term.Replace("\"","\"\"")+"\"",-1,new IntPtr(-1)));
                    int r;var ids=new SearchIds();
                    while((r=sqlite3_step(st))==100)ids.Add(sqlite3_column_int(st,0));
                    if(r!=101)Check(r);
                    return ids;
                }finally{sqlite3_finalize(st);}
            }catch(IOException){return null;}
        }
        internal void ReleaseCache(){
            try{Sql("PRAGMA shrink_memory");}catch(IOException){}
        }
        public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close_v2(db);db=IntPtr.Zero;}}
    }
}
