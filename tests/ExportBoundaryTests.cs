// Offline WAV checks. The reference asset contains only the selected samples.
// No decoder, engine, user library or audio endpoint participates.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Relay
{
    internal static class ExportBoundaryTests
    {
        const int Hz=Media.Hz;
        static Media media;
        static string output;
        static void Check(bool ok,string message){
            if(!ok)throw new Exception(message);
        }
        static void Reject(Action run,string label){
            try{run();}catch(InvalidDataException){return;}
            throw new Exception(label+" accepted an empty frame range");
        }
        static byte[] Export(Pad p,int frames){
            media.Export(p,output);
            var data=File.ReadAllBytes(output);
            Check(data.Length==44+frames*4&&Encoding.ASCII.GetString(data,0,4)=="RIFF"&&
                BitConverter.ToInt32(data,4)==data.Length-8&&Encoding.ASCII.GetString(data,8,8)=="WAVEfmt "&&
                BitConverter.ToInt32(data,16)==16&&BitConverter.ToInt16(data,20)==1&&
                BitConverter.ToInt16(data,22)==2&&BitConverter.ToInt32(data,24)==Hz&&
                BitConverter.ToInt16(data,34)==16&&Encoding.ASCII.GetString(data,36,4)=="data"&&
                BitConverter.ToInt32(data,40)==frames*4,"Unexpected WAV length, format or additional metadata");
            return data;
        }
        static Pad Store(float[] data){
            var p=media.Store(data,"Generated","Boundary","source path marker");
            p.FadeInMs=p.FadeOutMs=0;
            return p;
        }
        static void Tiny(){
            var raw=new float[4096*2];
            raw[0]=.25f;raw[2000]=.9375f;raw[6001]=-.875f;
            var p=Store(raw);
            // End=0 is the explicit EOF sentinel. Never treat a positive end
            // that rounds to zero frames as this sentinel, even at slow speed.
            var original=Export(p,4096);
            p.Speed=.25;
            foreach(double end in new[]{.4,.5,100.4}){
                p.Start=Math.Floor(end)/Hz;p.End=end/Hz;
                Check(Media.Seconds(p)>1d/Hz,"Expected a positive duration before frame rounding");
                Reject(()=>Controller.Sanitize(p.Clone()),"Sanitize");
                Reject(()=>media.Render(p),"Render");
                Reject(()=>media.Prepared(p),"Prepared");
                Reject(()=>media.ScenePrefix(p,out _,CancellationToken.None),"ScenePrefix");
                Reject(()=>media.Export(p,output),"Export");
                Check(original.SequenceEqual(File.ReadAllBytes(output)),"Rejected export replaced the destination");
            }
            p.Start=0;p.End=.6/Hz;
            Controller.Sanitize(p);
            var single=Export(p,4);
            Check(BitConverter.ToInt16(single,44)==8192,"Valid single source frame was lost");
            Console.WriteLine("PASS empty rounded trims rejected, existing WAV preserved, EOF and one-frame controls");
        }
        static void Locked(){
            var p=Store(Enumerable.Repeat(.125f,1920).ToArray());
            var before=File.ReadAllBytes(output);
            using(var held=File.Open(output,FileMode.Open,FileAccess.Read,FileShare.Read)){
                try{media.Export(p,output);throw new Exception("Replaced a locked WAV");}
                catch(IOException e)when(e.HResult==unchecked((int)0x80070020)){}
            }
            Check(before.SequenceEqual(File.ReadAllBytes(output)),"Locked destination changed");
            var work=new OfflineWork();
            work.Close();
            try{media.Export(p,output,work);throw new Exception("Published cancelled WAV");}
            catch(OperationCanceledException){}
            Check(before.SequenceEqual(File.ReadAllBytes(output)),"Cancelled export changed WAV");
            Check(Directory.GetFiles(Path.GetDirectoryName(output),".relay-*.tmp").Length==0,"Left staged WAV");
            Check(!before.SequenceEqual(Export(p,960)),"Released WAV did not update");
            Console.WriteLine("PASS locked and cancelled WAV preserve destination, clear staging and allow a fresh export");
        }
        static void Damaged(){
            var p=Store(new float[8192]);
            var before=Export(p,4096);
            foreach(int length in new[]{4096,4095,4097}){
                byte[] raw=new byte[8*length];raw[2]=32;
                File.WriteAllBytes(p.File,raw);
                try{media.Export(p,output);throw new Exception("Accepted altered audio");}
                catch(IOException){}
                Check(before.SequenceEqual(File.ReadAllBytes(output)),"Changed source replaced WAV");
            }
            Console.WriteLine("PASS altered, truncated and extended source cannot replace an existing WAV");
        }
        static void WarmEdits(){
            // The paired times share six-decimal strings but select adjacent
            // frames. Moving both edges keeps the same byte count.
            foreach(var pair in new[]{
                new { Start=1000.49, End=1996d, Begin=1000.51, Limit=1996d, Marker=2000 },
                new { Start=1001d, End=1996.51, Begin=1001d, Limit=1996.49, Marker=3993 },
                new { Start=1000.49, End=1996.49, Begin=1000.51, Limit=1996.51, Marker=2000 }
            }){
                var samples=new float[4096*2];samples[pair.Marker]=.9375f;
                var old=Store(samples);old.Reverse=true;
                old.Start=pair.Start/Hz;old.End=pair.End/Hz;
                var next=old.Clone();next.Start=pair.Begin/Hz;next.End=pair.Limit/Hz;
                Controller.Sanitize(old);Controller.Sanitize(next);
                int before=(int)(Math.Round(pair.End)-Math.Round(pair.Start));
                int after=(int)(Math.Round(pair.Limit)-Math.Round(pair.Begin));
                string path=media.Prepared(old);
                var warm=Export(old,before);
                Check(warm.Skip(44).Any(value=>value!=0),"Prior export did not include its marker");
                var current=Export(next,after);
                Check(current.Skip(44).All(value=>value==0),"WAV exposed an excluded marker");
                Check(Media.Version(old)!=Media.Version(next),"Distinct frame windows share a cache key");
                string prepared=media.Prepared(next);
                Check(new FileInfo(prepared).Length==8L*after&&File.ReadAllBytes(prepared).All(x=>x==0),
                      "Prepared playback exposed an excluded marker");
                if(before==after){
                    // A stale render can have exactly the requested length.
                    // Export must still read the selected source samples.
                    File.Copy(path,prepared,true);
                    Check(current.SequenceEqual(Export(next,after)),"WAV trusted a stale playback render");
                }
            }
            var a=Store(new float[4096*2]);var b=a.Clone();
            a.Speed=.77777741;b.Speed=.77777742;
            Check(Media.Version(a)!=Media.Version(b),"Rounded speed cache collision");
            a.Speed=b.Speed=1;a.Pitch=7.11111141;b.Pitch=7.11111142;
            Check(Media.Version(a)!=Media.Version(b),"Rounded pitch cache collision");
            Console.WriteLine("PASS warm start, end and equal-length edits excluded both markers, speed and pitch keys differ");
        }
        static void Reference(int frames,int begin,int length){
            var samples=new float[2*frames];
            for(int i=0;i<frames;i++){
                bool inside=i>=begin&&i<begin+length;
                samples[2*i]=inside?(1+i%89)/1024f:.875f;
                samples[2*i+1]=inside?-(1+i%113)/1024f:-.9375f;
            }
            var p=Store(samples);
            p.Start=(begin-.37)/Hz;p.End=(begin+length+.41)/Hz;
            p.Mode="Loop";p.LoopCrossfadeMs=12.5;p.Pan=.25;p.GainDb=-3;
            var cropped=new float[2*length];
            Array.Copy(samples,2*begin,cropped,0,cropped.Length);
            var expected=Store(cropped);
            int count=0;
            foreach(bool reverse in new[]{false,true})
            foreach(double speed in new[]{.25,.737,1,1.361,4})
            foreach(double pitch in new[]{-12d,0,7.823,12})
            foreach(double fade in new[]{0d,3.75}){
                p.Reverse=reverse;p.Speed=speed;p.Pitch=pitch;p.FadeInMs=fade;p.FadeOutMs=fade*2;
                Controller.Sanitize(p);
                var control=p.Clone();
                control.Hash=expected.Hash;control.File=expected.File;control.Duration=expected.Duration;
                control.Start=control.End=0;control.Mode="Restart";control.LoopCrossfadeMs=0;
                int n=(int)Math.Round(length/speed);
                var result=Export(p,n);
                Check(result.SequenceEqual(Export(control,n)),"Cropped reference differs for "+speed+" / "+pitch+" / "+reverse);
                if(fade>0)Check(BitConverter.ToInt32(result,44)==0&&BitConverter.ToInt32(result,result.Length-4)==0,"Fade endpoint");
                ++count;
            }
            Check(Media.Digest(p.File)==p.Hash,"Export modified the stored source");
            Console.WriteLine("PASS "+count+" WAV comparisons with cropped controls from "+frames+" frames, selection "+length);
        }
        [STAThread] public static int Main(){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ExportBoundary-"+Guid.NewGuid().ToString("N"));
            try{
                media=new Media(root);output=Path.Combine(root,"export.wav");
                Reference(4096,517,961);
                Reference(32*Hz,31*Hz+117,8193);
                WarmEdits();
                Tiny();
                Locked();
                Damaged();
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
            finally{if(Directory.Exists(root))Directory.Delete(root,true);}
        }
    }
}
