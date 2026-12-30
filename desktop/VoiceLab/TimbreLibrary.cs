using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    internal sealed class TimbreEntry
    {
        internal readonly string Id,Name;
        internal TimbreEntry(string id,string name){Id=id;Name=name;}
    }
    internal sealed class TimbreList
    {
        internal TimbreEntry[] Items;
        internal bool HasActive,ActiveSaved;
        internal string ActiveId;
        internal int Damaged;
    }

    // One immutable identity per sound, independent of display name. Saved
    // copies live outside the pad database, exports and share packs.
    internal sealed class TimbreStore
    {
        internal const string Invalid="This timbre is missing or damaged.";
        internal const string BadName="Use a name with 1 to 48 characters.";
        internal const string Duplicate="A timbre with this name already exists.";
        internal const string Saved="This sound is already saved. Rename the existing copy.";
        internal const string Full="Your library holds 128 timbres. Remove a saved copy first.";
        internal const string Destination="Choose a local .rvcprofile file outside the Relay profiles folder.";
        const int Bytes=5912,Limit=128;
        const uint Header=0x31564C52;
        static readonly Encoding Utf8=new UTF8Encoding(false,true);
        readonly string root,library;
        internal readonly string Active;
        internal TimbreStore(string folder){
            root=Path.Combine(folder,"Profiles");
            library=Path.Combine(root,"Timbres");
            Active=Path.Combine(root,"Active.rvcprofile");
        }
        static string Name(string value){
            string s=(value??"").Trim().Normalize();
            if(s.Length<1||s.Length>48||s.Any(char.IsControl))throw new InvalidDataException(BadName);
            return s;
        }
        static void NoLink(string path){
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException(Invalid);
        }
        static void DirectoryReady(string folder){
            Directory.CreateDirectory(folder);
            NoLink(folder);
        }
        string FileOf(string id){
            if(!VoicePackage.ValidDigest(id)||id!=id.ToLowerInvariant())throw new InvalidDataException(Invalid);
            return Path.Combine(library,id+".rvcolor");
        }
        // Keep this validator aligned with native/dsp/Profile.h. The native
        // engine independently validates every file before it offers weights.
        internal static string Identify(byte[] b){
            if(b.Length!=Bytes||BitConverter.ToUInt32(b,0)!=0x31545652u||BitConverter.ToUInt32(b,4)!=1)
                throw new InvalidDataException(Invalid);
            for(int i=8;i<=16;i+=4){
                uint n=BitConverter.ToUInt32(b,i);
                if(i==16?n<20||n>12000:n<144000||n>5760000)throw new InvalidDataException(Invalid);
            }
            for(int i=20;i<Bytes-4;i+=4){
                float x=BitConverter.ToSingle(b,i);
                if(!(Math.Abs(x)<=64)||i<28&&x<0)throw new InvalidDataException(Invalid);
            }
            uint check=2166136261;
            for(int i=0;i<Bytes-4;i++)check=unchecked((check^b[i])*16777619u);
            if(check!=BitConverter.ToUInt32(b,Bytes-4))throw new InvalidDataException(Invalid);
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(b)).Replace("-","").ToLowerInvariant();
        }
        static byte[] ReadProfile(string path){
            NoLink(path);
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
            using(var b=new BinaryReader(f)){
                if(f.Length!=Bytes)throw new InvalidDataException(Invalid);
                byte[] data=b.ReadBytes(Bytes);Identify(data);return data;
            }
        }
        static string LocalFile(string path){
            path=Path.GetFullPath(path);
            if(path.StartsWith(@"\\",StringComparison.Ordinal)||path.IndexOf(':',2)>=0||
               !String.Equals(Path.GetExtension(path),".rvcprofile",StringComparison.OrdinalIgnoreCase))
                throw new IOException(Destination);
            return path;
        }
        internal byte[] Import(string path){return ReadProfile(LocalFile(path));}
        internal byte[] Read(string id,out TimbreEntry info){
            string path=FileOf(id);
            NoLink(root);NoLink(library);NoLink(path);
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete))
            using(var reader=new BinaryReader(file,Utf8)){
                if(file.Length>Bytes+160||file.Length<Bytes+7||reader.ReadUInt32()!=Header)
                    throw new InvalidDataException(Invalid);
                int n=reader.ReadUInt16();
                if(n!=file.Length-Bytes-6)throw new InvalidDataException(Invalid);
                string name=Name(Utf8.GetString(reader.ReadBytes(n)));
                var data=reader.ReadBytes(Bytes);
                if(Identify(data)!=id)throw new InvalidDataException(Invalid);
                info=new TimbreEntry(id,name);return data;
            }
        }
        internal TimbreList Current(){
            var result=new TimbreList{ActiveId="",HasActive=File.Exists(Active)};
            if(result.HasActive){
                NoLink(root);
                try{result.ActiveId=Identify(ReadProfile(Active));}
                catch(InvalidDataException){result.Damaged++;}
            }
            return result;
        }
        internal Action CheckReplace(string replaceId,byte[] next){
            var current=Current();
            const string protect="Save the current timbre first.";
            bool implicitSave=current.HasActive&&current.ActiveId!=replaceId&&current.ActiveId!=Identify(next);
            void VerifyCopy(){
                if(!implicitSave)return;
                try{Read(current.ActiveId,out _);}
                catch(Exception e)when(e is IOException||e is InvalidDataException||e is ArgumentException||e is UnauthorizedAccessException){
                    throw new InvalidOperationException(protect);
                }
            }
            VerifyCopy();
            return ()=>{
                var latest=Current();
                if(latest.HasActive!=current.HasActive||latest.ActiveId!=current.ActiveId)
                    throw new InvalidOperationException(protect);
                VerifyCopy();
            };
        }
        internal TimbreList List(){
            var result=Current();
            var entries=new List<TimbreEntry>();
            if(Directory.Exists(library)){
                NoLink(root);NoLink(library);
                foreach(var path in Directory.EnumerateFiles(library,"*.rvcolor")){
                    try{
                        TimbreEntry entry;
                        Read(Path.GetFileNameWithoutExtension(path),out entry);
                        entries.Add(entry);
                    }catch(Exception e)when(e is IOException||e is InvalidDataException||e is ArgumentException||e is UnauthorizedAccessException){result.Damaged++;}
                    if(entries.Count>Limit)throw new IOException(Full);
                }
            }
            result.Items=entries.OrderBy(e=>e.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
            result.ActiveSaved=entries.Any(e=>e.Id==result.ActiveId);
            return result;
        }
        // A pending write can be canceled until Commit. Never truncate an
        // existing profile before the entire replacement has reached disk.
        internal sealed class Staged : IDisposable
        {
            readonly string path;
            string temp;
            internal Staged(string path,byte[] data){
                this.path=path;
                temp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".tmp");
                using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    try{f.Write(data,0,data.Length);f.Flush(true);}
                    catch{f.Dispose();Dispose();throw;}
                }
            }
            internal void Commit(bool overwrite){
                if(overwrite&&File.Exists(path)){NoLink(path);File.Replace(temp,path,null);}
                else File.Move(temp,path);
                temp=null;
            }
            public void Dispose(){if(temp!=null)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
        internal Staged Stage(byte[] data){
            Identify(data);DirectoryReady(root);
            return new Staged(Active,data);
        }
        internal TimbreEntry Store(string id,string name){
            name=Name(name);
            var all=List();
            bool saving=id==null;
            var bytes=saving?ReadProfile(Active):Read(id,out _);
            id=Identify(bytes);
            if(saving&&all.Items.Any(x=>x.Id==id))throw new IOException(Saved);
            if(saving&&all.Items.Length>=Limit)throw new IOException(Full);
            if(all.Items.Any(x=>x.Id!=id&&String.Equals(x.Name,name,StringComparison.OrdinalIgnoreCase)))throw new IOException(Duplicate);
            var encoded=Utf8.GetBytes(name);
            using(var stream=new MemoryStream())
            using(var writer=new BinaryWriter(stream,Utf8,true)){
                writer.Write(Header);writer.Write((ushort)encoded.Length);writer.Write(encoded);writer.Write(bytes);
                DirectoryReady(root);DirectoryReady(library);
                using(var staged=new Staged(FileOf(id),stream.ToArray()))staged.Commit(!saving);
            }
            return new TimbreEntry(id,name);
        }
        internal void Remove(string id){
            Read(id,out _);
            File.Delete(FileOf(id));
        }
        internal void Export(string id,string path){
            path=LocalFile(path);
            if(path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException(Destination);
            var data=File.Exists(FileOf(id))?Read(id,out _):ReadProfile(Active);
            if(Identify(data)!=id)throw new IOException(Invalid);
            using(var staged=new Staged(path,data))staged.Commit(true);
        }
    }

    public partial class Controller
    {
        readonly SemaphoreSlim timbreGate=new SemaphoreSlim(1,1);
        internal string ActiveTimbrePath=>new TimbreStore(Root).Active;
        internal bool CanUseLiveTimbre=>CanUseMic&&State.Armed&&State.Attached&&!State.Muted&&Settings.Channel!=0&&
            !connecting&&!closing&&voiceHolds.Count==0&&RouteKey()==connectedRoute&&!State.Recording;
        async Task<T> TimbreWork<T>(Func<TimbreStore,T> operation){
            await timbreGate.WaitAsync();
            try{
                if(closing)throw new OperationCanceledException();
                return await Task.Run(()=>operation(new TimbreStore(Root)));
            }finally{timbreGate.Release();}
        }
        internal Task<TimbreList> ListTimbresAsync()=>TimbreWork(s=>s.List());
        internal Task<TimbreEntry> SaveTimbreAsync(string name)=>TimbreWork(s=>s.Store(null,name));
        internal Task RenameTimbreAsync(string id,string name)=>TimbreWork(s=>s.Store(id,name));
        internal Task RemoveTimbreAsync(string id)=>TimbreWork(s=>{s.Remove(id);return true;});
        internal Task ExportTimbreAsync(string id,string path)=>TimbreWork(s=>{s.Export(id,path);return true;});
        internal Task ActivateTimbreAsync(string id,string replaceId=null)=>SwitchTimbre(id,null,false,replaceId);
        internal Task InstallTimbreAsync(string localPath,string replaceId=null)=>SwitchTimbre(null,localPath,false,replaceId);
        internal Task<bool> UseLiveTimbreAsync(string id,string replaceId=null)=>SwitchTimbre(id,null,true,replaceId);
        const string DisarmTimbre="Disarm live output before changing the stored profile.";
        async Task<bool> SwitchTimbre(string id,string file,bool live,string replaceId){
            if(live&&!CanUseLiveTimbre)return false;
            if(!live&&(State.Armed||connecting||HasRetainedMute))throw new InvalidOperationException(DisarmTimbre);
            if(!timbreGate.Wait(0))throw new InvalidOperationException("Finish the current timbre action first.");
            int intent=voiceRequest,epoch=session,arm=armGeneration,stamp=PollStamp();
            try{
                var s=new TimbreStore(Root);
                Action verify=null;
                using(var staged=await Task.Run(()=>{
                    var data=file!=null?s.Import(file):s.Read(id,out _);
                    verify=s.CheckReplace(replaceId,data);
                    return s.Stage(data);
                })){
                    if(closing||connecting||arm!=armGeneration||epoch!=session||stamp!=PollStamp()||HasRetainedMute)
                        throw new OperationCanceledException();
                    if(!live){
                        if(State.Armed)throw new InvalidOperationException(DisarmTimbre);
                        verify();staged.Commit(true);return true;
                    }
                    if(!CanUseLiveTimbre||intent!=voiceRequest)return false;
                    var lab=RecallLab(24,id)??LabControls.Current(Settings);
                    lab.Id=24;
                    if(!lab.Valid())throw new InvalidDataException("Check the voice controls.");
                    verify();staged.Commit(true);
                    Settings.Pitch=lab.Pitch;Settings.Tone=lab.Tone;Settings.Amount=lab.Amount;Settings.Room=lab.Room;
                    Settings.VoiceLock=lab.Lock;Settings.VoiceFormant=lab.Formant;Settings.VoiceStudio=lab.Studio;
                    Settings.Voice=24;
                    var confirmation=SendVoice();
                    int request=voiceRequest;
                    Refresh();
                    bool ok=await confirmation;
                    if(!ok||request!=voiceRequest||epoch!=session||!CanUseLiveTimbre)return false;
                    SaveSettings();return true;
                }
            }finally{timbreGate.Release();}
        }
        internal async Task<CallerResult> RenderTimbreAsync(string id,Pad source,CancellationToken cancel){
            if(State.Armed||HasRetainedMute||connecting||closing)throw new InvalidOperationException(DisarmTimbre);
            var pad=source.Clone();
            var controls=RecallLab(24,id)??new LabControls{Id=24};
            int arm=armGeneration;
            var data=await TimbreWork(s=>s.Read(id,out _));
            cancel.ThrowIfCancellationRequested();
            var result=await Task.Run(()=>{
                var folder=Path.Combine(Root,"Cache","Timbre-"+Guid.NewGuid().ToString("N"));
                var store=new TimbreStore(folder);
                try{
                    using(var staged=store.Stage(data))staged.Commit(false);
                    return VoiceCompare.Render(media,pad,controls,false,cancel,Offline,folder)[2];
                }finally{
                    try{
                        File.Delete(store.Active);
                        Directory.Delete(Path.GetDirectoryName(store.Active));
                        Directory.Delete(folder);
                    }catch(IOException){}catch(UnauthorizedAccessException){}
                }
            },cancel);
            cancel.ThrowIfCancellationRequested();
            if(arm!=armGeneration||State.Armed||closing||connecting||HasRetainedMute)throw new OperationCanceledException();
            return result;
        }
    }

    internal static partial class Loc
    {
        static IEnumerable<string> TimbreErrorTables(){
            yield return @"Save the current timbre first.|Speichere zuerst den aktuellen Klang.|Enregistrez d’abord le timbre actuel.|Guarda antes el timbre actual.
This timbre is missing or damaged.|Die Klangfarbe fehlt oder ist beschädigt.|Ce timbre est absent ou endommagé.|Falta este timbre o está dañado.
Use a name with 1 to 48 characters.|Verwende einen Namen mit 1 bis 48 Zeichen.|Utilisez un nom de 1 à 48 caractères.|Usa un nombre de entre 1 y 48 caracteres.
A timbre with this name already exists.|Dieser Name ist bereits vergeben.|Ce nom de timbre est déjà utilisé.|Ya existe un timbre con este nombre.
This sound is already saved. Rename the existing copy.|Schon gespeichert. Benenne die vorhandene Kopie um.|Timbre déjà enregistré. Renommez la copie existante.|Ya está guardado. Cambia el nombre de la copia.
Your library holds 128 timbres. Remove a saved copy first.|Die Bibliothek enthält 128 Klangfarben. Entferne zuerst eine Kopie.|La bibliothèque contient 128 timbres. Supprimez d’abord une copie.|La biblioteca contiene 128 timbres. Elimina una copia primero.
Choose a local .rvcprofile file outside the Relay profiles folder.|Wähle eine lokale .rvcprofile-Datei außerhalb des Relay-Profilordners.|Choisissez un fichier .rvcprofile local hors du dossier des profils Relay.|Elige un archivo .rvcprofile local fuera de la carpeta de perfiles de Relay.
Disarm live output before changing the stored profile.|Deaktiviere die Live-Ausgabe vor dem Profilwechsel.|Désactivez la sortie en direct avant de changer de profil.|Desactiva la salida en directo antes de cambiar de perfil.
Finish the current timbre action first.|Schließe zuerst die laufende Aktion ab.|Terminez d’abord l’action en cours.|Termina primero la acción actual.";
        }
    }
}
