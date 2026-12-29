using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    internal sealed class MatchRow
    {
        internal readonly Pad Source;
        internal LevelReading Audio;
        internal string Error="";
        internal bool Included=true;
        internal static bool Loops(Pad p){return p.Mode=="Loop"||p.Mode=="Hold loop";}
        internal double Energy {get{return Audio.Frames<19200?Audio.Momentary:Audio.Integrated;}}
        internal MatchRow(Pad p){Source=p.Clone();}
        // Activity counters, names and artwork may change while a scan runs.
        // Match only the measured settings, merging gain into the current pad.
        internal bool Same(Pad p){
            var s=Source;
            return p!=null&&s.Id==p.Id&&s.Hash==p.Hash&&s.Missing==p.Missing&&s.Start==p.Start&&s.End==p.End&&
                s.Reverse==p.Reverse&&s.Speed==p.Speed&&s.Pitch==p.Pitch&&s.FadeInMs==p.FadeInMs&&s.FadeOutMs==p.FadeOutMs&&
                s.VolumeLocked==p.VolumeLocked&&s.GainDb==p.GainDb&&s.Normalize==p.Normalize&&Media.AutoGain(s)==Media.AutoGain(p)&&
                s.LiveSend==p.LiveSend&&s.MonitorSend==p.MonitorSend&&s.Mode==p.Mode&&s.LoopCrossfadeMs==p.LoopCrossfadeMs;
        }
        internal static LevelReading Read(Media library,Pad p,CancellationToken cancel,bool headphonePan=false,OfflineWork work=null){
            cancel.ThrowIfCancellationRequested();
            string path=library.Prepared(p,cancel);
            var meter=new Loudness.Meter();
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan)){
                if(f.Length%8!=0||f.Length>Media.MaxAsset)throw new InvalidDataException();
                long first=Media.Baked(p)?0:(long)Math.Round(p.Start*Media.Hz);
                long end=Media.Baked(p)||p.End<=0?f.Length/8:Math.Min(f.Length/8,(long)Math.Round(p.End*Media.Hz));
                long frames=end-first;
                if(first<0||frames<=0)throw new InvalidDataException();
                var raw=new byte[65536];var samples=new float[16384];
                bool loop=Loops(p);
                int cross=loop?(int)Math.Min(frames/2,Math.Round((float)p.LoopCrossfadeMs*48.0,MidpointRounding.AwayFromZero)):0;
                long attack=48L*(int)p.FadeInMs,release=48L*(int)p.FadeOutMs;
                long period=frames-cross;
                if(cross>0){attack=Math.Min(attack,period);release=0;}
                // Include one full repetition and the next seam for true peak.
                // Cache short cycles to avoid repeated disk seeks on tiny loops.
                long total=loop?Math.Max(3*Media.Hz,frames+period+Math.Min(64,period)):frames;
                long memory=loop&&frames<=3*Media.Hz?frames:cross;
                var head=new float[checked((int)memory*2)];
                Action<long,int> block=(pos,n)=>{
                    long offset=(first+pos)*8;
                    if(f.Position!=offset)f.Position=offset;
                    for(int got=0;got<n*8;){
                        int read=f.Read(raw,got,n*8-got);
                        if(read==0)throw new EndOfStreamException();
                        got+=read;
                    }
                    Buffer.BlockCopy(raw,0,samples,0,n*8);
                };
                for(int pos=0;pos<memory;){
                    cancel.ThrowIfCancellationRequested();
                    work?.Checkpoint(cancel);
                    int n=(int)Math.Min(8192,memory-pos);
                    block(pos,n);Array.Copy(samples,0,head,2*pos,2*n);pos+=n;
                }
                float fadeStep=1f/Math.Max(1,cross-1);
                // Ordinary level scans describe the live stereo pair. The
                // editor compares what the headphone preview actually plays.
                float pan=headphonePan?(float)p.Pan:0;
                float left=1-Math.Max(0,pan),right=1+Math.Min(0,pan);
                for(long i=0;i<total;){
                    cancel.ThrowIfCancellationRequested();
                    work?.Checkpoint(cancel);
                    long start=i<frames?i:cross+(i-frames)%period;
                    int n=(int)Math.Min(8192,total-i);
                    if(memory!=frames){
                        n=(int)Math.Min(n,frames-start);
                        block(start,n);
                    }
                    long t=start;
                    for(int j=0;j<n;j++){
                        if(t==frames)t=cross;
                        int k=j*2;
                        if(memory==frames){
                            samples[k]=head[2*t];samples[k+1]=head[2*t+1];
                        }
                        if(cross>0&&t>=period){
                            int h=(int)(t-period);
                            float blend=cross==1?.5f:h*fadeStep;
                            samples[k]+=(head[h*2]-samples[k])*blend;
                            samples[k+1]+=(head[h*2+1]-samples[k+1])*blend;
                        }
                        float ramp=1;
                        if((cross==0||i+j<frames)&&t<attack)ramp*=t/(float)attack;
                        if(frames-t<=release)ramp*=(frames-t-1)/(float)release;
                        samples[k]*=ramp*left;samples[k+1]*=ramp*right;
                        t++;
                    }
                    meter.Append(samples,0,n*2,cancel);i+=n;
                }
            }
            return meter.Finish(cancel);
        }
    }

    internal enum MatchMode { Target, Anchor, Speech, Impact, Ambience }
    internal sealed class LevelChange
    {
        public MatchRow Row;
        public string Reason="";
        public bool Limit;
        public double Now,After,Peak,Gain;
        public bool Selected {get{return Row.Included&&Reason==""&&Gain!=Row.Source.GainDb;}}
    }
    internal sealed class LevelPlan
    {
        internal readonly List<LevelChange> Rows=new List<LevelChange>();
        internal readonly double Live,Local,Target;
        internal readonly MatchMode Mode;
        internal readonly double Speech;
        internal readonly string Input;
        internal readonly int Channel;
        internal readonly bool Available;
        internal LevelPlan(List<MatchRow> rows,Settings settings,MatchMode mode,double target){
            Mode=mode;Live=settings.LiveDb;Local=settings.LocalDb;
            Input=SpeechReference.InputOf(settings);Channel=settings.Channel;
            Speech=settings.SpeechLevel!=null&&settings.SpeechLevel.Matches(settings)?settings.SpeechLevel.PeakDb:Double.NaN;
            Available=true;
            if(mode==MatchMode.Anchor){
                var anchor=rows.FirstOrDefault();
                Available=anchor!=null&&anchor.Error==""&&anchor.Source.LiveSend>0;
                if(Available)target=anchor.Energy+Media.Db(Media.Gain(anchor.Source))+LiveOffset(anchor.Source);
            }else if(mode!=MatchMode.Target){
                Available=!Double.IsNaN(Speech);
                target=Speech-(mode==MatchMode.Speech?3:mode==MatchMode.Impact?6:12);
            }else if(!(target>=-36&&target<=-14))throw new ArgumentOutOfRangeException();
            Target=target;
            foreach(var row in rows)Rows.Add(Suggest(row));
        }
        internal bool UsesSpeech {get{return Mode!=MatchMode.Anchor&&Mode!=MatchMode.Target;}}
        double LiveOffset(Pad p){return Media.Db(p.LiveSend)+Math.Min(Live,Media.Db(4));}
        LevelChange Suggest(MatchRow row){
            var s=row.Source;var step=new LevelChange{Row=row,Gain=s.GainDb};
            if(row.Error!=""){step.Reason=row.Error;return step;}
            if(!(s.LiveSend>0&&s.LiveSend<=2)){step.Reason="Live send is off";return step;}
            double live=LiveOffset(s);
            double raw=UsesSpeech?row.Audio.TruePeak:row.Energy;
            double prior=Media.Db(Media.Gain(s));
            step.Now=step.After=raw+prior+live;
            step.Peak=row.Audio.TruePeak+prior+live;
            if(Mode==MatchMode.Anchor&&Rows.Count==0){step.Reason="Reference sound";return step;}
            if(s.VolumeLocked){step.Reason="Volume locked";return step;}
            if(!Available){step.Reason="No reference";return step;}
            double desired=Target-raw-live;
            // Keep the gain suggestion bounded across live, private preview,
            // monitor and unity paths. A speech estimate is in dBFS, never LUFS.
            double phones=Math.Max(0,Media.Db(s.MonitorSend))+Math.Min(Local,Media.Db(4));
            double cap=-3-row.Audio.TruePeak-Math.Max(0,Math.Max(live,phones));
            if(UsesSpeech)cap=Math.Min(cap,Media.Db(.85-Media.Ratio(Speech))-row.Audio.TruePeak-live);
            else if(!Double.IsInfinity(row.Audio.ShortTerm))cap=Math.Min(cap,Target+5-row.Audio.ShortTerm-live);
            double automatic=Media.AutoGain(s);
            double db=Math.Min(Math.Min(desired,cap),6)-automatic;
            db=Math.Floor(2*Math.Min(6,Math.Min(s.GainDb+6,db))+1e-8)/2;
            if(!(db>=-60&&db<=6)){step.Reason="Outside gain range";return step;}
            step.Gain=db;step.After=raw+automatic+db+live;step.Peak=row.Audio.TruePeak+automatic+db+live;
            step.Limit=Target-step.After>=.5-1e-7;
            return step;
        }
    }

    public partial class Controller
    {
        internal Task<List<MatchRow>> MeasureLevels(IList<Pad> selected,IProgress<int> progress,CancellationToken token){
            var rows=selected.Select(x=>new MatchRow(x)).ToList();
            return Task.Run(()=>{
                var thread=Thread.CurrentThread;var priority=thread.Priority;
                try{
                    thread.Priority=ThreadPriority.BelowNormal;
                    int i=0;
                    foreach(var row in rows){
                        Offline.Checkpoint(token);
                        if(row.Source.Missing)row.Error="Missing audio";
                        else try{
                            row.Audio=MatchRow.Read(media,row.Source,token,work:Offline);
                            if(!(row.Energy>=-70&&row.Energy<80&&row.Audio.TruePeak>=-70&&row.Audio.TruePeak<80))row.Error="Too quiet to match";
                        }catch(Exception e)when(e is IOException||e is UnauthorizedAccessException||e is InvalidDataException||e is ArgumentException){
                            row.Error="Cannot read audio";
                        }
                        if(++i==rows.Count||i%Math.Max(1,rows.Count/200)==0)progress?.Report(i);
                    }
                    return rows;
                }finally{thread.Priority=priority;}
            },token);
        }

        internal bool CommitLevels(LevelPlan plan){
            const string outdated="Levels changed. Scan again.";
            if(closing||!plan.Available||State.Armed||plan.Live!=Settings.LiveDb||plan.Local!=Settings.LocalDb||
               (plan.UsesSpeech&&(Settings.SpeechLevel==null||!Settings.SpeechLevel.Matches(Settings)||
                plan.Speech!=Settings.SpeechLevel.PeakDb||plan.Channel!=Settings.Channel||plan.Input!=SpeechReference.InputOf(Settings)))){
                Message(outdated);return false;
            }
            var current=Pads.ToDictionary(p=>p.Id);
            var revised=new Dictionary<int,Pad>();
            foreach(var step in plan.Rows){
                if(!step.Selected&&!(plan.Mode==MatchMode.Anchor&&step==plan.Rows[0]))continue;
                Pad p;
                if(!current.TryGetValue(step.Row.Source.Id,out p)||!step.Row.Same(p)||!File.Exists(media.Content(p.Hash))){
                    Message(outdated);return false;
                }
                if(!step.Selected)continue;
                var edit=p.Clone();edit.GainDb=step.Gain;
                revised.Add(p.Id,edit);
            }
            if(revised.Count==0)return false;
            return Edit(()=>Pads=Pads.Select(x=>revised.ContainsKey(x.Id)?revised[x.Id]:x).ToList());
        }
    }
}
