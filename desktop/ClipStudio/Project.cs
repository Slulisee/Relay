using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Relay
{
    // All coordinates are integer stereo frames relative to the pad's saved trim.
    // End is exclusive. A project stores decisions only, never sample data.
    public sealed class StudioMark
    {
        public int At;
        public string Name="";
        internal StudioMark Copy(){return (StudioMark)MemberwiseClone();}
    }

    public sealed class StudioCut
    {
        public string Name="";
        public int Start,End,GapMs;
        public double FadeIn=4,FadeOut=4,Gain,Speed=1,Pitch,Duck,From=25,To=75;
        public bool Reverse;
        internal StudioCut Copy(){return (StudioCut)MemberwiseClone();}
        internal double RenderSpeed=>Math.Abs(Speed-1)<.00001?1:Speed;
        internal int Frames=>Math.Max(1,(int)Math.Round((End-Start)/RenderSpeed));
        internal int WithGap=>GapMs*48+Frames;
    }

    public sealed class StudioProject
    {
        internal const int Limit=64,MaxFrames=Media.Hz*180;
        internal const string MaxLength="Select up to 180 seconds in Edit sound first.";
        internal const string Invalid="Check your region, marker and mix settings.";
        internal const string NoSpace="Use up to 64 regions and 180 seconds of output.";
        internal const string PickInside="Place the cursor inside a region.";
        public string Name="";
        public List<StudioCut> Cuts=new List<StudioCut>();
        public List<StudioMark> Marks=new List<StudioMark>();
        public int Width=100;
        public bool Invert;
        internal int Total=>Cuts.Sum(x=>x.WithGap);
        internal StudioProject Copy(){
            var copy=(StudioProject)MemberwiseClone();
            copy.Cuts=Cuts.Select(x=>x.Copy()).ToList();
            copy.Marks=Marks.Select(x=>x.Copy()).ToList();
            return copy;
        }
        internal static StudioProject Initial(Pad pad,int frames){
            string baseName=Media.SafeName(pad.Name);
            var project=new StudioProject{Name=baseName.Substring(0,Math.Min(baseName.Length,90))+" · "+Loc.Text("Edit")};
            project.Cuts.Add(new StudioCut{End=frames,Speed=pad.Speed,Reverse=pad.Reverse,Pitch=pad.Pitch,
                Gain=pad.GainDb,FadeIn=pad.FadeInMs,FadeOut=pad.FadeOutMs});
            project.Validate(frames);
            return project;
        }
        static bool TextOK(string name,int max){return name!=null&&name.Length<=max&&!name.Any(char.IsControl);}
        internal void Validate(int frames)
        {
            if(frames<1||frames>MaxFrames)throw new InvalidDataException(MaxLength);
            if(!TextOK(Name,104)||Width<0||Width>200||Marks==null||Marks.Count>Limit||Marks.Any(m=>m==null||
                m.At<0||m.At>frames||!TextOK(m.Name,48))||Marks.Select(m=>m.At).Distinct().Count()!=Marks.Count)
                throw new InvalidDataException(Invalid);
            if(Cuts==null||Cuts.Count<1||Cuts.Count>Limit)throw new InvalidDataException(NoSpace);
            long output=0,input=0;
            foreach(var c in Cuts)
            {
                if(c==null||!TextOK(c.Name,48)||c.Start<0||c.Start>=c.End||c.End>frames||
                   !(c.Speed>=.25&&c.Speed<=4&&c.Pitch>=-12&&c.Pitch<=12&&c.Gain>=-60&&c.Gain<=12&&
                   c.GapMs>=0&&c.GapMs<=10000&&c.FadeIn>=0&&c.FadeIn<=5000&&c.FadeOut>=0&&c.FadeOut<=5000&&
                   c.Duck>=-48&&c.Duck<=0&&c.From>=0&&c.From<c.To&&c.To<=100))throw new InvalidDataException(Invalid);
                if(Math.Round((c.End-c.Start)/c.RenderSpeed)<1)throw new InvalidDataException(PickInside);
                output+=c.WithGap;input+=c.End-c.Start;
                if(output>MaxFrames)throw new InvalidDataException(NoSpace);
                if(input>2L*MaxFrames)throw new InvalidDataException("Use up to 360 seconds of source regions.");
            }
        }
        internal int Mark(int at,string name)
        {
            int index=Marks.FindIndex(m=>m.At==at);
            if(index>=0){Marks[index].Name=name;return index;}
            if(Marks.Count>=Limit)throw new InvalidDataException("Use up to 64 markers.");
            Marks.Add(new StudioMark{At=at,Name=name});
            Marks.Sort((a,b)=>a.At.CompareTo(b.At));
            return Marks.FindIndex(m=>m.At==at);
        }
        internal int Split(int index,int position)
        {
            if(Cuts.Count>=Limit)throw new InvalidDataException(NoSpace);
            var c=Cuts[index];var second=c.Copy();
            if(position<=c.Start||position>=c.End)throw new InvalidDataException(PickInside);
            if(c.Reverse){c.Start=position;second.End=position;}
            else{c.End=position;second.Start=position;}
            second.GapMs=0;second.FadeIn=4;c.FadeOut=4;
            var at=Marks.FirstOrDefault(x=>x.At==position);
            if(at!=null&&!String.IsNullOrWhiteSpace(at.Name))second.Name=at.Name;
            Cuts.Insert(index+1,second);
            return index+1;
        }
        internal void SplitMarked()
        {
            int initial=Cuts.Count;
            for(int i=initial-1;i>=0;i--)
            {
                var c=Cuts[i];
                var matches=Marks.Where(m=>m.At>c.Start&&m.At<c.End).OrderBy(m=>c.Reverse?-m.At:m.At).ToList();
                int index=i;
                foreach(var m in matches)index=Split(index,m.At);
            }
            if(initial==Cuts.Count)throw new InvalidDataException("Add a marker inside a region first.");
        }
        internal int Move(int index,int to)
        {
            if(index==to||to<0||to>=Cuts.Count)return index;
            var cut=Cuts[index];Cuts.RemoveAt(index);Cuts.Insert(to,cut);return to;
        }
    }

    internal sealed class StudioHistory
    {
        readonly List<StudioProject> past=new List<StudioProject>(),future=new List<StudioProject>();
        readonly int frames;
        string lastField;
        DateTime changed;
        internal bool CanUndo=>past.Count>0;
        internal bool CanRedo=>future.Count>0;
        internal StudioProject Plan{get;private set;}
        internal StudioHistory(StudioProject plan,int frames){
            this.frames=frames;plan.Validate(frames);Plan=plan;
        }
        internal void Change(Action<StudioProject> edit,string field=null)
        {
            var next=Plan.Copy();
            edit(next);next.Validate(frames);
            if(field==null||field!=lastField||(DateTime.UtcNow-changed).TotalMilliseconds>600)
            {
                if(past.Count==48)past.RemoveAt(0);
                past.Add(Plan);
            }
            lastField=field;changed=DateTime.UtcNow;
            Plan=next;future.Clear();
        }
        internal void Reset(StudioProject defaults){
            defaults.Validate(frames);
            Change(x=>{x.Name=defaults.Name;x.Cuts=defaults.Cuts;x.Marks=defaults.Marks;x.Width=100;x.Invert=false;});
        }
        internal void Undo(bool redo=false)
        {
            var src=redo?future:past;var dst=redo?past:future;
            if(src.Count==0)return;
            dst.Add(Plan);Plan=src[src.Count-1];src.RemoveAt(src.Count-1);
            lastField=null;
        }
    }
}
