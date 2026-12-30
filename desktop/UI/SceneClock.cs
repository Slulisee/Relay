using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    public partial class Controller
    {
        // Only the saved preference belongs to the scene. The running clock
        // belongs to this connection, including every pending clip reference.
        sealed class AudioPlan
        {
            internal int Handle,Rate,Position;
            internal bool Submitted,Accepted,Polling;
            internal ulong Counted;
            internal readonly CancellationTokenSource Cancel=new CancellationTokenSource();
            internal readonly List<int> Indices=new List<int>();
            internal readonly Dictionary<int,Instance> Plays=new Dictionary<int,Instance>();
            internal readonly Dictionary<int,Pad> Sounds=new Dictionary<int,Pad>();
        }
        int nextAudioPlan;
        const string AudioLate="Sounds took too long to prepare. Use Keep ready and try again.";
        const string AudioShort="Audio clock needs short sounds that fit in memory.";
        string ClockIssue(Scene plan)
        {
            if(plan.Cues.Any(c=>c.Kind=="Voice"||c.Kind=="Restore"))
                return "Turn off Audio clock to use voice cues.";
            var ids=new HashSet<int>();
            foreach(var cue in plan.Cues){
                if(cue.Kind=="Play")ids.Add(cue.Id);
                else if(cue.Kind=="Pick")ids.UnionWith(cue.Choices);
            }
            if(ids.Count==0)return "Audio clock needs a Play sound cue.";
            foreach(var p in Pads){
                if(!ids.Remove(p.Id))continue;
                if(p.SceneVoice>=0||p.CooldownMs>0)
                    return "Turn off Audio clock for sounds with a linked voice or cooldown.";
                // Longer files only keep a quarter second past their trim
                // point in memory. Baked clips use the edited duration.
                if(Media.Baked(p)?Media.Seconds(p)>8:p.Duration>8&&Media.Seconds(p)>.25)return AudioShort;
                if(ids.Count==0)break;
            }
            return null;
        }
        int NewPlayToken(){
            if(++nextToken>=1000000000)nextToken=1;
            return nextToken;
        }
        int GroupNumber(Pad p){
            string name=(p.Group??"").Trim();
            if(name.Length==0)return 0;
            if(!groupIds.TryGetValue(name,out int group))groupIds[name]=group=groupIds.Count+1;
            return group;
        }
        static string JoinCue(params object[] fields){
            return String.Join(",",Array.ConvertAll(fields,x=>Convert.ToString(x,CultureInfo.InvariantCulture)));
        }
        string ClockCommand(SceneRun run)
        {
            var clocked=run.Clock;
            var lines=new List<string>();
            for(int i=0;i<run.Plan.Cues.Count;i++){
                var cue=run.Plan.Cues[i];
                if(cue.Kind=="Prompt")continue;
                clocked.Indices.Add(i);
                if(cue.Kind=="Stop")lines.Add(JoinCue(cue.At,"STOPID",cue.Id));
                else if(cue.Kind=="Ramp")lines.Add(JoinCue(cue.At,"RAMP",cue.Id,Wire.F(cue.LevelPermille/1000d),cue.RampMs));
                else{
                    var pad=clocked.Sounds[cue.Id];
                    int token=NewPlayToken();
                    bool loop=pad.Mode=="Loop"||pad.Mode=="Hold loop";
                    int end=Media.Baked(pad)?0:(int)Math.Round(pad.End*Media.Hz);
                    clocked.Plays[i]=new Instance{Token=token,Pad=pad,Loop=loop};
                    lines.Add(JoinCue(cue.At,"PLAY",pad.Id,token,0,loop?1:0,Wire.F(Media.Gain(pad)),Wire.F(pad.Pan),
                        LoadHead(pad),end,(int)pad.FadeInMs,(int)pad.FadeOutMs,GroupNumber(pad),pad.Mode=="Overlap"?pad.MaxCopies:1,
                        Wire.F(pad.LiveSend),Wire.F(pad.MonitorSend),pad.DuckUnderSpeech?1:0,pad.OtherPads,Wire.F(pad.LoopCrossfadeMs),
                        pad.Priority,pad.ProtectPlayback?1:0));
                }
            }
            return String.Join(";",lines);
        }
        async void StartAudioPlan(SceneRun run)
        {
            if(++nextAudioPlan>=1000000000)nextAudioPlan=1;
            var audioPlan=run.Clock=new AudioPlan{Handle=nextAudioPlan,Rate=State.Rate};
            var source=engine;
            int stamp=revision;
            try{
                var ids=new HashSet<int>(run.Plan.Cues.Where(c=>c.Kind=="Play").Select(c=>c.Id));
                foreach(var pad in Pads){
                    if(ids.Remove(pad.Id))audioPlan.Sounds.Add(pad.Id,pad);
                    if(ids.Count==0)break;
                }
                if(ids.Count!=0)throw new InvalidOperationException("Scene stopped because a sound is missing.");
                foreach(var pad in audioPlan.Sounds.Values){
                    if(pad.LiveSend<=0&&(pad.MonitorSend<=0||!Settings.Monitor))
                        throw new InvalidOperationException("Both pad sends are silent. Check pad levels and monitoring.");
                    await Load(pad,pad.Id,false,audioPlan.Cancel.Token);
                    if(!activeScenes.Contains(run))return;
                    if(time.ElapsedMilliseconds-run.Start>250)throw new InvalidOperationException(AudioLate);
                }
                if(closing||connecting||source!=engine||!CanUseMic||!State.Armed||State.Muted||!State.Attached||State.Rate!=audioPlan.Rate||
                   revision!=stamp||RouteKey()!=connectedRoute||audioPlan.Sounds.Values.Any(p=>p.Missing||!Pads.Contains(p))){
                    CancelScene(run.Plan.Id);return;
                }
                var commands=ClockCommand(run);
                if(time.ElapsedMilliseconds-run.Start>250)throw new InvalidOperationException(AudioLate);
                run.Index=run.Plan.Cues.Count;
                run.Start=time.ElapsedMilliseconds;
                // Submit and cancel through the same FIFO. Even a release
                // before the reply reaches the UI follows this exact plan.
                var request=source.Send("CLOCK",audioPlan.Handle,run.Plan.Duration,audioPlan.Rate,commands);
                audioPlan.Submitted=true;
                await request;
                if(!activeScenes.Contains(run))return;
                audioPlan.Accepted=true;
                PollAudioPlan(run);
            }catch(Exception ex){
                if(!activeScenes.Contains(run))return;
                CancelScene(run.Plan.Id);
                // An unpinned clip can have been evicted by a different load.
                // Forget those cache hints so the next attempt reloads it.
                if(ex.Message=="Clip not loaded"){
                    foreach(var pad in audioPlan.Sounds.Values)
                        if(ReadyBytes(pad.Id)==0)loaded.Remove(pad.Id);
                    Message(AudioLate);
                }else Message(ex.Message);
            }finally{audioPlan.Cancel.Dispose();}
        }
        void AddClockTokens(HashSet<int> active)
        {
            foreach(var run in activeScenes){
                if(run.Clock==null)continue;
                foreach(var pair in run.Clock.Plays){
                    var play=pair.Value;
                    if(!active.Contains(play.Token)||entries.ContainsKey(play.Token))continue;
                    play.Time=run.Start+run.Plan.Cues[pair.Key].At;
                    play.Started=true;entries.Add(play.Token,play);
                }
            }
        }
        async void PollAudioPlan(SceneRun run)
        {
            var timeline=run.Clock;
            if(!timeline.Accepted||timeline.Polling)return;
            timeline.Polling=true;
            try{
                var result=await engine.Send("CLOCKINFO",timeline.Handle);
                if(!activeScenes.Contains(run))return;
                int frame=Int32.Parse(result[1],CultureInfo.InvariantCulture);
                ulong mask=UInt64.Parse(result[2],CultureInfo.InvariantCulture);
                if(frame<0){CancelScene(run.Plan.Id);return;}
                timeline.Position=(int)((long)frame*1000/timeline.Rate);
                ulong added=mask&~timeline.Counted;
                if(added!=0){
                    for(int n=0;n<timeline.Indices.Count;n++){
                        int i=timeline.Indices[n];
                        if((added&(1UL<<n))==0||!timeline.Plays.TryGetValue(i,out var play))continue;
                        var pad=play.Pad;
                        if(run.NextSeeds!=null&&run.NextSeeds[i]!=0)RememberDraw(run.Plan.Id,i,pad.Id,run.NextSeeds[i]);
                        if(!Pads.Contains(pad))continue;
                        pad.Uses++;pad.LastUsed=DateTime.UtcNow.Ticks;recentChanges.Add(pad.Id);
                    }
                    timeline.Counted|=mask;
                    saveTimer.Stop();saveTimer.Start();
                }
                if(frame>=((long)run.Plan.Duration*timeline.Rate+500)/1000){
                    // The mixer released every remaining copy at the actual
                    // frame boundary. No desktop timer can cut off its tail.
                    timeline.Submitted=false;CancelScene(run.Plan.Id);return;
                }
                run.Prompt=null;
                foreach(var cue in run.Plan.Cues){
                    if(cue.At>timeline.Position)break;
                    if(cue.Kind=="Prompt"){
                        int left=cue.At+cue.ShowMs-timeline.Position;
                        run.Prompt=left>0?cue.Prompt:null;
                        run.PromptUntil=time.ElapsedMilliseconds+left;
                    }
                }
                PublishScenePrompt();
            }catch(Exception e){
                if(activeScenes.Contains(run)){CancelScene(run.Plan.Id);Message(e.Message);}
            }finally{timeline.Polling=false;}
        }
        async void CancelAudioPlan(AudioPlan timeline)
        {
            if(!timeline.Submitted){
                // An accepted plan has finished and disposed its loader.
                if(!timeline.Accepted)timeline.Cancel.Cancel();
                return;
            }
            var source=engine;
            var safety=emergency;
            try{await source.Send("UNCLOCK",timeline.Handle);}
            catch(Exception e){
                if(closing||source!=engine)return;
                try{if(safety!=null)await safety.Send("STOP");}catch(Exception){}
                Message(e.Message);
            }
        }
        void CancelChangedAudioPlans(){
            foreach(var run in activeScenes.Where(s=>s.Clock!=null).ToArray()){
                if(run.Clock.Sounds.Values.Any(p=>p.Missing||!Pads.Contains(p)))CancelScene(run.Plan.Id);
            }
        }
        void CancelLoadingScenes(Func<Pad,bool> matches,SceneRun[] prior=null){
            foreach(var run in activeScenes.Where(s=>(prior==null||prior.Contains(s))&&s.Clock!=null&&!s.Clock.Submitted&&s.Clock.Sounds.Values.Any(matches)).ToArray())
                CancelScene(run.Plan.Id);
        }
    }
}
