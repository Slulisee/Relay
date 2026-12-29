using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Speech.AudioFormat;
using System.Speech.Recognition;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    internal sealed class SpeechDraft
    {
        internal string Text;
        internal int Segments;
        internal double Confidence;
    }

    internal static class OfflineSpeech
    {
        internal static RecognizerInfo[] Installed(){
            return SpeechRecognitionEngine.InstalledRecognizers()
                .OrderBy(x=>x.Culture.Name).ThenBy(x=>x.Description).ToArray();
        }
        // Band-limit before reducing 48 kHz to the recognizer's 16 kHz PCM.
        static byte[] SpeechStream(float[] samples,CancellationToken cancel,OfflineWork work){
            var n=samples.Length/2;
            if(n<2400)throw new InvalidDataException("Select at least 50 ms of speech.");
            double left=0,right=0,mid=0;
            for(int i=0;i<n;i++){
                double a=samples[2*i],b=samples[2*i+1];
                if(!(Math.Abs(a)<64&&Math.Abs(b)<64))throw new InvalidDataException("Invalid audio.");
                left+=a*a;right+=b*b;mid+=(a+b)*(a+b)*.25;
            }
            if(Math.Max(left,right)<1e-10*n)throw new InvalidDataException("This recording is silent.");
            bool canceling=mid<.015*(left+right);
            int best=left>=right?0:1;
            var kernel=new double[43];double norm=0;
            for(int i=-21;i<=21;i++){
                double w=Math.PI*i;
                var c=(i==0?.30:Math.Sin(w*.30)/w)*(.5+.5*Math.Cos(w/21));
                kernel[i+21]=c;norm+=c;
            }
            var output=new float[(n+2)/3];double peak=.002;
            for(int j=0;j<output.Length;j++){
                if((j&2047)==0)work.Checkpoint(cancel);
                double v=0;
                for(int k=-21;k<=21;k++){
                    int i=j*3+k;
                    if(i>=0&&i<n)v+=kernel[k+21]*(canceling?samples[i*2+best]:(samples[i*2]+samples[i*2+1])*.5);
                }
                output[j]=(float)(v/norm);peak=Math.Max(peak,Math.Abs(output[j]));
            }
            // Include short leading and trailing silence so quiet boundaries are not clipped.
            var bytes=new byte[(output.Length+14400)*2];
            for(int j=0;j<output.Length;j++){
                short x=(short)Math.Round(output[j]*(26000/peak));
                int pos=(j+3200)*2;
                bytes[pos]=(byte)x;bytes[pos+1]=(byte)(x>>8);
            }
            return bytes;
        }
        internal static SpeechDraft Transcribe(Media media,Pad pad,string languageId,CancellationToken cancel,OfflineWork work){
            work.Checkpoint(cancel);
            double duration=Media.Seconds(pad);
            if(duration<=0||duration>90||duration*pad.Speed>90)
                throw new InvalidDataException("Trim the original and playback duration to 90 seconds or less.");
            if(pad.Missing)throw new InvalidDataException("Relink this clip first.");
            var info=Installed().FirstOrDefault(x=>x.Id==languageId);
            if(info==null)throw new InvalidOperationException("Choose an installed Windows desktop recognizer.");
            var audio=SpeechStream(media.Render(pad),cancel,work);
            return work.Speech(cancel,()=>Recognize(info,audio,cancel,work));
        }
        static SpeechDraft Recognize(RecognizerInfo info,byte[] pcm,CancellationToken cancel,OfflineWork work){
            using(var audio=new MemoryStream(pcm,false))
            using(var engine=new SpeechRecognitionEngine(info)){
                var result=new List<string>();
                double sum=0;
                var complete=new TaskCompletionSource<Exception>();
                engine.SetInputToAudioStream(audio,new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono));
                engine.LoadGrammar(new DictationGrammar());
                engine.SpeechRecognized+=(s,e)=>{
                    if(e.Result!=null&&!String.IsNullOrWhiteSpace(e.Result.Text)){
                        result.Add(e.Result.Text.Trim());sum+=e.Result.Confidence;
                    }
                };
                engine.RecognizeCompleted+=(s,e)=>complete.TrySetResult(e.Error);
                work.Checkpoint(cancel);
                engine.RecognizeAsync(RecognizeMode.Multiple);
                try{work.AwaitSpeech(complete.Task,120000,cancel,"Dictation timed out. Try a shorter recording.");}
                finally{
                    if(!complete.Task.IsCompleted){
                        engine.RecognizeAsyncCancel();
                        complete.Task.Wait(1200);
                    }
                }
                if(complete.Task.Result!=null)throw new InvalidOperationException("Windows could not recognize this audio.",complete.Task.Result);
                if(result.Count==0)throw new InvalidDataException("No words recognized. Try clear speech in the selected language.");
                return new SpeechDraft{Text=String.Join(" ",result),Segments=result.Count,Confidence=sum/result.Count};
            }
        }
    }

    public partial class Controller
    {
        readonly Lazy<AcousticIndex> acousticIndex=new Lazy<AcousticIndex>(()=>new AcousticIndex());
        internal Task<SpeechDraft> Transcribe(Pad source,string languageId,CancellationToken cancel){
            var draft=source.Clone();
            return Task.Run(()=>OfflineSpeech.Transcribe(media,draft,languageId,cancel,Offline),cancel);
        }
        internal bool SaveTranscript(Pad source,string text){
            var current=Pads.FirstOrDefault(x=>x.Id==source.Id);
            if(current==null||current.Hash!=source.Hash||current.Transcript!=source.Transcript||
                current.Start!=source.Start||current.End!=source.End||current.Speed!=source.Speed||
                current.Pitch!=source.Pitch||current.Reverse!=source.Reverse)return false;
            var updated=current.Clone();updated.Transcript=(text??"").Trim();
            if(updated.Transcript.Length>65536)return false;
            Save(updated);
            return Pads.Any(x=>x.Id==source.Id&&x.Transcript==updated.Transcript);
        }
        internal Task<AcousticResults> FindSimilar(Pad source,IProgress<int> progress,CancellationToken cancel){
            var all=Pads.Select(x=>x.Clone()).ToArray();
            var seed=source.Clone();
            return Task.Run(()=>acousticIndex.Value.Find(media,seed,all,progress,cancel,Offline),cancel);
        }
    }
}
