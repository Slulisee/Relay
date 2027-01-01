using System;
using System.Collections.Generic;
using System.Linq;

namespace Relay
{
    public sealed partial class Settings
    {
        public List<Setlist> Setlists=new List<Setlist>();
        public string SelectedSetlist="";
    }

    public sealed class SetTrack
    {
        public int Pad,Weight=1,Loops=1;
        public string Role="Track";
        public List<int> Alternates=new List<int>();
        internal SetTrack Copy()
        {
            var copy=(SetTrack)MemberwiseClone();
            copy.Alternates=new List<int>(Alternates??new List<int>());
            return copy;
        }
    }

    public sealed class Setlist
    {
        public string Name="",Order="In order";
        public int Bpm=120,CountIn,DelayMs,GridBeats,Cycles=1,Avoid=1,Seed=1234;
        public bool FixedSeed=true;
        public List<SetTrack> Tracks=new List<SetTrack>();
        internal Setlist Copy()
        {
            var copy=(Setlist)MemberwiseClone();
            copy.Tracks=Tracks.Select(x=>x.Copy()).ToList();
            return copy;
        }
    }

    internal sealed class SetCue
    {
        internal readonly int Id,Loops;
        internal readonly string Role;
        internal SetCue(int id,string role="Queue",int loops=1){Id=id;Role=role;Loops=loops;}
    }

    internal static class SetPlanner
    {
        internal const int MaxCues=512,MaxTracks=64,MaxQueue=32,MaxAlternates=7;
        internal static readonly string[] Orders={"In order","Shuffle","Weighted shuffle"};
        internal static readonly string[] Roles={"Track","Intro","Bed","Outro"};
        internal static readonly int[] Grids={0,1,2,4};
        internal static string Issue(Setlist list)
        {
            if(list==null||String.IsNullOrWhiteSpace(list.Name)||list.Name.Trim().Length>64)return "Choose a setlist name up to 64 characters.";
            if(list.Tracks==null||list.Tracks.Count<1||list.Tracks.Count>MaxTracks)return "Add between 1 and 64 tracks.";
            if(!Orders.Contains(list.Order)||list.Cycles<1||list.Cycles>16||list.Avoid<0||list.Avoid>16)return "Check the order, number of passes and repeat limit.";
            if(list.Bpm<40||list.Bpm>240||list.DelayMs<0||list.DelayMs>3000||list.CountIn<0||list.CountIn>8||!Grids.Contains(list.GridBeats))
                return "Check tempo, countdown and talk delay.";
            int beds=0,steps=0;
            foreach(var row in list.Tracks)
            {
                if(row==null||row.Pad<=0||!Roles.Contains(row.Role)||row.Weight<1||row.Weight>8||row.Loops<1||row.Loops>16)
                    return "Check each track, weight and loop count.";
                if(row.Alternates==null||row.Alternates.Count>MaxAlternates||row.Alternates.Contains(row.Pad)||
                    row.Alternates.Any(id=>id<=0)||row.Alternates.Distinct().Count()!=row.Alternates.Count)return "Use up to seven distinct alternate takes.";
                if(row.Role=="Bed"){beds++;continue;}
                int tickets=row.Role=="Track"?(list.Order=="Weighted shuffle"?row.Weight:1)*list.Cycles:1;
                steps+=tickets*row.Loops;
            }
            if(beds>1)return "Use one background bed per setlist.";
            if(beds==1&&list.Tracks.All(x=>x.Role=="Bed"||x.Role=="Outro"))return "Add a track or intro above the bed.";
            if(steps>MaxCues)return "Reduce passes, weights or loops to stay within 512 plays.";
            return null;
        }
        // Build a finite order on the control thread. Tickets give exact per-pass
        // weights. Only relax the oldest exclusion if all remaining choices clash.
        internal static List<SetCue> Build(Setlist list,int seed,bool preview)
        {
            var problem=Issue(list);
            if(problem!=null)throw new ArgumentException(problem);
            var result=new List<SetCue>();
            var random=new Random(seed);
            var history=new List<int>();
            var takeIndex=new Dictionary<SetTrack,int>();
            Action<SetTrack> choose=row=>{
                int take;
                takeIndex.TryGetValue(row,out take);
                int id=take==0?row.Pad:row.Alternates[take-1];
                takeIndex[row]=(take+1)%(row.Alternates.Count+1);
                int count=preview?row.Loops:1;
                for(int i=0;i<count;i++)result.Add(new SetCue(id,row.Role,preview?1:row.Loops));
                history.Add(row.Pad);
                if(history.Count>list.Avoid)history.RemoveAt(0);
            };
            foreach(var row in list.Tracks.Where(x=>x.Role=="Intro"))choose(row);
            var tracks=list.Tracks.Where(x=>x.Role=="Track").ToList();
            for(int pass=0;pass<list.Cycles;pass++)
            {
                if(list.Order=="In order"){foreach(var row in tracks)choose(row);continue;}
                var bag=new List<SetTrack>();
                foreach(var row in tracks)
                {
                    int tickets=list.Order=="Weighted shuffle"?row.Weight:1;
                    for(int i=0;i<tickets;i++)bag.Add(row);
                }
                var eligible=new List<int>(bag.Count);
                while(bag.Count>0)
                {
                    int oldest=Int32.MaxValue;
                    eligible.Clear();
                    for(int i=0;i<bag.Count;i++)
                    {
                        int rank=history.LastIndexOf(bag[i].Pad);
                        if(rank<oldest){oldest=rank;eligible.Clear();}
                        if(rank==oldest)eligible.Add(i);
                    }
                    int at=eligible[random.Next(eligible.Count)];
                    choose(bag[at]);bag[at]=bag[bag.Count-1];bag.RemoveAt(bag.Count-1);
                }
            }
            foreach(var row in list.Tracks.Where(x=>x.Role=="Outro"))choose(row);
            return result;
        }

        // A live loop plays the full first selection, then resumes after the
        // blended head on each wrap. Rehearsal instead uses separate one-shots.
        internal static long PlayLengthMs(Pad pad,int loops)
        {
            int start,count;
            long frames=Media.SelectionFrames(pad,(long)Math.Round(pad.Duration*Media.Hz),out start,out count);
            long overlap=Math.Min(frames/2,(long)Math.Round((float)pad.LoopCrossfadeMs*(Media.Hz/1000d),MidpointRounding.AwayFromZero));
            long total=frames+(loops-1)*(frames-overlap);
            return Math.Max(25,(long)Math.Round(total*1000d/Media.Hz));
        }

        internal static long Snap(long earliest,long anchor,int bpm,int beats)
        {
            if(beats<=0)return earliest;
            double period=60000d*beats/bpm;
            long index=(long)Math.Floor((earliest-anchor)/period);
            long target=anchor+(long)Math.Round(index*period);
            return target<earliest?anchor+(long)Math.Round((index+1)*period):target;
        }
        internal static long First(long now,long anchor,Setlist plan)
        {
            long ready=now+plan.DelayMs+(long)Math.Round(plan.CountIn*60000d/plan.Bpm);
            if(plan.GridBeats!=0&&ready==now)ready++;
            return Snap(ready,anchor,plan.Bpm,plan.GridBeats);
        }
    }

    internal sealed class TapClock
    {
        readonly Queue<long> intervals=new Queue<long>();
        internal long Last {get;private set;}=-1;
        internal int Tap(long at)
        {
            long delta=at-Last;
            if(Last<0||delta>1600){intervals.Clear();Last=at;return 0;}
            if(delta<200)return 0;
            Last=at;intervals.Enqueue(delta);
            while(intervals.Count>6)intervals.Dequeue();
            var sorted=intervals.OrderBy(t=>t).ToArray();
            double period=(sorted[(sorted.Length-1)/2]+sorted[sorted.Length/2])*.5;
            return Math.Max(40,Math.Min(240,(int)Math.Round(60000d/period)));
        }
    }
}
