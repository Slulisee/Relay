using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    static class LoudnessTests
    {
        static readonly CancellationToken None=CancellationToken.None;
        const int Hz=48000;
        static void Check(bool good,string message){if(!good)throw new Exception(message);}
        static void Near(string name,double actual,double expected,double tolerance)
        {
            Check(Math.Abs(actual-expected)<=tolerance,name+" measured "+actual+" expected "+expected+" ± "+tolerance);
        }
        static void Throws<T>(Action action)where T:Exception
        {
            try{action();}catch(T){return;}
            throw new Exception("Expected "+typeof(T).Name);
        }
        static void Tone(float[] pcm,int start,int frames,double db,double frequency=1000,double phase=0,
                         double right=1,bool fade=false)
        {
            double gain=Math.Pow(10,db/20);
            for(int i=0;i<frames;i++){
                double envelope=fade?Math.Min(1,Math.Min(i,frames-i-1)/480d):1;
                var sample=(float)(gain*envelope*Math.Sin(2*Math.PI*frequency*i/Hz+phase));
                pcm[2*(i+start)]=sample;pcm[2*(i+start)+1]=(float)(sample*right);
            }
        }
        static float[] Tone(int frames,double db,double hz=1000,double phase=0,double right=1,bool fade=false)
        {
            var pcm=new float[frames*2];
            Tone(pcm,0,frames,db,hz,phase,right,fade);return pcm;
        }
        static LevelReading Read(float[] pcm){return Loudness.Measure(pcm,None);}
        static void Undefined(params double[] fields)
        {
            foreach(double x in fields)Check(double.IsNegativeInfinity(x),"Expected undefined level, got "+x);
        }
        static void Limits()
        {
            foreach(int n in new[]{0,1,19199,19200,143999,144000,145003}){
                var z=Read(new float[2*n]);
                Check(z.Frames==n,"Frame count");
                Undefined(z.Integrated,z.Momentary,z.ShortTerm,z.SamplePeak,z.TruePeak);
            }
            var tiny=Tone(4800,-23);
            var m=Read(tiny);
            Undefined(m.ShortTerm,m.Integrated);
            Near("100 ms in 400",m.Momentary,-23-10*Math.Log10(4),.1);
            var padded=new float[38400];Array.Copy(tiny,padded,tiny.Length);
            Near("zero padding",m.Momentary,Read(padded).Integrated,1e-10);
            LevelReading pre=Read(Tone(19199,-23)),at=Read(Tone(19200,-23));
            Undefined(pre.Integrated,pre.ShortTerm,at.ShortTerm);
            Near("400 ms",at.Integrated,-23,.1);
            LevelReading shortPre=Read(Tone(143999,-23)),shortAt=Read(Tone(144000,-23));
            Undefined(shortPre.ShortTerm);Near("3 s",shortAt.ShortTerm,-23,.1);
            var quiet=Read(Tone(4*Hz,-84));Undefined(quiet.Integrated);
            Near("quiet M",quiet.Momentary,-84,.1);
            var tail=new float[38402];tail[tail.Length-1]=1;
            var late=Read(tail);Undefined(late.Integrated,late.ShortTerm);
            Check(late.Momentary>-70&&late.SamplePeak==0,"Incomplete gate/last frame");
            var unit=Read(new float[]{1,0});Near("single TP",unit.TruePeak,0,1e-8);
            Check(unit.Momentary>-70,"One-frame momentary");
            LevelReading first=Read(new float[]{1,0,1,0,0,0,0,0}),last=Read(new float[]{0,0,0,0,0,1,0,1});
            Near("end peak flush",first.TruePeak,last.TruePeak,1e-9);
            Check(last.TruePeak>1,"End transient should overshoot sample peak");
            Console.WriteLine("PASS empty, silence, -84 LUFS, 1 frame, padded 100 ms, M/S boundaries, incomplete gate and FIR tail");
        }
        static void References()
        {
            var left=Read(Tone(4*Hz,-23,right:0));
            var opposite=Read(Tone(4*Hz,-23,right:-1));
            Near("1 kHz opposite stereo",opposite.Integrated,-23,.1);
            Near("Independent channel sum",opposite.Integrated-left.Integrated,10*Math.Log10(2),1e-9);
            var dual=Read(Tone(4*Hz,-23));
            Near("Polarity",dual.Integrated,opposite.Integrated,1e-10);
            Near("Sample peak",dual.SamplePeak,-23,.00001);
            var tp=Read(Tone(2*Hz,1,12000,Math.PI/4,1,true));
            Near("Intersample sample peak",tp.SamplePeak,1-10*Math.Log10(2),.001);
            Near("Intersample true peak",tp.TruePeak,1,.05);
            var dc=new float[2*Hz*4];for(int i=0;i<dc.Length;i++)dc[i]=.1f;
            Check(Read(dc).Integrated<-38,"DC high pass did not attenuate the steady part");
            // EBU Tech 3341 synthetic offset sweeps. No official audio files used.
            for(int i=0;i<20;i++){
                int gap=i*960;
                var pcm=new float[(gap+19200+Hz)*2];Tone(pcm,gap,19200,-23);
                Near("20 ms offsets "+i,Read(pcm).Momentary,-23,.1);
                gap=i*7200;
                pcm=new float[(gap+4*Hz)*2];Tone(pcm,gap,3*Hz,-23);
                Near("150 ms offsets "+i,Read(pcm).ShortTerm,-23,.1);
            }
            var modulated=new float[20*Hz];
            for(int i=0;i<25;i++){
                Tone(modulated,19200*i,8640,-20);
                Tone(modulated,19200*i+8640,10560,-30);
            }
            Near("alternating M",Read(modulated).Momentary,-23,.1);
            Console.WriteLine("PASS K-weighting, channel independence, 40 shifted M/S windows, alternating levels and +1 dBTP intersample peak");
        }
        static float[] Dynamic()
        {
            var pcm=new float[16*Hz];
            Tone(pcm,0,2*Hz,-53,500);
            Tone(pcm,2*Hz,Hz,-30,3500,0,.2);
            Tone(pcm,3*Hz,3*Hz,-19,800);
            Tone(pcm,6*Hz,2*Hz,-65,250);
            return pcm;
        }
        static float[] SyntheticVowels()
        {
            // Locally generated stepped voiced envelopes, no microphone or media.
            var pcm=new float[12*Hz];
            for(int i=0;i<pcm.Length/2;i++){
                int syllable=i/24000;
                double phase=2*Math.PI*(i%24000)/24000;
                double fundamental=(110+10*(syllable%3))*.5*phase;
                double envelope=(.5-.5*Math.Cos(phase))*(.55+.45*Math.Cos(2*Math.PI*syllable/6));
                double baseTone=.26*Math.Sin(fundamental)+.15*Math.Sin(2*fundamental);
                double top=.1*Math.Sin(7*fundamental)+.064*Math.Sin(14*fundamental);
                pcm[2*i]=(float)((baseTone+top)*envelope);
                pcm[2*i+1]=(float)((baseTone-top*.33)*envelope);
            }
            return pcm;
        }
        static void Peaks()
        {
            // Tech 3341 cases 15–19. Exercise fractional peaks at three frequencies.
            int[] frequencies={12000,12000,8000,6000,12000};
            double[] phases={0,45,60,67.5,45};
            for(int i=0;i<frequencies.Length;i++){
                double db=20*Math.Log10(i==4?1.41:.5);
                double measured=Read(Tone(9600,db,frequencies[i],phases[i]*Math.PI/180,1,true)).TruePeak;
                double delta=measured-(i==4?3:-6);
                Check(delta>=-.4&&delta<=.2,"Tone true peak "+i+" failed "+measured);
            }
            // A synthetic transient in an 8 kHz tone. A single 12 kHz period
            // starts and ends at a zero crossing in the 192 kHz waveform.
            // Use an independent low-pass and four different decimation offsets.
            const int length=4800,half=80;
            var high=new double[length*4+half*2];
            for(int i=0;i<high.Length;i++){
                int t=i-half-length*2;
                double taper=Math.Max(0,Math.Min(1,Math.Min(i-half,high.Length-i-half-1)/1920d));
                high[i]=t>=0&&t<16?Math.Sin(t*Math.PI/8):
                    .5*taper*Math.Sin((t>=16?t-16:t)*Math.PI/12);
            }
            var lowpass=new double[half*2+1];double total=0;
            for(int j=-half;j<=half;j++){
                double theta=Math.PI*j/half;
                total+=lowpass[j+half]=(j==0?.24:Math.Sin(.24*Math.PI*j)/(Math.PI*j))*
                    (.42+.5*Math.Cos(theta)+.08*Math.Cos(2*theta));
            }
            for(int shift=0;shift<4;shift++){
                var test=new float[length*2];
                for(int i=0;i<length;i++){
                    double sum=0;
                    for(int j=0;j<lowpass.Length;j++)sum+=lowpass[j]*high[i*4+shift+j];
                    test[i*2]=test[i*2+1]=(float)(sum/total);
                }
                double result=Read(test).TruePeak;
                Check(result>=-.4&&result<=.2,"Transient phase "+shift+" failed "+result);
            }
            Console.WriteLine("PASS 5 phase/amplitude cases and 4 transient offsets, -0.4/+0.2 dBTP tolerance");
        }
        static void Streaming(float[] sound)
        {
            var expected=Read(sound);
            var meter=new Loudness.Meter();
            var buffer=new float[8216];var rng=new Random(98765);
            int pos=0;
            meter.Append(buffer,6,0,None);
            while(pos<sound.Length){
                int count=Math.Min(sound.Length-pos,2*rng.Next(1,4099));
                Array.Copy(sound,pos,buffer,10,count);
                meter.Append(buffer,10,count,None);pos+=count;
            }
            LevelReading actual=meter.Finish(None);
            Check(actual.Frames==expected.Frames&&actual.SamplePeak==expected.SamplePeak&&
                  actual.TruePeak==expected.TruePeak&&actual.Momentary==expected.Momentary&&
                  actual.ShortTerm==expected.ShortTerm&&actual.Integrated==expected.Integrated,"Chunking changed output");
            Throws<InvalidOperationException>(()=>meter.Append(buffer,0,2,None));
            Throws<InvalidOperationException>(()=>meter.Finish(None));
            Throws<ArgumentNullException>(()=>Read(null));
            Throws<ArgumentOutOfRangeException>(()=>Read(new float[3]));
            Throws<ArgumentOutOfRangeException>(()=>new Loudness.Meter().Append(buffer,3,2,None));
            Throws<ArgumentOutOfRangeException>(()=>new Loudness.Meter().Append(buffer,0,int.MaxValue-1,None));
            Throws<InvalidDataException>(()=>Read(new[]{0f,float.NaN}));
            Throws<InvalidDataException>(()=>Read(new[]{float.PositiveInfinity,0f}));
            Throws<OperationCanceledException>(()=>Loudness.Measure(sound,new CancellationToken(true)));
            Throws<OperationCanceledException>(()=>new Loudness.Meter().Finish(new CancellationToken(true)));
            var constant=new Loudness.Meter();
            var chunk=Tone(Hz,-23);
            var clock=Stopwatch.StartNew();
            for(int i=0;i<60;i++)constant.Append(chunk,0,chunk.Length,None);
            var minute=constant.Finish(None);
            clock.Stop();
            Check(minute.Frames==60*Hz,"Streaming duration");
            Near("stream",minute.Integrated,-23,.1);
            Console.WriteLine("PASS bit-identical random chunks, invalid data, cancellation, 60 s stream in {0:F1} ms ({1:F1}x realtime)",
                clock.Elapsed.TotalMilliseconds,60/clock.Elapsed.TotalSeconds);
        }
        static double Number(Group match){return double.Parse(match.Value,CultureInfo.InvariantCulture);}
        static double Field(string text,string pattern)
        {
            var match=Regex.Match(text,pattern);
            if(!match.Success)throw new InvalidDataException("FFmpeg field missing "+pattern+"\n"+text);
            return Number(match.Groups[1]);
        }
        static void Compare(string ffmpeg,string label,float[] pcm)
        {
            const string flags="-hide_banner -nostats -nostdin -loglevel info -protocol_whitelist pipe -f f32le -ar 48000 -ac 2 -i pipe:0 -af ebur128=peak=sample+true:framelog=info -f null -";
            string text;
            using(var child=Process.Start(new ProcessStartInfo(ffmpeg,flags){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true
            })){
                var report=child.StandardError.ReadToEndAsync();
                var write=Task.Run(()=>{
                    using(var stream=child.StandardInput.BaseStream){
                        byte[] raw=new byte[pcm.Length*4];
                        Buffer.BlockCopy(pcm,0,raw,0,raw.Length);stream.Write(raw,0,raw.Length);
                    }
                });
                if(!child.WaitForExit(15000)){child.Kill();throw new TimeoutException("FFmpeg test timed out");}
                text=report.GetAwaiter().GetResult();
                Check(child.ExitCode==0,text);write.GetAwaiter().GetResult();
            }
            double maxM=double.NegativeInfinity,maxS=double.NegativeInfinity;
            foreach(Match row in Regex.Matches(text,@"M:\s*([-0-9.]+)\s+S:\s*([-0-9.]+)")){
                maxM=Math.Max(maxM,Number(row.Groups[1]));maxS=Math.Max(maxS,Number(row.Groups[2]));
            }
            var i=Field(text,@"Integrated loudness:\s*I:\s*([-0-9.]+)");
            var sp=Field(text,@"Sample peak:\s*Peak:\s*([-0-9.]+)");
            var tp=Field(text,@"True peak:\s*Peak:\s*([-0-9.]+)");
            var r=Read(pcm);
            Console.WriteLine("FFmpeg {0,-14} Relay / ebur128 I {1:F3}/{2:F1}, M {3:F3}/{4:F1}, S {5:F3}/{6:F1}, sample {7:F3}/{8:F1}, TP {9:F3}/{10:F1}",
                label,r.Integrated,i,r.Momentary,maxM,r.ShortTerm,maxS,r.SamplePeak,sp,r.TruePeak,tp);
            Near(label+" I",r.Integrated,i,.11);
            Near(label+" M",r.Momentary,maxM,.11);
            Near(label+" S",r.ShortTerm,maxS,.11);
            Near(label+" sample",r.SamplePeak,sp,.06);
            Near(label+" dBTP",r.TruePeak,tp,.12);
        }
        public static int Main(string[] args)
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            try{
                Limits();References();Peaks();
                var levels=Dynamic();Streaming(levels);
                if(args.Length==1){
                    Compare(args[0],"1 kHz",Tone(4*Hz,-23));
                    Compare(args[0],"50 Hz",Tone(4*Hz,-12,50));
                    Compare(args[0],"4 kHz left",Tone(4*Hz,-19,4000,0,0,true));
                    Compare(args[0],"12 kHz ISP",Tone(4*Hz,1,12000,Math.PI/4,-1,true));
                    Compare(args[0],"relative gate",levels);
                    Compare(args[0],"voiced",SyntheticVowels());
                    Console.WriteLine("PASS external ebur128 reference, 6 signals");
                }else Console.WriteLine("SKIP FFmpeg comparisons. To require the reference run use -RequireFFmpeg.");
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
