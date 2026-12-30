using System;
using System.Collections.Generic;
using System.Linq;
using static Relay.Ui;

namespace Relay
{
    public partial class Controller
    {
        internal static bool ValidSceneRamp(SceneCue cue){
            return cue.Id>0&&cue.LevelPermille>=0&&cue.LevelPermille<=2000&&cue.RampMs>=1&&cue.RampMs<=180000;
        }
        internal string SceneRampIssue(SceneCue cue){
            if(!ValidSceneRamp(cue))return "Choose a level from 0 to 200% and a fade of 1 to 180,000 ms.";
            var pad=Pads.FirstOrDefault(x=>x.Id==cue.Id&&!x.Missing);
            if(pad==null)return "Missing sound #"+cue.Id+". Relink or remove this cue.";
            return pad.VolumeLocked?"Unlock the pad volume first.":null;
        }
        void RampSceneSound(SceneRun run,SceneCue cue){
            var issue=SceneRampIssue(cue);
            if(issue!=null){Message(issue);return;}
            foreach(var pair in run.Tokens){
                if(pair.Value.Id!=cue.Id||pair.Value.VolumeLocked)continue;
                int token=pair.Key;
                if(run.Private&&previewToken!=token)continue;
                if(entries.TryGetValue(token,out var entry)){
                    if(entry.Pad==pair.Value&&entry.Preview==run.Private&&entry.Transport?.Fading!=true)
                        SendSceneRamp(run,token,cue);
                }else if(submitted.Contains(token)){
                    SendSceneRamp(run,token,cue);
                }else if(run.Private||launching.ContainsKey(token)){
                    if(run.PendingRamps==null)run.PendingRamps=new Dictionary<int,SceneCue>();
                    run.PendingRamps[token]=cue;
                }
            }
        }
        void FlushSceneRamp(SceneRun run,int token){
            SceneCue cue;
            if(run.PendingRamps==null||!run.PendingRamps.TryGetValue(token,out cue))return;
            run.PendingRamps.Remove(token);
            if(!activeScenes.Contains(run)||!run.Tokens.TryGetValue(token,out var pad)||
                pad.Id!=cue.Id||pad.VolumeLocked||SceneRampIssue(cue)!=null)return;
            SendSceneRamp(run,token,cue);
        }
        async void SendSceneRamp(SceneRun run,int token,SceneCue cue){
            if(closing||connecting||!State.Attached||RouteKey()!=connectedRoute||
                !CanUseMic||(run.Private?previewToken!=token:!State.Armed||State.Muted))return;
            try{
                await engine.Send("RAMP",token,Wire.F(cue.LevelPermille/1000d),cue.RampMs);
            }catch(InvalidOperationException ex)when(ex.Message=="Playback has ended"||ex.Message=="Playback is fading out"){
                // A short clip can end before the next status poll.
            }catch(Exception ex){
                if(activeScenes.Contains(run)&&run.Tokens.ContainsKey(token))Message(ex.Message);
            }
        }
    }

    public sealed partial class MainWindow
    {
        static string SceneRampLabel(SceneCue cue){
            return Loc.Text("Fade level")+" · "+(cue.LevelPermille/10d).ToString("0.#",Inv)+"% · "+cue.RampMs+" ms";
        }
    }
}
