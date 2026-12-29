using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    internal sealed class ClipRegion
    {
        public int Start,End;
        public string Name;
        public bool Selected=true;
        public ClipRegion(int start,int end,string name){Start=start;End=end;Name=name;}
    }

    internal sealed class ClipAnalysis
    {
        internal static readonly string[] Renders={"Stereo width","Center · mono","Sides · mono","Left · mono","Right · mono","Invert right"};
        internal static readonly string[] Detectors={"Phrases · silence gaps","Hits · transients"};
        internal const int Limit=64;
        const int Hop=240;
        readonly float[] pcm;
        readonly double[] rms,peak,edge;
        internal readonly Pad Source,View;
        internal double Correlation,MonoDb,PeakDb,LeftDb,RightDb;
        internal string[] Suggestions;
        internal int Frames {get{return pcm.Length/2;}}
        internal ClipRegion Whole(int mode,int width){
            return new ClipRegion(0,Frames,mode==0?"Width "+width+"%":Renders[mode]);
        }
        internal ClipAnalysis(Media media,Pad source,CancellationToken cancel){
            cancel.ThrowIfCancellationRequested();
            if(source.Missing)throw new IOException("Relink this sound first.");
            Source=source.Clone();
            pcm=media.Render(Source);
            int windows=(Frames+Hop-1)/Hop;
            rms=new double[windows];peak=new double[windows];edge=new double[windows];
            double ll=0,rr=0,lr=0,oldL=0,oldR=0,high=0,top=0;
            for(int w=0;w<windows;w++){
                cancel.ThrowIfCancellationRequested();
                int start=w*Hop,end=Math.Min(start+Hop,Frames);
                double energy=0,delta=0;
                for(int i=start;i<end;i++){
                    double a=pcm[i*2],b=pcm[i*2+1];
                    if(!(Math.Abs(a)<=32&&Math.Abs(b)<=32))throw new InvalidDataException("Invalid audio sample.");
                    ll+=a*a;rr+=b*b;lr+=a*b;
                    energy+=a*a+b*b;
                    delta+=(a-oldL)*(a-oldL)+(b-oldR)*(b-oldR);oldL=a;oldR=b;
                    peak[w]=Math.Max(peak[w],Math.Max(Math.Abs(a),Math.Abs(b)));
                }
                high+=delta;
                top=Math.Max(top,peak[w]);
                rms[w]=Math.Sqrt(energy/((end-start)*2));
                edge[w]=Math.Sqrt(delta/((end-start)*2))+.20*rms[w];
            }
            double both=ll+rr;
            LeftDb=Media.Db(Math.Sqrt(ll/Frames));RightDb=Media.Db(Math.Sqrt(rr/Frames));
            PeakDb=Media.Db(top);
            View=new Pad{Duration=Frames/48000d,Color=Source.Color,Peaks=new float[Math.Min(320,windows)]};
            for(int i=0;i<windows;i++){
                int j=i*View.Peaks.Length/windows;
                View.Peaks[j]=Math.Max(View.Peaks[j],(float)(peak[i]/Math.Max(1e-8,top)));
            }
            Correlation=ll*rr<1e-20?0:Wire.Clamp(lr/Math.Sqrt(ll*rr),-1,1);
            MonoDb=both<1e-12?0:Media.Db(Math.Sqrt(Math.Max(0,(both+2*lr)/(2*both))));
            var tags=new List<string>();
            if(top<1e-5)tags.Add("silent");
            else{
                tags.Add(Frames<48000?"short":Frames>=480000?"long":"clip");
                tags.Add(Math.Abs(LeftDb-RightDb)>20?"one-sided":MonoDb< -8?"phase-risk":
                    Correlation>.995&&Math.Abs(LeftDb-RightDb)<.5?"mono":Correlation<.45?"wide":"stereo");
                tags.Add(high/both>.22?"bright":high/both<.025?"dark":"balanced");
                if(top>Math.Sqrt(both/(2*Frames))*6)tags.Add("punchy");
                if(top>=.9999)tags.Add("peak-risk");
                if(Regions(0,-45,220,8).Count>1)tags.Add("pauses");
                if(Regions(1,-45,100,8).Count>2)tags.Add("multi-hit");
            }
            Suggestions=tags.ToArray();
        }
        internal List<ClipRegion> Regions(int detector,double thresholdDb,int gapMs,double riseDb){
            if(detector<0||detector>1||!(thresholdDb>=-80&&thresholdDb<=-6)||gapMs<40||gapMs>2000||
               !(riseDb>=3&&riseDb<=30))throw new ArgumentOutOfRangeException("Slice detector");
            var regions=new List<ClipRegion>();
            double floor=Media.Ratio(thresholdDb),rise=Media.Ratio(riseDb),slow=0;
            int first=-1,last=-1,previous=-1;
            Action<int> finish=end=>{
                if(first<0)return;
                int start=Math.Max(0,(first-1)*Hop);
                end=Math.Min(Frames,end);
                if(end>start)regions.Add(new ClipRegion(start,end,(detector==0?"Phrase ":"Hit ")+(regions.Count+1).ToString("00")));
            };
            for(int w=0;w<rms.Length;w++){
                bool audible=rms[w]>=floor||peak[w]>=floor*4;
                if(audible){
                    if(first<0)first=previous=w;
                    else if(detector==0&&(w-last-1)*5>=gapMs){
                        finish((last+5)*Hop);first=w;
                    }else if(detector==1&&(w-previous)*5>=gapMs&&edge[w]>rise*Math.Max(slow,.18*floor)&&
                        edge[w]>edge[w-1]*1.45){
                        finish((w-1)*Hop);first=previous=w;
                    }
                    last=w;
                }
                // Compare rapid changes with the preceding local energy envelope.
                slow+=(edge[w]-slow)*(edge[w]>slow?.25:.07);
            }
            if(last>=0)finish((last+5)*Hop);
            return regions;
        }

        // Derive a new, independent pad. Keep the two channels at a common gain.
        // A side-only result is dual mono so it survives a mono voice call.
        internal CallerResult Render(ClipRegion region,int mode,int width,bool level,CancellationToken cancel){
            cancel.ThrowIfCancellationRequested();
            if(region.Start<0||region.End>Frames||region.End<=region.Start||mode<0||mode>=Renders.Length||width<0||width>200)
                throw new ArgumentOutOfRangeException("Audio region");
            int n=region.End-region.Start;
            var samples=new float[n*2];
            double gain=Media.Gain(Source),scale=width/100d,peakOut=0;
            int fade=Math.Min(n/4,192);
            for(int i=0;i<n;i++){
                if((i&4095)==0)cancel.ThrowIfCancellationRequested();
                int j=region.Start+i;
                double left=pcm[2*j],right=pcm[2*j+1],m=.5*(left+right),s=.5*(left-right);
                switch(mode){
                case 0:left=m+scale*s;right=m-scale*s;break;
                case 1:left=right=m;break;
                case 2:left=right=s;break;
                case 3:right=left;break;
                case 4:left=right;break;
                case 5:right=-right;break;
                }
                double k=gain;
                if(Source.FadeInMs>0)k*=Math.Min(1,j/(48*Source.FadeInMs));
                if(Source.FadeOutMs>0)k*=Math.Min(1,(Frames-1-j)/(48*Source.FadeOutMs));
                if(region.Start>0&&i<fade)k*=(double)i/fade;
                if(region.End<Frames&&n-1-i<fade)k*=(double)(n-1-i)/fade;
                samples[2*i]=(float)(left*k);samples[2*i+1]=(float)(right*k);
                peakOut=Math.Max(peakOut,Math.Max(Math.Abs(left*k),Math.Abs(right*k)));
            }
            string suffix=" · "+region.Name;
            string name=Source.Name??"Sound";
            var pad=new Pad{Name=Media.SafeName(name.Substring(0,Math.Min(128-suffix.Length,name.Length))+suffix),
                Board=Source.Board,Color=Source.Color,Duration=n/48000d,FadeInMs=0,FadeOutMs=0};
            double reduction=peakOut>1?.94/peakOut:1;
            if(reduction<1)for(int i=0;i<samples.Length;i++)samples[i]*=(float)reduction;
            Media.Analyse(pad,samples);
            if(level&&pad.Loudness> -65){
                pad.Normalize=true;
                float k=(float)Media.Gain(pad);
                pad.Normalize=false;
                for(int i=0;i<samples.Length;i++)samples[i]*=k;
                Media.Analyse(pad,samples);
            }
            cancel.ThrowIfCancellationRequested();
            return new CallerResult{Samples=samples,Variant=pad};
        }
    }

    public partial class Controller
    {
        internal Task<ClipAnalysis> AnalyseEdits(Pad source,CancellationToken cancel){
            var draft=source.Clone();
            return Task.Run(()=>{Offline.Checkpoint(cancel);return new ClipAnalysis(media,draft,cancel);},cancel);
        }
        internal bool AcceptSuggestedTags(Pad source,string tags){
            var current=Pads.FirstOrDefault(x=>x.Id==source.Id);
            if(current==null||current.Hash!=source.Hash||current.Tags!=source.Tags||tags.Length>1024)return false;
            var draft=current.Clone();draft.Tags=tags.Trim();
            Save(draft);
            return Pads.Any(x=>x.Id==source.Id&&x.Tags==draft.Tags);
        }
        internal async Task<List<Pad>> SaveEdits(ClipAnalysis audio,ClipRegion[] cuts,int mode,int width,bool level,CancellationToken cancel){
            if(cuts.Length<1||cuts.Length>ClipAnalysis.Limit)throw new InvalidDataException("Select between one and 64 regions.");
            var saved=await Task.Run(()=>{
                var list=new List<Pad>();
                foreach(var region in cuts){
                    Offline.Checkpoint(cancel);
                    var item=audio.Render(region,mode,width,level,cancel);
                    var p=media.Store(item.Samples,item.Variant.Name,item.Variant.Board,"");
                    p.Color=item.Variant.Color;p.FadeInMs=p.FadeOutMs=0;
                    Sanitize(p);list.Add(p);
                }
                return list;
            },cancel);
            cancel.ThrowIfCancellationRequested();
            if(closing)return new List<Pad>();
            var current=Pads.FirstOrDefault(x=>x.Id==audio.Source.Id&&x.Hash==audio.Source.Hash);
            if(current==null)throw new InvalidOperationException("The source changed. Reopen Discover before saving.");
            Append(saved,current.Board);
            if(saved.Any(p=>!Pads.Contains(p)))throw new IOException("Could not save edited pads.");
            return saved;
        }
    }
}
