using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Relay
{
    internal sealed partial class Media
    {
        internal static string StreamHash(FileStream file,OfflineWork work,CancellationToken cancel){
            using(var sha=SHA256.Create()){
                var buffer=new byte[128*1024];
                int n;
                while((n=file.Read(buffer,0,buffer.Length))>0){
                    cancel.ThrowIfCancellationRequested();
                    work?.Checkpoint(cancel);
                    sha.TransformBlock(buffer,0,n,buffer,0);
                }
                sha.TransformFinalBlock(Array.Empty<byte>(),0,0);
                return BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();
            }
        }
        internal static void VerifySource(FileStream file,string expected,OfflineWork work,CancellationToken cancel){
            if(StreamHash(file,work,cancel)!=expected)throw new IOException("Asset failed verification.");
            file.Position=0;
        }

        // Export and preview render only the selected source window. A playback
        // cache hit must never substitute another edit or an older, longer cut.
        internal int WriteSelection(Pad p,Stream output,bool wave,OfflineWork work,CancellationToken cancel){
            CheckTrim(p);
            cancel.ThrowIfCancellationRequested();
            using(var input=File.OpenRead(Content(p.Hash))){
                VerifySource(input,p.Hash,work,cancel);
                return WriteWindow(p,input,output,wave,work,cancel);
            }
        }

        // The pack writer keeps one verified read-only handle per source
        // group. Every cut uses its own absolute position on that handle.
        internal static int WriteWindow(Pad p,FileStream input,Stream output,bool wave,OfflineWork work,CancellationToken cancel){
            using(var writer=new BinaryWriter(output,Encoding.ASCII,true)){
                if(input.Length%8!=0)throw new InvalidDataException("Invalid audio length.");
                int length=SelectionFrames(p,input.Length/8,out int start,out int count);
                if(input.Length/8!=(long)Math.Round(p.Duration*Hz))
                    throw new InvalidDataException("Check the trim and length of this sound.");
                input.Position=(long)start*8;
                float[] rendered=null;
                if(Baked(p)){
                    var src=ReadFrames(input,count,cancel);
                    rendered=Transform(p,src,count,length,length,cancel);
                }
                if(wave){
                    uint size=checked((uint)length*4);
                    writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(36u+size);
                    writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);
                    writer.Write((short)1);writer.Write((short)2);writer.Write(Hz);writer.Write(Hz*4);
                    writer.Write((short)4);writer.Write((short)16);
                    writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(size);
                }
                var raw=new byte[65536];
                var samples=new float[16384];
                short[] pcm=wave?new short[16384]:null;
                double gain=Gain(p),left=Math.Min(1,1-p.Pan),right=Math.Min(1,1+p.Pan);
                for(int done=0;done<length;){
                    cancel.ThrowIfCancellationRequested();
                    work?.Checkpoint(cancel);
                    int n=Math.Min(8192,length-done);
                    if(rendered==null){
                        for(int offset=0;offset<n*8;){
                            int got=input.Read(raw,offset,n*8-offset);
                            if(got==0)throw new EndOfStreamException();
                            offset+=got;
                        }
                        Buffer.BlockCopy(raw,0,samples,0,n*8);
                    }else Array.Copy(rendered,done*2,samples,0,n*2);
                    for(int j=0;j<n;j++){
                        int t=done+j;
                        double ramp=Math.Min(1,Math.Min(p.FadeInMs>0?t/(48*p.FadeInMs):1,
                            p.FadeOutMs>0?(length-1-t)/(48*p.FadeOutMs):1));
                        for(int ch=0;ch<2;ch++){
                            int i=j*2+ch;
                            if(!(Math.Abs(samples[i])<=32))throw new InvalidDataException("Invalid audio samples.");
                            double value=Wire.Clamp(samples[i]*gain*(ch==0?left:right)*ramp,-1,1);
                            if(wave)pcm[i]=(short)Math.Round(value*32767);
                            else samples[i]=(float)value;
                        }
                    }
                    int bytes=n*(wave?4:8);
                    Buffer.BlockCopy(wave?(Array)pcm:samples,0,raw,0,bytes);
                    writer.Write(raw,0,bytes);
                    done+=n;
                }
                return length;
            }
        }

        public void Export(Pad p,string path,OfflineWork work=null){
            var temp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),".relay-"+Guid.NewGuid().ToString("N")+".tmp");
            try{
                using(var output=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    WriteSelection(p,output,true,work,default);
                work?.Checkpoint();
                if(!File.Exists(path)){File.Move(temp,path);return;}
                // ReplaceFile error 1175 leaves both names intact. Retry only
                // that failure and keep using the completed temporary WAV.
                for(int retry=0;;retry++){
                    try{File.Replace(temp,path,null);break;}
                    catch(IOException e)when(e.HResult==unchecked((int)0x80070497)&&retry<3){
                        Thread.Sleep(10<<retry);
                        work?.Checkpoint();
                    }
                }
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
