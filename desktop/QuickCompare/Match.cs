using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    // Keep only measurements and private pad clones. The existing streaming
    // reader handles long recordings without materializing either side.
    internal sealed class QuickPair
    {
        internal const string Changed="Audio changed. Reopen the editor.";
        internal const string Quiet="Too quiet to match. Use Preview to check the edit.";
        internal const string Unreadable="Cannot compare this audio. Check the source file.";
        internal const string Oversized="Trim pitch, speed and reverse edits to under 349 seconds.";
        internal readonly MatchRow Original,Edited;
        internal readonly double Target,Monitor;
        readonly long sourceStamp,renderStamp;

        static long Stamp(string path,long frames){
            var file=new FileInfo(path);
            if(!file.Exists||frames<=0||frames>Media.MaxAsset/8||file.Length!=frames*8)
                throw new InvalidDataException(Changed);
            return file.LastWriteTimeUtc.Ticks;
        }
        static long Validate(Pad p){
            if(p.Missing||!(p.Duration>0&&p.Duration<=14400&&p.Start>=0&&p.End>=0&&p.End<=p.Duration&&
                p.Speed>=.25&&p.Speed<=4&&Math.Abs(p.Pitch)<=12&&Math.Abs(p.Pan)<=1&&
                p.GainDb>=-60&&p.GainDb<=12&&p.FadeInMs>=0&&p.FadeInMs<=5000&&
                p.FadeOutMs>=0&&p.FadeOutMs<=5000&&p.LoopCrossfadeMs>=0&&p.LoopCrossfadeMs<=200))
                throw new InvalidDataException(Unreadable);
            long first=(long)Math.Round(p.Start*Media.Hz);
            long last=(long)Math.Round((p.End>0?p.End:p.Duration)*Media.Hz);
            long n=last-first;
            long rendered=(long)Math.Round(n/p.Speed);
            if(n<1||rendered<1)throw new InvalidDataException("Check the selected trim range and speed.");
            if(Media.Baked(p)&&Math.Max(n,rendered)>Media.MaxBytes/8)throw new InvalidDataException(Oversized);
            return rendered;
        }
        static double Limit(MatchRow row,double headroom){
            // Integrated for full clips, zero-padded momentary for stingers.
            // Never boost, even if a very low true peak would allow it.
            double energy=row.Energy,peak=row.Audio.TruePeak;
            double played=energy+Media.Db(Media.Gain(row.Source));
            if(!(energy>=-70&&energy<80&&peak>=-70&&peak<80&&played>=-70&&played<96))
                throw new InvalidDataException(Quiet);
            return Math.Min(played,energy-peak-3-headroom);
        }
        internal QuickPair(Media media,Pad draft,double local,CancellationToken token){
            token.ThrowIfCancellationRequested();
            if(!(local>=-120&&local<=60))throw new InvalidDataException(Unreadable);
            Monitor=local;
            Edited=new MatchRow(draft);
            var b=Edited.Source;
            long rendered=Validate(b);
            var a=new Pad{Id=b.Id,Name=b.Name,Hash=b.Hash,File=b.File,Duration=b.Duration,Color=b.Color,
                Board=b.Board,FadeInMs=0,FadeOutMs=0};
            Original=new MatchRow(a);
            string path=media.Content(b.Hash);
            sourceStamp=Stamp(path,(long)Math.Round(b.Duration*Media.Hz));
            if(Media.Baked(b))renderStamp=Stamp(media.Prepared(b,token),rendered);
            Original.Audio=MatchRow.Read(media,a,token,true);
            token.ThrowIfCancellationRequested();
            Edited.Audio=MatchRow.Read(media,b,token,true);
            CheckFiles(media,token);
            double headroom=Math.Max(0,Math.Min(local,Media.Db(4)));
            Target=Math.Min(Limit(Original,headroom),Limit(Edited,headroom));
            if(Target< -70)throw new InvalidDataException(Quiet);
        }
        internal bool Same(Pad draft,double local){
            return Edited.Same(draft)&&Edited.Source.Pan==draft.Pan&&Edited.Source.Duration==draft.Duration&&Monitor==local;
        }
        internal void CheckFiles(Media media,CancellationToken token){
            token.ThrowIfCancellationRequested();
            var p=Edited.Source;
            if(sourceStamp!=Stamp(media.Content(p.Hash),(long)Math.Round(p.Duration*Media.Hz))||
                Media.Baked(p)&&renderStamp!=Stamp(Path.Combine(media.Work,Media.Version(p)+".f32"),Validate(p)))
                throw new InvalidDataException(Changed);
        }
        internal Pad Cue(bool edit){
            var row=edit?Edited:Original;
            var p=row.Source.Clone();
            p.Normalize=false;p.GainDb=Target-row.Energy;
            // PreviewDraft forces the native preview bit. Strip independent
            // actions and sends too, so no cue carries a live performance.
            p.LiveSend=0;p.MonitorSend=1;p.SceneVoice=-1;p.Group=p.Key="";
            p.OtherPads=0;p.DuckUnderSpeech=false;
            return p;
        }
    }

    public partial class Controller
    {
        internal bool QuickReady=>!closing&&!connecting&&State.Attached&&RouteKey()==connectedRoute&&
            !CheckingMix&&!State.Recording&&!State.Loopback&&!PreparingCapture;
        internal Task<QuickPair> CompareQuick(Pad edit,QuickPair cached,CancellationToken cancel){
            var source=edit.Clone();
            double local=Settings.LocalDb;
            return Task.Run(()=>{
                cancel.ThrowIfCancellationRequested();
                if(cached!=null&&cached.Same(source,local)){
                    cached.CheckFiles(media,cancel);return cached;
                }
                return new QuickPair(media,source,local,cancel);
            },cancel);
        }
        internal int PlayQuick(QuickPair pair,bool edit,long expected,CancellationToken cancel){
            cancel.ThrowIfCancellationRequested();
            if(!QuickReady||StudioEpoch!=expected||Settings.LocalDb!=pair.Monitor)throw new OperationCanceledException();
            var p=pair.Cue(edit);
            if(!Pads.Any(x=>x.Id==p.Id&&x.Hash==p.Hash&&!x.Missing))throw new InvalidDataException(QuickPair.Changed);
            return PreviewDraft(p,MatchRow.Loops(p));
        }
    }
}
