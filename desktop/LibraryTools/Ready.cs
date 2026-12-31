using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    public sealed partial class Settings
    {
        // Local library IDs only. Never transfer pinning with a board pack.
        public List<int> ReadyPads=new List<int>();
    }
    public partial class Controller
    {
        internal const int ReadyLimit=64;
        readonly Dictionary<int,int> readyBytes=new Dictionary<int,int>();
        readonly Dictionary<int,string> readyErrors=new Dictionary<int,string>();
        // A request sent before cancellation may have reached the engine.
        // Track its ID until unpin is confirmed or this connection ends.
        readonly HashSet<int> pinRequests=new HashSet<int>();
        bool retryReady;
        internal int ReadyRevision {get;private set;}
        internal bool PreparingReady {get;private set;}
        internal int ReadyBytes(int id){return State.Attached&&readyBytes.TryGetValue(id,out var bytes)?bytes:0;}
        internal string ReadyError(int id){return readyErrors.TryGetValue(id,out var error)?error:"";}
        internal bool WantsReady(int id){return Settings.ReadyPads.Contains(id);}
        internal List<Pad> ReadyList(){
            if(Settings.ReadyPads.Count==0)return new List<Pad>();
            var wanted=new HashSet<int>(Settings.ReadyPads);
            var match=new Dictionary<int,Pad>();
            foreach(var p in Pads){
                if(wanted.Remove(p.Id))match[p.Id]=p;
                if(wanted.Count==0)break;
            }
            return Settings.ReadyPads.Where(match.ContainsKey).Select(id=>match[id]).ToList();
        }
        void NormalizeReady(){
            Settings.ReadyPads=(Settings.ReadyPads??new List<int>()).Where(i=>i>0).Distinct().Take(ReadyLimit).ToList();
            // An ID from a deleted pad must not bind to a future import.
            Settings.ReadyPads=ReadyList().Select(p=>p.Id).ToList();
        }
        internal bool SetReady(IEnumerable<Pad> selection,bool value){
            var before=Settings.ReadyPads;
            var ids=new HashSet<int>(selection.Select(p=>p.Id));
            var keep=ReadyList().Select(p=>p.Id).ToList();
            if(value){
                foreach(var p in Pads)if(ids.Contains(p.Id)&&!keep.Contains(p.Id)){
                    if(keep.Count==ReadyLimit){Message("Keep up to 64 sounds ready.");return false;}
                    keep.Add(p.Id);
                }
            }else keep.RemoveAll(ids.Contains);
            Settings.ReadyPads=keep;
            try{SaveSettings(true);}
            catch(Exception e){Settings.ReadyPads=before;Message(e.Message);return false;}
            PrepareReady();
            return true;
        }
        internal void PrepareReady(){Preload();ReadyRevision++;}
        void ClearReady(){
            PadTimes.Clear();legacyReceipts=false;
            pinRequests.Clear();readyBytes.Clear();readyErrors.Clear();retryReady=false;PreparingReady=false;ReadyRevision++;
        }
        void ForgetPin(int id){
            if(readyBytes.Remove(id))ReadyRevision++;
        }
        async Task<int> PinCached(int id,int stamp,CancellationToken cancel){
            cancel.ThrowIfCancellationRequested();
            pinRequests.Add(id);
            var reply=await loader.Send("PIN",id);
            if(stamp!=session||closing||cancel.IsCancellationRequested)return 0;
            int n=reply.Length==2?I(reply[1]):-1;
            if(n<0||n>64*1024*1024)throw new InvalidOperationException("Could not verify the audio cache.");
            if(n>0){readyBytes[id]=n;readyErrors.Remove(id);ReadyRevision++;}
            return n;
        }
        async Task SyncReady(List<Pad> list,int stamp,CancellationToken cancel){
            // Do the small control-only cleanup even when background loads are paused.
            var wanted=new HashSet<int>();
            foreach(var p in list){
                if(p.Missing||(Offline.Paused&&ReadyBytes(p.Id)==0))continue;
                if(loaded.TryGetValue(p.Id,out var prior)&&prior==LoadVersion(p))wanted.Add(p.Id);
            }
            foreach(var id in pinRequests.Where(id=>!wanted.Contains(id)).ToArray()){
                ForgetPin(id);
                cancel.ThrowIfCancellationRequested();
                await loading.WaitAsync(cancel);
                try{
                    if(stamp!=session||closing)return;
                    cancel.ThrowIfCancellationRequested();
                    await loader.Send("UNPIN",id);
                    if(stamp==session)pinRequests.Remove(id);
                }finally{loading.Release();}
            }
            if(Offline.Paused)return;
            foreach(var p in list){
                if(cancel.IsCancellationRequested||stamp!=session||closing||!State.Attached)return;
                if(p.Missing||ReadyBytes(p.Id)>0)continue;
                try{await Load(p,p.Id,false,cancel,true);}
                catch(OperationCanceledException){return;}
                catch(Exception e){
                    if(stamp!=session||cancel.IsCancellationRequested)return;
                    readyErrors[p.Id]=e.Message;ReadyRevision++;
                }
            }
        }
    }
}
