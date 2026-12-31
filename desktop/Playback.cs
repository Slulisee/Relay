using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Relay
{
    public partial class Controller
    {
        sealed class Instance
        {
            public Pad Pad;
            public int Token;
            public long Time,PauseAt,AfterPoll;
            public bool Preview,Loop,Started;
            public TransportRow Transport;
            public int SoloSource;
        }
        int nextToken=1, previewToken, previewSeq;
        readonly Dictionary<int,Instance> entries=new Dictionary<int,Instance>();
        readonly Dictionary<int,int> heldPads=new Dictionary<int,int>(),pendingPads=new Dictionary<int,int>();
        readonly Dictionary<int,Pad> launching=new Dictionary<int,Pad>();
        readonly HashSet<int> submitted=new HashSet<int>();
        long pollSerial;

        readonly Dictionary<int,string> loaded=new Dictionary<int,string>();
        readonly Dictionary<int,long> lastPress=new Dictionary<int,long>();
        readonly Dictionary<string,int> groupIds=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        readonly SemaphoreSlim loading=new SemaphoreSlim(1);
        readonly Random rng=new Random();
        readonly List<int> bag=new List<int>();
        int lastRandom;
        static bool Hold(Pad p){return p.Mode=="Hold"||p.Mode=="Hold loop";}
        internal static void SanitizePadMix(Pad p){
            p.LiveSend=Wire.Clamp(p.LiveSend,0,2);
            p.MonitorSend=Wire.Clamp(p.MonitorSend,0,2);
            p.LoopCrossfadeMs=Wire.Clamp(p.LoopCrossfadeMs,0,200);
            if(p.Priority<0||p.Priority>2)p.Priority=1;
            if(p.OtherPads<0||p.OtherPads>2)p.OtherPads=0;
        }
        internal static void KeepLockedMix(Pad oldPad,Pad update){
            if(oldPad==null||!oldPad.VolumeLocked)return;
            update.VolumeLocked=true;
            update.GainDb=oldPad.GainDb;update.Normalize=oldPad.Normalize;
            update.LiveSend=oldPad.LiveSend;update.MonitorSend=oldPad.MonitorSend;
            update.Pan=oldPad.Pan;
        }
        static bool VoiceOnPlay(Pad p){return p.SceneVoice>=0&&p.LiveSend>0;}
        static bool InGroup(Pad p,string group){
            return String.Equals((p.Group??"").Trim(),group,StringComparison.OrdinalIgnoreCase);
        }
        void CancelLaunching(Func<Pad,bool> matches,HashSet<int> prior=null,SceneRun[] scenes=null){
            if(activeScenes.Count!=0)CancelLoadingScenes(matches,scenes);
            foreach(var pair in launching.Where(x=>(prior==null||prior.Contains(x.Key))&&matches(x.Value)).ToArray()){
                CancelTalk(pair.Key);launching.Remove(pair.Key);
                if(prior==null)submitted.Remove(pair.Key);
                int held;
                if(heldPads.TryGetValue(pair.Value.Id,out held)&&held==pair.Key)heldPads.Remove(pair.Value.Id);
            }
        }
        public async void StopGroup(Pad p){
            string group=(p.Group??"").Trim();
            if(group.Length==0)return;
            CancelLaunching(x=>InGroup(x,group));
            foreach(var item in entries.Values.Where(x=>!x.Preview&&InGroup(x.Pad,group))){
                int held;
                if(heldPads.TryGetValue(item.Pad.Id,out held)&&held==item.Token)heldPads.Remove(item.Pad.Id);
            }
            int id;
            if(State.Attached&&groupIds.TryGetValue(group,out id))await Send("STOPGROUP",id);
        }
        void Purge(){
            if(preloading!=null&&(pinRequests.Count!=0||Settings.ReadyPads.Count!=0))retryReady=true;
            preloading?.Cancel();
            ClearTalk();ResetGestures();
            CancelLoopback();
            CancelSetlist(bulkStop:true);
            CancelScene(bulkStop:true);
            CancelShareRender();revision++;session++;previewSeq++;previewToken=0;
            // Mute and disarm invalidate play events. Previously confirmed pins
            // remain owned by this connection across either transition.
            PreparingReady=false;ReadyRevision++;
            if(readyBytes.Count==0)loaded.Clear();
            else foreach(int id in loaded.Keys.Where(x=>!readyBytes.ContainsKey(x)).ToArray())loaded.Remove(id);
            entries.Clear();heldPads.Clear();pendingPads.Clear();launching.Clear();submitted.Clear();voiceHolds.Clear();
        }
        void SyncTokens(string list){
            if(entries.Count==0&&activeScenes.Count==0)return;
            var ids=new HashSet<int>(list.Split(',').Select(I));
            if(activeScenes.Count!=0)AddClockTokens(ids);
            foreach(var pair in entries.ToArray()){
                var v=pair.Value;
                if(polling&&v.AfterPoll>=pollSerial)continue;
                if(ids.Contains(pair.Key)){v.Started=true;continue;}
                if(!v.Started&&time.ElapsedMilliseconds-v.Time<180)continue;
                entries.Remove(pair.Key);
                if(v.Preview&&v.Token==previewToken)previewToken=0;
                if(!v.Preview&&VoiceOnPlay(v.Pad))HoldVoice("scene/"+pair.Key,v.Pad.SceneVoice,false);
                int held;
                if(!v.Preview&&heldPads.TryGetValue(v.Pad.Id,out held)&&held==pair.Key)heldPads.Remove(v.Pad.Id);
            }
        }
        public bool IsPlaying(Pad p){return entries.Values.Any(v=>v.Pad.Id==p.Id&&!v.Preview);}
        public bool IsPreview(Pad p){return entries.Values.Any(v=>v.Pad.Id==p.Id&&v.Preview);}
        public double Progress(Pad p){
            var v=entries.Values.LastOrDefault(x=>x.Pad.Id==p.Id);
            if(v==null)return 0;
            if(v.Transport!=null&&v.Transport.Frames>0)return (double)v.Transport.Position/v.Transport.Frames;
            double elapsed=((v.PauseAt>0?v.PauseAt:time.ElapsedMilliseconds)-v.Time)/1000d;
            double length=Math.Max(.001,Media.Seconds(v.Pad));
            if(!v.Loop||elapsed<length)return Math.Min(1,elapsed/length);
            double overlap=Math.Min(v.Pad.LoopCrossfadeMs*.001,length*.5);
            return (overlap+(elapsed-length)%(length-overlap))/length;
        }
        static int LoadHead(Pad p){return Media.Baked(p)?0:(int)Math.Round(p.Start*Media.Hz);}
        static string LoadVersion(Pad p){return Media.Version(p)+"/"+LoadHead(p);}
        async Task Load(Pad p,int id,bool force=false,CancellationToken cancel=default,bool pin=false){
            int stamp=session;
            int head=LoadHead(p);
            string version=LoadVersion(p),prev;
            if(!pin&&!force&&loaded.TryGetValue(id,out prev)&&prev==version)return;
            await loading.WaitAsync(cancel);
            try{
                if(stamp!=session||closing)return;
                if(!force&&loaded.TryGetValue(id,out prev)&&prev==version){
                    if(!pin||ReadyBytes(id)>0)return;
                    if(await PinCached(id,stamp,cancel)>0)return;
                    if(stamp!=session||closing||cancel.IsCancellationRequested)return;
                    loaded.Remove(id); // Old, unprotected copy was already evicted.
                }
                string path=await Task.Run(()=>media.Prepared(p,cancel),cancel);
                cancel.ThrowIfCancellationRequested();
                if(session!=stamp||closing)return;
                // Until LOAD completes another request must wait for this
                // replacement, even if it happens to want the old version.
                loaded.Remove(id);ForgetPin(id);
                await loader.Send("LOAD",id,path,head);
                if(stamp!=session||closing)return;
                loaded[id]=version;
                if(pin&&await PinCached(id,stamp,cancel)==0&&!cancel.IsCancellationRequested&&stamp==session)
                    throw new InvalidOperationException("Could not verify the audio cache.");
            }finally{loading.Release();}
        }
        static int playbackPreparation;
        static void PreparePlayback(){
            // JIT only. Do not send a dummy PLAY, consume a token, decode a
            // file or mutate the library. The normal trigger never awaits us.
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
            try{
                var method=typeof(Controller).GetMethod(nameof(PlayCore),flags);
                var body=method?.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType.GetMethod("MoveNext",flags);
                if(body!=null)RuntimeHelpers.PrepareMethod(body.MethodHandle);
                var gesture=typeof(Controller).GetMethod(nameof(RunGesture),flags);
                if(gesture!=null)RuntimeHelpers.PrepareMethod(gesture.MethodHandle);
            }catch(Exception e){
                // Optional optimization. The runtime can compile on demand.
                Debug.WriteLine(e.Message);
            }
        }
        CancellationTokenSource preloading;
        async void Preload(){
            // Speculative loads have a shorter lifetime than the connection.
            // Never make a real trigger wait behind a queue of obsolete boards.
            preloading?.Cancel();
            readyErrors.Clear();PreparingReady=false;ReadyRevision++;
            if(!State.Attached||closing)return;
            if(Interlocked.Exchange(ref playbackPreparation,1)==0)_=Task.Run(PreparePlayback);
            int stamp=session;
            using(var owner=new CancellationTokenSource()){
                preloading=owner;
                try{
                    var list=ReadyList();
                    if(list.Count>0||pinRequests.Count>0){
                        PreparingReady=!Offline.Paused;
                        await SyncReady(list,stamp,owner.Token);
                        if(owner.IsCancellationRequested||stamp!=session||!State.Attached||closing)return;
                        PreparingReady=false;ReadyRevision++;
                    }
                    if(Offline.Paused)return;
                    var skip=list.Count>0?new HashSet<int>(list.Select(p=>p.Id)):null;
                    var candidates=Search("").Where(x=>!x.Missing&&(skip==null||!skip.Contains(x.Id))).OrderByDescending(x=>x.Favorite).ThenBy(x=>x.Duration).Take(64).ToArray();
                    double budget=(State.Rate==96000?120:235)-readyBytes.Values.Sum()/(8.0*Math.Max(1,State.Rate));
                    foreach(var p in candidates){
                        if(owner.IsCancellationRequested||stamp!=session||!State.Attached||closing)return;
                        double n=Media.Baked(p)?Media.Seconds(p):p.Duration;if(n>8)n=.25;if(n>budget)continue;
                        try{await Load(p,p.Id,false,owner.Token);budget-=n;}catch(Exception){}
                    }
                }catch(OperationCanceledException){}
                catch(Exception e){
                    if(!owner.IsCancellationRequested&&stamp==session&&!closing)Message(e.Message);
                }finally{
                    if(preloading==owner){preloading=null;PreparingReady=false;ReadyRevision++;}
                }
            }
        }
        public void Play(Pad p,bool preview=false){PlayCore(p,preview,false);}
        public void PreviewEdit(Pad p){PreviewDraft(p,false);}
        // Claim the token only after the send and cooldown gates pass. A second
        // source can press the same pad before this source receives its up.
        internal Action PressPad(Pad p){return PressPad(p,null);}
        Action PressPad(Pad p,Pad source){
            if(!Hold(p)){PlayCore(p,false,false,source:source);return null;}
            int token=0,generation=revision;
            PlayCore(p,false,false,source:source,claim:t=>token=t);
            if(token==0)return null;
            return ()=>{
                int owned=token;token=0;
                if(owned!=0&&generation==revision)ReleasePress(p,owned);
            };
        }
        internal int PreviewDraft(Pad p,bool repeat){
            int previous=previewToken;
            PlayCore(p.Clone(),true,true,null,repeat);
            return previous==previewToken?0:previewToken;
        }
        internal void StopDraft(int token){
            if(token>0&&token==previewToken)StopPreview();
        }
        enum CueDecision { Canceled, Active, Expired, Rejected, Finished }
        async Task<CueDecision> ConfirmCue(Link connection,string receipt,long deadline,Func<bool> valid,long directPress){
            // Only the audio callback can decide whether it started on time.
            // A pending reply sampled before expiry may arrive after playback.
            bool retried=false;
            while(connection==engine&&valid()){
                string[] result;
                bool timed=directPress>0&&!legacyReceipts;
                try{
                    result=timed?await connection.Send("PLAYRESULT",receipt,"TIME"):
                        await connection.Send("PLAYRESULT",receipt);
                }catch(InvalidOperationException e)when(timed&&e.Message=="Incorrect number of parameters"){
                    // An older engine can still answer the original read-only query.
                    if(connection!=engine||!valid())return CueDecision.Canceled;
                    legacyReceipts=true;
                    continue;
                }
                if(connection!=engine||!valid())return CueDecision.Canceled;
                if(result.Length!=2&&(!timed||result.Length!=4))throw new IOException("Incompatible Relay engine. Install matching files.");
                if(timed)PadTimes.Observe(directPress,result);
                switch(result[1]){
                    case "1":return CueDecision.Active;
                    case "2":Message(Link.ExpiredCue);return CueDecision.Expired;
                    case "3":return CueDecision.Rejected;
                    case "4":return CueDecision.Finished;
                    case "0":
                        long now=Stopwatch.GetTimestamp();
                        if(retried&&now>deadline+Stopwatch.Frequency/5)throw new TimeoutException(Link.ExpiredCue);
                        retried=now>deadline;
                        if(!retried)await Task.Delay(1);
                        else await Task.Delay(5);
                        break;
                    default:throw new IOException("Incompatible Relay engine. Install matching files.");
                }
            }
            return CueDecision.Canceled;
        }
        async void PlayCore(Pad p,bool preview,bool draft,SceneRun run=null,bool repeatPreview=false,Pad source=null,Action<int> claim=null){
            long pressed=Stopwatch.GetTimestamp();
            bool ending=run!=null&&run.Ending;
            string ticket=preview?null:padsTicket;
            if(State.StripMuted&&(run!=null||(!preview&&(!State.PadsOnly||!Settings.PadsWhileMuted||
                ticket==null||!Pads.Contains(source??p))))){Message(MutedStripNotice);return;}
            if(preview&&run==null&&PrivateSetlist)CancelSetlist();
            if(preview&&run==null&&PrivateScene)CancelScene();
            if(!State.Attached){Message("Connect an audio route first.");return;}
            if(!preview&&(!State.Armed||State.Muted||RouteKey()!=connectedRoute)){Message("Enable live output first. Nothing has been queued.");return;}
            if(p.Missing){Message("Relink this missing sound in Edit.");return;}
            if(!preview&&!prioritySupported&&(p.Priority!=1||p.ProtectPlayback)){
                Message("Update the audio engine to use protected playback or priority.");return;
            }
            if(!preview&&p.LiveSend<=0&&(p.MonitorSend<=0||!Settings.Monitor)){
                Message("Both pad sends are silent. Check pad levels and monitoring.");return;
            }
            int delay=run==null&&!preview&&ticket==null?DirectDelay(p):0;
            int generation=revision,me=NewPlayToken();
            long voiceIntent=++nextVoiceIntent;
            bool stopsOthers=!preview&&!ending&&p.LiveSend>0&&p.OtherPads==2;
            var olderPads=stopsOthers?new HashSet<int>(launching.Keys):null;
            var olderScenes=stopsOthers?activeScenes.ToArray():null;
            long start=time.ElapsedMilliseconds;
            int id=draft?999999999:p.Id;
            if(preview){CancelShareRender();previewSeq++;previewToken=me;}
            else{
                long old;
                if(run==null&&(IsPlaying(p)||submitted.Any(t=>launching.TryGetValue(t,out var pad)&&pad.Id==p.Id))){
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
                bool cooling=lastPress.TryGetValue(p.Id,out old)&&start-old<p.CooldownMs;
                if(delay>0&&!CanWait(p,cooling))return;
                if(cooling)return;
                lastPress[p.Id]=start;
                if(!ending){
                    if(Hold(p)){heldPads[p.Id]=me;claim?.Invoke(me);}
                    pendingPads[p.Id]=me;
                }
                launching[me]=p;
            }
            if(run!=null)run.Tokens[me]=p;
            if(ending)pendingEndings.Add(run);
            int seq=previewSeq;
            Func<bool> valid=()=>!closing&&State.Attached&&revision==generation&&(run==null||run.Tokens.ContainsKey(me))&&(preview?seq==previewSeq:
                ending?launching.ContainsKey(me)&&EndingAllowed(run)&&!p.Missing&&Pads.Contains(p):
                State.Armed&&!State.Muted&&ticket==padsTicket&&(ticket==null||Settings.PadsWhileMuted)&&launching.ContainsKey(me)&&pendingPads.ContainsKey(p.Id)&&(p.Mode=="Overlap"||pendingPads[p.Id]==me)
                &&(!Hold(p)||(heldPads.ContainsKey(p.Id)&&heldPads[p.Id]==me)));
            WaitingPad wait=null;
            bool heldVoice=false,uncertain=false,finished=false;
            long deadline=preview?0:pressed+Stopwatch.Frequency*(delay+250L)/1000;
            var connection=engine;
            try{
                if(delay>0){
                    wait=new WaitingPad{Id=p.Id,Due=start+delay};
                    talkWaits.Add(me,wait);
                }
                Media.CheckTrim(p);
                int group=preview||ending?0:GroupNumber(p);
                bool loop=preview?repeatPreview:!ending&&(p.Mode=="Loop"||p.Mode=="Hold loop");
                bool voiceOnPlay=!preview&&ticket==null&&VoiceOnPlay(p)&&(run==null||!run.SuppressVoice);
                int a=Media.Baked(p)?0:(int)Math.Round(p.Start*Media.Hz),b=Media.Baked(p)?0:(int)Math.Round(p.End*Media.Hz);
                Pad loadingSource=null;
                for(int attempt=0;attempt<2;attempt++){
                    var load=Load(p,id,attempt!=0,wait?.Cancel.Token??CancellationToken.None);
                    // A library edit replaces the row but can keep its ID.
                    // Only a suspended direct load needs a membership check.
                    // Gestures own the original row, while detached variants,
                    // drafts, scenes and setlists have separate lifetimes.
                    if(!load.IsCompleted&&run==null&&!draft&&Pads.Contains(source??p))
                        loadingSource=source??p;
                    await load;
                    if(!valid()||(loadingSource!=null&&(loadingSource.Missing||!Pads.Contains(loadingSource))))return;
                    if(wait!=null){
                        await WaitForTalk(wait);
                        if(!valid()||RouteKey()!=connectedRoute||!Pads.Contains(source??p)||(source??p).Missing)return;
                    }
                    if(!preview&&Stopwatch.GetTimestamp()>deadline){Message(Link.ExpiredCue);return;}
                    try{
                        object[] play={"PLAY",id,me,preview?1:0,loop?1:0,Wire.F(Media.Gain(p)),Wire.F(p.Pan),a,b,(int)p.FadeInMs,(int)p.FadeOutMs,group,ending||p.Mode=="Overlap"?p.MaxCopies:1,
                            Wire.F(p.LiveSend),Wire.F(p.MonitorSend),p.DuckUnderSpeech?1:0,ending?0:p.OtherPads,Wire.F(p.LoopCrossfadeMs)};
                        if(!preview&&(p.Priority!=1||p.ProtectPlayback)){
                            Array.Resize(ref play,20);
                            play[18]=p.Priority;play[19]=p.ProtectPlayback?1:0;
                        }
                        if(wait!=null)talkWaits.Remove(me);
                        if(ticket!=null){
                            // Only direct library pads can reach this branch. A normal
                            // PLAY or a ticket from a previous arm cannot cross over.
                            Array.Resize(ref play,play.Length+1);
                            Array.Copy(play,1,play,2,play.Length-2);
                            play[0]="PLAYPADS";play[1]=ticket;
                        }
                        if(preview)await connection.Send(play);
                        else{
                            Array.Resize(ref play,play.Length+1);
                            play[play.Length-1]=deadline;
                            var request=connection.SendBefore(deadline,play);
                            submitted.Add(me);
                            uncertain=true;
                            // The writer is FIFO. Let a same-tick scene ramp target
                            // the queued token even before its first rendered block.
                            if(run?.PendingRamps!=null&&valid())FlushSceneRamp(run,me);
                            string[] queuedCue;
                            try{queuedCue=await request;}
                            catch(Exception ex)when(ex is InvalidOperationException||ex is TimeoutException){
                                uncertain=false;submitted.Remove(me);throw;
                            }
                            if(queuedCue.Length!=2)throw new IOException("Incompatible Relay engine. Install matching files.");
                            var decision=await ConfirmCue(connection,queuedCue[1],deadline,valid,run==null&&delay==0?pressed:0);
                            if(decision==CueDecision.Canceled)return;
                            uncertain=false;
                            if(decision==CueDecision.Expired||decision==CueDecision.Rejected)return;
                            finished=decision==CueDecision.Finished;
                        }
                        if(run?.PendingRamps!=null&&valid())FlushSceneRamp(run,me);
                        break;
                    }catch(InvalidOperationException e)when(!uncertain&&e.Message!=Link.ExpiredCue&&attempt==0&&(e.Message.ToLowerInvariant().Contains("load")||e.Message.ToLowerInvariant().Contains("cache"))){
                        loaded.Remove(id);ForgetPin(id);
                        if(heldVoice){HoldVoice("scene/"+me,p.SceneVoice,false);heldVoice=false;}
                    }
                }
                long queued=time.ElapsedMilliseconds;
                if(!valid()){await Send("RELEASE",me);if(heldVoice)HoldVoice("scene/"+me,p.SceneVoice,false);return;}
                if(!finished){
                    if(voiceOnPlay&&voiceIntent>=lastVoiceIntent){HoldVoice("scene/"+me,p.SceneVoice,true,voiceIntent);heldVoice=true;}
                    entries[me]=new Instance{Pad=p,Token=me,Time=queued,Preview=preview,Loop=loop,Started=!preview,AfterPoll=pollSerial};
                }
                if(run?.PendingRamps!=null)FlushSceneRamp(run,me);
                if(!preview){
                    if(stopsOthers)CancelLaunching(x=>x.Id!=p.Id,olderPads,olderScenes);
                    var counted=source??p;
                    counted.Uses++;counted.LastUsed=DateTime.UtcNow.Ticks;recentChanges.Add(counted.Id);saveTimer.Stop();saveTimer.Start();
                }
                Meters?.Invoke();
            }catch(OperationCanceledException)when(wait!=null&&wait.Cancel.IsCancellationRequested){
                return;
            }catch(Exception e){
                if(heldVoice)HoldVoice("scene/"+me,p.SceneVoice,false);
                Message(e.Message);
            }finally{
                if(wait!=null){talkWaits.Remove(me);wait.Cancel.Dispose();}
                if(ending)pendingEndings.Remove(run);
                run?.PendingRamps?.Remove(me);
                bool unclaimed=submitted.Remove(me)&&uncertain;
                launching.Remove(me);
                if(unclaimed&&connection==engine&&!closing&&generation==revision)
                    ReleaseSceneToken(me);
                if(preview&&previewToken==me&&!entries.ContainsKey(me))previewToken=0;
                int held;
                if(!preview&&!entries.ContainsKey(me)&&heldPads.TryGetValue(p.Id,out held)&&held==me)heldPads.Remove(p.Id);
            }
        }
        public void Release(Pad p){
            if(heldPads.TryGetValue(p.Id,out int token))ReleasePress(p,token);
        }
        async void ReleasePress(Pad p,int token){
            // A newer delayed press can own the map while the old loop is
            // still audible. Only retire this exact instance in either case.
            if(heldPads.TryGetValue(p.Id,out int held)&&held==token)heldPads.Remove(p.Id);
            else if(!(entries.TryGetValue(token,out var live)&&live.Pad==p)&&
                    !(launching.TryGetValue(token,out var pending)&&pending==p))return;
            if(talkWaits.ContainsKey(token)){CancelTalk(token);return;}
            submitted.Remove(token);
            if(VoiceOnPlay(p))HoldVoice("scene/"+token,p.SceneVoice,false);
            await Send("RELEASE",token);
        }
        public async void StopPreview(){
            if(PrivateSetlist)CancelSetlist();
            if(PrivateScene)CancelScene();
            CancelShareRender();previewSeq++;int old=previewToken;previewToken=0;
            var stale=entries.Values.Where(x=>x.Preview&&x.Token!=old).ToList();
            if(old!=0)await Send("RELEASE",old);
            foreach(var v in stale)await Send("RELEASE",v.Token);
        }
        public async void StopPad(Pad p){
            pendingPads.Remove(p.Id);heldPads.Remove(p.Id);
            CancelLaunching(x=>x.Id==p.Id);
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
