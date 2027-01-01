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
            internal bool Private,First=true,Finishing,Reserved,Waiting,Advancing,SuppressVoice;
            internal int Token,Generation,PreviewStamp,At,Queued,Seed,BedPad,CurrentToken,BedToken;
            internal long Anchor,Due,Until,Requested;
            internal List<SetCue> Plan;
            internal SetCue Current;
            internal SceneRun Main,Bed;
            internal readonly List<SetCue> Next=new List<SetCue>();
            // A count-in commits the opener. Requests follow it even when
            // received before the first sound. The UI and player share this rule.
            internal SetCue Pending => !First&&Next.Count>0?Next[0]:At<Plan.Count?Plan[At]:null;
        }
        Performance performance;
        DispatcherTimer setTimer;
        int setlistSequence;
        internal int ActiveSetlistToken => performance?.Token??0;
        internal int SetlistOrderRevision {get;private set;}
        internal bool CanSkipSetlist => performance!=null&&!performance.First&&!performance.Reserved&&
            !performance.Waiting&&!performance.Advancing;
        internal bool CanFinishSetlist => performance!=null&&!performance.Finishing&&
            performance.Current?.Role!="Outro"&&!(performance.First&&performance.Pending?.Role=="Outro");
        internal bool CanQueueSetlist => CanFinishSetlist&&performance.Queued<SetPlanner.MaxQueue;
        internal long SetlistClock {get{return time.ElapsedMilliseconds;}}
        internal bool PrivateSetlist {get{return performance!=null&&performance.Private;}}
        internal Setlist ActiveSetlist {get{return performance?.List;}}
        internal SetCue CurrentSetCue => performance==null||performance.Reserved?null:performance.Current;
        internal int CurrentTrack => CurrentSetCue?.Id??0;
        internal string CurrentRole => CurrentSetCue?.Role??"";
        internal int QueueSize {get{return performance?.Next.Count??0;}}
        internal int CurrentSeed {get{return performance?.Seed??0;}}
        internal long SetlistTarget {get{return performance?.Due??0;}}
        internal long SetlistElapsed {get{return performance==null||performance.First?0:Math.Max(0,SetlistClock-performance.Requested);}}
        internal int NextTrack => performance?.Pending?.Id??0;
        internal int UpcomingCount => performance==null?0:performance.Next.Count+performance.Plan.Count-performance.At;
        // These are the already drawn takes, not a second shuffle. Each entry
        // has its own identity, including repeated requests for the same pad.
        internal IEnumerable<SetCue> UpcomingSetlist()
        {
            var run=performance;
            if(run==null)yield break;
            int at=run.At;
            if(run.First&&at<run.Plan.Count)yield return run.Plan[at++];
            foreach(var item in run.Next)yield return item;
            for(;at<run.Plan.Count;at++)yield return run.Plan[at];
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
            setlistSequence=setlistSequence==Int32.MaxValue?1:setlistSequence+1;
            var run=new Performance{
                Token=setlistSequence,List=plan.Copy(),Plan=order,Private=preview,Seed=seed,
                Generation=revision,PreviewStamp=previewSeq,Anchor=tap>=0&&tap<=now?tap:now,
                BedPad=preview?0:plan.Tracks.FirstOrDefault(x=>x.Role=="Bed")?.Pad??0
            };
            run.Due=SetPlanner.First(now,run.Anchor,run.List);
            performance=run;SetlistOrderRevision++;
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
            if(run==null){Message("Start a setlist before queuing a pad.");return false;}
            if(!CanFinishSetlist){Message("The setlist is ending.");return false;}
            if(run.Queued>=SetPlanner.MaxQueue){Message("This run has reached its queue limit.");return false;}
            if(id==run.BedPad){Message("Choose a separate pad for the bed.");return false;}
            if(!SetRoute(run.Private)||!Pads.Any(p=>p.Id==id&&!p.Missing)){Message("Choose a playable pad.");return false;}
            run.Next.Add(new SetCue(id));run.Queued++;
            QueueChanged();return true;
        }
        void QueueChanged(){SetlistOrderRevision++;Meters?.Invoke();}
        internal bool MoveQueued(SetCue entry,int step)
        {
            var queue=performance?.Next;
            if(queue==null||(step!=-1&&step!=1))return false;
            int from=queue.IndexOf(entry),to=from+step;
            if(from<0||to<0||to>=queue.Count)return false;
            queue[from]=queue[to];queue[to]=entry;
            QueueChanged();return true;
        }
        internal bool RemoveQueued(SetCue entry)
        {
            if(performance?.Next.Remove(entry)!=true)return false;
            QueueChanged();return true;
        }
        internal void ClearNext()
        {
            if(QueueSize==0)return;
            performance.Next.Clear();QueueChanged();
        }
        internal void AdvanceSetlist(bool outro)
        {
            var run=performance;if(run==null)return;
            if(outro)
            {
                if(!CanFinishSetlist)return;
                run.Finishing=true;run.Next.Clear();SetlistOrderRevision++;
                while(run.At<run.Plan.Count&&run.Plan[run.At].Role!="Outro")run.At++;
                if(run.At==run.Plan.Count){CancelSetlist();return;}
            }
            else if(!CanSkipSetlist)return;
            if(run.First){Meters?.Invoke();return;}
            run.Waiting=false;run.Advancing=true;
            long now=SetlistClock;
            run.Until=run.Due=SetPlanner.Snap(now+1,run.Anchor,run.List.Bpm,run.List.GridBeats);
            SetWake(run,run.Due);Meters?.Invoke();
        }
        internal void CancelSetlist(bool bulkStop=false)
        {
            var run=performance;
            if(run==null)return;
            performance=null;SetlistOrderRevision++;setTimer.Stop();run.Next.Clear();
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
                s.Until=main.Time+SetPlanner.PlayLengthMs(main.Pad,s.Current.Loops);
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
            s.Current=s.Pending;
            if(s.Current==null){CancelSetlist();return;}
            if(s.Current.Role=="Queue")s.Next.RemoveAt(0);else s.At++;
            s.Advancing=false;SetlistOrderRevision++;
            if(s.Current.Role=="Outro"&&s.Bed!=null){ReleaseSceneSounds(s.Bed);s.Bed=null;s.BedToken=0;}
            if(s.First&&s.BedPad>0&&s.Current.Role!="Outro"&&!StartLayer(s,s.BedPad,true,true))return;
            s.First=false;s.Reserved=false;s.Waiting=true;s.Requested=now;
            if(StartLayer(s,s.Current.Id,s.Current.Loops>1,false))SetWake(s,now+12);
            Meters?.Invoke();
        }
    }
}
