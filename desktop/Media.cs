using System;
using System.IO;
using System.Threading;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Text;
using System.Security.Cryptography;

namespace Relay
{
    internal sealed partial class Media
    {
        public readonly string Root, Files, Work;
        public const int Hz=48000, MaxBytes=128*1024*1024;
        public const long MaxAsset=4L*3600*Hz*8;
        public static string[] Names={"Airlock","Crowd cheer","Glass ping","Static","Vinyl stop","Thunder","Camera","Room tone","Radio click","Soft pop","Message","Error buzz","Rain","Wind","Laser","Heartbeat","Drum hit","Sparkles","Applause","Ocean","Whoosh","Scanner","Power down","Rumble"};
        public static string[] Palette={"#FE9C68","#A8BAFC","#DADE75","#FFADD0","#BDA6EF","#8DD2C0","#F7C05F","#96C9EC"};
        public static readonly string[] Extensions={".mp3",".wav",".aac",".m4a",".ogg",".opus",".flac",".mp4",".webm",".mkv",".mov",".wma",".aif",".aiff",".m4v"};
        public Media(string root){
            Root=root; Files=Path.Combine(root,"Media"); Work=Path.Combine(root,"Cache");
            Directory.CreateDirectory(Files); Directory.CreateDirectory(Work);
        }
        public string Temp(string ext){return Path.Combine(Work,Guid.NewGuid().ToString("N")+ext);}
        internal static void ValidateHash(string hash){
            if(hash==null||hash.Length!=64)throw new InvalidDataException("Invalid media digest");
            foreach(char c in hash)if(!(c>='0'&&c<='9'||c>='a'&&c<='f'))throw new InvalidDataException("Invalid media digest");
        }
        internal HashSet<string> ListAssets(){
            try{
                return new HashSet<string>(Directory.EnumerateFiles(Files,"*.f32")
                    .Where(x=>x.EndsWith(".f32",StringComparison.OrdinalIgnoreCase))
                    .Select(Path.GetFileNameWithoutExtension),StringComparer.OrdinalIgnoreCase);
            }catch(Exception e)when(e is IOException||e is UnauthorizedAccessException){return null;}
        }
        public string Content(string hash){
            ValidateHash(hash);
            return Path.Combine(Files,hash+".f32");
        }
        static string Hash(Stream f){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
        public static string Digest(string f){using(var s=File.OpenRead(f))return Hash(s);}
        public static string SafeName(string name){
            var n=new string((name??"").Where(c=>!Char.IsControl(c)).Take(128).ToArray()).Trim();
            return n.Length>0?n:"Untitled";
        }
        public static double Db(double v){return 20*Math.Log10(Math.Max(1e-6,v));}
        public static double Ratio(double db){return Math.Pow(10,db/20);}
        public static double AutoGain(Pad p){
            if(!p.Normalize||p.Loudness < -65)return 0;
            return Math.Min(6,Math.Min(-2-p.PeakDb,-23-p.Loudness));
        }
        public static double Gain(Pad p){return Math.Min(4,Ratio(p.GainDb+AutoGain(p)));}
        public static double Seconds(Pad p){return ((p.End>0?p.End:p.Duration)-p.Start)/Math.Max(.25,p.Speed);}

        static float[] Read(string path){
            using(var f=File.OpenRead(path)){
                if(f.Length<8||f.Length>MaxBytes||f.Length%8!=0)throw new InvalidDataException("Invalid audio length.");
                return ReadFrames(f,(int)(f.Length/8),default);
            }
        }
        static float[] ReadFrames(FileStream f,int frames,CancellationToken cancel){
            cancel.ThrowIfCancellationRequested();
            var a=new float[frames*2];
            var buffer=new byte[65536];
            for(int pos=0;pos<frames*8;){
                cancel.ThrowIfCancellationRequested();
                int n=f.Read(buffer,0,Math.Min(buffer.Length,frames*8-pos));
                if(n==0)throw new EndOfStreamException();
                Buffer.BlockCopy(buffer,0,a,pos,n);pos+=n;
            }
            return a;
        }
        static void WriteRaw(string path,float[] pcm,CancellationToken cancel=default){
            byte[] buf=new byte[65536];
            using(var f=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                for(int i=0;i<pcm.Length*4;){
                    cancel.ThrowIfCancellationRequested();
                    int n=Math.Min(buf.Length,pcm.Length*4-i);
                    Buffer.BlockCopy(pcm,i,buf,0,n);f.Write(buf,0,n);i+=n;
                }
            }
        }
        static int Run(string exe,string args){
            using(var p=new Process()){
                p.StartInfo=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true};
                p.Start();
                if(!p.WaitForExit(300000)){p.Kill();p.WaitForExit();throw new TimeoutException("Audio decoder timed out.");}
                return p.ExitCode;
            }
        }
        static string ExternalTool(){
            foreach(var dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
                try{
                    string d=dir.Trim(' ','"');
                    if(!Path.IsPathRooted(d)||d.StartsWith(@"\\",StringComparison.Ordinal))continue;
                    string path=Path.Combine(d,"ffmpeg.exe");if(File.Exists(path))return path;
                }catch(ArgumentException){}
            }
            return null;
        }
        public Pad Import(string path,string board,HashSet<string> created=null){
            var target=Temp(".f32");
            try{
                var p=StageImport(path,board,target);
                PublishImport(p,target,created);
                return p;
            }finally{if(File.Exists(target))File.Delete(target);}
        }
        // A relink must check the existing cut and pad identity before it
        // publishes any decoded bytes. The caller owns its staging file.
        internal Pad StageImport(string path,string board,string target){
            path=Path.GetFullPath(path);
            if(!Extensions.Contains(Path.GetExtension(path).ToLowerInvariant())||!File.Exists(path))throw new IOException("Unsupported or missing media.");
            string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayCodec.exe");
            string args="\""+path+"\" \""+target+"\"";
            string ff=null;
            int Decode(string flags){
                int code=Run(exe,args+flags);
                switch(code){
                    case 5:throw new IOException("Could not save decoded audio. Check free space and folder access.");
                    case 10:throw new IOException("Cannot read this file. Check access or close other editors.");
                    case 7:throw new InvalidDataException("Use an audio source up to four hours.");
                    case 8:throw new InvalidDataException("Incomplete or damaged audio. Check the original file.");
                    default:return code;
                }
            }
            // Audio-only formats stay in our helper. For containers with
            // edit lists or codec preroll, prefer an available FFmpeg and
            // keep Windows as the fallback when the external tool fails.
            int status=File.Exists(exe)?Decode(" --prefer-external"):6;
            if(status!=0){
                ff=ExternalTool();
                if(ff!=null){
                    try{
                        int result=Run(ff,"-nostdin -loglevel error -xerror -n -protocol_whitelist file,pipe -i \""+path+"\" -map 0:a:0 -vn -ac 2 -ar 48000 -t 14401 -f f32le \""+target+"\"");
                        if(result==0&&File.Exists(target)){
                            long bytes=new FileInfo(target).Length;
                            if(bytes>=8&&bytes%8==0)status=0;
                        }
                    }catch(System.ComponentModel.Win32Exception)when(status==9){}
                }
                if(status==9){
                    if(File.Exists(target))File.Delete(target);
                    status=Decode("");
                }
                if(status!=0&&ff==null)throw new InvalidDataException("Windows could not decode this file. Install FFmpeg for additional formats.");
                if(status!=0)throw new InvalidDataException("Could not decode "+Path.GetFileName(path));
            }
            var p=new Pad{Name=SafeName(Path.GetFileNameWithoutExtension(path)),Board=board,Source=path};
            AnalyseFile(p,target);
            p.Hash=Digest(target);p.File=Content(p.Hash);
            return p;
        }
        internal bool PublishImport(Pad p,string target,HashSet<string> created,string repairHash=null){
            if(!File.Exists(p.File)){File.Move(target,p.File);created?.Add(p.Hash);return false;}
            if(Digest(p.File)==p.Hash)return false;
            // Only an explicit relink of this exact asset can repair it.
            // Atomic replacement retains the previous bytes outside Media.
            // Never add a repaired file to the rollback list for new assets.
            if(repairHash!=p.Hash||Digest(target)!=repairHash)throw new IOException("Asset failed verification.");
            var folder=Directory.CreateDirectory(Path.Combine(Root,"Damaged"));
            string backup=Path.Combine(folder.FullName,p.Hash+"-"+Guid.NewGuid().ToString("N")+".f32");
            File.Replace(target,p.File,backup);
            return true;
        }
        public Pad Store(float[] a,string name,string board,string source,HashSet<string> created=null){
            var p=new Pad{Name=SafeName(name),Board=board,Source=source,Duration=a.Length/96000.0};
            Analyse(p,a);
            string tmp=Temp(".f32");
            try{
                WriteRaw(tmp,a);p.Hash=Digest(tmp);p.File=Content(p.Hash);
                if(!File.Exists(p.File)){File.Move(tmp,p.File);created?.Add(p.Hash);}
                else if(Digest(p.File)!=p.Hash)throw new IOException("Stored asset failed integrity check. Relink it.");
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
            return p;
        }
        // Two K-weighting sections at 48 kHz. Scan 400 ms windows at a 100 ms hop.
        struct K {
            double a,b,c,d;
            public double Filter(double x){
                double t=x*1.53512485958697+a;
                a=-2.69169618940638*x+1.69065929318241*t+b;
                b=1.19839281085285*x-.73248077421585*t;
                double y=t+c;c=-2*t+1.99004745483398*y+d;d=t-.99007225036621*y;
                return y;
            }
        }
        public static void AnalyseFile(Pad p,string path){
            long length=new FileInfo(path).Length;
            if(length<8||length>MaxAsset||length%8!=0)throw new InvalidDataException("Use an audio source up to four hours.");
            p.Duration=length/384000d;
            if(length<=4*1024*1024){Analyse(p,Read(path));return;}
            var frames=(int)(length/8);p.Peaks=new float[320];
            var bins=new double[(frames+4799)/4800+3];
            double peak=0;K left=new K(),right=new K();
            var buf=new byte[65536];var pcm=new float[buf.Length/4];
            using(var f=File.OpenRead(path)){
                for(int pos=0;pos<frames;){
                    int count=Math.Min(buf.Length/8,frames-pos);
                    for(int i=0;i<8*count;){
                        int n=f.Read(buf,i,8*count-i);
                        if(n==0)throw new EndOfStreamException();i+=n;
                    }
                    Buffer.BlockCopy(buf,0,pcm,0,count*8);
                    for(int i=0;i<count;i++){
                        var l=pcm[2*i];var r=pcm[2*i+1];
                        float level=Math.Max(Math.Abs(l),Math.Abs(r));
                        if(!(level<=32))throw new InvalidDataException("Invalid audio samples.");
                        int at=(int)((long)(pos+i)*p.Peaks.Length/frames);
                        p.Peaks[at]=Math.Max(p.Peaks[at],level);peak=Math.Max(peak,level);
                        double x=left.Filter(l),y=right.Filter(r);
                        bins[(pos+i)/4800]+=x*x+y*y;
                    }
                    pos+=count;
                }
            }
            Finish(p,bins,frames,peak);
        }
        public static void Analyse(Pad p,float[] a){
            int frames=a.Length/2;
            if(frames==0||frames*8L>MaxBytes||a.Length%2!=0)throw new InvalidDataException("Invalid audio length.");
            p.Peaks=new float[Math.Min(320,frames)];
            double peak=0;K left=new K(),right=new K();
            var buckets=new double[(frames+4799)/4800+3];
            for(int i=0;i<frames;i++){
                var l=a[2*i];var r=a[2*i+1];
                var v=Math.Max(Math.Abs(l),Math.Abs(r));
                if(!(v<=32))throw new InvalidDataException("Damaged or invalid samples.");
                var j=(int)((long)i*p.Peaks.Length/frames);
                p.Peaks[j]=Math.Max(p.Peaks[j],v);
                peak=Math.Max(peak,v);
                double x=left.Filter(l),y=right.Filter(r);
                buckets[i/4800]+=x*x+y*y;
            }
            Finish(p,buckets,frames,peak);
        }
        static void Finish(Pad p,double[] buckets,int frames,double peak){
            for(int i=0;i<p.Peaks.Length;i++)p.Peaks[i]=(float)(p.Peaks[i]/Math.Max(.000001,peak));
            var energies=new List<double>();
            for(int j=0;j<Math.Max(1,(frames-19200)/4800+1);j++){
                double v=(buckets[j]+buckets[j+1]+buckets[j+2]+buckets[j+3])/19200;
                if(v>1.1725e-7)energies.Add(v);
            }
            p.PeakDb=Math.Round(Db(peak),2);
            if(energies.Count==0)p.Loudness=-120;
            else{
                var gate=energies.Average()*.1;
                p.Loudness=Math.Round(-.691+10*Math.Log10(energies.Where(e=>e>=gate).Average()),2);
            }
        }
        public static bool Baked(Pad p){return p.Reverse||Math.Abs(p.Speed-1)>.00001||Math.Abs(p.Pitch)>.00001;}
        // A positive end must never round to the sentinel meaning "to EOF".
        // The same whole-frame limits define the cache, renderer and player.
        internal static void CheckTrim(Pad p){
            if(!(p.Start>=0&&p.Start<=14400&&p.End>=0&&p.End<=14400&&
                 p.Speed>=.25&&p.Speed<=4&&p.Pitch>=-12&&p.Pitch<=12)||
                 p.End>0&&Math.Round(p.End*Hz)<=Math.Round(p.Start*Hz))
                throw new InvalidDataException("Check the trim and length of this sound.");
        }
        internal static int SelectionFrames(Pad p,long available,out int start,out int count){
            CheckTrim(p);
            if(available<1||available>MaxAsset/8)throw new InvalidDataException("Invalid audio length.");
            start=(int)Math.Round(p.Start*Hz);
            int end=p.End==0?(int)available:Math.Min((int)available,(int)Math.Round(p.End*Hz));
            count=end-start;
            if(count<=0||Baked(p)&&count>MaxBytes/8)throw new InvalidDataException("Check the trim and length of this sound.");
            return Baked(p)?RenderLength(count,p.Speed):count;
        }
        public static string Version(Pad p){
            CheckTrim(p);
            if(!Baked(p))return p.Hash;
            // Do not reuse prepared files from the six-decimal time keys.
            string key=String.Format(CultureInfo.InvariantCulture,"v2:{0}:{1}:{2}:{3}:{4}:{5}",
                p.Hash,(int)Math.Round(p.Start*Hz),p.End==0?-1:(int)Math.Round(p.End*Hz),
                BitConverter.DoubleToInt64Bits(p.Speed),BitConverter.DoubleToInt64Bits(p.Pitch),p.Reverse);
            using(var s=new MemoryStream(Encoding.UTF8.GetBytes(key)))return Hash(s);
        }
        public string Prepared(Pad p,CancellationToken cancel=default){
            CheckTrim(p);
            if(!Baked(p))return Content(p.Hash);
            var target=Path.Combine(Work,Version(p)+".f32");
            // An exact repair restores the original hash. A processed copy
            // made from damaged bytes has the same key but predates the fix.
            bool cached=File.Exists(target);
            if(cached&&File.GetLastWriteTimeUtc(target)>=File.GetLastWriteTimeUtc(Content(p.Hash)))return target;
            string temp=Temp(".f32");
            try{
                var audio=Render(p,cancel);WriteRaw(temp,audio,cancel);
                cancel.ThrowIfCancellationRequested();
                if(cached)File.Replace(temp,target,null);
                else try{File.Move(temp,target);}catch(IOException){if(!File.Exists(target))throw;}
                return target;
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        const int hop=960, overlap=480, search=192, sceneFrames=3*Hz+Hz/5;
        // The last grain needs the search margin, its entire pitched span and
        // an interpolation neighbour. Keep true lengths for tail alignment.
        // A reversed prefix reads backwards from the trim's end.
        internal float[] ScenePrefix(Pad p,out int totalFrames,CancellationToken cancel){
            cancel.ThrowIfCancellationRequested();
            if(p==null)throw new ArgumentNullException(nameof(p));
            if(!(p.Start>=0&&p.Start<=14400&&p.End>=0&&p.End<=14400&&
                 p.Speed>=.25&&p.Speed<=4&&p.Pitch>=-12&&p.Pitch<=12))
                throw new InvalidDataException("Invalid pad edits.");
            bool baked=Baked(p);
            float[] src;
            int n,output;
            using(var file=File.OpenRead(Content(p.Hash))){
                long bytes=file.Length;
                if(bytes<8||bytes>MaxAsset||bytes%8!=0)throw new InvalidDataException("Invalid audio length.");
                totalFrames=SelectionFrames(p,bytes/8,out int begin,out n);
                int end=begin+n;
                output=Math.Min(totalFrames,sceneFrames);
                int count=output;
                if(baked){
                    int last=(output-1)/hop*hop;
                    double pitch=Math.Pow(2,p.Pitch/12);
                    count=Math.Min(n,(int)(last*p.Speed)+search+(int)Math.Ceiling(pitch*(hop+overlap))+1);
                }
                file.Position=(p.Reverse?end-count:begin)*8L;
                src=ReadFrames(file,count,cancel);
            }
            foreach(var value in src)if(!(Math.Abs(value)<=32))throw new InvalidDataException("Invalid audio samples.");
            cancel.ThrowIfCancellationRequested();
            return baked?Transform(p,src,n,totalFrames,output,cancel):src;
        }
        static int RenderLength(int n,double speed){
            int length=(int)Math.Round(n/Wire.Clamp(speed,.25,4));
            if(length<1||length>MaxBytes/8)throw new InvalidDataException("Rendered clip exceeds the audio cache.");
            return length;
        }
        internal float[] Render(Pad p,CancellationToken cancel=default){
            CheckTrim(p);
            using(var input=File.OpenRead(Content(p.Hash))){
                if(input.Length%8!=0)throw new InvalidDataException("Invalid audio length.");
                int length=SelectionFrames(p,input.Length/8,out int start,out int n);
                if(n>MaxBytes/8)throw new InvalidDataException("Rendered clip exceeds the audio cache.");
                input.Position=(long)start*8;
                var src=ReadFrames(input,n,cancel);
                return Transform(p,src,n,length,length,cancel);
            }
        }
        // Full renders and auditions use identical overlap and candidate math.
        // The scene cut is a whole hop, so its last search fits in the prefix.
        static float[] Transform(Pad p,float[] src,int n,int length,int output,CancellationToken cancel){
            double pitch=Math.Pow(2,p.Pitch/12);
            float[] dst=new float[2*output];
            if(p.Reverse)for(int i=0;i<src.Length/4;i++)for(int c=0;c<2;c++){
                int a=i*2+c,b=src.Length-2-i*2+c;
                var tmp=src[a];src[a]=src[b];src[b]=tmp;
            }
            if(Math.Abs(p.Pitch)<.00001&&Math.Abs(p.Speed-1)<.00001&&length<=n){Array.Copy(src,dst,output*2);return dst;}
            for(int w=0;w<output;w+=hop){
                cancel.ThrowIfCancellationRequested();
                int pos=(int)(w*p.Speed);
                int max=Math.Max(0,n-(int)Math.Ceiling(pitch*Math.Min(length-w,hop+overlap))-1);
                int anchor=Math.Min(pos,max);
                if(w>0&&w+overlap<length&&max>400){
                    double best=Double.PositiveInfinity;
                    for(int candidate=Math.Max(0,anchor-search);candidate<=Math.Min(max,anchor+search);candidate+=4){
                        double err=0;
                        for(int i=0;i<overlap;i+=12){
                            double x=dst[2*(w+i)]-src[2*(candidate+(int)(i*pitch))];err+=x*x;
                        }
                        if(err<best){pos=candidate;best=err;}
                    }
                }else pos=anchor;
                for(int i=0;i<hop+overlap&&w+i<output;i++){
                    double index=Math.Min(n-1,pos+i*pitch);int a=(int)index;
                    float frac=(float)(index-a),blend=w==0?1:Math.Min(1,i/(float)overlap);
                    for(int c=0;c<2;c++){
                        int j=(w+i)*2+c;
                        float x=src[a*2+c]*(1-frac)+src[Math.Min(n-1,a+1)*2+c]*frac;
                        dst[j]+=blend*(x-dst[j]);
                    }
                }
            }
            return dst;
        }
        public Pad Generate(int id,string board,int seed,HashSet<string> created=null){
            // Original procedural non-musical cues. No downloads or sampled media.
            if(id<0||id>=Names.Length)throw new ArgumentOutOfRangeException();
            double[] lengths={1.4,2.4,.85,1.3,1.2,3.8,.55,5,.25,.25,.49,.5,6,6,.45,1.2,.9,1.5,2.8,7,.82,.8,.93,3};
            var random=new Random(seed);
            double duration=lengths[id],f=1+random.NextDouble()*.16-.08,lo=0,slow=0,phase=0,burst=0;
            int n=(int)(Hz*duration);var samples=new float[n*2];
            double freq=600;
            for(int i=0;i<n;i++){
                double t=i/(double)Hz,u=t/duration,noise=random.NextDouble()*2-1;
                lo+=(noise-lo)*.085;slow+=(noise-slow)*.012;
                double x=0,pi=Math.PI*2;
                switch(id){
                    case 0:x=(noise*.25+lo)*Math.Sin(u*Math.PI)+Math.Sin(t*pi*75)*Math.Exp(-14*t);break;
                    case 1:x=(lo*2+Math.Sin(pi*(530*t+8*Math.Sin(t*6)))*.08)*Math.Pow(Math.Sin(u*Math.PI),.65);break;
                    case 2:x=(Math.Sin(pi*1640*f*t)+.38*Math.Sin(pi*2530*f*t))*Math.Exp(-7*t);break;
                    case 3:x=(noise*.4+lo*.4)*(.55+.4*Math.Sin(64*t));break;
                    case 4:x=(Math.Sin(pi*480*f*t*(1-.5*u))*.75+lo)*Math.Sqrt(1-u);break;
                    case 5:x=(slow*7+lo*.2)*Math.Exp(-.8*t)*(.68+.32*Math.Cos(17*t));break;
                    case 6:x=(lo*2+noise*.65)*(Math.Exp(-55*t)+(t>.155?Math.Exp(-70*(t-.155)):0));break;
                    case 7:x=(lo+.6*slow)*.35;break;
                    case 8:x=noise*.75*Math.Exp(-24*t)+Math.Sin(pi*920*t)*Math.Exp(-81*t);break;
                    case 9:x=Math.Sin(pi*(880*t-1680*t*t)*f)*Math.Exp(-27*t);break;
                    case 10:x=Math.Sin(pi*(620*t+430*t*t)*f)*Math.Exp(-7*t);break;
                    case 11:x=Math.Tanh(4*Math.Sin(165*pi*t*f))*.4*(u>.46&&u<.55?0:1);break;
                    case 12:if(random.Next(2600)==0)burst=1;burst*=.990;x=lo*.5+noise*(.08+burst*.42);break;
                    case 13:x=slow*(2+Math.Sin(pi*u*3));break;
                    case 14:phase+=(170+1950*Math.Exp(-13*t))*pi*f/Hz;x=Math.Sin(phase)*Math.Exp(-5*t);break;
                    case 15:x=Math.Sin(62*pi*t)*(Math.Exp(-32*t)+(t>.18?.7*Math.Exp(-40*(t-.18)):0));break;
                    case 16:x=(Math.Sin(pi*(59*t+1.6*(1-Math.Exp(-44*t))))+.3*noise*Math.Exp(-100*t))*Math.Exp(-8*t);break;
                    case 17:if(random.Next(7500)==0||i==0){burst=1;freq=2000+random.Next(2400);}burst*=.9994;x=Math.Sin(freq*pi*t)*burst*(1-u);break;
                    case 18:if(random.Next(640)==0)burst=1;burst*=.995;x=(noise*.48+lo)*(.2+burst)*Math.Sqrt(1-u);break;
                    case 19:x=(slow+lo*.42)*(1.3+.95*Math.Sin(pi*2*u));break;
                    case 20:x=(lo*1.6+noise*.15)*Math.Pow(Math.Sin(u*Math.PI),3);break;
                    case 21:x=(Math.Sin(pi*t*1340*f)+lo)*.5*(t%.12<.035?1:0);break;
                    case 22:x=Math.Sin(pi*870*f*t*(1-.49*u))*.55*(1-u);break;
                    case 23:x=(slow+Math.Sin(pi*t*46)*.06)*4*Math.Sin(Math.PI*u);break;
                }
                samples[2*i]=samples[2*i+1]=(float)(Math.Tanh(x)*.40*Math.Min(1,Math.Min(t*500,(duration-t)*45)));
            }
            var p=Store(samples,Names[id],board,"",created);
            p.Tags="generated "+(new[]{7,12,13,19,23}.Contains(id)?"ambience":"effect");
            p.Color=Palette[id%Palette.Length];return p;
        }
    }
}
