using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {
        sealed class Performance
        {
            internal Setlist List;
            internal bool Private,First=true,Finishing,Reserved,Waiting,SuppressVoice;
            internal int Generation,PreviewStamp,At,Queued,Seed,BedPad,CurrentToken,BedToken;
            internal long Anchor,Due,Until,Requested;
            internal List<SetCue> Plan;
            internal SetCue Current;
            internal SceneRun Main,Bed;
            internal readonly Queue<SetCue> Next=new Queue<SetCue>();
        }
        Performance performance;
        DispatcherTimer setTimer;
        internal long SetlistClock {get{return time.ElapsedMilliseconds;}}
        internal bool PrivateSetlist {get{return performance!=null&&performance.Private;}}
        internal Setlist ActiveSetlist {get{return performance?.List;}}
        internal int CurrentTrack {get{return performance?.Current?.Id??0;}}
        internal string CurrentRole {get{return performance?.Current?.Role??"";}}
        internal int QueueSize {get{return performance?.Next.Count??0;}}
        internal int CurrentSeed {get{return performance?.Seed??0;}}
        internal long SetlistTarget {get{return performance?.Due??0;}}
        internal long SetlistElapsed {get{return performance==null||performance.First?0:Math.Max(0,SetlistClock-performance.Requested);}}
        internal int NextTrack
        {
            get{
                var s=performance;
                if(s==null)return 0;
                if(s.Next.Count>0)return s.Next.Peek().Id;
                return s.At<s.Plan.Count?s.Plan[s.At].Id:0;
            }
        }
        internal string PerformanceTitle
        {
            get{
                var s=performance;
                if(s==null)return "";
                if(s.First)
                {
                    long left=Math.Max(0,s.Due-SetlistClock);
                    int beats=(int)Math.Ceiling(left*s.List.Bpm/60000d);
                    if(beats>0&&beats<=s.List.CountIn)return "Count in · "+beats;
                    return s.List.DelayMs>0&&!s.Private?"Hold talk":"Waiting for beat";
                }
                if(s.Reserved)return "Waiting for beat";
                return (s.Private?"Rehearsal":"Setlist")+" · "+s.List.Name;
            }
        }

        string ResolveSetlist(Setlist plan,bool live)
        {
            string issue=SetPlanner.Issue(plan);
            if(issue!=null)return issue;
            var ids=new HashSet<int>(plan.Tracks.SelectMany(x=>x.Alternates.Concat(new[]{x.Pad})));
            foreach(var p in Pads)
            {
                if(p.Missing||!ids.Contains(p.Id))continue;
                if(live&&Settings.Channel==0&&p.SceneVoice>0)return "Confirm the mic channel before starting a voice scene.";
                ids.Remove(p.Id);
                if(ids.Count==0)break;
            }
            if(ids.Count>0)return "Missing pad #"+ids.First()+". Relink it or change the list.";
            var bed=plan.Tracks.FirstOrDefault(x=>x.Role=="Bed");
            if(bed!=null&&plan.Tracks.Any(x=>x!=bed&&(x.Pad==bed.Pad||x.Alternates.Contains(bed.Pad))))
                return "Choose a separate pad for the bed.";
            return null;
        }
        internal bool SaveSetlist(Setlist draft,string previous=null)
        {
            var issue=ResolveSetlist(draft,false);
            if(issue!=null){Message(issue);return false;}
            draft.Name=draft.Name.Trim();
            var lists=Settings.Setlists?.ToList()??new List<Setlist>();
            if(lists.Any(x=>x.Name!=previous&&String.Equals(x.Name,draft.Name,StringComparison.OrdinalIgnoreCase)))
            {Message("That setlist name is taken.");return false;}
            int i=lists.FindIndex(x=>x.Name==previous);
            if(i<0)lists.Add(draft.Copy());else lists[i]=draft.Copy();
            if(!CommitSetlists(lists,draft.Name))return false;
            Refresh();return true;
        }
        bool CommitSetlists(List<Setlist> lists,string selected)
        {
            var original=Settings.Setlists;
            var previous=Settings.SelectedSetlist;
            Settings.Setlists=lists;Settings.SelectedSetlist=selected;
            try{SaveSettings(true);return true;}
            catch(Exception e){
                Settings.Setlists=original;Settings.SelectedSetlist=previous;
                Message(e.Message);return false;
            }
        }
        internal void RemoveSetlist(string name)
        {
            var lists=Settings.Setlists.Where(x=>x.Name!=name).ToList();
            if(!CommitSetlists(lists,lists.FirstOrDefault()?.Name??""))return;
            if(ActiveSetlist?.Name==name)CancelSetlist();
            Refresh();
        }
        bool SetRoute(bool preview)
        {
            return CanUseMic&&!closing&&!connecting&&State.Attached&&RouteKey()==connectedRoute&&!State.Muted&&(preview||State.Armed);
        }
        internal bool StartSetlist(Setlist plan,bool preview,long tap=-1)
        {
            if(!CanUseMic){Message(MutedStripNotice);return false;}
            if(!SetRoute(preview))
            {
                Message(!State.Attached?"Connect an audio route first.":State.Muted?"Unmute before starting a setlist.":"Enable live output first. Nothing has been queued.");
                return false;
            }
            if(performance!=null){Message("Stop the current setlist first.");return false;}
            if(RunningScene!=null){Message("Stop the current scene first.");return false;}
            string issue=ResolveSetlist(plan,!preview);
            if(issue!=null){Message(issue);return false;}
            int seed=plan.FixedSeed?plan.Seed:rng.Next();
            var order=SetPlanner.Build(plan,seed,preview);
            long now=SetlistClock;
            var run=new Performance{
                List=plan.Copy(),Plan=order,Private=preview,Seed=seed,
                Generation=revision,PreviewStamp=previewSeq,Anchor=tap>=0&&tap<=now?tap:now,
                BedPad=preview?0:plan.Tracks.FirstOrDefault(x=>x.Role=="Bed")?.Pad??0
            };
            run.Due=SetPlanner.First(now,run.Anchor,run.List);
            performance=run;
            if(setTimer==null)
            {
                setTimer=new DispatcherTimer(DispatcherPriority.Input);
                setTimer.Tick+=(s,e)=>SetTick();
            }
            RunSetlistClock();
            Meters?.Invoke();
            return performance!=null;
        }
        void SetTick()
        {
            try{RunSetlistClock();}
            catch(Exception e){CancelSetlist();Message(e.Message);}
        }
        internal bool QueueNext(int id)
        {
            var run=performance;
            if(run==null||run.Finishing||run.Current?.Role=="Outro"){Message("Start a setlist before queuing a pad.");return false;}
            if(run.Queued>=SetPlanner.MaxQueue){Message("This run has reached its queue limit.");return false;}
            if(id==run.BedPad){Message("Choose a separate pad for the bed.");return false;}
            if(!SetRoute(run.Private)||!Pads.Any(p=>p.Id==id&&!p.Missing)){Message("Choose a playable pad.");return false;}
            run.Next.Enqueue(new SetCue(id));run.Queued++;
            Meters?.Invoke();return true;
        }
        internal void ClearNext(){performance?.Next.Clear();Meters?.Invoke();}
        internal void AdvanceSetlist(bool outro)
        {
            var run=performance;if(run==null)return;
            if(outro)
            {
                if(run.Current?.Role=="Outro"){CancelSetlist();return;}
                run.Finishing=true;run.Next.Clear();
                while(run.At<run.Plan.Count&&run.Plan[run.At].Role!="Outro")run.At++;
                if(run.At==run.Plan.Count){CancelSetlist();return;}
            }
            else if(run.First||run.Waiting)return;
            if(run.First)return;
            run.Waiting=false;
            long now=SetlistClock;
            run.Until=run.Due=SetPlanner.Snap(now+1,run.Anchor,run.List.Bpm,run.List.GridBeats);
            SetWake(run,run.Due);Meters?.Invoke();
        }
        internal void CancelSetlist(bool bulkStop=false)
        {
            var run=performance;
            if(run==null)return;
            performance=null;setTimer.Stop();run.Next.Clear();
            if(bulkStop)
            {
                run.Main?.Tokens.Clear();run.Bed?.Tokens.Clear();
                return;
            }
            if(run.Main!=null)ReleaseSceneSounds(run.Main);
            if(run.Bed!=null)ReleaseSceneSounds(run.Bed);
            Meters?.Invoke();
        }
        void FailSet(string why){CancelSetlist();Message(why);}
        void SetWake(Performance run,long target)
        {
            if(performance!=run)return;
            setTimer.Stop();
            setTimer.Interval=TimeSpan.FromMilliseconds(Math.Max(1,target-SetlistClock));
            setTimer.Start();
        }
        // A separate token owner lets Stop setlist release just its own sounds,
        // even while another pad or caller audition is running.
        bool StartLayer(Performance run,int id,bool loop,bool bed)
        {
            var pad=Pads.FirstOrDefault(x=>x.Id==id&&!x.Missing);
            if(pad==null){FailSet("Missing pad #"+id+". Relink it or change the list.");return false;}
            if(!run.Private&&!run.SuppressVoice&&pad.SceneVoice>0&&Settings.Channel==0)
            {FailSet("Confirm the mic channel before starting a voice scene.");return false;}
            var copy=pad.Clone();copy.Mode=loop?"Loop":"Restart";
            var owner=new SceneRun{Private=run.Private,SuppressVoice=run.SuppressVoice};
            if(bed)run.Bed=owner;else run.Main=owner;
            PlayCore(copy,run.Private,false,owner);
            if(performance!=run)return false;
            if(owner.Tokens.Count==0){FailSet("A pad was unavailable or cooling down. Setlist stopped.");return false;}
            if(bed)run.BedToken=owner.Tokens.Keys.First();else run.CurrentToken=owner.Tokens.Keys.First();
            if(run.Private)run.PreviewStamp=previewSeq;
            return true;
        }
        void CountPlayed(Instance entry)
        {
            if(entry.Preview)return;
            var original=Pads.FirstOrDefault(p=>p.Id==entry.Pad.Id);
            if(original!=null&&original.Hash==entry.Pad.Hash)
            {
                original.Uses++;original.LastUsed=Math.Max(entry.Pad.LastUsed,original.LastUsed);
                recentChanges.Add(original.Id);
            }
        }
        void RunSetlistClock()
        {
            setTimer.Stop();
            var s=performance;
            if(s==null)return;
            if(s.Generation!=revision||!SetRoute(s.Private)||s.Private&&s.PreviewStamp!=previewSeq){CancelSetlist();return;}
            long now=SetlistClock;
            if(s.Waiting)
            {
                Instance main,bed=null;
                if(!entries.TryGetValue(s.CurrentToken,out main)||s.BedToken!=0&&!entries.TryGetValue(s.BedToken,out bed))
                {
                    if(now-s.Requested>650){FailSet("Playback did not start in time. Setlist stopped.");return;}
                    SetWake(s,now+12);return;
                }
                CountPlayed(main);if(bed!=null){CountPlayed(bed);s.BedToken=0;}
                s.Waiting=false;
                double length=Media.Seconds(main.Pad)*1000*s.Current.Loops;
                s.Until=main.Time+Math.Max(25,(long)Math.Round(length));
                s.Due=SetPlanner.Snap(s.Until,s.Anchor,s.List.Bpm,s.List.GridBeats);
                SetWake(s,s.Until);Meters?.Invoke();return;
            }
            if(!s.First&&!s.Reserved)
            {
                if(now<s.Until){SetWake(s,s.Until);return;}
                if(s.Main!=null){ReleaseSceneSounds(s.Main);s.Main=null;}
                if(s.Private)s.PreviewStamp=previewSeq;
                s.Reserved=true;
            }
            if(!s.First&&NextTrack==0){CancelSetlist();return;}
            if(now<s.Due){SetWake(s,s.Due);return;}
            if(now-s.Due>250){FailSet("A scheduled start was late. Setlist stopped.");return;}
            if(s.Next.Count>0&&!s.First)s.Current=s.Next.Dequeue();
            else if(s.At<s.Plan.Count)s.Current=s.Plan[s.At++];
            else{CancelSetlist();return;}
            if(s.Current.Role=="Outro"&&s.Bed!=null){ReleaseSceneSounds(s.Bed);s.Bed=null;s.BedToken=0;}
            if(s.First&&s.BedPad>0&&s.Current.Role!="Outro"&&!StartLayer(s,s.BedPad,true,true))return;
            s.First=false;s.Reserved=false;s.Waiting=true;s.Requested=now;
            if(StartLayer(s,s.Current.Id,s.Current.Loops>1,false))SetWake(s,now+12);
            Meters?.Invoke();
        }
    }
}
