// Local speech-to-text and acoustic search integration. No microphone or speakers.
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Threading;

namespace Relay
{
    internal static class DiscoverTests
    {
        static Controller app;
        static Media media;
        static CancellationToken none=CancellationToken.None;
        static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label);Console.WriteLine("PASS "+label);
        }
        static Pad Tone(string name,int frames,double hz,double level=.18,bool invert=false){
            var pcm=new float[2*frames];
            for(int i=0;i<frames;i++){
                double w=i*2*Math.PI*hz/48000;
                pcm[i*2]=(float)(level*(Math.Sin(w)+.31*Math.Sin(2*w)+.17*Math.Sin(4*w)));
                pcm[i*2+1]=invert?-pcm[i*2]:pcm[i*2];
            }
            var p=media.Store(pcm,name,"Favorites","");p.Id=app.Pads.Count+1;app.Pads.Add(p);
            return p;
        }
        static void Compare(){
            var source=Tone("Source",24000,445);
            var duplicate=Tone("Quiet inverted",24000,445,.02,true);
            var near=Tone("Nearby pitch",24000,451);
            var far=Tone("Unrelated",24000,4200);
            Tone("Silent",16000,220,0);
            var missing=Tone("Missing",8000,570);missing.Missing=true;
            var trim=source.Clone();trim.Id=app.Pads.Count+1;trim.Start=.1;trim.End=.23;app.Pads.Add(trim);
            var matches=app.FindSimilar(source,null,none).GetAwaiter().GetResult();
            var top=matches.Matches.First();
            Check(top.Pad.Id==duplicate.Id&&top.Similarity>.999&&matches.Matches.All(r=>r.Pad.Id!=source.Id),"Spectral match survives gain change and polarity cancellation");
            Check(matches.Matches.First(r=>r.Pad.Id==near.Id).Similarity>matches.Matches.First(r=>r.Pad.Id==far.Id).Similarity+.45,"Neighboring pitches rank above unrelated tones");
            Check(matches.Matches.Any(r=>r.Pad.Id==trim.Id&&r.Similarity<.98)&&matches.Skipped==2,"Trim-specific signatures and missing or silent exclusions");
            for(int i=0;i<180;i++)Tone("Fixture "+i,12500,990+31*i);
            var sw=Stopwatch.StartNew();
            var cold=app.FindSimilar(source,null,none).GetAwaiter().GetResult();
            long elapsed=sw.ElapsedMilliseconds;
            sw.Restart();
            var warm=app.FindSimilar(source,null,none).GetAwaiter().GetResult();
            Check(warm.Matches.Length==12&&warm.Reused>=190&&cold.Matches.Select(x=>x.Pad.Id).SequenceEqual(warm.Matches.Select(x=>x.Pad.Id)),
                warm.Scanned+" comparisons, "+elapsed+" ms including 180 new signatures, "+sw.ElapsedMilliseconds+" ms cached");
            bool stopped=false;
            try{app.FindSimilar(source,null,new CancellationToken(true)).GetAwaiter().GetResult();}catch(OperationCanceledException){stopped=true;}
            Check(stopped,"Cancelled similarity scan");
            app.Pads.RemoveRange(8,app.Pads.Count-8);
        }
        static void Dictation(bool required){
            var installed=OfflineSpeech.Installed();
            var recognizer=installed.FirstOrDefault(x=>x.Culture.Name=="en-US");
            if(recognizer==null&&!required){Console.WriteLine("SKIP installed en-US recognizer unavailable");return;}
            Check(recognizer!=null,"Local US English desktop recognizer");
            const string phrase="The quick brown fox jumps over the lazy dog. Please call me tomorrow morning.";
            Pad source;
            using(var output=new MemoryStream())
            using(var synth=new SpeechSynthesizer()){
                var voice=synth.GetInstalledVoices().FirstOrDefault(v=>v.Enabled&&v.VoiceInfo.Culture.Name=="en-US");
                if(voice==null&&!required){Console.WriteLine("SKIP en-US synthesizer unavailable");return;}
                Check(voice!=null,"Local synthesis fixture");
                synth.SelectVoice(voice.VoiceInfo.Name);
                synth.SetOutputToAudioStream(output,new SpeechAudioFormatInfo(48000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));
                synth.Speak(phrase);
                var bytes=output.ToArray();
                var pcm=new float[bytes.Length];
                for(int i=0;i<bytes.Length;i+=2)pcm[i]=pcm[i+1]=BitConverter.ToInt16(bytes,i)/32768f;
                source=media.Store(pcm,"Spoken example","Favorites","");
            }
            Console.WriteLine("Input "+phrase);
            var sw=Stopwatch.StartNew();
            var heard=app.Transcribe(source,recognizer.Id,none).GetAwaiter().GetResult();
            Console.WriteLine("Output "+heard.Text);
            var words=new[]{"quick","brown","fox","dog","call","tomorrow","morning"};
            int count=words.Count(x=>heard.Text.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0);
            Check(count>=2&&heard.Confidence>=0&&heard.Confidence<=1&&source.Transcript=="",
                count+"/7 probe words in "+source.Duration.ToString("F2")+" s of generated dictation, "+sw.ElapsedMilliseconds+" ms wall time, source unchanged");
            bool stopped=false,invalid=false,longClip=false,quiet=false;
            try{app.Transcribe(source,recognizer.Id,new CancellationToken(true)).GetAwaiter().GetResult();}catch(OperationCanceledException){stopped=true;}
            try{app.Transcribe(source,"unavailable",none).GetAwaiter().GetResult();}catch(InvalidOperationException){invalid=true;}
            var longPad=source.Clone();longPad.Duration=91;
            try{app.Transcribe(longPad,recognizer.Id,none).GetAwaiter().GetResult();}catch(InvalidDataException){longClip=true;}
            var silent=media.Store(new float[24000],"Silent","Favorites","");
            try{app.Transcribe(silent,recognizer.Id,none).GetAwaiter().GetResult();}catch(InvalidDataException){quiet=true;}
            Check(stopped&&invalid&&longClip&&quiet,"Reject cancellation, unavailable recognizer, excessive length and silence");
        }
        [STAThread] public static int Main(string[] args){
            try{
                string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"discover-"+Guid.NewGuid().ToString("N"));
                Environment.SetEnvironmentVariable("RELAY_DATA",root);
                app=new Controller();app.Initialize(root,true);media=new Media(root);
                Compare();
                Dictation(args.Contains("--require-speech"));
                var original=app.Pads.First().Clone();
                const string phrase="Kestrel searchable phrase";
                Check(app.SaveTranscript(original,phrase)&&app.Search("kestrel").Single().Id==original.Id,"Transcript saved and searchable");
                Check(!app.SaveTranscript(original,"stale draft"),"Stale transcript cannot overwrite a newer edit");
                app.Undo();Check(!app.Search("kestrel").Any(),"Transcript undo");
                Check(app.SaveTranscript(original,phrase),"Save transcript after undo");
                app.Shutdown();app=new Controller();app.Initialize(root,true);
                Check(app.Search("kestrel").Single().Transcript==phrase&&!app.State.Attached,"Search persists after reopen without connecting audio");
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
            finally{app?.Shutdown();}
        }
    }
}
