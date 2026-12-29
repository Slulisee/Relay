using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Relay
{
    // LUFS for the gated integrated value and ungated M/S maxima.
    // TruePeak is dBTP, SamplePeak is dBFS. Never use an undefined reading as a gain.
    internal sealed class LevelReading
    {
        public long Frames;
        public double Integrated=double.NegativeInfinity;
        public double Momentary=double.NegativeInfinity;
        public double ShortTerm=double.NegativeInfinity;
        public double TruePeak=double.NegativeInfinity;
        public double SamplePeak=double.NegativeInfinity;
    }

    // One pass over 48 kHz interleaved stereo. Run on a worker, never in the callback.
    internal static class Loudness
    {
        public static LevelReading Measure(float[] samples,CancellationToken token)
        {
            if(samples==null)throw new ArgumentNullException(nameof(samples));
            token.ThrowIfCancellationRequested();
            var meter=new Meter();
            meter.Append(samples,0,samples.Length,token);
            return meter.Finish(token);
        }

        // BS.1770-5 Annex 1, Tables 1 and 2. Two independent transposed direct
        // form II sections retain state across chunk boundaries, one pair per channel.
        struct KFilter
        {
            double s1,s2,r1,r2;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public double Weight(double x)
            {
                double head=1.53512485958697*x+s1;
                s1=-2.69169618940638*x+1.69065929318241*head+s2;
                s2=1.19839281085285*x-.73248077421585*head;
                double y=head+r1;
                r1=-2*head+1.99004745483398*y+r2;
                r2=head-.99007225036621*y;
                return y;
            }
        }

        // Annex 2 permits a floating-point 4x interpolator. Use a normalized
        // 32-sample Kaiser-windowed sinc at quarter, half and three-quarter
        // samples. The original samples supply phase zero exactly.
        static class Interpolation
        {
            internal static readonly double[] Quarter=Kernel(.25),Half=Kernel(.5);
            internal static readonly double Bound=Math.Max(Norm(Quarter),Norm(Half));
            static double I0(double x)
            {
                double term=1,sum=1;
                for(int n=1;n<40;n++){
                    term*=x*x/(4*n*n);sum+=term;
                    if(term<1e-18*sum)break;
                }
                return sum;
            }
            static double[] Kernel(double shift)
            {
                var h=new double[32];
                double sum=0;
                for(int i=0;i<h.Length;i++){
                    double t=i-15-shift,angle=Math.PI*t;
                    sum+=h[i]=Math.Sin(angle)/angle*I0(9*Math.Sqrt(1-t*t/256));
                }
                for(int i=0;i<h.Length;i++)h[i]/=sum;
                return h;
            }
            static double Norm(double[] h)
            {
                double sum=0;
                foreach(double v in h)sum+=Math.Abs(v);
                return sum;
            }
        }

        public sealed class Meter
        {
            const int Ms=48,M=400,S=3000;
            // Store 1 ms K-weighted energies, no PCM apart from the FIR history.
            readonly double[] windows=new double[S],left=new double[64],right=new double[64];
            readonly List<double> blocks=new List<double>();
            static readonly double Gate=M*Ms*Math.Pow(10,(-70+.691)/10);
            KFilter l,r;
            long frames,elapsed;
            int cursor,partial,position;
            double energy,mSum,sSum,maxM,maxS,absoluteSum;
            double samplePeak,truePeak,prevL,prevR,groupL,groupR;
            bool closed;

            static double Lufs(double power){return power>0?-.691+10*Math.Log10(power):double.NegativeInfinity;}
            static double PeakDb(double value){return value>0?20*Math.Log10(value):double.NegativeInfinity;}

            void Tick(bool gate)
            {
                int oldM=cursor-M;
                if(oldM<0)oldM+=S;
                mSum+=energy-windows[oldM];
                sSum+=energy-windows[cursor];
                windows[cursor]=energy;
                if(++cursor==S)cursor=0;
                ++elapsed;
                if(elapsed>=M){
                    if(mSum>maxM)maxM=mSum;
                    // Complete 400 ms blocks with 75% overlap. Store only blocks
                    // above the absolute gate for the later relative threshold.
                    if(gate&&elapsed%100==0&&mSum>Gate){
                        blocks.Add(mSum);absoluteSum+=mSum;
                    }
                }
                if(elapsed>=S&&sSum>maxS)maxS=sSum;
                if(energy<1e-90){l=default(KFilter);r=default(KFilter);}
                partial=0;energy=0;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            void Weight(double a,double b)
            {
                double x=l.Weight(a),y=r.Weight(b);
                energy+=x*x+y*y;
                if(++partial==Ms)Tick(true);
            }

            void Oversample(double[] channel,int start)
            {
                // Mirror symmetry gives phase 3 from phase 1 and halves phase 2.
                double q=0,h=0,t=0;
                var quarter=Interpolation.Quarter;
                var half=Interpolation.Half;
                for(int i=0;i<16;i++){
                    double a=channel[start+i],b=channel[start+31-i];
                    double k=quarter[i],mirror=quarter[31-i];
                    q+=k*a+mirror*b;
                    h+=half[i]*(a+b);
                    t+=k*b+mirror*a;
                }
                q=Math.Abs(q);h=Math.Abs(h);t=Math.Abs(t);
                if(q>truePeak)truePeak=q;
                if(h>truePeak)truePeak=h;
                if(t>truePeak)truePeak=t;
            }

            void Peaks(double a,double b)
            {
                left[position]=left[position+32]=a;
                right[position]=right[position+32]=b;
                double x=Math.Abs(a),y=Math.Abs(b);
                if(x>groupL)groupL=x;
                if(y>groupR)groupR=y;
                if(x>samplePeak)samplePeak=x;
                if(y>samplePeak)samplePeak=y;
                if(samplePeak>truePeak)truePeak=samplePeak;
                // Two adjacent 32-frame groups bound every input in the active
                // kernel. Skip a channel only if the FIR cannot set a new peak.
                double k=Interpolation.Bound;
                if(prevL*k>truePeak||groupL*k>truePeak)Oversample(left,position+1);
                if(prevR*k>truePeak||groupR*k>truePeak)Oversample(right,position+1);
                if(++position==32){
                    position=0;prevL=groupL;prevR=groupR;groupL=groupR=0;
                }
            }

            // Offset and count are in interleaved floats. Use one meter per
            // clip. Discard the meter on cancellation or malformed audio.
            public void Append(float[] samples,int offset,int count,CancellationToken token)
            {
                if(closed)throw new InvalidOperationException("The level measurement has ended.");
                if(samples==null)throw new ArgumentNullException(nameof(samples));
                if(offset<0||count<0||offset>samples.Length-count||((offset|count)&1)!=0)
                    throw new ArgumentOutOfRangeException(nameof(count),"Expected complete stereo frames.");
                token.ThrowIfCancellationRequested();
                int end=offset+count;
                for(int i=offset;i<end;i+=2){
                    if((i&2047)==0)token.ThrowIfCancellationRequested();
                    double a=samples[i],b=samples[i+1];
                    if(!(Math.Abs(a)<=float.MaxValue&&Math.Abs(b)<=float.MaxValue))
                        throw new InvalidDataException("Invalid audio sample.");
                    Weight(a,b);
                    Peaks(a,b);
                }
                frames+=count/2;
            }

            public LevelReading Finish(CancellationToken token)
            {
                if(closed)throw new InvalidOperationException("The level measurement has ended.");
                closed=true;
                token.ThrowIfCancellationRequested();
                if(frames==0)return new LevelReading();
                // Right-pad tiny clips only for M. Never add a padded block to I.
                if(frames<M*Ms){
                    for(long i=frames;i<M*Ms;i++){
                        double x=l.Weight(0),y=r.Weight(0);
                        energy+=x*x+y*y;
                        if(++partial==Ms)Tick(false);
                    }
                }else if(partial!=0)Tick(false); // Include a final event off the 1 ms grid.
                // Flush the interpolation tail even when the last input is a peak.
                for(int i=0;i<31;i++)Peaks(0,0);
                Array.Clear(left,0,left.Length);Array.Clear(right,0,right.Length);
                double gated=0;
                int n=0;
                if(blocks.Count!=0){
                    double threshold=absoluteSum/blocks.Count*.1;
                    for(int i=0;i<blocks.Count;i++){
                        if((i&4095)==0)token.ThrowIfCancellationRequested();
                        if(blocks[i]>threshold){gated+=blocks[i];n++;}
                    }
                }
                token.ThrowIfCancellationRequested();
                return new LevelReading{
                    Frames=frames,Integrated=n==0?double.NegativeInfinity:Lufs(gated/n/(M*Ms)),
                    Momentary=Lufs(maxM/(M*Ms)),ShortTerm=frames<S*Ms?double.NegativeInfinity:Lufs(maxS/(S*Ms)),
                    SamplePeak=PeakDb(samplePeak),TruePeak=PeakDb(truePeak)
                };
            }
        }
    }
}
