using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;

namespace Relay
{
    internal enum ReviewTap { Mix, Receiver, Both }
    internal sealed class ReviewTake
    {
        public CallerResult Mix,Receiver;
        public void Clear(){
            foreach(var item in new[]{Mix,Receiver})
                if(item!=null)Array.Clear(item.Samples,0,item.Samples.Length);
            Mix=Receiver=null;
        }
        // Both workers emit a fixed 44-byte little-endian PCM header. Do not
        // accept arbitrary files, extra chunks, multiple streams or partial reads.
        internal static CallerResult Read(byte[] data,string label,int rate,int frames){
            if(data==null||data.Length<48||data.Length>3840044)throw new InvalidDataException("Invalid check audio.");
            Func<int,int> n=i=>BitConverter.ToInt32(data,i);
            if(n(0)!=0x46464952||n(4)!=data.Length-8||n(8)!=0x45564157||n(12)!=0x20746d66||
               n(16)!=16||n(20)!=0x00020001||n(24)!=rate||n(28)!=rate*4||n(32)!=0x00100004||
               n(36)!=0x61746164||n(40)!=data.Length-44||frames<1||frames>rate*10||
               data.Length!=44+frames*4||(rate!=44100&&rate!=48000&&rate!=96000))
                throw new InvalidDataException("Invalid check audio.");
            var samples=new float[frames*2];
            for(int i=0;i<samples.Length;i++)samples[i]=BitConverter.ToInt16(data,44+2*i)/32768f;
            if(rate!=48000)samples=ConvertRate(samples,rate);
            return Analyse(samples,label);
        }
        // A short, windowed sinc bank runs on the review worker only. At
        // 96 kHz low-pass before decimating so ultrasound cannot fold into speech.
        internal static float[] ConvertRate(float[] input,int rate){
            const int radius=24;
            int frames=input.Length/2,steps=rate==96000?1:160;
            double cutoff=rate==96000?.46:.96;
            var taps=new double[steps][];
            for(int p=0;p<steps;p++){
                var row=taps[p]=new double[2*radius];
                double sum=0;
                for(int j=0;j<row.Length;j++){
                    double x=j-radius+1-(double)p/steps;
                    double a=Math.PI*x;
                    double sinc=x==0?cutoff:Math.Sin(cutoff*a)/a;
                    sum+=row[j]=sinc*(.42+.5*Math.Cos(a/radius)+.08*Math.Cos(2*a/radius));
                }
                for(int j=0;j<row.Length;j++)row[j]/=sum;
            }
            var output=new float[2*(int)Math.Round((long)frames*48000.0/rate)];
            for(int k=0;k<output.Length/2;k++){
                long at=(long)k*rate;
                int start=(int)(at/48000)-radius+1;
                var row=taps[(at%48000)*steps/48000];
                double left=0,right=0;
                for(int j=Math.Max(0,-start);j<row.Length&&start+j<frames;j++){
                    int u=2*(start+j);
                    left+=input[u]*row[j];right+=input[u+1]*row[j];
                }
                output[2*k]=(float)Wire.Clamp(left,-1,1);
                output[2*k+1]=(float)Wire.Clamp(right,-1,1);
            }
            return output;
        }
        internal static CallerResult Analyse(float[] pcm,string name){
            double sum=0,center=0;
            for(int i=0;i<pcm.Length;i+=2){
                double l=pcm[i],r=pcm[i+1];
                sum+=l*l+r*r;center+=(l+r)*(l+r)*.5;
            }
            var pad=new Pad{Name=name,Duration=pcm.Length/96000d,FadeInMs=0,FadeOutMs=0,Color=Media.Palette[1]};
            Media.Analyse(pad,pcm);
            return new CallerResult{Samples=pcm,Variant=pad,FoldLoss=sum<1e-12?0:Media.Db(Math.Sqrt(center/sum))};
        }
    }

    internal static class CheckReceiver
    {
        static Exception Failure(string code){
            if(code=="busy"||code=="latebusy")return new IOException("Another app is using B1. Wait until it is idle.");
            if(code=="missing"||code=="ambiguous")return new IOException("Choose one active Voicemeeter Out B1 device in Windows.");
            if(code=="gap"||code=="changed")return new IOException("The receiver lost audio. This take was discarded.");
            if(code=="cancelled")return new OperationCanceledException();
            return new IOException("B1 capture unavailable. Check the recording device and microphone access.");
        }
        internal static Task<CallerResult> Capture(int seconds,bool simulated,TaskCompletionSource<bool> ready,CancellationToken cancel){
            return Task.Run(()=>{
                try{
                    cancel.ThrowIfCancellationRequested();
                    string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayReceiver.exe");
                    string args=simulated?"--fixture "+seconds+" ok":"--capture "+seconds;
                    var info=new ProcessStartInfo(exe,args){
                        WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,
                        RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
                    };
                    using(var child=Process.Start(info))
                    using(var registration=cancel.Register(()=>{
                        // Never block a UI cancellation on a receiver or a full pipe.
                        try{if(!child.HasExited)child.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                    })){
                        Task<byte[]> packet=null;
                        try{
                            packet=Task.Run(()=>{
                                using(var bytes=new MemoryStream()){
                                    var block=new byte[32768];int n;
                                    while((n=child.StandardOutput.BaseStream.Read(block,0,block.Length))>0){
                                        if(n+bytes.Length>1920044)throw new InvalidDataException("Invalid check audio.");
                                        bytes.Write(block,0,n);
                                    }
                                    return bytes.ToArray();
                                }
                            });
                            string line=child.StandardError.ReadLine();
                            if(line=="READY")ready.TrySetResult(true);
                            else throw Failure(Code(line));
                            string end=child.StandardError.ReadLine();
                            child.WaitForExit();cancel.ThrowIfCancellationRequested();
                            if(end!="DONE"||child.ExitCode!=0)throw Failure(Code(end));
                            var wav=packet.GetAwaiter().GetResult();
                            try{return ReviewTake.Read(wav,"B1 receiver",48000,(wav.Length-44)/4);}
                            finally{Array.Clear(wav,0,wav.Length);}
                        }finally{
                            try{if(!child.HasExited){child.Kill();child.WaitForExit(1500);}}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                            if(packet!=null)packet.ContinueWith(t=>{
                                if(t.IsFaulted){var ignored=t.Exception;}
                                else if(t.Status==TaskStatus.RanToCompletion)Array.Clear(t.Result,0,t.Result.Length);
                            },CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
                        }
                    }
                }catch(Exception e){
                    if(cancel.IsCancellationRequested){ready.TrySetCanceled();throw new OperationCanceledException();}
                    ready.TrySetException(e);throw;
                }
            });
        }
        static string Code(string line){return line!=null&&line.StartsWith("ERR\t",StringComparison.Ordinal)?line.Substring(4).Trim():"";}
    }
}
