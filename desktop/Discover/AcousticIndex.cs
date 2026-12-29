using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

namespace Relay
{
    internal sealed class AcousticMatch
    {
        public Pad Pad;
        public double Similarity;
    }
    internal sealed class AcousticResults
    {
        public int Scanned,Skipped,Reused;
        public AcousticMatch[] Matches;
    }

    // One session-only index per library. Each entry describes a source trim.
    // Analysis is opt-in. The playback engine and the normal text index do no work here.
    internal sealed class AcousticIndex
    {
        const int N=1024,Frames=32,Bands=40;
        sealed class Signature
        {
            public double Seconds;
            public float[] Spectrum=new float[Bands],Time=new float[Frames],Sections=new float[Bands*4];
        }
        readonly Dictionary<string,Signature> cache=new Dictionary<string,Signature>();
        readonly SemaphoreSlim sync=new SemaphoreSlim(1);
        readonly int[] shuffle=new int[N],low=new int[N/2];
        readonly double[] real=new double[N],imag=new double[N],hann=new double[N],power=new double[Bands],
            cosine=new double[N/2],sine=new double[N/2],fraction=new double[N/2];
        readonly byte[] raw=new byte[N*8];
        readonly float[] pcm=new float[N*2];

        public AcousticIndex(){
            for(int i=0;i<N;i++){
                int v=i,r=0;
                for(int j=1;j<N;j*=2){r=2*r+(v&1);v>>=1;}
                shuffle[i]=r;
                double a=2*Math.PI*i/N;
                hann[i]=.5-.5*Math.Cos(a);
                if(i<N/2){
                    cosine[i]=Math.Cos(a);sine[i]=-Math.Sin(a);
                    double hz=48000d*i/N;
                    double pos=Math.Log(1+hz/430)/Math.Log(1+24000/430d)*(Bands-1);
                    low[i]=(int)pos;fraction[i]=pos-low[i];
                }
            }
        }
        void Transform(){
            for(int size=2;size<=N;size*=2){
                int half=size/2,step=N/size;
                for(int k=0;k<N;k+=size)for(int j=0;j<half;j++){
                    int a=k+j,b=a+half,w=step*j;
                    double x=real[b]*cosine[w]-imag[b]*sine[w],y=real[b]*sine[w]+imag[b]*cosine[w];
                    real[b]=real[a]-x;imag[b]=imag[a]-y;
                    real[a]+=x;imag[a]+=y;
                }
            }
        }
        static void Normalize(float[] v){
            double energy=0;
            foreach(float x in v)energy+=x*x;
            if(energy<=1e-14)return;
            float k=(float)(1/Math.Sqrt(energy));
            for(int i=0;i<v.Length;i++)v[i]*=k;
        }
        static double Dot(float[] a,float[] b){
            double sum=0;for(int i=0;i<a.Length;i++)sum+=a[i]*b[i];
            return Math.Min(1,sum);
        }
        static double Score(Signature a,Signature b){
            double duration=Math.Min(a.Seconds,b.Seconds)/Math.Max(a.Seconds,b.Seconds);
            return .61*Dot(a.Spectrum,b.Spectrum)+.22*Dot(a.Sections,b.Sections)+
                .12*Dot(a.Time,b.Time)+.05*duration;
        }
        Signature Scan(Media media,Pad pad,AcousticResults result,CancellationToken cancel,OfflineWork work){
            if(pad.Missing)return null;
            long start=(long)Math.Round(pad.Start*48000);
            long stop=(long)Math.Round((pad.End>0?pad.End:pad.Duration)*48000);
            long frames=stop-start;
            if(start<0||stop>Media.MaxAsset/8||frames<16)return null;
            string key=pad.Hash+"/"+start+"/"+stop;
            Signature cached;
            if(cache.TryGetValue(key,out cached)){result.Reused++;return cached;}
            var signature=new Signature{Seconds=frames/48000d};
            int size=(int)Math.Min(frames,N);
            long previous=-1;
            double level=0,peak=0;
            using(var f=new FileStream(media.Content(pad.Hash),FileMode.Open,FileAccess.Read,FileShare.Read,4096,FileOptions.RandomAccess)){
                if(f.Length<stop*8||f.Length%8!=0)return null;
                for(int w=0;w<Frames;w++){
                    work.Checkpoint(cancel);
                    long offset=start+(frames-size)*w/(Frames-1);
                    if(offset!=previous){
                        previous=offset;
                        f.Position=offset*8;
                        for(int done=0;done<8*size;){
                            int n=f.Read(raw,done,8*size-done);
                            if(n==0)throw new EndOfStreamException();
                            done+=n;
                        }
                        Buffer.BlockCopy(raw,0,pcm,0,size*8);
                        double l=0,r=0,m=0;
                        for(int i=0;i<size;i++){
                            double a=pcm[2*i],b=pcm[2*i+1];
                            if(!(Math.Abs(a)<64&&Math.Abs(b)<64))return null;
                            l+=a*a;r+=b*b;m+=(a+b)*(a+b)*.25;
                        }
                        level=Math.Sqrt((l+r)/(size*2));peak=Math.Max(level,peak);
                        int best=l>=r?0:1;
                        Array.Clear(real,0,N);Array.Clear(imag,0,N);
                        for(int i=0;i<size;i++){
                            int j=(N-size)/2+i;
                            double x=m<.015*(l+r)?pcm[i*2+best]:(pcm[2*i]+pcm[2*i+1])*.5;
                            real[shuffle[j]]=x*hann[j];
                        }
                        Transform();
                        Array.Clear(power,0,Bands);
                        for(int k=1;k<N/2;k++){
                            double p=real[k]*real[k]+imag[k]*imag[k];
                            power[low[k]]+=p*(1-fraction[k]);
                            power[low[k]+1]+=p*fraction[k];
                        }
                    }
                    signature.Time[w]=(float)Math.Sqrt(level);
                    for(int i=0;i<Bands;i++){
                        float v=(float)Math.Sqrt(power[i]);
                        signature.Spectrum[i]+=v;
                        signature.Sections[(w/(Frames/4))*Bands+i]+=v;
                    }
                }
            }
            if(peak<1e-5)return null;
            Normalize(signature.Spectrum);Normalize(signature.Time);Normalize(signature.Sections);
            if(cache.Count>=4096)cache.Clear();
            cache.Add(key,signature);
            return signature;
        }
        internal AcousticResults Find(Media media,Pad seed,Pad[] pads,IProgress<int> progress,CancellationToken cancel,OfflineWork work){
            work.Checkpoint(cancel);
            sync.Wait(cancel);
            try{
                var result=new AcousticResults();
                var reference=Scan(media,seed,result,cancel,work);
                if(reference==null)throw new InvalidDataException("Choose a clip with audible samples to find similar sounds.");
                var matches=new List<AcousticMatch>();
                foreach(var p in pads){
                    work.Checkpoint(cancel);
                    if(p.Id==seed.Id)continue;
                    result.Scanned++;
                    if(result.Scanned%16==0)progress?.Report(result.Scanned);
                    Signature candidate=null;
                    try{candidate=Scan(media,p,result,cancel,work);}
                    catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}
                    if(candidate==null){result.Skipped++;continue;}
                    matches.Add(new AcousticMatch{Pad=p,Similarity=Score(reference,candidate)});
                }
                result.Matches=matches.OrderByDescending(x=>x.Similarity).ThenBy(x=>x.Pad.Name).Take(12).ToArray();
                return result;
            }finally{sync.Release();}
        }
    }
}
