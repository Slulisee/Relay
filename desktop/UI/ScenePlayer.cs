using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;

namespace Relay
{
    // A data-only sequence. Timers, active playback tokens and held voices are
    // session state, and never enter the database or a shared board pack.
    public sealed class SceneCue
    {
        public int At,Id;
        public string Kind="Play";
        public SceneCue Copy(){return (SceneCue)MemberwiseClone();}
    }
    public sealed class Scene
    {
        public int Id,Duration=5000;
        public string Name="",Key="";
        public bool Hold;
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
            internal bool Private;
            internal long Start;
            internal int Index;
            internal readonly Dictionary<int,Pad> Tokens=new Dictionary<int,Pad>();
        }
        SceneRun sequence;
        DispatcherTimer sceneTimer;
        internal Scene RunningScene {get{return sequence?.Plan;}}
        internal bool PrivateScene {get{return sequence!=null&&sequence.Private;}}
        internal long ScenePosition {get{return sequence==null?0:time.ElapsedMilliseconds-sequence.Start;}}

        internal string SceneIssue(Scene plan)
        {
            if(plan==null||String.IsNullOrWhiteSpace(plan.Name)||plan.Name.Trim().Length>64)return "Choose a scene name up to 64 characters.";
            if(plan.Duration<100||plan.Duration>180000)return "Set the scene length between 100 and 180,000 ms.";
            if(plan.Cues==null||plan.Cues.Count<1||plan.Cues.Count>64)return "Add between 1 and 64 cues.";
            foreach(var cue in plan.Cues)
            {
                if(cue==null||cue.At<0||cue.At>=plan.Duration)return "Each cue must start before the scene ends.";
                switch(cue.Kind)
                {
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
            return null;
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
            if(plan.Id==0)
            {
                Settings.NextSceneId=Math.Max(Settings.NextSceneId,Settings.Scenes.Select(x=>x.Id).DefaultIfEmpty(0).Max()+1);
                plan.Id=Settings.NextSceneId++;
            }
            else CancelScene(plan.Id);
            int i=Settings.Scenes.FindIndex(s=>s.Id==plan.Id);
            if(i<0)Settings.Scenes.Add(plan.Copy());else Settings.Scenes[i]=plan.Copy();
            SaveSettings();Refresh();return true;
        }
        internal void DeleteScene(int id)
        {
            CancelScene(id);
            Settings.Scenes.RemoveAll(x=>x.Id==id);
            foreach(string k in Settings.ControlMap.Where(x=>x.Value=="scene/"+id).Select(x=>x.Key).ToList())Settings.ControlMap.Remove(k);
            SaveSettings();Refresh();
        }
        internal void LaunchScene(int id,bool preview=false)
        {
            if(RunningScene?.Id==id&&PrivateScene==preview){CancelScene(id);return;}
            var plan=Settings.Scenes.FirstOrDefault(x=>x.Id==id);
            if(plan!=null)StartScene(plan,preview);
        }
        internal void StartScene(Scene plan,bool preview)
        {
            if(closing||connecting||!State.Attached||RouteKey()!=connectedRoute){Message("Connect an audio route first.");return;}
            if(!preview&&(!State.Armed||State.Muted)){Message("Enable live output to start a scene. Nothing was queued.");return;}
            if(preview&&sequence!=null&&!PrivateScene){Message("Stop the live scene before you rehearse.");return;}
            var issue=SceneIssue(plan);
            if(issue!=null){Message(issue);return;}
            if(!preview&&Settings.Channel==0&&plan.Cues.Any(c=>c.Kind=="Voice"&&c.Id!=0))
            {Message("Confirm the mic channel before starting a voice scene.");return;}
            if(preview&&plan.Cues.All(c=>c.Kind!="Play")){Message("Rehearsal plays sound cues only. Add a sound cue to hear it.");return;}
            CancelScene();
            sequence=new SceneRun{Plan=plan.Copy(),Private=preview,Start=time.ElapsedMilliseconds};
            if(sceneTimer==null)
            {
                sceneTimer=new DispatcherTimer(DispatcherPriority.Input);
                sceneTimer.Tick+=(s,e)=>RunCues();
            }
            RunCues();
            Meters?.Invoke();
        }
        void RunCues()
        {
            var run=sequence;
            if(run==null)return;
            sceneTimer.Stop();
            if(closing||!State.Attached||connecting||RouteKey()!=connectedRoute||!run.Private&&(!State.Armed||State.Muted))
            {CancelScene();return;}
            long position=ScenePosition;
            if(position>=run.Plan.Duration){CancelScene();return;}
            while(run.Index<run.Plan.Cues.Count&&run.Plan.Cues[run.Index].At<=position)
            {
                var cue=run.Plan.Cues[run.Index++];
                if(cue.At+250<position){Message("Scene stopped because a cue was late.");CancelScene();return;}
                switch(cue.Kind)
                {
                    case "Play":
                        var p=Pads.FirstOrDefault(x=>x.Id==cue.Id&&!x.Missing);
                        if(p==null){Message("Scene stopped because a sound is missing.");CancelScene();return;}
                        PlayCore(p,run.Private,false,run);
                        break;
                    case "Stop":ReleaseSceneSounds(run,cue.Id);break;
                    case "Voice":
                        if(!run.Private)
                        {
                            if(Settings.Channel==0&&cue.Id!=0){Message("Scene stopped because the mic channel changed.");CancelScene();return;}
                            HoldVoice("sequence",cue.Id,true);
                        }
                        break;
                    case "Restore":if(!run.Private)HoldVoice("sequence",0,false);break;
                }
                if(run!=sequence)return;
            }
            long next=run.Index==run.Plan.Cues.Count?run.Plan.Duration:run.Plan.Cues[run.Index].At;
            // Do not poll at the audio or display rate. Wake only for the next cue.
            sceneTimer.Interval=TimeSpan.FromMilliseconds(Math.Max(1,next-ScenePosition));
            sceneTimer.Start();
        }
        void ReleaseSceneSounds(SceneRun run,int padId=0)
        {
            foreach(var item in run.Tokens.Where(x=>padId==0||x.Value.Id==padId).ToArray())
            {
                int token=item.Key,id=item.Value.Id,held;
                run.Tokens.Remove(token);
                if(run.Private&&previewToken==token){previewToken=0;previewSeq++;}
                if(heldPads.TryGetValue(id,out held)&&held==token)heldPads.Remove(id);
                if(item.Value.SceneVoice>=0&&!run.Private&&voiceHolds.Any(x=>x.Key=="scene/"+token))HoldVoice("scene/"+token,0,false);
                // A pending load checks token ownership again after the await.
                if(entries.ContainsKey(token))ReleaseSceneToken(token);
            }
        }
        async void ReleaseSceneToken(int token){await Send("RELEASE",token);}
        internal void CancelScene(int id=0,bool bulkStop=false)
        {
            if(sequence==null||id!=0&&id!=sequence.Plan.Id)return;
            var run=sequence;sequence=null;sceneTimer?.Stop();
            if(bulkStop){run.Tokens.Clear();return;}
            ReleaseSceneSounds(run);
            if(!run.Private&&voiceHolds.Any(v=>v.Key=="sequence"))HoldVoice("sequence",0,false);
            Meters?.Invoke();
        }
        internal void ReleaseSceneKey(int id)
        {
            if(RunningScene?.Id==id&&!PrivateScene&&RunningScene.Hold)CancelScene(id);
        }
    }
}
