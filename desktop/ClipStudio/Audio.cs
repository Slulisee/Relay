using System;
using System.IO;
using System.Threading;

namespace Relay
{
    internal struct StudioPhase
    {
        internal readonly double MonoDb,Correlation;
        internal readonly bool Pair;
        internal StudioPhase(double ll,double rr,double lr){
            Pair=ll*rr>1e-16;
            Correlation=Pair?Wire.Clamp(lr/Math.Sqrt(ll*rr),-1,1):0;
            MonoDb=ll+rr<1e-12?0:Media.Db(Math.Sqrt(Math.Max(0,(ll+rr+2*lr)/(2*(ll+rr)))));
        }
    }

    internal sealed class StudioMatch
    {
        internal CallerResult Original,Edit;
        internal bool Matched;
    }

    internal sealed class StudioAudio
    {
        readonly Media media;
        internal readonly Pad Source;
        internal readonly int First,Frames;
        internal readonly StudioProject Original;
        readonly float[] pcm,peaks;
        readonly double[] power;
        readonly double normalization;
        const int Block=128;

        internal static int Selection(Pad p,out int first)
        {
            if(p.Missing)throw new IOException("Relink this sound first.");
            if(!(p.Duration>0&&p.Duration<=14400&&p.Start>=0&&p.Start<p.Duration&&p.End>=0&&p.End<=p.Duration&&
                p.Speed>=.25&&p.Speed<=4&&p.Pitch>=-12&&p.Pitch<=12))throw new InvalidDataException(StudioProject.Invalid);
            first=(int)Math.Round(p.Start*Media.Hz);
            int length=(int)Math.Round((p.End==0?p.Duration:p.End)*Media.Hz)-first;
            if(length<1||length>StudioProject.MaxFrames||Math.Round(length/p.Speed)>StudioProject.MaxFrames)
                throw new InvalidDataException(StudioProject.MaxLength);
            return length;
        }

        internal StudioAudio(Media media,Pad pad,CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            this.media=media;Source=pad.Clone();
            Frames=Selection(Source,out First);
            Original=StudioProject.Initial(Source,Frames);
            normalization=Media.AutoGain(Source);
            if(double.IsNaN(normalization)||double.IsInfinity(normalization))throw new InvalidDataException(StudioProject.Invalid);
            // Bound memory to the saved trim, even for an hours-long backing file.
            using(var f=File.OpenRead(media.Content(Source.Hash)))
            {
                if(f.Length%8!=0||f.Length>Media.MaxAsset||f.Length<(First+Frames)*8L)
                    throw new InvalidDataException("Relink this sound first.");
                f.Position=First*8L;
                pcm=new float[Frames*2];
                var b=new byte[65536];
                for(int pos=0;pos<Frames*8;){
                    cancel.ThrowIfCancellationRequested();
                    int count=f.Read(b,0,Math.Min(Frames*8-pos,b.Length));
                    if(count==0)throw new EndOfStreamException();
                    Buffer.BlockCopy(b,0,pcm,pos,count);pos+=count;
                }
            }
            int blocks=(Frames+Block-1)/Block;
            peaks=new float[blocks*2];power=new double[3*(blocks+1)];
            double ll=0,rr=0,lr=0;
            for(int i=0;i<Frames;i++)
            {
                if((i&8191)==0)cancel.ThrowIfCancellationRequested();
                double l=pcm[2*i],r=pcm[2*i+1];
                if(!(Math.Abs(l)<=32&&Math.Abs(r)<=32))throw new InvalidDataException("Invalid audio sample.");
                int k=i/Block;
                peaks[2*k]=Math.Max(peaks[2*k],(float)Math.Abs(l));peaks[2*k+1]=Math.Max(peaks[2*k+1],(float)Math.Abs(r));
                ll+=l*l;rr+=r*r;lr+=l*r;
                if((i+1)%Block==0){power[3*k+3]=ll;power[3*k+4]=rr;power[3*k+5]=lr;}
            }
        }

        internal float Sample(int frame,int channel){return pcm[2*frame+channel];}
        internal float Peak(int a,int b,int channel)
        {
            float peak=0;
            for(int i=Math.Max(0,a),end=Math.Min(Frames,b);i<end;)
            {
                if(i%Block==0&&i+Block<=end){peak=Math.Max(peak,peaks[i/Block*2+channel]);i+=Block;}
                else{peak=Math.Max(peak,Math.Abs(pcm[2*i+channel]));i++;}
            }
            return peak;
        }
        internal StudioPhase Phase(int a,int b,bool flip,int width)
        {
            if(a<0||b<=a||b>Frames||width<0||width>200)throw new ArgumentOutOfRangeException();
            int first=(a+Block-1)/Block,last=b/Block;
            double ll=0,rr=0,lr=0;
            if(last>first){
                ll=power[last*3]-power[first*3];rr=power[last*3+1]-power[first*3+1];lr=power[last*3+2]-power[first*3+2];
            }
            for(int i=a;i<b;i++){
                if(last>first&&i==first*Block){i=last*Block-1;continue;}
                double l=pcm[2*i],r=pcm[2*i+1];ll+=l*l;rr+=r*r;lr+=l*r;
            }
            if(flip)lr=-lr;
            double u=(1+width*.01)*.5,v=1-u;
            return new StudioPhase(u*u*ll+v*v*rr+2*u*v*lr,v*v*ll+u*u*rr+2*u*v*lr,
                u*v*(ll+rr)+(u*u+v*v)*lr);
        }
        internal int Snap(int at){
            if(at<=0||at>=Frames)return Math.Max(0,Math.Min(at,Frames));
            int best=at;double cost=double.MaxValue;
            for(int i=Math.Max(1,at-240);i<Math.Min(Frames,at+241);i++){
                double l=pcm[2*i],r=pcm[2*i+1],pl=pcm[2*i-2],pr=pcm[2*i-1];
                if((Math.Abs(l)+Math.Abs(pl)>Math.Abs(r)+Math.Abs(pr)?l*pl:r*pr)>0)continue;
                double score=Math.Abs(l)+Math.Abs(r)+Math.Abs(pl)+Math.Abs(pr)+Math.Abs(at-i)/480d;
                if(score<cost){best=i;cost=score;}
            }
            return best;
        }

        static void Scale(float[] samples,double gain,CancellationToken cancel)
        {
            if(gain>=1)return;
            for(int i=0;i<samples.Length;i++){if((i&16383)==0)cancel.ThrowIfCancellationRequested();samples[i]*=(float)gain;}
        }

        internal CallerResult Render(StudioProject plan,CancellationToken cancel,int one=-1)
        {
            cancel.ThrowIfCancellationRequested();
            plan.Validate(Frames);
            if(one< -1||one>=plan.Cuts.Count)throw new InvalidDataException(StudioProject.Invalid);
            int count=one>=0?plan.Cuts[one].WithGap:plan.Total;
            var result=new float[2*count];
            int pos=0;
            double top=0,width=plan.Width*.01;
            for(int index=0;index<plan.Cuts.Count;index++)
            {
                if(one>=0&&one!=index)continue;
                cancel.ThrowIfCancellationRequested();
                var c=plan.Cuts[index];
                int n=c.Frames;
                pos+=48*c.GapMs;
                float[] stretched=null;
                if(Math.Abs(c.Pitch)>=.00001||c.RenderSpeed!=1)
                {
                    var p=Source.Clone();
                    p.Start=(First+c.Start)/48000d;p.End=(First+c.End)/48000d;
                    p.Speed=c.RenderSpeed;p.Pitch=c.Pitch;p.Reverse=c.Reverse;
                    stretched=media.Render(p);
                    if(stretched.Length!=n*2)throw new InvalidDataException(StudioProject.Invalid);
                }
                var src=stretched??pcm;
                double gain=Math.Min(4,Media.Ratio(c.Gain+normalization)),duck=1-Media.Ratio(c.Duck);
                double from=c.From*n/100,to=c.To*n/100,edge=Math.Max(1,Math.Min(960,(to-from)/2));
                double fadeIn=48*c.FadeIn,fadeOut=48*c.FadeOut;
                for(int i=0;i<n;i++,pos++)
                {
                    if((i&8191)==0)cancel.ThrowIfCancellationRequested();
                    int j=stretched!=null?i:c.Reverse?c.End-1-i:c.Start+i;
                    double l=src[2*j],r=src[2*j+1];
                    if(plan.Invert)r=-r;
                    double m=.5*(l+r),s=.5*width*(l-r);
                    double k=gain;
                    if(i<fadeIn)k*=i/fadeIn;
                    if(n-i-1<fadeOut)k*=(n-i-1)/fadeOut;
                    if(duck>0&&i>=from&&i<to)k*=1-duck*Math.Min(1,Math.Min(i-from,to-i)/edge);
                    result[2*pos]=(float)((m+s)*k);result[2*pos+1]=(float)((m-s)*k);
                    top=Math.Max(top,Math.Max(Math.Abs(result[2*pos]),Math.Abs(result[2*pos+1])));
                }
            }
            if(pos!=count||double.IsNaN(top)||double.IsInfinity(top))throw new InvalidDataException("Invalid audio sample.");
            // Preserve the internal balance of the whole edit when protecting its peak.
            if(top>1)Scale(result,.98/top,cancel);
            string title=String.IsNullOrWhiteSpace(plan.Name)?Source.Name:plan.Name.Trim();
            if(one>=0){
                string name=plan.Cuts[one].Name.Trim();
                title=(one+1).ToString("00")+" · "+(name.Length>0?name:title);
            }
            var variant=new Pad{Name=Media.SafeName(title),Board=Source.Board,Color=Source.Color,Duration=count/48000d,
                FadeInMs=0,FadeOutMs=0};
            Media.Analyse(variant,result);
            cancel.ThrowIfCancellationRequested();
            return new CallerResult{Samples=result,Variant=variant};
        }
        internal StudioMatch Compare(StudioProject plan,CancellationToken cancel)
        {
            var a=Render(Original,cancel);var b=Render(plan,cancel);
            bool match=Math.Min(a.Variant.Loudness,b.Variant.Loudness)>-65;
            if(match)
            {
                var louder=a.Variant.Loudness>b.Variant.Loudness?a:b;
                Scale(louder.Samples,Media.Ratio(-Math.Abs(a.Variant.Loudness-b.Variant.Loudness)),cancel);
                Media.Analyse(louder.Variant,louder.Samples);
            }
            return new StudioMatch{Original=a,Edit=b,Matched=match};
        }

        internal static CallerResult Mono(CallerResult source,CancellationToken cancel)
        {
            var mono=new float[source.Samples.Length];
            for(int i=0;i<mono.Length;i+=2)
            {
                if((i&16383)==0)cancel.ThrowIfCancellationRequested();
                mono[i]=mono[i+1]=(source.Samples[i]+source.Samples[i+1])*.5f;
            }
            var variant=source.Variant.Clone();Media.Analyse(variant,mono);
            return new CallerResult{Samples=mono,Variant=variant};
        }
    }
}
