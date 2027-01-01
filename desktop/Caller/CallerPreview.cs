using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    internal sealed class CallerResult
    {
        public Pad Variant;
        public float[] Samples;
        public double FoldLoss, GateClosed;
        public bool UsedOpus;
        public int EncodedBytes;
    }

    // Offline only. All audio passed to FFmpeg and the isolated voice worker uses
    // standard streams. Never selects a capture, mixer, render or network device.
    internal static class CallerRenderer
    {
        internal static readonly string[] Modes={"Mono fold-down","Phone · 300–3,400 Hz","Voice gate","Opus · 16 kb/s","Opus · 24 kb/s","Opus · 48 kb/s","Gate + Opus · 16 kb/s"};
        internal static bool Gated(int mode){return mode==2||mode==6;}
        internal static string Codec=>Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayCodec.exe");
        internal static bool HasOpus=>File.Exists(Codec)||FindFfmpeg()!=null;
        internal static string FindFfmpeg()
        {
            foreach(var part in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
                string dir=part.Trim(' ','"');
                if(dir.Length<3||dir[1]!=':'||(dir[2]!='\\'&&dir[2]!='/'))continue;
                try{
                    string path=Path.Combine(dir,"ffmpeg.exe");
                    if(File.Exists(path))return path;
                }catch(ArgumentException){}
            }
            return null;
        }
        internal static byte[] Pipe(string exe,string args,byte[] input,int limit,CancellationToken cancel,string profileRoot=null)
        {
            return StreamPipe(exe,args,sink=>sink.Write(input,0,input.Length),limit,cancel,profileRoot);
        }
        internal static byte[] StreamPipe(string exe,string args,Action<Stream> send,int limit,CancellationToken cancel,string profileRoot=null)
        {
            cancel.ThrowIfCancellationRequested();
            using(var child=new Process()){
                child.StartInfo=new ProcessStartInfo(exe,args){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
                    RedirectStandardOutput=true,RedirectStandardError=true,
                    WorkingDirectory=Path.GetDirectoryName(exe)
                };
                if(profileRoot!=null)child.StartInfo.EnvironmentVariables["RELAY_DATA"]=profileRoot;
                child.Start();
                Action terminate=()=>{try{if(!child.HasExited)child.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}};
                using(cancel.Register(terminate))
                using(var output=new MemoryStream(Math.Min(limit,576000))){
                    var err=child.StandardError.ReadToEndAsync();
                    var write=Task.Run(()=>{
                        try{using(var sink=child.StandardInput.BaseStream)send(sink);}
                        catch{terminate();throw;}
                    });
                    var read=Task.Run(()=>{
                        var bytes=new byte[65536];int n;
                        try{
                            using(var source=child.StandardOutput.BaseStream)
                            while((n=source.Read(bytes,0,bytes.Length))>0){
                                if(output.Length+n>limit){terminate();throw new InvalidDataException("Unexpected audio output length.");}
                                output.Write(bytes,0,n);
                            }
                        }finally{Array.Clear(bytes,0,bytes.Length);}
                    });
                    bool finished=child.WaitForExit(60000);
                    if(!finished){terminate();child.WaitForExit();}
                    try{
                        try{Task.WaitAll(write,read);}
                        catch(AggregateException)when(child.ExitCode!=0){/* Report worker diagnostics below. */}
                        cancel.ThrowIfCancellationRequested();
                        if(!finished)throw new TimeoutException("The selected conversion exceeded one minute.");
                        if(child.ExitCode!=0){
                            var why=err.GetAwaiter().GetResult().Trim();
                            if(why.Length>240)why=why.Substring(0,240);
                            throw new InvalidDataException(why.Length>0?why:"The selected conversion failed.");
                        }
                        return output.ToArray();
                    }finally{Array.Clear(output.GetBuffer(),0,(int)output.Length);}
                }
            }
        }
        static byte[] Bytes(float[] mono)
        {
            var bytes=new byte[mono.Length*4];Buffer.BlockCopy(mono,0,bytes,0,bytes.Length);return bytes;
        }
        internal static void Voice(float[] mono,int voice,Settings options,CancellationToken cancel,bool cuda=false,string profileRoot=null,bool detailedPitch=false)
        {
            string worker=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayNeural.exe");
            if(!File.Exists(worker))throw new FileNotFoundException("RelayNeural.exe is missing from this installation.");
            string args=(detailedPitch?"--studio-render ":"--render ")+voice+" "+Wire.F(options.Amount)+" "+Wire.F(options.Pitch)+" "+Wire.F(options.Tone)+" "+Wire.F(options.Room);
            string rack=RackPatch.ForVoice(options,voice);
            if(voice>=21&&voice<=24)args+=" "+(options.VoiceStudio?"1":"0")+" "+Wire.F(options.VoiceFormant)+(cuda?" cuda":" cpu");
            else if(rack!="-")args+=" 0 0 cpu";
            if(rack!="-")args+=" "+rack;
            var source=Bytes(mono);
            byte[] pcm=null;
            try{
                pcm=Pipe(worker,args,source,mono.Length*4,cancel,profileRoot);
                if(pcm.Length!=mono.Length*4)throw new InvalidDataException("Unexpected voice render length.");
                Buffer.BlockCopy(pcm,0,mono,0,pcm.Length);
            }finally{
                Array.Clear(source,0,source.Length);
                if(pcm!=null)Array.Clear(pcm,0,pcm.Length);
            }
        }
        static int Opus(float[] mono,int rate,CancellationToken cancel)
        {
            if(File.Exists(Codec)){
                var input=Bytes(mono);
                byte[] result=null;
                try{
                    result=Pipe(Codec,"--caller-opus "+rate.ToString(CultureInfo.InvariantCulture),input,input.Length+4,cancel);
                    if(result.Length!=input.Length+4)throw new InvalidDataException("Unexpected Opus duration.");
                    int payload=BitConverter.ToInt32(result,input.Length);
                    if(payload<=0)throw new InvalidDataException("No Opus packets were produced.");
                    Buffer.BlockCopy(result,0,mono,0,input.Length);
                    return payload;
                }finally{
                    Array.Clear(input,0,input.Length);
                    if(result!=null)Array.Clear(result,0,result.Length);
                }
            }
            string ff=FindFfmpeg();
            if(ff==null)throw new IOException("Opus needs FFmpeg with libopus on PATH. Mono, Phone and Voice gate work offline without it.");
            const string flags="-nostdin -hide_banner -loglevel error -protocol_whitelist pipe ";
            var encoded=Pipe(ff,flags+"-f f32le -ar 48000 -ac 1 -i pipe:0 -map 0:a:0 -c:a libopus -application voip -frame_duration 20 -b:a "+rate+"k -vbr on -f opus pipe:1",
                Bytes(mono),mono.Length*4+65536,cancel);
            if(encoded.Length<64)throw new InvalidDataException("No Opus packets were produced.");
            var decoded=Pipe(ff,flags+"-f ogg -i pipe:0 -map 0:a:0 -ac 1 -ar 48000 -f f32le pipe:1",
                encoded,mono.Length*4+4096,cancel);
            if(decoded.Length<4||decoded.Length%4!=0||Math.Abs(decoded.Length-mono.Length*4)>4096)
                throw new InvalidDataException("Unexpected Opus duration.");
            int bytes=Math.Min(mono.Length*4,decoded.Length);
            Buffer.BlockCopy(decoded,0,mono,0,bytes);
            for(int i=bytes/4;i<mono.Length;i++)mono[i]=0;
            return encoded.Length;
        }
        static double Fold(float[] samples,float[] mono,Pad pad)
        {
            double gain=Media.Gain(pad),left=0,right=0,mid=0;
            for(int i=0;i<mono.Length;i++){
                double fadeIn=pad.FadeInMs>0?i/(48*pad.FadeInMs):1;
                double fadeOut=pad.FadeOutMs>0?(mono.Length-1-i)/(48*pad.FadeOutMs):1;
                // Live B1 ignores the monitor-only pan and multiplies overlapping fades.
                double k=gain*Math.Min(1,fadeIn)*Math.Min(1,fadeOut);
                double l=samples[2*i]*k,r=samples[2*i+1]*k;
                if(!(Math.Abs(l)<256&&Math.Abs(r)<256))throw new InvalidDataException("Invalid audio sample.");
                left+=l*l;right+=r*r;
                var m=(l+r)*.5;
                mid+=m*m;
                mono[i]=(float)Wire.Clamp(m,-1,1);
            }
            return left+right<1e-12?0:Media.Db(Math.Sqrt(2*mid/(left+right)));
        }
        static void Phone(float[] mono)
        {
            // Cascaded high-pass and low-pass sections with gentle saturation.
            double low=0,low2=0,top=0,top2=0;
            double hiPass=1-Math.Exp(-2*Math.PI*300/48000);
            double loPass=1-Math.Exp(-2*Math.PI*3400/48000);
            for(int i=0;i<mono.Length;++i){
                double x=mono[i];low+=hiPass*(x-low);x-=low;
                low2+=hiPass*(x-low2);x-=low2;
                top+=loPass*(x-top);top2+=loPass*(top-top2);
                mono[i]=(float)Math.Tanh(top2*1.28);
            }
        }
        static double Gate(float[] mono,double thresholdDb)
        {
            double threshold=Media.Ratio(thresholdDb),gate=0;
            int hold=0,closed=0;
            for(int start=0;start<mono.Length;start+=480){
                int end=Math.Min(start+480,mono.Length);
                double rms=0;
                for(int i=start;i<end;++i)rms+=mono[i]*mono[i];
                rms=Math.Sqrt(rms/(end-start));
                if(rms>threshold)hold=12;
                else if(rms<threshold*.71&&hold>0)hold--;
                double target=hold>0?1:0;
                if(hold==0)closed+=end-start;
                for(int i=start;i<end;++i){
                    gate+=(target-gate)*(target>gate?.009:.00095);
                    mono[i]*=(float)gate;
                }
            }
            return (double)closed/mono.Length;
        }
        internal static CallerResult ForReview(CallerResult source,int mode,CancellationToken cancel)
        {
            if(mode<0||mode>=Modes.Length)throw new ArgumentOutOfRangeException();
            cancel.ThrowIfCancellationRequested();
            var pcm=(float[])source.Samples.Clone();
            var mono=new float[pcm.Length/2];
            var dry=new Pad{FadeInMs=0,FadeOutMs=0,Normalize=false,GainDb=0};
            Fold(pcm,mono,dry);
            if(mode==1)Phone(mono);
            if(Gated(mode))Gate(mono,-36);
            if(mode>=3)Opus(mono,mode==4?24:mode==5?48:16,cancel);
            cancel.ThrowIfCancellationRequested();
            for(int i=0;i<mono.Length;i++)pcm[i*2]=pcm[i*2+1]=(float)Wire.Clamp(mono[i],-1,1);
            return ReviewTake.Analyse(pcm,Modes[mode]);
        }
        internal static CallerResult Render(Media media,Pad pad,int mode,double threshold,int voice,Settings options,CancellationToken cancel)
        {
            if(mode<0||mode>=Modes.Length||voice<0||voice>=Controller.Voices.Length||!(threshold>=-72&&threshold<=-6))
                throw new ArgumentOutOfRangeException("Caller settings");
            if(pad.Missing)throw new InvalidDataException("Relink this sound before rendering.");
            cancel.ThrowIfCancellationRequested();
            var pcm=media.Render(pad);
            var mono=new float[pcm.Length/2];
            var result=new CallerResult{Samples=pcm};
            result.FoldLoss=Fold(pcm,mono,pad);
            if(voice!=0)Voice(mono,voice,options,cancel);
            if(mode==1)Phone(mono);
            if(Gated(mode))result.GateClosed=Gate(mono,threshold);
            if(mode>=3){
                int rate=mode==4?24:mode==5?48:16;
                result.EncodedBytes=Opus(mono,rate,cancel);
                result.UsedOpus=true;
            }
            cancel.ThrowIfCancellationRequested();
            for(int i=0;i<mono.Length;++i){
                if(!((Math.Abs(mono[i]))<=8))throw new InvalidDataException("The converted samples are invalid.");
                pcm[i*2]=pcm[i*2+1]=(float)Wire.Clamp(mono[i],-1,1);
            }
            string suffix=" · "+(voice==0?"":Controller.Voices[voice]+" · ")+Modes[mode];
            string name=pad.Name??"Sound";
            var v=new Pad{Name=Media.SafeName(name.Substring(0,Math.Min(128-suffix.Length,name.Length))+suffix),
                Duration=mono.Length/48000.0,Board=pad.Board,Color=pad.Color,Transcript=pad.Transcript,
                Tags="caller mono "+(result.UsedOpus?"opus ":"")+(voice==0?"":Controller.Voices[voice]),
                FadeInMs=0,FadeOutMs=0};
            Media.Analyse(v,pcm);
            result.Variant=v;
            return result;
        }
    }

    public partial class Controller
    {
        internal Task<CallerResult> RenderCaller(Pad source,int mode,double db,int voice,CancellationToken cancel)
        {
            var draft=source.Clone();
            var knobs=new Settings{Pitch=Settings.Pitch,Amount=Settings.Amount,Tone=Settings.Tone,Room=Settings.Room,
                VoiceStudio=Settings.VoiceStudio,VoiceFormant=Settings.VoiceFormant,
                RackEnabled=Settings.RackEnabled,RackData=Settings.RackData};
            return Task.Run(()=>CallerRenderer.Render(media,draft,mode,db,voice,knobs,cancel),cancel);
        }
        internal async Task<Pad> SaveCaller(CallerResult result)
        {
            var draft=result.Variant.Clone();
            string board=Boards.Contains(draft.Board)?draft.Board:Destination();
            var pad=await Task.Run(()=>media.Store(result.Samples,draft.Name,board,""));
            if(closing)return null;
            pad.Color=draft.Color;pad.Tags=draft.Tags;pad.Transcript=draft.Transcript;pad.FadeInMs=pad.FadeOutMs=0;
            Sanitize(pad);
            Append(new List<Pad>{pad},Boards.Contains(board)?board:Destination());
            return Pads.Contains(pad)?pad:null;
        }
        internal async Task PreviewCaller(CallerResult result,bool review=false,bool headphones=false)
        {
            // Dedicated cache key and fixed preview flag prevent caller drafts from
            // changing a live pad, activating a scene or being sent to a live bus.
            if(!State.Attached||connecting||RouteKey()!=connectedRoute)
                throw new InvalidOperationException("Connect a monitor to hear the private preview.");
            if(PrivateScene)CancelScene();
            int key=review?CheckKey:999999998;
            int me=++nextToken;
            if(me>=1000000000){nextToken=1;me=1;}
            CancelShareRender();
            int generation=revision,seq=++previewSeq;
            previewToken=me;
            Func<bool> valid=()=>!closing&&!connecting&&State.Attached&&RouteKey()==connectedRoute&&revision==generation&&seq==previewSeq&&(!headphones||HeadphoneReady)&&(!review||reviewPlayback&&!State.Armed&&!State.Muted&&!CheckingMix);
            await loading.WaitAsync();
            string file=review?CheckFile(".f32"):media.Temp(".f32");
            try{
                if(!valid())return;
                await Task.Run(()=>{
                    var samples=result.Samples;
                    using(var f=File.Open(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        byte[] bytes=new byte[65536];
                        for(int offset=0;offset<samples.Length*4;offset+=bytes.Length){
                            int n=Math.Min(bytes.Length,samples.Length*4-offset);
                            Buffer.BlockCopy(samples,offset,bytes,0,n);f.Write(bytes,0,n);
                        }
                    }
                });
                if(!valid())return;
                await loader.Send("LOAD",key,file);
                if(!valid())return;
                await engine.Send("PLAY",key,me,1,0,1,0,0,0,0,0,0,1);
                if(!valid()){await Send("RELEASE",me);return;}
                var temp=result.Variant.Clone();temp.Id=key;
                entries[me]=new Instance{Pad=temp,Token=me,Preview=true,Time=time.ElapsedMilliseconds};
                Meters?.Invoke();
            }finally{
                if(previewToken==me&&!entries.ContainsKey(me))previewToken=0;
                loading.Release();
                if(File.Exists(file))File.Delete(file);
            }
        }
    }
}
