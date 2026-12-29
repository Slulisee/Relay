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

    // Built into Windows 10 and 11. One connection belongs to the controller thread.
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
        public bool Fts {get; private set;}
        void Check(int code){if(code!=0) throw new IOException("Relay library · "+Marshal.PtrToStringUni(sqlite3_errmsg16(db)));}
        List<string> Sql(string sql,params string[] values)
        {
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
        public Storage(string path)
        {
            try{Open(path);}catch{Dispose();throw;}
        }
        void Open(string path){
            Check(sqlite3_open16(path,out db));
            Sql("PRAGMA busy_timeout=1000");
            if(int.Parse(Sql("PRAGMA user_version")[0])>1)throw new IOException("This library requires a newer release of Relay.");
            Sql("PRAGMA journal_mode=WAL");
            Sql("PRAGMA synchronous=NORMAL");
            Sql("CREATE TABLE IF NOT EXISTS meta(k TEXT PRIMARY KEY, v TEXT NOT NULL)");
            Sql("CREATE TABLE IF NOT EXISTS pads(id INTEGER PRIMARY KEY, item TEXT NOT NULL)");
            try {Sql("CREATE VIRTUAL TABLE IF NOT EXISTS terms USING fts5(content,tokenize='trigram')");Fts=true;}
            catch(IOException){Fts=false;}
            Sql("PRAGMA user_version=1");
        }
        public string Read(string k){return Sql("SELECT v FROM meta WHERE k=?",k).FirstOrDefault();}
        public void Set(string k,string v){Sql("INSERT OR REPLACE INTO meta(k,v) VALUES(?,?)",k,v);}
        public void Tx(Action a){
            Sql("BEGIN IMMEDIATE");
            try{a();Sql("COMMIT");}
            catch{
                // SQLITE_FULL and certain I/O failures can roll the transaction back
                // automatically. A second ROLLBACK would mask the original diagnostic.
                if(sqlite3_get_autocommit(db)==0)Sql("ROLLBACK");
                throw;
            }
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
        public void Backup(string path){
            string temp=Path.GetFullPath(path)+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Sql("VACUUM INTO ?",temp);
                using(var copy=new Storage(temp)){
                    if(copy.Sql("PRAGMA quick_check").Single()!="ok")throw new IOException("Backup verification failed.");
                }
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        public List<Pad> Load(){
            var ids=Wire.Read<int[]>(Read("order")??"[]");
            var byId=Sql("SELECT item FROM pads").Select(x=>Wire.Read<Pad>(x)).ToDictionary(x=>x.Id);
            var all=new List<Pad>();
            foreach(int id in ids){Pad p;if(byId.TryGetValue(id,out p)){all.Add(p);byId.Remove(id);}}
            all.AddRange(byId.Values);
            return all;
        }
        public static string Words(Pad p){return String.Join(" ",new[]{p.Name,p.Tags,p.Transcript,p.Board,p.Key,Path.GetFileName(p.Source)});}
        public void Put(Pad p){
            string id=p.Id.ToString(CultureInfo.InvariantCulture);
            Sql("INSERT OR REPLACE INTO pads(id,item) VALUES(?,?)",id,Wire.Json(p));
            if(Fts)Sql("INSERT OR REPLACE INTO terms(rowid,content) VALUES(?,?)",id,Words(p));
        }
        public void Delete(int id){
            Sql("DELETE FROM pads WHERE id=?",id.ToString());
            if(Fts)Sql("DELETE FROM terms WHERE rowid=?",id.ToString());
        }
        public HashSet<int> Find(string term){
            if(!Fts||term.Length<3)return null;
            return new HashSet<int>(Sql("SELECT rowid FROM terms WHERE terms MATCH ?","\""+term.Replace("\"","\"\"")+"\"").Select(int.Parse));
        }
        public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close_v2(db);db=IntPtr.Zero;}}
    }
}
