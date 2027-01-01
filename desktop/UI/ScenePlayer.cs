using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Relay
{
    // A data-only sequence. Timers, active playback tokens and held voices are
    // session state, and never enter the database or a shared board pack.
    public sealed class SceneCue
    {
        public int At,Id;
        public string Kind="Play";
        public int[] Choices;
        public string Prompt;
        public int ShowMs;
        public int LevelPermille,RampMs;
        public SceneCue Copy(){
            var copy=(SceneCue)MemberwiseClone();
            if(Choices!=null)copy.Choices=(int[])Choices.Clone();
            return copy;
        }
    }
    public sealed class Scene
    {
        public int Id,Duration=5000,ReleasePadId;
        public int PickSeed=Guid.NewGuid().GetHashCode()&Int32.MaxValue;
        public string Name="",Key="";
        public bool Hold,AudioClock;
        public List<SceneCue> Cues=new List<SceneCue>();
        public Scene Copy()
        {
            var copy=(Scene)MemberwiseClone();
            copy.Cues=Cues.OrderBy(c=>c.At).Select(c=>c.Copy()).ToList();
            return copy;
        }
    }

    public partial class Controller
    {
        sealed class SceneRun
        {
            internal Scene Plan;
            internal AudioPlan Clock;
            internal bool Private,SuppressVoice,Ending;
            internal IntPtr Focus;
            internal string Input;
            internal string Source {get{return "sequence/"+Plan.Id;}}
            internal long Start;
            internal int Index;
            internal int[] NextSeeds;
            internal string Prompt;
            internal long PromptUntil;
            internal readonly Dictionary<int,Pad> Tokens=new Dictionary<int,Pad>();
            // A cue can follow Play while the file is still loading. Keep the
            // last target for this exact instance, never for a future pad ID.
            internal Dictionary<int,SceneCue> PendingRamps;
        }
        readonly List<SceneRun> activeScenes=new List<SceneRun>();
        readonly HashSet<SceneRun> pendingEndings=new HashSet<SceneRun>();
        [DllImport("user32.dll",EntryPoint="GetForegroundWindow")]
        static extern IntPtr SceneWindow();
        IntPtr SceneFocus(){return Fake?new IntPtr(1):SceneWindow();}
        SceneRun sequence {get{return activeScenes.LastOrDefault();}}
        internal bool HasScene(int id){return activeScenes.Any(s=>s.Plan.Id==id);}
        DispatcherTimer sceneTimer;
        internal Scene RunningScene {get{return sequence?.Plan;}}
        internal bool PrivateScene {get{return sequence!=null&&sequence.Private;}}
        internal long ScenePosition {get{return sequence==null?0:sequence.Clock!=null?sequence.Clock.Position:time.ElapsedMilliseconds-sequence.Start;}}

        internal string SceneIssue(Scene plan)
        {
            if(plan==null||String.IsNullOrWhiteSpace(plan.Name)||plan.Name.Trim().Length>64)return "Choose a scene name up to 64 characters.";
            if(plan.Duration<100||plan.Duration>180000)return "Set the scene length between 100 and 180,000 ms.";
            if(plan.Cues==null||plan.Cues.Count<1||plan.Cues.Count>64)return "Add between 1 and 64 cues.";
            if(plan.PickSeed<0)return "Enter a nonnegative seed.";
            if(plan.ReleasePadId!=0){
                if(!plan.Hold)return "A release sound needs Hold to run.";
                if(plan.Cues.Count==64)return "Keep one of the 64 cues free for the release sound.";
                if(!Pads.Any(p=>p.Id==plan.ReleasePadId&&!p.Missing))return "Choose another release sound or clear it.";
            }
            HashSet<int> choices=null;
            foreach(var cue in plan.Cues)
            {
                if(cue==null||cue.At<0||cue.At>=plan.Duration)return "Each cue must start before the scene ends.";
                if(cue.Kind!="Pick"&&cue.Choices!=null||cue.Kind!="Prompt"&&(cue.Prompt!=null||cue.ShowMs!=0)||
                    cue.Kind!="Ramp"&&(cue.RampMs!=0||cue.LevelPermille!=0))
                    return "Check the scene action and its details.";
                switch(cue.Kind)
                {
                    case "Pick":
                        if(cue.Id!=0||cue.Choices==null||cue.Choices.Length<2||cue.Choices.Length>12||
                            cue.Choices.Distinct().Count()!=cue.Choices.Length||cue.Choices.Any(k=>k<=0))
                            return "Choose 2 to 12 different sounds.";
                        if(choices==null)choices=new HashSet<int>();
                        choices.UnionWith(cue.Choices);
                        break;
                    case "Prompt":
                        var issue=PromptIssue(cue);
                        if(issue!=null)return issue;
                        break;
                    case "Ramp":
                        var rampIssue=SceneRampIssue(cue);
                        if(rampIssue!=null)return rampIssue;
                        break;
                    case "Play":case "Stop":
                        if(!Pads.Any(x=>x.Id==cue.Id&&!x.Missing))return "Missing sound #"+cue.Id+". Relink or remove this cue.";
                        break;
                    case "Voice":
                        if(cue.Id<0||cue.Id>=Voices.Length)return "Choose a voice for each voice cue.";
                        break;
                    case "Restore":break;
                    default:return "Unknown cue type.";
                }
            }
            if(choices!=null){
                foreach(var pad in Pads){
                    if(!pad.Missing)choices.Remove(pad.Id);
                    if(choices.Count==0)break;
                }
                if(choices.Count!=0)return "Missing sound #"+choices.First()+". Relink or remove this cue.";
            }
            return plan.AudioClock?ClockIssue(plan):null;
        }
        internal bool SaveScene(Scene plan)
        {
            var issue=SceneIssue(plan);
            if(issue!=null){Message(issue);return false;}
            plan.Name=plan.Name.Trim();
            if(Settings.Scenes.Exists(s=>s.Id!=plan.Id&&String.Equals(s.Name,plan.Name,StringComparison.OrdinalIgnoreCase)))
            {Message("A scene already has that name.");return false;}
            if(Settings.Scenes.Exists(s=>s.Id!=plan.Id&&!String.IsNullOrWhiteSpace(s.Key)&&String.Equals(s.Key,plan.Key,StringComparison.OrdinalIgnoreCase)))
            {Message("That shortcut belongs to another scene.");return false;}
            var next=plan.Copy();
            int nextId=Settings.NextSceneId;
            if(next.Id==0){
                next.Id=Math.Max(nextId,Settings.Scenes.Select(x=>x.Id).DefaultIfEmpty(0).Max()+1);
                nextId=next.Id+1;
            }
            var scenes=Settings.Scenes.ToList();
            int i=scenes.FindIndex(s=>s.Id==next.Id);
            if(i<0)scenes.Add(next);else scenes[i]=next;
            if(!CommitScenes(scenes,nextId,Settings.ControlMap))return false;
            if(plan.Id!=0)CancelScene(plan.Id);
            plan.Id=next.Id;
            Refresh();return true;
        }
        // Save the scene list, ID allocator and controller bindings together.
        // Leave running cues and the editor draft alone if SQLite rejects it.
        bool CommitScenes(List<Scene> scenes,int nextId,Dictionary<string,string> bindings)
        {
            var oldScenes=Settings.Scenes;
            int oldNext=Settings.NextSceneId;
            var oldBindings=Settings.ControlMap;
            Settings.Scenes=scenes;Settings.NextSceneId=nextId;Settings.ControlMap=bindings;
            try{SaveSettings(true);return true;}
            catch(Exception e){
                Settings.Scenes=oldScenes;Settings.NextSceneId=oldNext;Settings.ControlMap=oldBindings;
                Message(e.Message);return false;
            }
        }
        internal void DeleteScene(int id)
        {
            var bindings=new Dictionary<string,string>(Settings.ControlMap,Settings.ControlMap.Comparer);
            foreach(string k in bindings.Where(x=>x.Value=="scene/"+id).Select(x=>x.Key).ToList())bindings.Remove(k);
            if(!CommitScenes(Settings.Scenes.Where(s=>s.Id!=id).ToList(),Settings.NextSceneId,bindings))return;
            CancelScene(id);
            sceneDraws.Remove(id);
            Refresh();
        }
        internal void LaunchScene(int id,bool preview=false)
        {
            if(HasScene(id)&&PrivateScene==preview){CancelScene(id);return;}
            var plan=Settings.Scenes.FirstOrDefault(x=>x.Id==id);
            if(plan!=null)StartScene(plan,preview);
        }
        // The up action belongs to this exact instance. A stale release must
        // neither cancel a replacement nor play its closing sound.
        internal Action<bool> PressScene(int id,string input="Keyboard"){
            var plan=Settings.Scenes.FirstOrDefault(x=>x.Id==id);
            if(plan==null)return null;
            if(!plan.Hold){LaunchScene(id);return null;}
            if(HasScene(id)&&!PrivateScene)return null;
            IntPtr focus=plan.ReleasePadId==0?IntPtr.Zero:SceneFocus();
            if(plan.ReleasePadId!=0&&focus==IntPtr.Zero)return null;
            StartScene(plan,false);
            var run=activeScenes.FirstOrDefault(x=>x.Plan.Id==id&&!x.Private&&x.Plan.Hold);
            if(run==null)return null;
            run.Focus=focus;run.Input=input;
            if(run.Focus!=IntPtr.Zero){
                ScheduleScenes();
                var ending=Pads.FirstOrDefault(p=>p.Id==run.Plan.ReleasePadId&&!p.Missing);
                if(ending!=null&&loading.CurrentCount>0)WarmEnding(ending);
            }
            return deliberate=>{
                if(!activeScenes.Contains(run))return;
                bool play=deliberate&&(run.Clock==null||run.Clock.Accepted)&&run.Plan.ReleasePadId>0&&time.ElapsedMilliseconds-run.Start<run.Plan.Duration&&
                    (run.Index==run.Plan.Cues.Count||time.ElapsedMilliseconds-run.Start<=run.Plan.Cues[run.Index].At+250)&&
                    EndingAllowed(run);
                CancelScene(id);
                if(!play||HasScene(id)||!EndingAllowed(run))return;
                var sound=Pads.FirstOrDefault(p=>p.Id==run.Plan.ReleasePadId&&!p.Missing);
                if(sound==null){Message("Choose another release sound or clear it.");return;}
                // This is a new bounded one-shot. It cannot change a voice,
                // restart a loop or stop the other participants in the scene.
                var tail=new SceneRun{Plan=run.Plan,Ending=true,SuppressVoice=true,Focus=run.Focus,Input=run.Input};
                PlayCore(sound,false,false,tail);
            };
        }
        async void WarmEnding(Pad p){
            try{await Load(p,p.Id);}catch(Exception){/* Actual playback reports any load error. */}
        }
        bool EndingAllowed(SceneRun run){
            return !closing&&!connecting&&CanUseMic&&State.Attached&&State.Armed&&!State.Muted&&RouteKey()==connectedRoute&&
                   run.Focus!=IntPtr.Zero&&run.Focus==SceneFocus();
        }
        // A genuine up can have started a cold load just before unplug, blur
        // or a device rebind. Keep the owner identity through that await.
        internal void DropSceneInput(string prefix=""){
            if(pendingEndings.Count>0){
                foreach(var run in pendingEndings.Where(r=>r.Input.StartsWith(prefix,StringComparison.Ordinal)).ToArray()){
                    run.Tokens.Clear();pendingEndings.Remove(run);
                }
            }
            if(activeScenes.Count>0){
                foreach(var run in activeScenes.Where(r=>r.Focus!=IntPtr.Zero&&r.Input.StartsWith(prefix,StringComparison.Ordinal)).ToArray())
                    CancelScene(run.Plan.Id);
            }
        }
        void CancelEndings(int id){
            if(pendingEndings.Count==0)return;
            foreach(var run in pendingEndings.Where(r=>id==0||r.Plan.Id==id).ToArray()){
                run.Tokens.Clear();pendingEndings.Remove(run);
            }
        }
        internal void StartScene(Scene plan,bool preview)
        {
            if(!CanUseMic){Message(MutedStripNotice);return;}
            if(closing||connecting||!State.Attached||RouteKey()!=connectedRoute){Message("Connect an audio route first.");return;}
            if(!preview&&(!State.Armed||State.Muted)){Message("Enable live output to start a scene. Nothing was queued.");return;}
            if(preview&&sequence!=null&&!PrivateScene){Message("Stop the live scene before you rehearse.");return;}
            var issue=SceneIssue(plan);
            if(issue!=null){Message(issue);return;}
            if(!preview&&Settings.Channel==0&&plan.Cues.Any(c=>c.Kind=="Voice"&&c.Id!=0))
            {Message("Confirm the mic channel before starting a voice scene.");return;}
            if(preview&&plan.Cues.All(c=>c.Kind!="Play"&&c.Kind!="Pick"&&c.Kind!="Prompt")){
                Message("Add a sound or prompt to rehearse this scene.");return;
            }
            if(State.Muted&&plan.Cues.Any(c=>c.Kind=="Prompt")){Message("Connect an unmuted route first.");return;}
            if(preview||!plan.Hold||PrivateScene||sequence!=null&&!sequence.Plan.Hold)CancelScene();
            else if(HasScene(plan.Id))CancelScene(plan.Id);
            if(activeScenes.Count>=4){Message("Up to four held scenes can run together.");return;}
            CancelEndings(plan.Id);
            int[] nextSeeds;
            var prepared=ResolveScene(plan,out nextSeeds);
            var added=new SceneRun{Plan=prepared,NextSeeds=nextSeeds,Private=preview,Start=time.ElapsedMilliseconds};
            activeScenes.Add(added);
            if(sceneTimer==null)
            {
                sceneTimer=new DispatcherTimer(DispatcherPriority.Input);
                sceneTimer.Tick+=(s,e)=>RunCues();
            }
            if(!preview&&plan.AudioClock)StartAudioPlan(added);
            RunCues();
            Meters?.Invoke();
        }
        void RunCues()
        {
            if(sequence==null)return;
            sceneTimer.Stop();
            if(closing||!CanUseMic||!State.Attached||connecting||RouteKey()!=connectedRoute||!PrivateScene&&(!State.Armed||State.Muted))
            {CancelScene();return;}
            foreach(var run in activeScenes.ToArray())if(activeScenes.Contains(run))AdvanceScene(run);
            PublishScenePrompt();
            ScheduleScenes();
        }
        void ScheduleScenes(){
            sceneTimer?.Stop();
            if(activeScenes.Count==0)return;
            long check=time.ElapsedMilliseconds+40;
            long next=activeScenes.Min(run=>run.Clock!=null?check:run.Start+(run.Index>=run.Plan.Cues.Count?run.Plan.Duration:run.Plan.Cues[run.Index].At));
            foreach(var run in activeScenes)if(run.Clock==null&&run.Prompt!=null)next=Math.Min(next,run.PromptUntil);
            if(activeScenes.Any(r=>r.Focus!=IntPtr.Zero))next=Math.Min(next,time.ElapsedMilliseconds+120);
            sceneTimer.Interval=TimeSpan.FromMilliseconds(Math.Max(1,next-time.ElapsedMilliseconds));
            sceneTimer.Start();
        }
        void AdvanceScene(SceneRun run){
            if(run.Focus!=IntPtr.Zero&&run.Focus!=SceneFocus()){CancelScene(run.Plan.Id);return;}
            if(run.Clock!=null){PollAudioPlan(run);return;}
            long position=time.ElapsedMilliseconds-run.Start;
            if(position>=run.Plan.Duration){CancelScene(run.Plan.Id);return;}
            if(run.Prompt!=null&&time.ElapsedMilliseconds>=run.PromptUntil)run.Prompt=null;
            while(run.Index<run.Plan.Cues.Count&&run.Plan.Cues[run.Index].At<=position)
            {
                var cue=run.Plan.Cues[run.Index++];
                if(cue.At+250<position){Message("Scene stopped because a cue was late.");CancelScene(run.Plan.Id);return;}
                switch(cue.Kind)
                {
                    case "Play":
                        var p=Pads.FirstOrDefault(x=>x.Id==cue.Id&&!x.Missing);
                        if(p==null){Message("Scene stopped because a sound is missing.");CancelScene(run.Plan.Id);return;}
                        if(!run.Private&&run.NextSeeds!=null&&run.NextSeeds[run.Index-1]!=0)
                            RememberDraw(run.Plan.Id,run.Index-1,p.Id,run.NextSeeds[run.Index-1]);
                        PlayCore(p,run.Private,false,run);
                        break;
                    case "Prompt":
                        run.Prompt=cue.Prompt;
                        run.PromptUntil=run.Start+Math.Min(run.Plan.Duration,cue.At+cue.ShowMs);
                        break;
                    case "Stop":ReleaseSceneSounds(run,cue.Id);break;
                    case "Ramp":RampSceneSound(run,cue);break;
                    case "Voice":
                        if(!run.Private&&!run.SuppressVoice)
                        {
                            if(Settings.Channel==0&&cue.Id!=0){Message("Scene stopped because the mic channel changed.");CancelScene(run.Plan.Id);return;}
                            HoldVoice(run.Source,cue.Id,true);
                        }
                        break;
                    case "Restore":if(!run.Private&&!run.SuppressVoice)HoldVoice(run.Source,0,false);break;
                }
                if(!activeScenes.Contains(run))return;
            }
        }
        void ReleaseSceneSounds(SceneRun run,int padId=0)
        {
            foreach(var item in run.Tokens.Where(x=>padId==0||x.Value.Id==padId).ToArray())
            {
                int token=item.Key,id=item.Value.Id,held;
                run.Tokens.Remove(token);
                run.PendingRamps?.Remove(token);
                if(run.Private&&previewToken==token){previewToken=0;previewSeq++;}
                if(heldPads.TryGetValue(id,out held)&&held==token)heldPads.Remove(id);
                if(item.Value.SceneVoice>=0&&!run.Private&&voiceHolds.Any(x=>x.Key=="scene/"+token))HoldVoice("scene/"+token,0,false);
                // A pending load checks token ownership again after the await.
                if(entries.ContainsKey(token)||submitted.Remove(token))ReleaseSceneToken(token);
            }
        }
        async void ReleaseSceneToken(int token){await Send("RELEASE",token);}
        internal void CancelScene(int id=0,bool bulkStop=false)
        {
            CancelEndings(id);
            if(activeScenes.Count==0)return;
            foreach(var run in activeScenes.Where(x=>id==0||x.Plan.Id==id).ToArray()){
                activeScenes.Remove(run);
                if(run.Clock!=null){CancelAudioPlan(run.Clock);continue;}
                if(bulkStop){run.Tokens.Clear();run.PendingRamps?.Clear();continue;}
                ReleaseSceneSounds(run);
                if(!run.Private&&voiceHolds.Any(v=>v.Key==run.Source))HoldVoice(run.Source,0,false);
            }
            PublishScenePrompt();
            ScheduleScenes();
            if(!bulkStop)Meters?.Invoke();
        }
        internal void ReleaseSceneKey(int id)
        {
            if(activeScenes.Any(r=>!r.Private&&r.Plan.Id==id&&r.Plan.Hold))CancelScene(id);
        }
    }
}
