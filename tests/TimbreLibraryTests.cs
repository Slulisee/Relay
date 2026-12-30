using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    // Set only the controller's local observations. No engine, database,
    // audio devices, user library or speech services are started.
    public partial class Controller
    {
        internal void TimbreFixture(string mode){
            State=new State{Simulated=true,Armed=true,Attached=true};
            Settings=new Settings{Channel=1,Standalone=false};
            simulated=true;
            connectedRoute=RouteKey();
            connecting=closing=retainedMute=false;
            voiceHolds.Clear();
            switch(mode){
                case "disarmed":State.Armed=false;break;
                case "offline":State.Attached=false;break;
                case "mute":State.Muted=true;break;
                case "strip":State.StripMuted=true;break;
                case "channel":Settings.Channel=0;break;
                case "connecting":connecting=true;State.Armed=false;break;
                case "closing":closing=true;State.Armed=false;break;
                case "retained":retainedMute=true;State.Armed=false;State.Muted=true;break;
                case "hold":voiceHolds.Add(new KeyValuePair<string,int>("test",1));break;
                case "route":connectedRoute="stale";break;
                case "recording":State.Recording=true;break;
                case "live":break;
                default:throw new ArgumentException(mode);
            }
        }
        internal void TimbreInterrupt(string mode){
            switch(mode){
                case "arm":++armGeneration;break;
                case "session":++session;break;
                case "mute":ResetShortcutConfirmation();break;
                case "voice":++voiceRequest;break;
                default:throw new ArgumentException(mode);
            }
        }
    }

    internal static class TimbreLibraryTests
    {
        const int Size=5912;
        static string root;
        static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
        static void Refuse<T>(Action action,string label,string message=null) where T:Exception{
            try{action();}catch(T e){if(message!=null)Check(e.Message==message,label+" · "+e.Message);return;}
            throw new Exception("Accepted "+label);
        }
        static void Await(Task task){task.GetAwaiter().GetResult();}
        static T Get<T>(Task<T> task){return task.GetAwaiter().GetResult();}
        static string Folder(string name){return Directory.CreateDirectory(Path.Combine(root,name)).FullName;}
        static string CopyPath(string folder,string id){return Path.Combine(folder,"Profiles","Timbres",id+".rvcolor");}
        static void Put(byte[] data,int at,uint n){BitConverter.GetBytes(n).CopyTo(data,at);}
        static byte[] Seal(byte[] data){
            uint hash=2166136261;
            for(int i=0;i<Size-4;i++)hash=unchecked((hash^data[i])*16777619u);
            Put(data,Size-4,hash);
            return data;
        }
        static byte[] Profile(int seed){
            byte[] data=new byte[Size];
            Put(data,0,0x31545652u);Put(data,4,1);
            Put(data,8,144000);Put(data,12,5760000);Put(data,16,20);
            BitConverter.GetBytes(64f).CopyTo(data,24);
            BitConverter.GetBytes(seed/100f).CopyTo(data,28);
            BitConverter.GetBytes(-64f).CopyTo(data,Size-8);
            return Seal(data);
        }
        static string Id(byte[] bytes){
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }
        static byte[] Record(string name,byte[] data){
            using(var stream=new MemoryStream())
            using(var output=new BinaryWriter(stream)){
                var text=Encoding.UTF8.GetBytes(name);
                output.Write(0x31564C52);output.Write((ushort)text.Length);output.Write(text);output.Write(data);
                return stream.ToArray();
            }
        }
        static void Active(TimbreStore store,byte[] data){
            using(var next=store.Stage(data))next.Commit(true);
        }
        static void Exact(string path,byte[] data){Check(File.ReadAllBytes(path).SequenceEqual(data),"Changed "+Path.GetFileName(path));}
        static void Clean(string dir){
            Check(!Directory.EnumerateFiles(dir,"*.tmp",SearchOption.AllDirectories).Any(),"Orphan staging file");
        }
        static void Validate(){
            var folder=Folder("validation");
            var store=new TimbreStore(folder);
            byte[] valid=Profile(1);
            Check(TimbreStore.Identify(valid)==Id(valid),"Valid identity");
            Active(store,valid);
            var invalid=new List<byte[]>{new byte[0],valid.Take(Size-1).ToArray(),valid.Concat(new byte[]{1}).ToArray()};
            var bad=Profile(2);bad[42]^=1;invalid.Add(bad);
            foreach(var pair in new[]{(0,0u),(4,2u),(8,143999u),(12,5760001u),(16,19u),(16,12001u)}){
                bad=Profile(2);Put(bad,pair.Item1,pair.Item2);invalid.Add(Seal(bad));
            }
            foreach(var pair in new[]{(20,-.01f),(24,64.01f),(28,float.NaN),(32,float.PositiveInfinity),(Size-8,-64.01f)}){
                bad=Profile(2);BitConverter.GetBytes(pair.Item2).CopyTo(bad,pair.Item1);invalid.Add(Seal(bad));
            }
            string input=Path.Combine(folder,"source.rvcprofile");
            foreach(var bytes in invalid){
                File.WriteAllBytes(input,bytes);
                Refuse<InvalidDataException>(()=>store.Import(input),"damaged import");
                Refuse<InvalidDataException>(()=>Active(store,bytes),"damaged commit");
                Exact(store.Active,valid);
            }
            File.Delete(input);
            Refuse<FileNotFoundException>(()=>store.Import(input),"missing import");
            using(store.Stage(Profile(2)))Exact(store.Active,valid);
            using(var next=store.Stage(Profile(2)))Refuse<IOException>(()=>next.Commit(false),"overwrite without permission");
            Exact(store.Active,valid);Clean(folder);
            Console.WriteLine("PASS "+invalid.Count+" invalid profile shapes, missing import and discarded or denied writes");
        }
        static void StoreAndPaths(){
            string dir=Folder("files");
            var s=new TimbreStore(dir);
            var a=Profile(1);var b=Profile(2);
            Check(!s.List().HasActive&&!Directory.Exists(Path.Combine(dir,"Profiles")),"Read created a library");
            Active(s,a);
            foreach(var invalid in new[]{null,"","  ","\t","a\0b","line\nbreak",new string('x',49)})
                Refuse<InvalidDataException>(()=>s.Store(null,invalid),"name",TimbreStore.BadName);
            var one=s.Store(null,"  Cafe\u0301  ");
            Check(one.Name=="Café"&&one.Id==Id(a),"Normalized name and identity");
            Refuse<IOException>(()=>s.Store(null,"Different name"),"duplicate audio",TimbreStore.Saved);
            Active(s,b);
            Refuse<IOException>(()=>s.Store(null,"cAfÉ"),"duplicate normalized label",TimbreStore.Duplicate);
            var two=s.Store(null,new string('声',48));
            Refuse<IOException>(()=>s.Store(two.Id,"café"),"duplicate rename",TimbreStore.Duplicate);
            var changed=s.Store(two.Id,"Alto");
            Check(changed.Id==two.Id,"Rename changed sound");
            s=new TimbreStore(dir);
            var rows=s.List();
            Check(rows.ActiveSaved&&rows.ActiveId==two.Id&&rows.Items.Length==2&&rows.Damaged==0,"Reload");
            Check(s.Read(two.Id,out var record).SequenceEqual(b)&&record.Name=="Alto","Rename persisted");
            foreach(var id in new[]{null,"",one.Id.ToUpperInvariant(),new string('x',64),@"..\Active",one.Id+".rvcolor"})
                Refuse<InvalidDataException>(()=>s.Read(id,out _),"invalid key");
            string dest=Path.Combine(Folder("files/Profiles backup"),"test.RVCPROFILE");
            s.Export(one.Id,dest);Exact(dest,a);
            s.Export(two.Id,dest);Exact(dest,b);
            Check(s.Import(dest).SequenceEqual(b),"Local round trip");
            using(new FileStream(dest,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                Refuse<IOException>(()=>s.Export(one.Id,dest),"locked export destination");
            Exact(dest,b);Clean(dir);
            foreach(string reserved in new[]{s.Active,Path.Combine(dir,"profiles","Other.rvcprofile"),
                Path.Combine(dir,"Profiles","Timbres","..","Active.rvcprofile"),
                Path.Combine(dir,"Profiles","Timbres","Other.rvcprofile"),Path.ChangeExtension(dest,"exe")}){
                Refuse<IOException>(()=>s.Export(one.Id,reserved),"reserved export",TimbreStore.Destination);
                Exact(s.Active,b);
            }
            // Both are local aliases of the generated destination. Some
            // Windows runtime versions reject the syntax before store checks.
            foreach(var alias in new[]{@"\\?\"+Path.GetFullPath(dest),dest+":extra.rvcprofile"}){
                bool refused=false;
                try{s.Export(one.Id,alias);}
                catch(Exception e)when(e is IOException||e is NotSupportedException||e is ArgumentException){refused=true;}
                Check(refused,"Alternate path accepted");Exact(dest,b);
            }
            Refuse<IOException>(()=>s.Import(Path.ChangeExtension(dest,"wav")),"import extension",TimbreStore.Destination);
            s.Remove(two.Id);
            Check(!s.List().ActiveSaved&&s.List().ActiveId==two.Id,"Removing saved copy lost active");
            s.Export(two.Id,dest);Exact(dest,b);
            Refuse<FileNotFoundException>(()=>s.Read(two.Id,out _),"missing saved record");
            Refuse<IOException>(()=>s.Export(Id(Profile(3)),dest),"unknown export");
            Exact(dest,b);Exact(s.Active,b);Clean(dir);
            Console.WriteLine("PASS Unicode names, duplicate identity and labels, reload, reserved paths, export and independent active copy");
        }
        static void Damage(){
            string dir=Folder("damage");
            var s=new TimbreStore(dir);
            byte[] a=Profile(5),b=Profile(6);
            Active(s,a);var one=s.Store(null,"One");
            Active(s,b);var two=s.Store(null,"Two");
            var path=CopyPath(dir,two.Id);
            var valid=File.ReadAllBytes(path);
            var broken=new List<byte[]>{new byte[0],valid.Take(valid.Length-1).ToArray(),
                valid.Concat(new byte[200]).ToArray(),Record("Two",a),Record("a\0b",b)};
            foreach(int offset in new[]{0,4,6,valid.Length-1}){
                var bytes=(byte[])valid.Clone();bytes[offset]=0xff;broken.Add(bytes);
            }
            foreach(var bytes in broken){
                File.WriteAllBytes(path,bytes);
                var list=s.List();
                Check(list.Items.Single().Id==one.Id&&list.Damaged==1&&!list.ActiveSaved,"Damaged record admitted");
                Exact(path,bytes);Exact(s.Active,b);
            }
            File.WriteAllBytes(path,valid);
            File.WriteAllBytes(s.Active,new byte[]{1,2});
            var damaged=s.List();
            Check(damaged.HasActive&&damaged.ActiveId==""&&!damaged.ActiveSaved&&damaged.Damaged==1&&
                  damaged.Items.Length==2,"Damaged active identity");
            File.Delete(s.Active);
            Check(!s.List().HasActive&&s.List().Items.Length==2,"Missing active lost library");
            Refuse<FileNotFoundException>(()=>s.Store(null,"New"),"missing active");
            Clean(dir);
            Console.WriteLine("PASS "+broken.Count+" damaged saved records excluded, valid siblings preserved, missing or broken active detected");
        }
        static void Capacity(){
            var dir=Folder("capacity");
            var s=new TimbreStore(dir);
            Active(s,Profile(131));
            var bank=Directory.CreateDirectory(Path.Combine(dir,"Profiles","Timbres")).FullName;
            for(int i=0;i<128;i++){
                var data=Profile(i+1);
                File.WriteAllBytes(CopyPath(dir,Id(data)),Record("Voice "+i,data));
            }
            Check(s.List().Items.Length==128,"Full library invisible");
            Refuse<IOException>(()=>s.Store(null,"Overflow"),"129th timbre",TimbreStore.Full);
            File.WriteAllBytes(Path.Combine(bank,"!broken1.rvcolor"),new byte[]{1});
            File.WriteAllBytes(Path.Combine(bank,"!broken2.rvcolor"),new byte[]{1});
            var list=s.List();
            Check(list.Items.Length==128&&list.Damaged==2,"Damaged records hid valid entries");
            Refuse<IOException>(()=>s.Store(null,"Overflow"),"129th timbre after damage",TimbreStore.Full);
            s.Remove(Id(Profile(10)));
            Check(s.Store(null,"New").Id==Id(Profile(131))&&s.List().Items.Length==128,"Recovered capacity");
            Console.WriteLine("PASS 128-entry limit, damaged neighbors, removal and reuse");
        }
        // Hold the real continuation on the calling thread while changing
        // observed state, without sleeping or running a WPF application.
        sealed class Pause : SynchronizationContext
        {
            readonly BlockingCollection<Action> work=new BlockingCollection<Action>();
            public override void Post(SendOrPostCallback d,object state){work.Add(()=>d(state));}
            internal static Task Hold(Func<Task> start,Action change){
                var prior=Current;var queue=new Pause();Task task;
                SetSynchronizationContext(queue);
                try{task=start();}finally{SetSynchronizationContext(prior);}
                if(!queue.work.TryTake(out var resume,5000))throw new Exception("No staged continuation");
                change();resume();return task;
            }
        }
        static void ControllerChecks(){
            string dir=Folder("controller");
            var app=new Controller{Root=dir};
            app.TimbreFixture("disarmed");
            var a=Profile(1);var b=Profile(2);var c=Profile(3);
            var file=Path.Combine(dir,"incoming.rvcprofile");
            File.WriteAllBytes(file,a);Await(app.InstallTimbreAsync(file));
            var first=Get(app.SaveTimbreAsync("First"));
            File.WriteAllBytes(file,b);Await(app.InstallTimbreAsync(file));
            var second=Get(app.SaveTimbreAsync("Second"));
            Await(app.RenameTimbreAsync(second.Id,"Changed"));
            Check(Get(app.ListTimbresAsync()).Items.Any(t=>t.Name=="Changed"&&t.Id==second.Id),"Controller rename");
            File.WriteAllBytes(file,c);Await(app.InstallTimbreAsync(file));
            var active=app.ActiveTimbrePath;
            Await(app.InstallTimbreAsync(file)); // Same bytes do not replace unsaved work.
            File.WriteAllBytes(file,a);
            foreach(var stale in new[]{null,"",second.Id}){
                Refuse<InvalidOperationException>(()=>Await(app.ActivateTimbreAsync(first.Id,stale)),"unconfirmed activation");
                Refuse<InvalidOperationException>(()=>Await(app.InstallTimbreAsync(file,stale)),"unconfirmed install");
                app.TimbreFixture("live");
                Refuse<InvalidOperationException>(()=>Await(app.UseLiveTimbreAsync(first.Id,stale)),"unconfirmed live switch");
                app.TimbreFixture("disarmed");Exact(active,c);
            }
            Await(app.ActivateTimbreAsync(second.Id,Id(c)));Exact(active,b);
            File.WriteAllBytes(active,new byte[]{1,2});
            Refuse<InvalidOperationException>(()=>Await(app.InstallTimbreAsync(file)),"unconfirmed damaged replacement");
            Await(app.InstallTimbreAsync(file,""));Exact(active,a);
            Await(app.ExportTimbreAsync(second.Id,file));Exact(file,b);
            Console.WriteLine("PASS controller save, reload, rename, export and exact unsaved or damaged replacement permission");
            foreach(string mode in new[]{"disarmed","offline","mute","strip","channel","connecting","closing","retained","hold","route","recording"}){
                app.TimbreFixture(mode);
                if(mode=="connecting"||mode=="closing")app.State.Armed=true;
                Check(!app.CanUseLiveTimbre&&!Get(app.UseLiveTimbreAsync(second.Id)),"Unsafe live activation "+mode);
                Exact(active,a);
            }
            foreach(string mode in new[]{"live","connecting","retained"}){
                app.TimbreFixture(mode);
                Refuse<InvalidOperationException>(()=>Await(app.ActivateTimbreAsync(second.Id)),"unsafe activation "+mode);
                Refuse<InvalidOperationException>(()=>Await(app.InstallTimbreAsync(file)),"unsafe install "+mode);
                Refuse<InvalidOperationException>(()=>Await(app.RenderTimbreAsync(second.Id,new Pad(),CancellationToken.None)),"unsafe render "+mode);
                Exact(active,a);
            }
            app.TimbreFixture("closing");
            Refuse<OperationCanceledException>(()=>Await(app.ActivateTimbreAsync(second.Id)),"commit after shutdown");
            Refuse<OperationCanceledException>(()=>Await(app.SaveTimbreAsync("After shutdown")),"save after shutdown");
            Exact(active,a);
            app.TimbreFixture("disarmed");
            foreach(var mode in new[]{"arm","session","mute"}){
                var task=Pause.Hold(()=>app.ActivateTimbreAsync(second.Id),()=>app.TimbreInterrupt(mode));
                Refuse<OperationCanceledException>(()=>Await(task),"interrupted commit "+mode);
                Exact(active,a);
            }
            foreach(bool present in new[]{true,false}){
                if(!present)File.Delete(active);
                var task=Pause.Hold(()=>app.ActivateTimbreAsync(second.Id),()=>{
                    Refuse<InvalidOperationException>(()=>Await(app.InstallTimbreAsync(file)),"overlapping activation");
                    File.WriteAllBytes(active,c);
                });
                Refuse<InvalidOperationException>(()=>Await(task),"new or changed unsaved profile during activation");
                Exact(active,c);
                Await(app.ActivateTimbreAsync(first.Id,Id(c)));
            }
            app.TimbreFixture("live");
            var voice=(Task<bool>)Pause.Hold(()=>app.UseLiveTimbreAsync(second.Id),()=>app.TimbreInterrupt("voice"));
            Check(!Get(voice)&&app.Settings.Voice==0,"Superseded voice request");
            Exact(active,a);
            var staleSwitch=Pause.Hold(()=>app.UseLiveTimbreAsync(second.Id),()=>File.WriteAllBytes(active,c));
            Refuse<InvalidOperationException>(()=>Await(staleSwitch),"new unsaved profile during live switch");
            Exact(active,c);
            app.TimbreFixture("disarmed");
            Await(app.ActivateTimbreAsync(first.Id,Id(c)));
            string backup=CopyPath(dir,first.Id);
            var bytes=File.ReadAllBytes(backup);
            foreach(bool remove in new[]{true,false}){
                var vanished=Pause.Hold(()=>app.InstallTimbreAsync(file),()=>{
                    if(remove)File.Delete(backup);
                    else File.WriteAllBytes(backup,Record("Another",c));
                });
                Refuse<InvalidOperationException>(()=>Await(vanished),"saved copy removed or damaged during install");
                Exact(active,a);
                File.WriteAllBytes(backup,bytes);
            }
            Await(app.RemoveTimbreAsync(first.Id));Exact(active,a);
            Check(!Get(app.ListTimbresAsync()).ActiveSaved,"Removed active remained saved");
            Clean(dir);
            Console.WriteLine("PASS live and disarmed guards, retained mute, arm, session, emergency, voice and file races");
        }
        [STAThread] public static int Main(){
            root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"generated-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            try{
                Validate();StoreAndPaths();Damage();ControllerChecks();Capacity();
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
            finally{Directory.Delete(root,true);}
        }
    }
}
