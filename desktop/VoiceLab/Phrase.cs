using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    // Three seconds only. No library object, export operation or file-backed
    // mapping. Input and rendered buffers are never bound to UI elements.
    internal sealed class PhraseAudio : IDisposable
    {
        internal const int Frames=3*48000;
        const int Capacity=3*96000*4;
        readonly float[] source;
        float[] clean,changed;
        internal int Voice {get;private set;}
        internal PhraseAudio(float[] input){source=input;}
        static void Clear(float[] buffer){if(buffer!=null)Array.Clear(buffer,0,buffer.Length);}
        public void Dispose(){Clear(source);Clear(clean);Clear(changed);clean=changed=null;}

        static MemoryMappedFile Open(string key){
            Guid parsed;
            if(!Guid.TryParseExact(key,"N",out parsed))throw new InvalidDataException();
            return MemoryMappedFile.OpenExisting(@"Local\RelayPhrase-"+key,MemoryMappedFileRights.ReadWrite);
        }
        internal static PhraseAudio Read(string key,int rate,CancellationToken cancel){
            if(rate!=44100&&rate!=48000&&rate!=96000)throw new InvalidDataException();
            var input=new float[3*rate];
            float[] stereo=null,converted=null,mono=null;
            try{
                cancel.ThrowIfCancellationRequested();
                using(var map=Open(key))
                using(var view=map.CreateViewAccessor(0,Capacity,MemoryMappedFileAccess.ReadWrite)){
                    if(view.ReadArray(0,input,0,input.Length)!=input.Length)throw new InvalidDataException();
                    view.WriteArray(0,new float[input.Length],0,input.Length);
                }
                mono=new float[Frames];
                if(rate!=48000){
                    stereo=new float[2*input.Length];
                    for(int i=0;i<input.Length;i++)stereo[2*i]=stereo[2*i+1]=input[i];
                    converted=ReviewTake.ConvertRate(stereo,rate);
                }
                for(int i=0;i<Frames;i++){
                    float v=converted==null?input[i]:converted[2*i];
                    if(!(Math.Abs(v)<64))throw new InvalidDataException();
                    mono[i]=(float)Wire.Clamp(v,-1,1);
                }
                cancel.ThrowIfCancellationRequested();
                var result=new PhraseAudio(mono);mono=null;return result;
            }finally{Clear(mono);Clear(input);Clear(stereo);Clear(converted);}
        }
        static LevelReading Measure(float[] mono,CancellationToken cancel){
            var pair=new float[2*Frames];
            try{
                for(int i=0;i<Frames;i++){
                    if(!(Math.Abs(mono[i])<64))throw new InvalidDataException();
                    pair[2*i]=pair[2*i+1]=mono[i];
                }
                var measure=Loudness.Measure(pair,cancel);
                if(!(measure.Integrated>=-65))throw new InvalidDataException("This recording is too quiet to compare.");
                return measure;
            }finally{Clear(pair);}
        }
        internal void Render(int voice,Settings options,CancellationToken cancel){
            if(voice<=0||voice>=Controller.Voices.Length)throw new ArgumentOutOfRangeException();
            cancel.ThrowIfCancellationRequested();
            Clear(clean);Clear(changed);
            clean=(float[])source.Clone();changed=(float[])source.Clone();
            var a=Measure(clean,cancel);
            CallerRenderer.Voice(changed,voice,options,cancel);
            var b=Measure(changed,cancel);
            double target=Math.Min(-23,Math.Min(a.Integrated+Math.Min(12,-2-a.TruePeak),
                                                 b.Integrated+Math.Min(12,-2-b.TruePeak)));
            float gainA=(float)Media.Ratio(target-a.Integrated),gainB=(float)Media.Ratio(target-b.Integrated);
            for(int i=0;i<Frames;i++){clean[i]*=gainA;changed[i]*=gainB;}
            cancel.ThrowIfCancellationRequested();
            Voice=voice;
        }
        internal float[] CopySource(){return (float[])source.Clone();}
        internal void Stage(string key,bool effect){StagePrivate(key,effect?changed:clean);}
        internal static void StagePrivate(string key,float[] samples){
            if(samples.Length!=Frames)throw new InvalidDataException();
            using(var map=Open(key))
            using(var view=map.CreateViewAccessor(0,Capacity,MemoryMappedFileAccess.ReadWrite))
                view.WriteArray(0,samples,0,Frames);
        }
    }

    public partial class Controller
    {
        sealed class PhraseRun {
            public readonly CancellationTokenSource Stop=new CancellationTokenSource();
            public string Key;
            public PhraseAudio Audio;
            public CancellationTokenSource Mix;
            public int Desired,Playing,Channel;
            public bool Capturing=true,Preparing;
            public long Since;
            public string Failure;
        }
        PhraseRun rehearsal;
        internal bool InPhrase {get{return rehearsal!=null;}}
        internal int PhraseSecondsLeft=>rehearsal==null?0:Math.Max(0,90-(int)((time.ElapsedMilliseconds-rehearsal.Since)/1000));
        internal bool PhraseCapturing {get{return rehearsal!=null&&rehearsal.Capturing;}}
        internal bool PhrasePlaying {get{return rehearsal!=null&&rehearsal.Playing!=0;}}
        internal bool PhraseReady {get{return rehearsal!=null&&!rehearsal.Stop.IsCancellationRequested&&
            rehearsal.Mix==null&&!rehearsal.Preparing&&rehearsal.Audio!=null&&rehearsal.Audio.Voice==rehearsal.Desired;}}
        internal string PhraseRequirement(){
            if(!CanUseMic)return MutedStripNotice;
            if(closing||connecting||engine==null||!State.Attached||State.Muted||connectedRoute!=RouteKey())
                return "Connect an unmuted route first.";
            if(State.Armed||armRequests!=0)return "Disarm output before listening.";
            if(Settings.Channel==0||Settings.Standalone&&Settings.MicDevice=="none")
                return "Choose the microphone channel before using a voice.";
            if(Settings.Channel==3&&MonoUnsafe)return InputCalibration.PhaseWarning;
            if(Settings.Replay!=0)return "Turn off replay before recording a temporary phrase.";
            if(HasCaptureReview||CaptureReviewBusy||State.Recording||State.Loopback||capturePending||State.Preview||previewToken!=0||
                PrivateScene||PrivateSetlist||CheckingMix)return "Finish the current recording or preview first.";
            return "";
        }
        internal void DiscardPhrase(){rehearsal?.Stop.Cancel();}
        internal void ChangePhraseVoice(int id){
            if(PhraseReady&&!PhrasePlaying&&id>0&&id<Voices.Length)rehearsal.Desired=id;
        }
        internal async Task PlayPhrase(bool effect){
            if(!PhraseReady||PhrasePlaying)return;
            var run=rehearsal;
            try{
                if(closing||State.Armed||State.Muted||!State.Attached||RouteKey()!=connectedRoute||
                    run.Channel!=Settings.Channel||Settings.Replay!=0){
                    run.Stop.Cancel();return;
                }
                if(nextToken>=999999999)nextToken=1;
                run.Playing=++nextToken;
                run.Audio.Stage(run.Key,effect);
                await engine.Send("PHRASE","PLAY",run.Key,run.Playing,PhraseAudio.Frames);
            }catch(Exception){FailPhrase(run);}
        }
        internal async Task StopPhrase(){
            rehearsal?.Mix?.Cancel();
            if(!PhrasePlaying)return;
            var run=rehearsal;
            try{await engine.Send("RELEASE",run.Playing);}
            catch(Exception){FailPhrase(run);}
        }
        static void FailPhrase(PhraseRun run){
            if(!run.Stop.IsCancellationRequested){
                run.Failure="Preview failed. The phrase was discarded.";
                run.Stop.Cancel();
            }
        }
        // The entire comparison owns the same interlock as Mix check. Mute,
        // disconnect, route invalidation and shutdown already cancel that lock.
        internal async Task<string> RecordPhrase(int voice){
            string missing=PhraseRequirement();
            if(missing!="")return missing;
            if(voice<=0||voice>=Voices.Length)throw new ArgumentOutOfRangeException();
            var run=new PhraseRun{Desired=voice,Channel=Settings.Channel,Since=time.ElapsedMilliseconds};
            var stop=run.Stop;var cancel=stop.Token;
            int current=session,channel=Settings.Channel;
            var link=engine;
            var options=new Settings{Pitch=Settings.Pitch,Amount=Settings.Amount,Tone=Settings.Tone,Room=Settings.Room,
                VoiceStudio=Settings.VoiceStudio,VoiceFormant=Settings.VoiceFormant,
                RackEnabled=Settings.RackEnabled,RackData=Settings.RackData};
            Action verify=()=>{
                cancel.ThrowIfCancellationRequested();
                if(closing||current!=session||!State.Attached||State.Armed||State.Muted||RouteKey()!=connectedRoute||
                    Settings.Channel!=channel||Settings.Replay!=0||engine!=link)throw new OperationCanceledException();
                if(time.ElapsedMilliseconds-run.Since>90000)throw new TimeoutException();
            };
            rehearsal=run;checkCancel=stop;
            try{
                Refresh();
                var start=await link.Send("PHRASE","BEGIN",channel);
                if(start.Length!=2)throw new InvalidDataException();
                run.Key=start[1];verify();
                checkingSince=time.ElapsedMilliseconds;
                while(true){
                    await Task.Delay(75,cancel);verify();
                    var take=await link.Send("PHRASE","TAKE",run.Key);verify();
                    if(take.Length==2&&take[1]=="waiting")continue;
                    if(take.Length!=3||take[1]!="ready")throw new InvalidDataException();
                    run.Capturing=false;checkingSince=-1;
                    run.Audio=await Task.Run(()=>PhraseAudio.Read(run.Key,I(take[2]),cancel),cancel);
                    break;
                }
                verify();
                while(true){
                    if(run.Audio.Voice!=run.Desired){
                        run.Preparing=true;
                        int id=run.Desired;
                        await Task.Run(()=>run.Audio.Render(id,options,cancel),cancel);
                        verify();run.Preparing=false;
                    }
                    var playing=run.Playing;
                    var state=await link.Send("PHRASE","CHECK",run.Key);verify();
                    if(state.Length!=2)throw new InvalidDataException();
                    if(state[1]=="idle"&&run.Playing==playing)run.Playing=0;
                    await Task.Delay(run.Playing==0?250:85,cancel);verify();
                }
            }catch(OperationCanceledException){}
            catch(TimeoutException){run.Failure="The temporary phrase expired.";}
            catch(Exception e){
                if(!cancel.IsCancellationRequested)run.Failure=e.Message=="This recording is too quiet to compare."?e.Message:
                    run.Desired==24?"Check My timbre. The phrase was discarded.":"Preview failed. The phrase was discarded.";
            }finally{
                stop.Cancel();run.Audio?.Dispose();
                if(run.Key!=null&&!closing)try{await link.Send("PHRASE","END",run.Key);}catch(Exception){}
                checkingSince=-1;rehearsal=null;checkCancel=null;stop.Dispose();
                if(!closing)Refresh();
            }
            return run.Failure??"";
        }
    }
}
