// Real scan and render processes. No installation, user media, microphones or live endpoints.
using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace Relay
{
    internal static class VstTests
    {
        static void Check(bool success,string label)
        {
            if(!success)throw new Exception("FAIL "+label);
            Console.WriteLine("PASS "+label);
        }
        static void Expect<T>(Action action,string label) where T:Exception
        {
            try{action();}catch(T){Check(true,label);return;}
            throw new Exception("FAIL "+label);
        }
        static void Mode(string value){Environment.SetEnvironmentVariable("RELAY_VST_FIXTURE",value);}
        static void Run(string root,string fixture)
        {
            var none=CancellationToken.None;
            var media=new Media(root);
            var samples=new float[2*48577];
            for(int i=0;i<samples.Length/2;i++){
                samples[i*2]=(float)(.45*Math.Cos(i*.041));
                samples[i*2+1]=(float)(-.16*Math.Cos(i*.019));
            }
            var pad=media.Store(samples,"Source","Effects","");
            pad.FadeInMs=pad.FadeOutMs=0;
            Mode(null);
            var fx=VstWorker.Inspect(media,fixture,none);
            Check(fx.Name=="Relay Test Gain"&&fx.Latency==17&&fx.Controls.Count==1&&fx.Controls[0].Id==101&&
                fx.Controls[0].Name=="Level"&&fx.Controls[0].Value==.5,"VST3 factory + stereo buses + generic parameter + latency");
            var baseline=VstWorker.Render(media,pad,fx,1,0,none);
            Check(baseline.Samples.Length==samples.Length&&baseline.Samples.SequenceEqual(samples.Select(x=>x*.5f)),
                "both channels sample-exact, 17-frame delay removed, non-aligned final block");
            fx.Controls[0].Value=.25;
            var half=VstWorker.Render(media,pad,fx,.5,.1,none);
            Check(half.Samples.Length==samples.Length+9600&&
                half.Samples.Take(samples.Length).Zip(samples,(y,x)=>Math.Abs(y-x*.625)<1e-6).All(x=>x)&&
                half.Samples.Skip(samples.Length).All(x=>x==0),"automation point, aligned wet/dry, 100 ms tail");
            pad.Start=.01;pad.End=.05;pad.Reverse=true;pad.FadeInMs=3;pad.FadeOutMs=4;
            var dry=VstWorker.Render(media,pad,fx,0,0,none);
            Check(dry.Samples.Length==3840&&dry.Samples.First()==0&&dry.Samples.Last()==0&&
                dry.Samples[600]==samples[(2400-301)*2],"trim, reverse and pad fades applied before processing");
            Mode("mono");
            Expect<InvalidDataException>(()=>VstWorker.Inspect(media,fixture,none),"incompatible mono bus refused");
            Mode("nan");
            Expect<InvalidDataException>(()=>VstWorker.Render(media,pad,fx,1,0,none),"non-finite output refused");
            Mode("latency");
            Expect<InvalidDataException>(()=>VstWorker.Render(media,pad,fx,1,0,none),"changing delay refused");
            Mode("hang");
            Expect<TimeoutException>(()=>VstWorker.Render(media,pad,fx,1,0,none,300),"hung process terminated on deadline");
            using(var cancel=new CancellationTokenSource(250))
                Expect<OperationCanceledException>(()=>VstWorker.Render(media,pad,fx,1,0,cancel.Token),"cancel terminates hung process");
            Mode("crash");
            Expect<InvalidOperationException>(()=>VstWorker.Render(media,pad,fx,1,0,none,12000),"unhandled native exception contained in child");
            Mode(null);
            Check(VstWorker.Render(media,pad,fx,1,0,none).Samples.Length==3840,"fresh render after crash");
            fx.Hash="changed";
            Expect<InvalidDataException>(()=>VstWorker.Render(media,pad,fx,1,0,none),"replaced plugin requires new scan");
            Check(!Directory.EnumerateFiles(media.Work).Any()&&Directory.EnumerateFiles(media.Files).Count()==1&&
                Media.Digest(pad.File)==pad.Hash,"temporary files cleaned and source preserved");
        }
        public static int Main(string[] args)
        {
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"VST test "+Guid.NewGuid().ToString("N"));
            try{Run(root,args.Single());return 0;}
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
            finally{
                if(Directory.Exists(root))Directory.Delete(root,true);
            }
        }
    }
}
