using System;
using System.Collections.Generic;
using System.Linq;

namespace Relay
{
    public sealed partial class Settings
    {
        public int[] Pins=new[]{1,7,4,10,3};
        public List<Gesture> Gestures=new List<Gesture>();
        public int DoubleTapMs=320;
        internal void ValidateGestures(){
            Pins=(Pins??new int[0]).Concat(new[]{1,7,4,10,3}).Where(i=>i>0&&i<Controller.Voices.Length).Distinct().Take(5).ToArray();
            DoubleTapMs=Math.Max(160,Math.Min(700,DoubleTapMs));
            Gestures=(Gestures??new List<Gesture>()).Where(g=>g!=null&&g.Valid).Take(128).ToList();
        }
    }

    public sealed class Gesture
    {
        public string Key="",Mode="Press",Target="Preview pad";
        public int Id;
        internal static readonly string[] Modes={"Press","On release","Double tap","While held","Toggle"};
        internal static readonly string[] Targets={"Preview pad","Play pad","Switch voice","Stop sounds","Clean voice","Mute only","Random pad","Save recent audio"};
        internal bool Valid {get{
            int n=Array.IndexOf(Targets,Target);
            return !String.IsNullOrWhiteSpace(Key)&&Key.Length<=72&&Modes.Contains(Mode)&&n>=0&&
                (n<2?Id>0:n==2?Id>0&&Id<Controller.Voices.Length:Id==0)&&
                (Mode!="While held"&&Mode!="Toggle"||n<=2);
        }}
        internal bool Private {get{return Target=="Preview pad";}}
        internal bool Emergency {get{return Target=="Stop sounds"||Target=="Clean voice"||Target=="Mute only";}}
        internal bool Permitted(State s){return Emergency||s.Attached&&(Private||Target=="Save recent audio"&&!s.Muted||s.Armed&&!s.Muted);}
        internal string Signature {get{return Key+"/"+Mode+"/"+Target+"/"+Id;}}
    }

    // One timing rule per chord. An isolated press never waits for a possible second tap.
    internal sealed class GestureLatch
    {
        readonly string mode;
        readonly int window;
        readonly Func<Action> start;
        readonly Func<bool> owns;
        Action release;
        bool pressed;
        long last=-1;
        public GestureLatch(string timing,int interval,Func<Action> action,Func<bool> active=null){mode=timing;window=interval;start=action;owns=active;}
        public void Press(long stamp){
            if(pressed)return;
            pressed=true;
            switch(mode){
                case "On release":return;
                case "Double tap":
                    if(last<0||stamp-last>window||stamp<last){last=stamp;return;}
                    last=-1;start();return;
                case "Toggle":
                    // A previous launch may have been cancelled while waiting,
                    // or its one-shot may have finished between presses.
                    if(release!=null&&(owns==null||owns())){End();return;}
                    goto case "While held";
                case "While held":release=start();return;
                default:start();return;
            }
        }
        void End(){var a=release;release=null;a?.Invoke();}
        public void Up(){
            if(!pressed)return;
            pressed=false;
            if(mode=="While held")End();
            else if(mode=="On release")start();
        }
        public void Cancel(){pressed=false;last=-1;End();}
    }

    public partial class Controller
    {
        internal event Action CancelGestures,CancelVoiceGestures;
        internal void ResetGestures(){CancelGestures?.Invoke();}
        internal GestureLatch BindGesture(Gesture g){
            if(g.Target!="Play pad"||g.Mode!="Toggle")
                return new GestureLatch(g.Mode,Settings.DoubleTapMs,()=>RunGesture(g));
            int owner=0;
            return new GestureLatch(g.Mode,Settings.DoubleTapMs,()=>{
                var release=RunGesture(g);
                if(release!=null)heldPads.TryGetValue(g.Id,out owner);
                return release;
            },()=>heldPads.TryGetValue(g.Id,out var current)&&current==owner);
        }
        internal Action RunGesture(Gesture g){
            if(!g.Valid||!g.Permitted(State))return null;
            bool pair=g.Mode=="While held"||g.Mode=="Toggle";
            switch(g.Target){
                case "Stop sounds":Stop();return null;
                case "Clean voice":Voice(0);return null;
                case "Mute only":if(!State.Muted)Mute(true);return null;
                case "Save recent audio":SaveReplay(Settings.Replay);return null;
                case "Random pad":RandomPad();return null;
                case "Switch voice":
                    if(!pair){Voice(g.Id);return null;}
                    string source="gesture/"+g.Key;
                    HoldVoice(source,g.Id,true);
                    return ()=>HoldVoice(source,g.Id,false);
            }
            var p=Pads.FirstOrDefault(x=>x.Id==g.Id);
            if(p==null||p.Missing){Message("Missing pad");return null;}
            if(g.Private){
                int cue=PreviewDraft(p,pair);
                if(cue!=0&&pair)return ()=>StopDraft(cue);
                return null;
            }
            if(!pair&&!Hold(p)){Play(p);return null;}
            // A one-shot gesture on a normally held pad must never leave a loop running.
            var draft=p.Clone();
            draft.Mode=pair?(p.Mode=="Hold loop"||p.Mode=="Loop"?"Hold loop":"Hold"):"Restart";
            int before=nextToken,token;
            PlayCore(draft,false,false,source:p);
            if(pair&&nextToken!=before&&heldPads.TryGetValue(p.Id,out token)&&token==nextToken){
                return ()=>{int active;if(heldPads.TryGetValue(p.Id,out active)&&active==token)Release(draft);};
            }
            return null;
        }
    }
}
