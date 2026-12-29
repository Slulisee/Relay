using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    // All inputs are existing library items. This tool never opens a recorder.
    internal sealed class SpeechProbe
    {
        internal double Low,Median,High,Level,FoldDb,Crest,Voiced;
        internal bool StrongerSide;
        internal double[] Periods;
        internal static double Quantile(IEnumerable<double> values,double fraction){
            var a=values.OrderBy(x=>x).ToArray();
            if(a.Length==0)return 0;
            double pos=fraction*(a.Length-1);int i=(int)pos;
            return a[i]+(a[Math.Min(i+1,a.Length-1)]-a[i])*(pos-i);
        }
        internal static double ShiftTo(double from,double target){
            if(!(from>=65&&from<=500&&target>=65&&target<=500))throw new InvalidDataException("Choose a voiced phrase first.");
            return Wire.Clamp(Math.Round(48*Math.Log(target/from,2))*.25,-12,12);
        }
        internal static bool Eligible(Pad p){
            return p!=null&&!p.Missing&&Media.Seconds(p)>=.75&&Media.Seconds(p)<=20&&Media.Seconds(p)*p.Speed<=30;
        }

        // Decimate with a symmetric low pass to 8 kHz, then estimate periodicity
        // in 48 ms frames. Keep one measurement per 20 ms of voiced speech.
        static readonly double[] Fir=LowPass();
        static double[] LowPass(){
            var coeff=new double[37];
            for(int i=0;i<coeff.Length;i++){
                double t=(i-18)*Math.PI*2*2500/48000;
                coeff[i]=(t==0?1:Math.Sin(t)/t)*(.5-.5*Math.Cos(2*Math.PI*i/36));
            }
            double sum=coeff.Sum();return coeff.Select(v=>v/sum).ToArray();
        }
        static double F0(double[] frame,double[] correlations){
            const int span=384;
            for(int lag=15;lag<=124;lag++){
                double xx=0,yy=0,xy=0;
                for(int i=lag;i<span;i++){
                    double l=frame[i-lag],r=frame[i];
                    xx+=l*l;yy+=r*r;xy+=l*r;
                }
                correlations[lag]=xy/Math.Sqrt(Math.Max(1e-18,xx*yy));
            }
            double best=.70;
            for(int lag=16;lag<=123;lag++)
                if(correlations[lag]>best)best=correlations[lag];
            double need=Math.Max(.70,best*.94);
            for(int lag=16;lag<=123;lag++){
                double a=correlations[lag-1],b=correlations[lag],c=correlations[lag+1];
                if(b<need||b<a||b<=c)continue;
                double offset=Wire.Clamp(.5*(a-c)/(a-2*b+c),-.5,.5);
                double hz=8000/(lag+offset);
                if(hz>=65&&hz<=500)return hz;
            }
            return 0;
        }
        internal static SpeechProbe Scan(float[] stereo,CancellationToken cancel){
            if(stereo==null||stereo.Length<2*48000*.4||stereo.Length%2!=0||stereo.Length>20*96000)
                throw new InvalidDataException("Select a speech clip from 0.75 to 20 seconds.");
            cancel.ThrowIfCancellationRequested();
            var result=new SpeechProbe();int count=stereo.Length/2;
            double aa=0,bb=0,ab=0;
            for(int i=0;i<count;i++){
                double a=stereo[2*i],b=stereo[2*i+1];
                if(!(Math.Abs(a)<64&&Math.Abs(b)<64))throw new InvalidDataException("Invalid audio.");
                aa+=a*a;bb+=b*b;ab+=a*b;
            }
            if(Math.Max(aa,bb)<count*1e-10)throw new InvalidDataException("This recording is silent.");
            result.FoldDb=Media.Db(Math.Sqrt(Math.Max(0,.5*(aa+bb+2*ab)/(aa+bb))));
            result.StrongerSide=aa+bb+2*ab<.04*(aa+bb);
            var mono=new double[count];double peak=0,power=0;
            for(int i=0;i<count;i++){
                double v=result.StrongerSide?stereo[2*i+(aa>=bb?0:1)]:(stereo[2*i]+stereo[2*i+1])*.5;
                mono[i]=v;peak=Math.Max(peak,Math.Abs(v));power+=v*v;
            }
            result.Crest=Media.Db(peak/Math.Sqrt(Math.Max(1e-18,power/count)));
            var samples=new double[count/6];
            for(int i=3;i<samples.Length-3;i++){
                double sum=0;
                for(int j=0;j<Fir.Length;j++)sum+=Fir[j]*mono[6*i+j-18];
                samples[i]=sum;
            }
            var pitches=new List<double>();var levels=new List<double>();
            var frame=new double[384];var correlations=new double[125];
            double gate=Math.Max(.0005,Math.Sqrt(power/count)*.065);
            for(int start=0;start+frame.Length<=samples.Length;start+=160){
                cancel.ThrowIfCancellationRequested();
                double mean=0,energy=0;
                for(int j=0;j<frame.Length;j++)mean+=samples[start+j];
                mean/=frame.Length;
                for(int j=0;j<frame.Length;j++){
                    double x=samples[start+j]-mean;frame[j]=x;energy+=x*x;
                }
                double rms=Math.Sqrt(energy/frame.Length);
                double hz=rms<gate?0:F0(frame,correlations);
                pitches.Add(hz);if(hz>0)levels.Add(Media.Db(rms));
            }
            result.Periods=pitches.ToArray();
            result.Voiced=(double)levels.Count/pitches.Count;
            if(levels.Count>=10&&result.Voiced>=.08){
                var voiced=pitches.Where(x=>x>0).ToArray();
                result.Median=Quantile(voiced,.50);result.Low=Quantile(voiced,.10);result.High=Quantile(voiced,.90);
                result.Level=Quantile(levels,.50);
            }
            return result;
        }
        internal double? ErrorCents(SpeechProbe reference,double shift){
            var errors=new List<double>();
            for(int i=0;i<Math.Min(Periods.Length,reference.Periods.Length);i++)
                if(Periods[i]>0&&reference.Periods[i]>0)
                    errors.Add(Math.Abs(1200*Math.Log(Periods[i]/reference.Periods[i],2)-100*shift));
            return errors.Count<10?(double?)null:Quantile(errors,.5);
        }
    }

    internal sealed class ListeningRender
    {
        internal CallerResult[] Audio;
        internal SpeechProbe[] Analysis;
        internal double Span;
        internal int[] Onsets;
        static int Onset(float[] samples){
            double peak=0;
            for(int i=0;i<samples.Length;i+=2)peak=Math.Max(peak,Math.Abs(samples[i]));
            for(int start=0;start+192<=samples.Length;start+=96){
                double sum=0;for(int i=0;i<192;i+=2)sum+=samples[start+i]*samples[start+i];
                if(sum>peak*peak*.0036*96)return start/96;
            }
            return 0;
        }
        internal static ListeningRender Build(Media media,Pad pad,LabControls controls,CancellationToken cancel,OfflineWork work){
            if(!SpeechProbe.Eligible(pad))throw new InvalidDataException("Select a speech clip from 0.75 to 20 seconds.");
            var result=new ListeningRender{Audio=VoiceCompare.Render(media,pad,controls,false,cancel,work),Analysis=new SpeechProbe[3]};
            var audio=result.Audio;
            result.Onsets=audio.Select(x=>Onset(x.Samples)).ToArray();
            int first=result.Onsets.Min();
            // A common window suppresses the initial timing cue. Reject wildly
            // different detected attacks rather than removing part of a word.
            int spread=result.Onsets.Max()-first;
            if(spread>45)throw new InvalidDataException("The onsets differ too much. Try a phrase with a clear start.");
            int frames=audio[0].Samples.Length/2-spread*48;
            double target=-23;
            for(int k=0;k<3;k++){
                cancel.ThrowIfCancellationRequested();
                var r=audio[k];int start=(result.Onsets[k]-first)*48;
                var matched=new float[frames*2];
                for(int i=0;i<frames;i++){
                    float edge=Math.Min(1,Math.Min(i,frames-i-1)/192f);
                    matched[2*i]=matched[2*i+1]=r.Samples[2*(i+start)]*edge;
                }
                r.Samples=matched;
                r.Variant=new Pad{Name="ABX",Duration=frames/48000d,FadeInMs=0,FadeOutMs=0};
                Media.Analyse(r.Variant,matched);
                if(r.Variant.Loudness< -65)throw new InvalidDataException("This recording is too quiet to compare.");
                target=Math.Min(target,r.Variant.Loudness+Math.Min(0,-2-r.Variant.PeakDb));
            }
            for(int k=0;k<3;k++){
                var r=audio[k];
                float gain=(float)Media.Ratio(target-r.Variant.Loudness);
                for(int i=0;i<r.Samples.Length;i++)r.Samples[i]*=gain;
                Media.Analyse(r.Variant,r.Samples);
                result.Analysis[k]=SpeechProbe.Scan(r.Samples,cancel);
            }
            result.Span=audio.Max(r=>r.Variant.Loudness)-audio.Min(r=>r.Variant.Loudness);
            if(!(result.Span<=.30)||audio.Any(r=>!(r.Variant.PeakDb<=-1.99)))throw new InvalidDataException("Unable to match levels. Choose another phrase.");
            return result;
        }
        internal CallerResult BlindSample(int variant,int label){
            if(variant<0||variant>=3||label<0||label>=3)throw new ArgumentOutOfRangeException();
            var item=Audio[variant];
            return new CallerResult{Samples=item.Samples,Variant=new Pad{Name="ABX "+"ABX"[label],Duration=item.Variant.Duration,FadeInMs=0,FadeOutMs=0}};
        }
    }

    public partial class Controller
    {
        internal Task<SpeechProbe> ScanSpeaker(Pad source,CancellationToken cancel){
            if(!SpeechProbe.Eligible(source))throw new InvalidDataException("Select a speech clip from 0.75 to 20 seconds.");
            var copy=source.Clone();
            return Task.Run(()=>SpeechProbe.Scan(media.Render(copy),cancel),cancel);
        }
        internal Task<ListeningRender> ListenRender(Pad source,LabControls controls,CancellationToken cancel){
            var copy=source.Clone();var knobs=controls.Clone();
            return Task.Run(()=>ListeningRender.Build(media,copy,knobs,cancel,Offline),cancel);
        }
        internal bool ListeningReady {get{return !closing&&!connecting&&State.Attached&&!State.Armed&&!State.Recording&&!State.Loopback&&
            State.Playing==0&&RouteKey()==connectedRoute&&!PrivateScene&&!PrivateSetlist;}}
        int listeningToken;
        internal void StopListening(){
            if(listeningToken!=0&&listeningToken==previewToken)StopPreview();
            listeningToken=0;
        }
        internal async Task<bool> HearTest(CallerResult item,CancellationToken cancel){
            if(!ListeningReady)return false;
            cancel.ThrowIfCancellationRequested();
            int run=session;
            var task=PreviewCaller(item);
            int token=listeningToken=previewToken;
            await task;
            // Count only this private preview token. A quick cancellation or a
            // stale status packet must not count as a listening attempt.
            long first=-1;
            for(int i=0;i<80;i++){
                if(cancel.IsCancellationRequested||!ListeningReady||run!=session||previewToken!=token||token==0)break;
                Instance entry;
                if(entries.TryGetValue(token,out entry)&&entry.Preview&&entry.Started&&State.Preview){
                    long now=time.ElapsedMilliseconds;
                    if(first<0)first=now;
                    if(now-first>=300)return true;
                }
                await Task.Delay(20);
            }
            if(listeningToken==token)StopListening();
            return false;
        }
    }
}
