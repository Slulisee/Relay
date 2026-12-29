using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    internal sealed class StemSource
    {
        internal readonly Pad Source,View;
        internal readonly float[] Pcm;
        internal int Frames=>Pcm.Length/2;
        internal const int Limit=120*48000;
        internal const string TooLong="Save a trim up to 120 seconds in Edit sound first.";
        internal StemSource(Media media,Pad pad,CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            Source=pad.Clone();
            if(Source.Missing)throw new IOException("Relink this sound first.");
            double end=Source.End==0?Source.Duration:Source.End;
            int first=(int)Math.Round(Source.Start*Media.Hz),n=(int)Math.Round(end*Media.Hz)-first;
            if(!(Source.Start>=0&&end<=14400&&end>Source.Start&&Source.Speed>=.25&&Source.Speed<=4&&
                n>0&&n<=Limit&&Math.Round(n/Source.Speed)<=Limit))throw new InvalidDataException(TooLong);
            Pcm=media.Render(Source);
            if(Frames>Limit)throw new InvalidDataException(TooLong);
            double gain=Media.Gain(Source),peak=0;
            for(int i=0;i<Frames;i++){
                if((i&8191)==0)cancel.ThrowIfCancellationRequested();
                double k=gain;
                if(Source.FadeInMs>0)k*=Math.Min(1,i/(48*Source.FadeInMs));
                if(Source.FadeOutMs>0)k*=Math.Min(1,(Frames-i-1)/(48*Source.FadeOutMs));
                Pcm[2*i]*=(float)k;Pcm[2*i+1]*=(float)k;
                peak=Math.Max(peak,Math.Max(Math.Abs(Pcm[2*i]),Math.Abs(Pcm[2*i+1])));
            }
            if(!(peak<=128))throw new InvalidDataException("Invalid audio sample.");
            if(peak>1)for(int i=0;i<Pcm.Length;i++)Pcm[i]*=(float)(.98/peak);
            View=Variant("Original",Pcm);
        }
        internal Pad Variant(string label,float[] data)
        {
            string name=Media.SafeName(Source.Name);
            var p=new Pad{Name=Media.SafeName(name.Substring(0,Math.Min(83,name.Length))+" · "+Loc.Text(label)),Board=Source.Board,
                Color=Source.Color,Duration=data.Length/96000d,FadeInMs=0,FadeOutMs=0};
            Media.Analyse(p,data);
            return p;
        }
    }

    internal sealed class StemResult
    {
        internal static readonly string[] Focus={"Sustained","Foreground","Speech","Vocals"};
        internal static readonly string[] Other={"Percussion","Room noise","Background","Accompaniment"};
        internal readonly StemSource Input;
        internal readonly int Mode;
        internal readonly Pad Primary,Residual;
        internal readonly float[] Estimate;
        internal readonly double PairGain;
        internal StemResult(StemSource source,int mode,float[] primary,CancellationToken cancel)
        {
            if(primary.Length!=source.Pcm.Length||mode<0||mode>=Focus.Length)throw new InvalidDataException("Invalid stem output.");
            Input=source;Mode=mode;Estimate=primary;
            float peak=0;var rest=new float[primary.Length];
            for(int i=0;i<primary.Length;i++){
                if((i&16383)==0)cancel.ThrowIfCancellationRequested();
                rest[i]=source.Pcm[i]-primary[i];
                peak=Math.Max(peak,Math.Max(Math.Abs(primary[i]),Math.Abs(rest[i])));
            }
            if(!(peak<=32))throw new InvalidDataException("Invalid stem output.");
            PairGain=peak>1?.98/peak:1;
            Primary=Input.Variant(Focus[mode],primary);
            Residual=Input.Variant(Other[mode],rest);
        }
        // 0 original, 1 target, 2 residual, 3 custom blend.
        internal CallerResult Mix(int kind,double firstDb,double lastDb,CancellationToken cancel,int from=0,int to=0)
        {
            if(to==0)to=Input.Frames;
            if(from<0||to<=from||to>Input.Frames||kind<0||kind>3||!(firstDb>=-60&&firstDb<=12&&lastDb>=-60&&lastDb<=12))
                throw new InvalidDataException("Invalid stem output.");
            double a=kind==1?PairGain:kind==3&&firstDb> -60?Media.Ratio(firstDb):0;
            double b=kind==2?PairGain:kind==3&&lastDb> -60?Media.Ratio(lastDb):0;
            var samples=new float[(to-from)*2];
            float peak=0;
            for(int i=0;i<samples.Length;i++){
                if((i&16383)==0)cancel.ThrowIfCancellationRequested();
                int j=from*2+i;
                samples[i]=kind==0?Input.Pcm[j]:(float)(Estimate[j]*a+(Input.Pcm[j]-Estimate[j])*b);
                peak=Math.Max(peak,Math.Abs(samples[i]));
            }
            if(peak>1)for(int i=0;i<samples.Length;i++)samples[i]*=.98f/peak;
            if(from!=0||to!=Input.Frames){
                // Only a private excerpt gets the short protective edge fades.
                int ramp=Math.Min(144,samples.Length/4);
                for(int i=0;i<ramp;i++)for(int c=0;c<2;c++){
                    if(from>0)samples[i*2+c]*=(float)i/ramp;
                    if(to<Input.Frames)samples[samples.Length-2-2*i+c]*=(float)i/ramp;
                }
            }
            string title=kind==1?Focus[Mode]:kind==2?Other[Mode]:kind==0?"Original":"Stem mix";
            return new CallerResult{Samples=samples,Variant=Input.Variant(title,samples)};
        }
        internal static void Export(CallerResult result,string path,CancellationToken cancel)
        {
            string file=Path.GetFullPath(path);
            if(!String.Equals(Path.GetExtension(file),".wav",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a WAV file.");
            string temp=Path.Combine(Path.GetDirectoryName(file),".relay-"+Guid.NewGuid().ToString("N")+".tmp");
            try{
                using(var writer=new BinaryWriter(new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))){
                    int bytes=result.Samples.Length*4;
                    writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(50+bytes);
                    writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(18);
                    writer.Write((short)3);writer.Write((short)2);writer.Write(48000);writer.Write(384000);
                    writer.Write((short)8);writer.Write((short)32);writer.Write((short)0);
                    writer.Write(Encoding.ASCII.GetBytes("fact"));writer.Write(4);writer.Write(result.Samples.Length/2);
                    writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(bytes);
                    StemRunner.WriteData(writer.BaseStream,result.Samples,cancel);
                }
                cancel.ThrowIfCancellationRequested();
                if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }

    internal sealed class StemRunner
    {
        internal const string D1="22b91cae3855e5a0620e66a917ca6c82c58db0e842c770f58d86751c5e8d4ae3",
            D2="e20c92f9233fccf29cddf86970d0d0161a03aebccc26d6f4d5639c4d5ec2e639",
            Kim="ce74ef3b6a6024ce44211a07be9cf8bc6d87728cc852a68ab34eb8e58cde9c8b";
        internal const string InvalidModel="Choose the verified ONNX files listed in Stems.md.";
        internal volatile bool Manual,Game;
        internal volatile int Progress;
        internal bool Paused=>Manual||Game;
        static readonly string[] Codes={"tonal","noise","speech","vocal"};
        internal static void WriteData(Stream stream,float[] data,CancellationToken cancel)
        {
            var temp=new byte[65536];
            for(int at=0;at<data.Length*4;at+=temp.Length){
                cancel.ThrowIfCancellationRequested();
                int count=Math.Min(temp.Length,data.Length*4-at);
                Buffer.BlockCopy(data,at,temp,0,count);stream.Write(temp,0,count);
            }
        }
        static float[] ReadData(string file,int n,CancellationToken cancel)
        {
            using(var f=File.OpenRead(file)){
                if(f.Length!=n*4L)throw new InvalidDataException("Invalid stem output.");
                var data=new float[n];var bytes=new byte[65536];
                for(int i=0;i<n*4;){
                    cancel.ThrowIfCancellationRequested();
                    int count=f.Read(bytes,0,Math.Min(bytes.Length,n*4-i));
                    if(count==0)throw new EndOfStreamException();
                    Buffer.BlockCopy(bytes,0,data,i,count);i+=count;
                }
                return data;
            }
        }
        static void Pin(List<FileStream> locks,string path,long size,string digest)
        {
            if(String.IsNullOrEmpty(path)||path.Length<4||path[1]!=':'||path.IndexOf('"')>=0||
                !Path.IsPathRooted(path)||!path.EndsWith(".onnx",StringComparison.Ordinal)||!File.Exists(path))
                throw new InvalidDataException(InvalidModel);
            var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            locks.Add(file);
            if(file.Length!=size||Media.Digest(path)!=digest)throw new InvalidDataException(InvalidModel);
        }
        internal StemResult Run(Media media,StemSource input,int mode,string path,int from,int to,CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayStems.exe");
            if(!File.Exists(exe))throw new IOException("Install the matching RelayStems helper.");
            if(mode<0||mode>=Codes.Length)throw new ArgumentOutOfRangeException();
            if(mode==1&&(from<0||to>input.Frames||to-from<2048||to-from>480000))
                throw new InvalidDataException("Select 43 ms to 10 seconds of room noise.");
            string file=media.Temp(".f32"),output=media.Temp(".f32"),hold=output+".hold";
            var locks=new List<FileStream>();
            try{
                string args="--separate "+Codes[mode]+" \""+file+"\" \""+output+"\"";
                if(mode==1)args+=" "+from+" "+to;
                if(mode==2||mode==3){
                    Pin(locks,path,mode==2?1458237:66759214,mode==2?D1:Kim);
                    if(mode==2)Pin(locks,Path.Combine(Path.GetDirectoryName(path),"model_2.onnx"),2510010,D2);
                    args+=" \""+path+"\"";
                }
                using(var f=File.Open(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))WriteData(f,input.Pcm,cancel);
                bool pause=Paused;
                if(pause)File.WriteAllText(hold,"");
                cancel.ThrowIfCancellationRequested();
                using(var job=new Process()){
                    job.StartInfo=new ProcessStartInfo(exe,args){
                        WorkingDirectory=media.Work,CreateNoWindow=true,UseShellExecute=false,
                        RedirectStandardOutput=true,RedirectStandardError=true};
                    job.OutputDataReceived+=(s,e)=>{int pct;if(Int32.TryParse(e.Data,out pct)&&pct>=0&&pct<=100)Progress=pct;};
                    job.ErrorDataReceived+=(s,e)=>{};
                    job.Start();
                    try{
                        job.BeginOutputReadLine();job.BeginErrorReadLine();
                        var timer=Stopwatch.StartNew();
                        if(pause)timer.Stop();
                        while(!job.WaitForExit(90)){
                            cancel.ThrowIfCancellationRequested();
                            if(Paused!=pause){
                                pause=Paused;
                                if(pause){File.WriteAllText(hold,"");timer.Stop();}
                                else{File.Delete(hold);timer.Start();}
                            }
                            if(timer.Elapsed.TotalMinutes>8)throw new TimeoutException("Separation timed out.");
                        }
                        job.WaitForExit();
                        cancel.ThrowIfCancellationRequested();
                        if(job.ExitCode!=0)throw new InvalidOperationException(job.ExitCode==4?"Windows ML could not run this model.":mode==1?
                            "Choose an audible room noise sample.":"Separation failed. Check the source and model.");
                    }
                    finally{if(!job.HasExited){job.Kill();job.WaitForExit(3000);}}
                }
                Progress=100;
                return new StemResult(input,mode,ReadData(output,input.Pcm.Length,cancel),cancel);
            }finally{
                foreach(var f in locks)f.Dispose();
                foreach(string p in new[]{file,output,hold})if(File.Exists(p))File.Delete(p);
            }
        }
    }

    public partial class Controller
    {
        internal Task<StemSource> LoadStems(Pad source,CancellationToken cancel)
        {
            var pad=source.Clone();
            return Task.Run(()=>{Offline.Checkpoint(cancel);return new StemSource(media,pad,cancel);},cancel);
        }
        internal Task<StemResult> SplitStems(StemRunner runner,StemSource source,int mode,string model,int from,int to,CancellationToken cancel)
        {
            return Task.Run(()=>{Offline.Checkpoint(cancel);return runner.Run(media,source,mode,model,from,to,cancel);},cancel);
        }
        internal long StemEpoch=>((long)revision<<32)|(uint)previewSeq;
        internal bool OwnStem(int token){return token!=0&&token==previewToken;}
        internal Task PlayStem(CallerResult result,long epoch,CancellationToken cancel,out int token)
        {
            token=0;cancel.ThrowIfCancellationRequested();
            if(closing||!State.Attached||connecting||RouteKey()!=connectedRoute||epoch!=StemEpoch)throw new OperationCanceledException();
            if(PrivateSetlist)CancelSetlist();
            var play=PreviewCaller(result);token=previewToken;return play;
        }
        Pad StemPad(StemSource input)
        {
            if(closing)throw new OperationCanceledException();
            var p=Pads.FirstOrDefault(x=>x.Id==input.Source.Id&&x.Hash==input.Source.Hash);
            var initial=input.Source;
            if(p==null||p.Missing||initial.Start!=p.Start||initial.End!=p.End||initial.FadeInMs!=p.FadeInMs||
               initial.FadeOutMs!=p.FadeOutMs||initial.GainDb!=p.GainDb||initial.Normalize!=p.Normalize||
               initial.Reverse!=p.Reverse||initial.Speed!=p.Speed||initial.Pitch!=p.Pitch)
                throw new InvalidOperationException("The source changed. Reopen stem separation.");
            return p;
        }
        internal async Task<List<Pad>> StoreStems(StemResult result,int kind,double a,double b,CancellationToken cancel)
        {
            if(kind<1||kind>4)throw new ArgumentOutOfRangeException();
            var source=StemPad(result.Input).Clone();
            var saved=await Task.Run(()=>{
                var pads=new List<Pad>();
                foreach(int item in kind==4?new[]{1,2}:new[]{kind}){
                    Offline.Checkpoint(cancel);
                    var render=result.Mix(item,a,b,cancel);
                    cancel.ThrowIfCancellationRequested();
                    var p=media.Store(render.Samples,render.Variant.Name,source.Board,"");
                    p.FadeInMs=p.FadeOutMs=0;p.Color=source.Color;p.Artwork=source.Artwork;
                    p.LiveSend=source.LiveSend;p.MonitorSend=source.MonitorSend;p.Pan=source.Pan;p.DuckUnderSpeech=source.DuckUnderSpeech;
                    p.Tags=Media.SafeName("stem "+(item==1?StemResult.Focus[result.Mode]:item==2?StemResult.Other[result.Mode]:"mix"));
                    Sanitize(p);pads.Add(p);
                }
                return pads;
            },cancel);
            cancel.ThrowIfCancellationRequested();
            Append(saved,StemPad(result.Input).Board);
            if(saved.Any(x=>!Pads.Contains(x)))throw new IOException("Could not save edited pads.");
            return saved;
        }
    }
}
