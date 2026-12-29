// Offline comparison against the real production renderer. Only the reference
// Prepared call is allowed to create a cached render in this private fixture.
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Relay
{
    internal static class MediaPrefixTests
    {
        const int cap=153600;
        static Media media;
        static int matched;
        static void Check(bool ok,string label){
            if(!ok)throw new Exception("FAIL "+label);
        }
        static void Reject<T>(Action action,string label) where T:Exception{
            try{action();}catch(T){return;}
            throw new Exception("FAIL accepted "+label);
        }
        static float[] Source(int frames){
            uint x=8943;
            var raw=new float[frames*2];
            for(int i=0;i<raw.Length;++i){
                x=unchecked(x*1664525u+1013904223u);
                raw[i]=((x>>12)-524288f)/524288f;
            }
            return raw;
        }
        static void EmptyCache(){
            Check(!Directory.EnumerateFileSystemEntries(media.Work).Any(),"audition wrote to cache");
        }
        static void Compare(Pad p,string label){
            var samples=media.ScenePrefix(p,out int total,CancellationToken.None);
            EmptyCache();
            bool baked=Media.Baked(p);
            string path=media.Prepared(p);
            try{
                using(var file=File.OpenRead(path)){
                    long begin=baked?0:(long)Math.Round(p.Start*Media.Hz);
                    long end=baked||p.End==0?file.Length/8:Math.Min(file.Length/8,(long)Math.Round(p.End*Media.Hz));
                    Check(total==end-begin&&samples.Length==Math.Min(cap,total)*2,label+" dimensions");
                    file.Position=begin*8;
                    var actual=new byte[samples.Length*4];
                    Buffer.BlockCopy(samples,0,actual,0,actual.Length);
                    var expected=new BinaryReader(file).ReadBytes(actual.Length);
                    Check(actual.SequenceEqual(expected),label+" bit comparison");
                    ++matched;
                }
            }finally{if(baked)File.Delete(path);}
        }
        static void Edits(Pad original){
            var p=original.Clone();
            Compare(p,"plain");
            p.Start=.107638;p.End=17.006782;
            Compare(p,"fractional trim");
            p.End=0;
            Compare(p,"open trim");
            p.End=17.106782;
            foreach(var reverse in new[]{false,true}){
                p.Reverse=reverse;
                foreach(var speed in new[]{.25,.718,1,1.6789,4}){
                    p.Speed=speed;
                    foreach(var pitch in new[]{-12,0,7.823,12}){
                        p.Pitch=pitch;
                        Compare(p,"reverse="+reverse+" speed="+speed+" pitch="+pitch);
                    }
                }
            }
            p.Speed=1;p.Pitch=-5.7;
            foreach(int n in new[]{1,2,47,400,480,959,960,961,1440,1441,cap-1,cap,cap+1,cap+479,cap+960}){
                p.Start=112d/Media.Hz;p.End=(112d+n)/Media.Hz;
                Compare(p,"edge "+n);
            }
            p.Speed=.999991;p.Pitch=0;
            Compare(p,"near-unity reverse rounded up by one frame");
            Check(Media.Digest(media.Content(original.Hash))==original.Hash,"source unchanged");
            Console.WriteLine("PASS "+matched+" bit-exact prefixes and full lengths vs Prepared with trims, tiny clips, seams, reverse, pitch and speed");
        }
        // A second handle cannot read through this lock. The maximum source
        // window is 613633 frames including the grain and interpolation guard.
        static void Bounded(Pad original){
            var p=original.Clone();
            string path=media.Content(p.Hash);
            p.Speed=4;p.Pitch=12;
            using(var guard=File.OpenRead(path)){
                foreach(bool reverse in new[]{true,false}){
                    p.Reverse=reverse;
                    long at=reverse?0:615000L*8;
                    long bytes=guard.Length-615000L*8;
                    guard.Lock(at,bytes);
                    try{
                        Reject<IOException>(()=>{using(var r=File.OpenRead(path)){r.Position=at;r.ReadByte();}},"read through source lock");
                        var prefix=media.ScenePrefix(p,out int total,CancellationToken.None);
                        Check(prefix.Length==cap*2&&total>cap,"bounded read");
                    }finally{guard.Unlock(at,bytes);}
                }
            }
            EmptyCache();
            var cache=Path.Combine(media.Work,Media.Version(p)+".f32");
            File.WriteAllBytes(cache,new byte[]{3,1,4,1,5});
            using(var occupied=File.Open(cache,FileMode.Open,FileAccess.Read,FileShare.None))
                Check(media.ScenePrefix(p,out _,CancellationToken.None).Length==cap*2,"no cache dependency");
            Check(File.ReadAllBytes(cache).SequenceEqual(new byte[]{3,1,4,1,5}),"existing cache preserved");
            File.Delete(cache);
            Console.WriteLine("PASS locked unread ranges at maximum speed and pitch, both directions, no cache access");
        }
        // Sparse files let a tiny fixture exercise offsets beyond 4 GiB.
        [DllImport("kernel32.dll")]
        static extern bool DeviceIoControl(SafeFileHandle file,uint operation,IntPtr input,int inputSize,
            IntPtr output,int outputSize,out int returned,IntPtr overlapped);
        static void LongSource(){
            var p=new Pad{Hash=new string('b',64)};
            string path=media.Content(p.Hash);
            long bytes;
            using(var f=File.Create(path)){
                const uint setSparse=0x900c4;
                bool sparse=DeviceIoControl(f.SafeFileHandle,setSparse,IntPtr.Zero,0,IntPtr.Zero,0,out _,IntPtr.Zero);
                bytes=sparse?Media.MaxAsset:Media.MaxBytes+4096L;
                f.SetLength(bytes);
                var b=new byte[cap*8];
                Buffer.BlockCopy(Source(cap),0,b,0,b.Length);
                f.Write(b,0,b.Length);f.Position=bytes-b.Length;f.Write(b,0,b.Length);
            }
            Compare(p,"long plain");
            p.Reverse=true;
            Reject<InvalidDataException>(()=>media.ScenePrefix(p,out _,default),"oversized transformation");
            p.Reverse=false;p.Speed=.25;p.Start=2;p.End=102;
            Reject<InvalidDataException>(()=>media.ScenePrefix(p,out _,default),"oversized transformed output");
            p.Start=(bytes/8-cap+31)/(double)Media.Hz;p.End=0;p.Speed=1;
            Compare(p,"long tail");
            p.Reverse=true;p.Speed=.43;p.Pitch=4.72;
            Compare(p,"long reversed tail");
            if(bytes==Media.MaxAsset){
                using(var f=File.OpenWrite(path))f.SetLength(bytes+8);
                Reject<InvalidDataException>(()=>media.ScenePrefix(p,out _,default),"over four hours");
            }
            File.Delete(path);
            Console.WriteLine("PASS "+(bytes/8)+"-frame raw source, tail trim, reversed pitched tail and transform limits");
        }
        static void Invalid(Pad original){
            Reject<OperationCanceledException>(()=>media.ScenePrefix(original,out _,new CancellationToken(true)),"cancelled request");
            foreach(var edit in new Action<Pad>[]{
                p=>p.Hash="../invalid",p=>p.Start=double.NaN,p=>p.End=double.PositiveInfinity,
                p=>p.Start=-1,p=>p.End=-1,p=>p.Pitch=12.01,p=>p.Pitch=double.NaN,
                p=>p.Speed=.24,p=>p.Speed=double.NaN,p=>p.Speed=4.01,
                p=>{p.Start=1;p.End=.5;},p=>{p.End=1d/Media.Hz;p.Speed=4;}
            }){
                var p=original.Clone();edit(p);
                Reject<InvalidDataException>(()=>media.ScenePrefix(p,out _,default),"invalid edit");
            }
            var bad=new Pad{Hash=new string('d',64)};
            string path=media.Content(bad.Hash);
            foreach(var b in new[]{new byte[0],new byte[9],BitConverter.GetBytes(double.NaN),
                BitConverter.GetBytes(float.PositiveInfinity).Concat(new byte[4]).ToArray(),
                BitConverter.GetBytes(-33f).Concat(new byte[4]).ToArray()}){
                File.WriteAllBytes(path,b);
                Reject<InvalidDataException>(()=>media.ScenePrefix(bad,out _,default),"malformed source");
            }
            EmptyCache();
            Console.WriteLine("PASS cancellation, corrupt samples, misaligned sources, invalid trims and transform values");
        }
        public static int Main(){
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            try{
                media=new Media(root);
                var pad=media.Store(Source(861573),"Synthetic","Test","");
                Edits(pad);Bounded(pad);LongSource();Invalid(pad);
                Console.WriteLine("PASS "+matched+" exact comparisons, no residual cache files");
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
            finally{if(Directory.Exists(root))Directory.Delete(root,true);}
        }
    }
}
