using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    internal sealed class VstControl
    {
        public uint Id;
        public int Steps;
        public double Initial,Value;
        public string Name;
    }
    internal sealed class VstEffect
    {
        public string File,Name,Hash;
        public int Latency;
        public readonly List<VstControl> Controls=new List<VstControl>();
    }
    // Only the child process loads native extensions. No module paths enter the library or packs.
    internal static class VstWorker
    {
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        public static string Exe {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayVst.exe");}}
        static string Quote(string path){return "\""+path+"\"";}
        static void Run(string args,CancellationToken cancel,int timeout)
        {
            cancel.ThrowIfCancellationRequested();
            using(var child=new Process()){
                child.StartInfo=new ProcessStartInfo(Exe,args){
                    UseShellExecute=false,CreateNoWindow=true,
                    WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory
                };
                if(!child.Start())throw new InvalidOperationException("The effect process could not start.");
                try{
                    var time=Stopwatch.StartNew();
                    while(!child.WaitForExit(40)){
                        cancel.ThrowIfCancellationRequested();
                        if(time.ElapsedMilliseconds>timeout)throw new TimeoutException("The effect stopped responding. Relay closed the effect process.");
                    }
                    cancel.ThrowIfCancellationRequested();
                    switch(child.ExitCode){
                    case 0:return;
                    case 3:throw new InvalidDataException("This module could not load. Choose an installed Windows x64 VST3.");
                    case 4:throw new InvalidDataException("Choose a stereo audio effect with one input, one output and 32-bit offline processing.");
                    case 5:throw new IOException("The effect could not read or write the temporary audio. Check free disk space.");
                    case 6:throw new InvalidDataException("The effect rejected offline processing.");
                    case 7:throw new InvalidDataException("The effect produced invalid audio. No sound was saved.");
                    case 8:throw new InvalidDataException("The effect changed its latency or requested over ten seconds of delay.");
                    default:throw new InvalidOperationException("The effect process stopped unexpectedly. Your original pad is unchanged.");
                    }
                }finally{
                    if(!child.HasExited){
                        try{child.Kill();}catch(InvalidOperationException){}
                        child.WaitForExit(3000);
                    }
                }
            }
        }
        static void Remove(string file)
        {
            try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        static string CheckFile(string path)
        {
            string file=Path.GetFullPath(path);
            if(!String.Equals(Path.GetExtension(file),".vst3",StringComparison.OrdinalIgnoreCase)||
                file.Length<4||file[1]!=':'||new DriveInfo(file.Substring(0,3)).DriveType==DriveType.Network)
                throw new InvalidDataException("Choose a local .vst3 module.");
            if(Directory.Exists(file))file=Path.Combine(file,"Contents","x86_64-win",Path.GetFileName(file));
            if(!File.Exists(file))throw new FileNotFoundException("The selected module is missing.");
            return file;
        }
        public static VstEffect Inspect(Media media,string plugin,CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            var fx=new VstEffect{File=CheckFile(plugin)};
            string metadata=media.Temp(".vstinfo");
            try{
                using(File.Open(fx.File,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    fx.Hash=Media.Digest(fx.File);
                    Run("--inspect "+Quote(fx.File)+" "+Quote(metadata),cancel,15000);
                }
                var file=new FileInfo(metadata);
                if(!file.Exists||file.Length>32768)throw new InvalidDataException("Missing or invalid effect metadata.");
                var rows=File.ReadAllLines(metadata,Encoding.UTF8);
                if(rows.Length<1||rows.Length>49)throw new InvalidDataException("Invalid parameter list.");
                var head=rows[0].Split('\t');
                if(head.Length!=3||head[0]!="RelayVst1"||!Int32.TryParse(head[1],NumberStyles.None,Inv,out fx.Latency)||
                   fx.Latency>480000)throw new InvalidDataException("Invalid effect header.");
                fx.Name=Media.SafeName(head[2]);
                for(int i=1;i<rows.Length;i++){
                    var fields=rows[i].Split('\t');
                    int steps;uint id;double value;
                    if(fields.Length!=4||!UInt32.TryParse(fields[0],NumberStyles.None,Inv,out id)||
                       !Double.TryParse(fields[1],NumberStyles.Float,Inv,out value)||!(value>=0&&value<=1)||
                       !Int32.TryParse(fields[2],NumberStyles.None,Inv,out steps)||steps>1000000||fx.Controls.Any(p=>p.Id==id))
                        throw new InvalidDataException("Invalid effect parameter.");
                    fx.Controls.Add(new VstControl{Id=id,Name=Media.SafeName(fields[3]),Steps=steps,Initial=value,Value=value});
                }
                return fx;
            }finally{Remove(metadata);}
        }
        static void Transfer(string path,float[] pcm,bool write,CancellationToken cancel)
        {
            using(var io=File.Open(path,write?FileMode.CreateNew:FileMode.Open,write?FileAccess.Write:FileAccess.Read,FileShare.None)){
                if(!write&&io.Length!=pcm.Length*4L)throw new InvalidDataException("The effect returned incomplete audio.");
                byte[] bytes=new byte[65536];
                for(int offset=0;offset<pcm.Length*4;offset+=bytes.Length){
                    cancel.ThrowIfCancellationRequested();
                    int n=Math.Min(bytes.Length,pcm.Length*4-offset);
                    if(write){
                        Buffer.BlockCopy(pcm,offset,bytes,0,n);io.Write(bytes,0,n);
                    }else{
                        for(int done=0;done<n;){
                            int m=io.Read(bytes,done,n-done);
                            if(m<=0)throw new EndOfStreamException();
                            done+=m;
                        }
                        Buffer.BlockCopy(bytes,0,pcm,offset,n);
                    }
                }
            }
        }
        public static CallerResult Render(Media media,Pad pad,VstEffect fx,double mix,double seconds,CancellationToken cancel,int timeout=120000)
        {
            if(pad.Missing)throw new InvalidDataException("Relink this sound first.");
            if(!(mix>=0&&mix<=1&&seconds>=0&&seconds<=10))throw new ArgumentOutOfRangeException();
            cancel.ThrowIfCancellationRequested();
            string src=media.Temp(".f32"),dest=media.Temp(".f32");
            try{
                var pcm=media.Render(pad);
                int n=pcm.Length/2,tail=(int)Math.Round(seconds*Media.Hz);
                if((n+tail)*8L>Media.MaxBytes)throw new InvalidDataException("Trim the pad or reduce the tail to fit 128 MiB of stereo audio.");
                double gain=Media.Gain(pad);
                for(int i=0;i<n;++i){
                    double a=pad.FadeInMs>0?Math.Min(1,i/(48*pad.FadeInMs)):1;
                    double b=pad.FadeOutMs>0?Math.Min(1,(n-i-1)/(48*pad.FadeOutMs)):1;
                    pcm[i*2]*=(float)(gain*a*b);pcm[i*2+1]*=(float)(gain*a*b);
                }
                Transfer(src,pcm,true,cancel);
                string args="--render "+Quote(CheckFile(fx.File))+" "+Quote(src)+" "+Quote(dest)+" "+
                    mix.ToString("R",Inv)+" "+tail.ToString(Inv);
                foreach(var c in fx.Controls.Where(c=>c.Value!=c.Initial)){
                    if(!(c.Value>=0&&c.Value<=1))throw new InvalidDataException("The effect parameter is out of range.");
                    args+=" "+c.Id.ToString(Inv)+"="+c.Value.ToString("R",Inv);
                }
                using(File.Open(fx.File,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    if(fx.Hash!=Media.Digest(fx.File))throw new InvalidDataException("The effect changed. Select and inspect it again.");
                    Run(args,cancel,timeout);
                }
                if(tail>0)pcm=new float[(n+tail)*2];
                Transfer(dest,pcm,false,cancel);
                if(pcm.Any(v=>!(Math.Abs(v)<=1)))throw new InvalidDataException("The effect produced invalid samples.");
                var name=pad.Name??"Sound";
                name=name.Substring(0,Math.Min(92,name.Length))+" · "+fx.Name;
                var variant=new Pad{Name=Media.SafeName(name),Duration=(n+tail)/48000.0,Board=pad.Board,
                    Color=pad.Color,Transcript=pad.Transcript,Tags=pad.Tags,FadeInMs=0,FadeOutMs=0};
                Media.Analyse(variant,pcm);
                return new CallerResult{Samples=pcm,Variant=variant};
            }finally{Remove(src);Remove(dest);}
        }
    }

    public partial class Controller
    {
        internal Task<VstEffect> InspectVst(string file,CancellationToken cancel)
        {
            return Task.Run(()=>VstWorker.Inspect(media,file,cancel),cancel);
        }
        internal Task<CallerResult> RenderVst(Pad source,VstEffect fx,double wet,double tail,CancellationToken cancel)
        {
            var pad=source.Clone();
            return Task.Run(()=>VstWorker.Render(media,pad,fx,wet,tail,cancel),cancel);
        }
    }
}
