using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;

namespace Relay
{
    public partial class Controller
    {
        sealed class Instance
        {
            public Pad Pad;
            public int Token;
            public long Time,PauseAt;
            public bool Preview,Loop,Started;
        }
        int nextToken=1, previewToken, previewSeq;
        readonly Dictionary<int,Instance> entries=new Dictionary<int,Instance>();
        readonly Dictionary<int,int> heldPads=new Dictionary<int,int>(),pendingPads=new Dictionary<int,int>();
        readonly Dictionary<int,string> loaded=new Dictionary<int,string>();
        readonly Dictionary<int,long> lastPress=new Dictionary<int,long>();
        readonly Dictionary<string,int> groupIds=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        readonly SemaphoreSlim loading=new SemaphoreSlim(1);
        readonly Random rng=new Random();
        readonly List<int> bag=new List<int>();
        int lastRandom;
        static bool Hold(Pad p){return p.Mode=="Hold"||p.Mode=="Hold loop";}
        void Purge(){
            CancelLoopback();
            CancelScene(bulkStop:true);
            revision++;session++;previewSeq++;previewToken=0;
            entries.Clear();loaded.Clear();heldPads.Clear();pendingPads.Clear();voiceHolds.Clear();
        }
        void SyncTokens(string list){
            if(entries.Count==0)return;
            var ids=new HashSet<int>(list.Split(',').Select(I));
            foreach(var pair in entries.ToArray()){
                var v=pair.Value;
                if(ids.Contains(pair.Key)){v.Started=true;continue;}
                if(!v.Started&&time.ElapsedMilliseconds-v.Time<180)continue;
                entries.Remove(pair.Key);
                if(v.Preview&&v.Token==previewToken)previewToken=0;
                if(!v.Preview&&v.Pad.SceneVoice>=0)HoldVoice("scene/"+pair.Key,v.Pad.SceneVoice,false);
            }
        }
        public bool IsPlaying(Pad p){return entries.Values.Any(v=>v.Pad.Id==p.Id&&!v.Preview);}
        public bool IsPreview(Pad p){return entries.Values.Any(v=>v.Pad.Id==p.Id&&v.Preview);}
        public double Progress(Pad p){
            var v=entries.Values.LastOrDefault(x=>x.Pad.Id==p.Id);
            if(v==null)return 0;
            double pos=((v.PauseAt>0?v.PauseAt:time.ElapsedMilliseconds)-v.Time)/1000d/Math.Max(.001,Media.Seconds(v.Pad));
            return v.Loop?pos%1:Math.Min(1,pos);
        }
        async Task Load(Pad p,int id,bool force=false){
            int stamp=session;
            int head=Media.Baked(p)?0:(int)Math.Round(p.Start*Media.Hz);
            string version=Media.Version(p)+"/"+head,prev;
            if(!force&&loaded.TryGetValue(id,out prev)&&prev==version)return;
            await loading.WaitAsync();
            try{
                if(stamp!=session||closing)return;
                if(!force&&loaded.TryGetValue(id,out prev)&&prev==version)return;
                string path=await Task.Run(()=>media.Prepared(p));
                if(session!=stamp||closing)return;
                await loader.Send("LOAD",id,path,head);
                if(stamp==session)loaded[id]=version;
            }finally{loading.Release();}
        }
        async void Preload(){
            if(!State.Attached||closing)return;
            int stamp=session;
            var candidates=Search("").Where(x=>!x.Missing).OrderByDescending(x=>x.Favorite).ThenBy(x=>x.Duration).Take(64).ToArray();
            double budget=State.Rate==96000?120:235;
            foreach(var p in candidates){
                if(stamp!=session||!State.Attached||closing)return;
                double n=Media.Baked(p)?Media.Seconds(p):p.Duration;if(n>8)n=.25;if(n>budget)continue;
                try{await Load(p,p.Id);budget-=n;}catch(Exception){}
            }
        }
        public void Play(Pad p,bool preview=false){PlayCore(p,preview,false);}
        public void PreviewEdit(Pad p){PlayCore(p.Clone(),true,true);}
        async void PlayCore(Pad p,bool preview,bool draft,SceneRun run=null){
            if(preview&&run==null&&PrivateScene)CancelScene();
            if(!State.Attached){Message("Connect an audio route first.");return;}
            if(!preview&&(!State.Armed||State.Muted||RouteKey()!=connectedRoute)){Message("Enable live output first. Nothing has been queued.");return;}
            if(p.Missing){Message("Relink this missing sound in Edit.");return;}
            int generation=revision,me=++nextToken;
            if(me>=1000000000){nextToken=1;me=1;}
            long start=time.ElapsedMilliseconds;
            int id=draft?999999999:p.Id;
            if(preview){previewSeq++;previewToken=me;}
            else{
                long old;
                if(run==null&&IsPlaying(p)){
                    if(p.Mode=="One shot")return;
                    if(p.Mode=="Play / stop"||p.Mode=="Loop"){StopPad(p);return;}
                    if(p.Mode=="Pause / resume"){
                        if(await Send("PAUSE",p.Id))foreach(var v in entries.Values.Where(v=>!v.Preview&&v.Pad.Id==p.Id)){
                            if(v.PauseAt==0)v.PauseAt=start;
                            else {v.Time+=start-v.PauseAt;v.PauseAt=0;}
                        }
                        return;
                    }
                }
                if(lastPress.TryGetValue(p.Id,out old)&&start-old<p.CooldownMs)return;
                lastPress[p.Id]=start;
                if(Hold(p))heldPads[p.Id]=me;
                pendingPads[p.Id]=me;
            }
            if(run!=null)run.Tokens[me]=p;
            int seq=previewSeq;
            Func<bool> valid=()=>!closing&&State.Attached&&revision==generation&&(run==null||run.Tokens.ContainsKey(me))&&(preview?seq==previewSeq:
                State.Armed&&!State.Muted&&pendingPads.ContainsKey(p.Id)&&(p.Mode=="Overlap"||pendingPads[p.Id]==me)
                &&(!Hold(p)||(heldPads.ContainsKey(p.Id)&&heldPads[p.Id]==me)));
            try{
                int group=0;
                if(!preview&&!String.IsNullOrWhiteSpace(p.Group)&&!groupIds.TryGetValue(p.Group,out group)){
                    group=groupIds.Count+1;groupIds[p.Group]=group;
                }
                bool loop=!preview&&(p.Mode=="Loop"||p.Mode=="Hold loop");
                int a=Media.Baked(p)?0:(int)Math.Round(p.Start*Media.Hz),b=Media.Baked(p)?0:(int)Math.Round(p.End*Media.Hz);
                for(int attempt=0;attempt<2;attempt++){
                    await Load(p,id,attempt!=0);
                    if(!valid())return;
                    if(!preview&&time.ElapsedMilliseconds-start>250){Message("Clip loaded too late. Press again to play.");return;}
                    try{
                        if(!preview&&p.SceneVoice>=0)HoldVoice("scene/"+me,p.SceneVoice,true);
                        await engine.Send("PLAY",id,me,preview?1:0,loop?1:0,Wire.F(Media.Gain(p)),Wire.F(p.Pan),a,b,(int)p.FadeInMs,(int)p.FadeOutMs,group,p.Mode=="Overlap"?p.MaxCopies:1);
                        break;
                    }catch(InvalidOperationException e)when(attempt==0&&(e.Message.ToLowerInvariant().Contains("load")||e.Message.ToLowerInvariant().Contains("cache"))){
                        loaded.Remove(id);
                    }
                }
                if(!valid()){await Send("RELEASE",me);if(!preview&&p.SceneVoice>=0)HoldVoice("scene/"+me,p.SceneVoice,false);return;}
                entries[me]=new Instance{Pad=p,Token=me,Time=time.ElapsedMilliseconds,Preview=preview,Loop=loop};
                if(!preview){
                    p.Uses++;p.LastUsed=DateTime.UtcNow.Ticks;recentChanges.Add(p.Id);saveTimer.Stop();saveTimer.Start();
                }
                Meters?.Invoke();
            }catch(Exception e){
                if(!preview&&p.SceneVoice>=0)HoldVoice("scene/"+me,p.SceneVoice,false);
                Message(e.Message);
            }
        }
        public async void Release(Pad p){
            int id;
            if(heldPads.TryGetValue(p.Id,out id)){
                heldPads.Remove(p.Id);
                if(p.SceneVoice>=0)HoldVoice("scene/"+id,p.SceneVoice,false);
                await Send("RELEASE",id);
            }
        }
        public async void StopPreview(){
            if(PrivateScene)CancelScene();
            previewSeq++;int old=previewToken;previewToken=0;
            if(old!=0)await Send("RELEASE",old);
            foreach(var v in entries.Values.Where(x=>x.Preview).ToList())if(v.Token!=old)await Send("RELEASE",v.Token);
        }
        public async void StopPad(Pad p){
            pendingPads.Remove(p.Id);heldPads.Remove(p.Id);
            if(State.Attached)await Send("STOPID",p.Id);
        }
        public void RandomPad(bool preview=false){
            var pool=Search("").Where(p=>!p.Missing&&!Hold(p)).ToList();
            if(pool.Count==0){Message("No playable sounds on this board.");return;}
            bag.RemoveAll(id=>!pool.Any(p=>p.Id==id));
            if(bag.Count==0){
                bag.AddRange(pool.OrderBy(x=>rng.Next()).Select(x=>x.Id));
                if(bag.Count>1&&bag[0]==lastRandom){bag[0]=bag[1];bag[1]=lastRandom;}
            }
            lastRandom=bag[0];bag.RemoveAt(0);
            Play(pool.First(p=>p.Id==lastRandom),preview);
        }
    }
}
