using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    internal sealed class DelaySeries
    {
        internal double[] Events,Values;
        internal int Correlated;
        internal double P50,P95,P99,Worst,Drift;
        internal bool Stable {get{return Math.Abs(Drift)<=2;}}
        internal static DelaySeries New(double[] events,double[] values,int correlated){
            var sorted=values.OrderBy(v=>v).ToArray();
            return new DelaySeries{Events=events,Values=values,Correlated=correlated,
                P50=SpeechProbe.Quantile(sorted,.5),P95=sorted[94],P99=sorted[98],Worst=sorted[99],
                Drift=SpeechProbe.Quantile(values.Skip(90),.5)-SpeechProbe.Quantile(values.Take(10),.5)};
        }
        internal static DelaySeries Subtract(DelaySeries baseline,DelaySeries path){
            if(!baseline.Stable||!path.Stable)throw new InvalidDataException("Timing drift exceeds 2 ms. Use synchronized taps.");
            for(int i=1;i<100;i++)
                if(Math.Abs(path.Events[i]-path.Events[0]-baseline.Events[i]+baseline.Events[0])>2)
                    throw new InvalidDataException("The reference events are misaligned.");
            return New(path.Events,path.Values.Zip(baseline.Values,(x,y)=>x-y).ToArray(),0);
        }
    }

    internal static class DelayProbe
    {
        const int FramesPerMs=48;
        // A nonperiodic train of band-limited noise attacks. Output is used
        // in memory unless a user explicitly chooses to make a local pad.
        internal static float[] Markers(){
            var output=new float[48000*28];var rng=new Random(478827);
            for(int k=0;k<100;k++){
                int start=(95+278*k+rng.Next(-12,13))*FramesPerMs+rng.Next(48);
                double filter=0;
                for(int j=0;j<1800;j++){
                    filter+=.55*(2*rng.NextDouble()-1-filter);
                    double edge=Math.Min(1,Math.Min(j/120d,(1799-j)/300d));
                    output[start+j]=(float)(.070*edge*filter);
                }
            }
            return output;
        }
        static double[] Onsets(float[] samples,CancellationToken cancel){
            if(samples.Length<48000*25||samples.Length>48000*65)
                throw new InvalidDataException("Use an unmodified stereo capture from 25 to 65 seconds.");
            var power=new double[samples.Length/FramesPerMs];
            double peak=0;
            for(int i=0;i<power.Length;i++){
                if((i&2047)==0)cancel.ThrowIfCancellationRequested();
                double e=0;
                for(int k=0;k<FramesPerMs;k++){
                    float x=samples[i*FramesPerMs+k];
                    if(!(Math.Abs(x)<=32))throw new InvalidDataException("Invalid audio.");
                    e+=x*x;
                }
                power[i]=Math.Sqrt(e/FramesPerMs);peak=Math.Max(peak,power[i]);
            }
            if(peak<.0001)throw new InvalidDataException("No timing markers detected.");
            double threshold=peak*.20;int last=-500;
            var result=new List<double>();
            for(int i=1;i<power.Length-2;i++){
                if(power[i]<threshold||power[i+1]<threshold||power[i+2]<threshold)continue;
                if(i-last>130){
                    double fraction=(threshold-power[i-1])/(power[i]-power[i-1]);
                    result.Add(i-1+Wire.Clamp(fraction,0,1));
                }
                last=i;
            }
            if(result.Count!=100)throw new InvalidDataException("Expected 100 distinct markers on each channel.");
            // Validate the reference pattern in Measure. A shifted or unstable
            // response can move the detected landmarks away from that pattern.
            return result.ToArray();
        }
        static bool Refine(float[] reference,float[] path,double start,double estimate,out double delay){
            int position=(int)Math.Round(start*48);int center=(int)Math.Round(estimate*48);
            int left=Math.Max(position,0);
            int right=Math.Min(position+960,reference.Length);
            int best=center;double score=0;
            for(int lag=center-96;lag<=center+96;lag++){
                if(left+lag<0||right+lag>path.Length)continue;
                double aa=0,bb=0,ab=0;
                for(int j=left;j<right;j+=4){
                    double a=reference[j],b=path[j+lag];
                    aa+=a*a;bb+=b*b;ab+=a*b;
                }
                double r=Math.Abs(ab)/Math.Sqrt(Math.Max(1e-18,aa*bb));
                if(r>score){score=r;best=lag;}
            }
            delay=score>=.94?best/48d:estimate;
            return score>=.94;
        }
        internal static DelaySeries Measure(float[] reference,float[] path,CancellationToken cancel){
            if(reference.Length!=path.Length)throw new InvalidDataException("The reference events are misaligned.");
            var source=Onsets(reference,cancel);var response=Onsets(path,cancel);
            var values=new double[100];int correlated=0;
            for(int i=0;i<100;i++){
                cancel.ThrowIfCancellationRequested();
                if(i>0&&(source[i]-source[i-1]<250||source[i]-source[i-1]>306))
                    throw new InvalidDataException("The reference events are misaligned.");
                var rough=response[i]-source[i];
                if(rough< -3||rough>220)throw new InvalidDataException("Check that the reference is on the left and the return is on the right.");
                if(Refine(reference,path,source[i],rough,out values[i]))correlated++;
            }
            return DelaySeries.New(source,values,correlated);
        }
        internal static DelaySeries Stereo(float[] audio,CancellationToken cancel){
            if((audio.Length&1)!=0)throw new InvalidDataException("Invalid audio.");
            var left=new float[audio.Length/2];var right=new float[left.Length];
            for(int i=0;i<left.Length;i++){left[i]=audio[i*2];right[i]=audio[i*2+1];}
            return Measure(left,right,cancel);
        }
        internal static bool Eligible(Pad p){
            return p!=null&&!p.Missing&&!p.Reverse&&p.Speed==1&&p.Pitch==0&&Media.Seconds(p)>=25&&Media.Seconds(p)<=65;
        }
        internal static DelaySeries[] Run(LabControls controls,CancellationToken cancel){
            var source=Markers();var settings=controls.Options();
            var result=new List<DelaySeries>{Measure(source,source,cancel)};
            foreach(int id in new[]{1,3,4,0,controls.Id}){
                var path=(float[])source.Clone();
                CallerRenderer.Voice(path,id,id>=1&&id<=4?new Settings():settings,cancel);
                result.Add(Measure(source,path,cancel));
            }
            return result.ToArray();
        }
    }

    public partial class Controller
    {
        internal Task<DelaySeries> MeasureReturn(Pad pad,CancellationToken cancel){
            if(!DelayProbe.Eligible(pad))throw new InvalidDataException("Use an unmodified stereo capture from 25 to 65 seconds.");
            var copy=pad.Clone();return Task.Run(()=>DelayProbe.Stereo(media.Render(copy),cancel),cancel);
        }
        internal async Task<Pad> MakeTimingPad(){
            var probe=await Task.Run(()=>{
                var mono=DelayProbe.Markers();var stereo=new float[mono.Length*2];
                for(int i=0;i<mono.Length;i++)stereo[2*i]=stereo[2*i+1]=mono[i];
                return new CallerResult{Samples=stereo,Variant=new Pad{Name="Relay · 100 markers",Tags="timing",Board=Board,FadeInMs=0,FadeOutMs=0}};
            });
            return await SaveCaller(probe);
        }
    }
}
