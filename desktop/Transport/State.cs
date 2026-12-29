using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Relay
{
    internal sealed class TransportRow
    {
        public Pad Pad;
        public int Token,Position,Frames,Flags,Level=1000,FadeMs,SoloSource;
        public bool Paused {get{return (Flags&1)!=0;}}
        public bool Loop {get{return (Flags&2)!=0;}}
        public bool Preview {get{return (Flags&4)!=0;}}
        public bool Solo {get{return (Flags&8)!=0;}}
        public bool Fading {get{return (Flags&16)!=0;}}
    }

    public partial class Controller
    {
        readonly int[] transportFields=new int[6];
        int lastSolo;
        bool prioritySupported;
        long lastRejected;
        // Parse on the dispatcher only. Reuse rows and the six-field scratch buffer between polls.
        void ReadTransport(string[] status)
        {
            long rejected;
            if(status.Length>28&&long.TryParse(status[28],out rejected)){
                if(prioritySupported&&rejected>lastRejected)
                    Message("Playback full. Stop a sound or change its playback protection or priority.");
                prioritySupported=true;lastRejected=rejected;
            }else prioritySupported=false;
            if(status.Length<=27||entries.Count==0)return;
            string text=status[27];
            var f=transportFields;
            int k=0,value=0;
            bool any=false;
            for(int i=0;i<=text.Length;++i){
                char c=i==text.Length?',':text[i];
                if(c>='0'&&c<='9'){
                    if(value>214748364||(value==214748364&&c>'7'))return;
                    value=value*10+(c-'0');any=true;continue;
                }
                if((c!=':'&&c!=',')||!any||k>=6)return;
                f[k++]=value;value=0;any=false;
                if(c==':')continue;
                if(k!=6)return;k=0;
                Instance entry;
                if(!entries.TryGetValue(f[0],out entry)||f[2]==0||f[1]>f[2]||f[3]>31||f[4]>2000||f[5]>30000||
                   entry.Preview!=((f[3]&4)!=0))continue;
                var row=entry.Transport??(entry.Transport=new TransportRow{
                    Token=entry.Token,Pad=entry.Pad,SoloSource=entry.SoloSource
                });
                row.Position=f[1];row.Frames=f[2];row.Flags=f[3];row.Level=f[4];row.FadeMs=f[5];
            }
        }
        internal IEnumerable<TransportRow> TransportRows(){
            foreach(var entry in entries.Values)if(entry.Transport!=null)yield return entry.Transport;
        }
        internal bool TransportLocked(TransportRow row){
            if(row.Pad.VolumeLocked)return true;
            return Pads.Any(p=>p.Id==row.Pad.Id&&p.VolumeLocked);
        }
        bool CanAdjust(int token,out TransportRow row)
        {
            row=null;
            Instance item;
            if(closing||connecting||!State.Attached||RouteKey()!=connectedRoute||!entries.TryGetValue(token,out item))return false;
            row=item.Transport;
            return row!=null&&!row.Fading&&(item.Preview||State.Armed&&!State.Muted);
        }
        internal Task<bool> SeekItem(int token,int frame)
        {
            TransportRow row;
            if(!CanAdjust(token,out row)||frame<0||frame>=row.Frames)return Task.FromResult(false);
            return Send("SEEK",token,frame);
        }
        internal Task<bool> LevelItem(int token,int level)
        {
            TransportRow row;
            if(!CanAdjust(token,out row)||TransportLocked(row)||level<0||level>2000)return Task.FromResult(false);
            return Send("LEVEL",token,Wire.F(level/1000d));
        }
        internal Task<bool> PauseItem(int token,bool pause){
            TransportRow row;
            if(!CanAdjust(token,out row))return Task.FromResult(false);
            return Send("PAUSETOKEN",token,pause?1:0);
        }
        internal Task<bool> FadeItem(int token,int ms){
            TransportRow row;
            if(!CanAdjust(token,out row)||ms<10||ms>30000)return Task.FromResult(false);
            return Send("FADE",token,ms);
        }
        internal Task<bool> StopItem(int token){
            Instance item;
            if(!entries.TryGetValue(token,out item))return Task.FromResult(false);
            if(item.Preview&&previewToken==token){previewToken=0;previewSeq++;}
            int held;
            if(!item.Preview&&heldPads.TryGetValue(item.Pad.Id,out held)&&held==token)heldPads.Remove(item.Pad.Id);
            return Send("RELEASE",token);
        }
        internal async Task<bool> SoloItem(int source)
        {
            TransportRow row;
            if(!CanAdjust(source,out row)||row.Preview)return false;
            if(PrivateSetlist)CancelSetlist();
            if(PrivateScene)CancelScene();
            if(++nextToken>=1000000000)nextToken=1;
            int me=nextToken,seq=++previewSeq,generation=revision;
            previewToken=lastSolo=me;
            if(!await Send("SOLO",source,me)){
                if(previewToken==me)previewToken=0;
                if(lastSolo==me)lastSolo=0;
                return false;
            }
            if(closing||seq!=previewSeq||revision!=generation||!State.Attached){
                if(!closing)await Send("RELEASE",me);
                return false;
            }
            entries[me]=new Instance{Token=me,Pad=row.Pad,Loop=row.Loop,Preview=true,SoloSource=source,Time=time.ElapsedMilliseconds};
            return true;
        }
        internal void EndTransportSolo(){
            int token=lastSolo;lastSolo=0;
            if(token<=0||closing)return;
            if(previewToken==token){previewToken=0;previewSeq++;}
            _=Send("RELEASE",token);
        }
    }
}
