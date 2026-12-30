using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    // Only a snapshot crosses to the worker. The real scene scheduler,
    // microphone and pad transport are never used by an audition.
    internal sealed class SceneAudition
    {
        const int Frames=PhraseAudio.Frames;
        readonly List<Pad> sounds=new List<Pad>();
        readonly List<int> voices=new List<int>();
        readonly List<int[]> events=new List<int[]>();
        readonly Settings settings;
        readonly int baseline;
        readonly Media media;
        internal SceneAudition(Scene plan,int releaseMs,int baseVoice,IList<Pad> library,Settings options,Media pool){
            if(plan==null||plan.Cues.Count>64||baseVoice<0||baseVoice>=Controller.Voices.Length)
                throw new InvalidDataException();
            settings=new Settings{Pitch=options.Pitch,Amount=options.Amount,Tone=options.Tone,Room=options.Room,
                VoiceStudio=options.VoiceStudio,VoiceFormant=options.VoiceFormant,RackEnabled=options.RackEnabled,
                RackData=options.RackData,LiveDb=options.LiveDb,DuckDb=options.DuckDb};
            media=pool;
            voices.Add(baseline=baseVoice);
            // Releasing at or after the scene timeout is not a deliberate ending.
            int end=plan.Hold?Math.Min(plan.Duration,Math.Max(100,releaseMs)):plan.Duration;
            var last=new Dictionary<int,int>();
            Func<int,int> sound=id=>{
                int n=sounds.FindIndex(p=>p.Id==id);
                if(n>=0)return n;
                var pad=library.FirstOrDefault(p=>p.Id==id&&!p.Missing);
                if(pad==null||sounds.Count>=64)throw new InvalidDataException();
                sounds.Add(pad.Clone());return sounds.Count-1;
            };
            foreach(var cue in plan.Cues.OrderBy(c=>c.At)){
                if(cue.At>=Math.Min(3000,end))break;
                if(cue.Kind=="Prompt")continue;
                if(cue.Kind=="Restore"){events.Add(new[]{cue.At,3,0});continue;}
                if(cue.Kind=="Voice"){
                    events.Add(new[]{cue.At,2,cue.Id});AddVoice(cue.Id);continue;
                }
                if(cue.Kind=="Ramp"){
                    if(!Controller.ValidSceneRamp(cue))throw new InvalidDataException();
                    int target=sounds.FindIndex(item=>item.Id==cue.Id);
                    // A pick cue may have selected a different candidate.
                    if(target>=0){
                        if(sounds[target].VolumeLocked)throw new InvalidDataException();
                        events.Add(new[]{cue.At,6,target,cue.LevelPermille,cue.RampMs});
                    }
                    continue;
                }
                if(cue.Kind!="Play"&&cue.Kind!="Stop")throw new InvalidDataException();
                if(cue.Kind=="Stop"){
                    int index=sounds.FindIndex(item=>item.Id==cue.Id);
                    if(index>=0)events.Add(new[]{cue.At,1,index});
                    continue;
                }
                int key=sound(cue.Id);
                var p=sounds[key];
                if(last.TryGetValue(cue.Id,out int at)&&cue.At-at<p.CooldownMs)continue;
                last[p.Id]=cue.At;
                if(p.LiveSend>0&&p.SceneVoice>=0)AddVoice(p.SceneVoice);
                events.Add(new[]{cue.At,0,key});
            }
            if(end<3000){
                events.Add(new[]{end,4,0});
                if(plan.Hold&&end<plan.Duration&&plan.ReleasePadId>0){
                    int key=sound(plan.ReleasePadId);
                    var p=sounds[key];
                    if(!last.TryGetValue(p.Id,out int at)||end-at>=p.CooldownMs)
                        events.Add(new[]{end,5,key});
                }
            }
            if(events.Count>65)throw new InvalidDataException();
        }
        void AddVoice(int id){
            if(id<0||id>=Controller.Voices.Length)throw new InvalidDataException();
            if(!voices.Contains(id))voices.Add(id);
        }
        void WritePad(BinaryWriter output,Pad pad,int group,byte[] buffer,CancellationToken cancel){
            var pcm=media.ScenePrefix(pad,out int length,cancel);
            output.Write(length);
            output.Write((float)Media.Gain(pad));output.Write((float)pad.LiveSend);output.Write(pad.DuckUnderSpeech?1:0);
            output.Write(pad.Mode=="Loop"||pad.Mode=="Hold loop"?1:0);
            output.Write((int)pad.FadeInMs*48);output.Write((int)pad.FadeOutMs*48);
            output.Write((int)Math.Round(pad.LoopCrossfadeMs*48,MidpointRounding.AwayFromZero));
            output.Write(group);output.Write(pad.Mode=="Overlap"?pad.MaxCopies:1);
            output.Write(pad.Priority);output.Write(pad.ProtectPlayback?1:0);output.Write(pad.OtherPads);
            output.Write(pad.LiveSend>0&&voices.Contains(pad.SceneVoice)?pad.SceneVoice:-1);
            for(int offset=0;offset<pcm.Length*4;){
                cancel.ThrowIfCancellationRequested();
                int size=Math.Min(buffer.Length,pcm.Length*4-offset);
                Buffer.BlockCopy(pcm,offset,buffer,0,size);
                output.Write(buffer,0,size);offset+=size;
            }
        }
        void Write(Stream stream,float[] source,CancellationToken cancel){
            using(var w=new BinaryWriter(stream,Encoding.UTF8,true)){
                w.Write(0x314d5352);
                w.Write((float)Math.Min(4,Media.Ratio(settings.LiveDb)));
                w.Write((float)settings.DuckDb);w.Write(baseline);
                w.Write(voices.Count);
                var data=new byte[4*Frames];var lane=new float[Frames];
                try{
                    foreach(int id in voices){
                        cancel.ThrowIfCancellationRequested();
                        Array.Copy(source,lane,Frames);
                        if(id!=0)CallerRenderer.Voice(lane,id,settings,cancel);
                        w.Write(id);Buffer.BlockCopy(lane,0,data,0,data.Length);w.Write(data);
                    }
                    var groups=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
                    w.Write(sounds.Count);
                    foreach(var pad in sounds){
                        cancel.ThrowIfCancellationRequested();
                        string name=(pad.Group??"").Trim();
                        if(!groups.TryGetValue(name,out int group)&&name.Length!=0)group=groups[name]=groups.Count+1;
                        WritePad(w,pad,group,data,cancel);
                    }
                    w.Write(events.Count);
                    foreach(var cue in events)foreach(int field in cue)w.Write(field);
                }finally{Array.Clear(data,0,data.Length);Array.Clear(lane,0,lane.Length);}
            }
        }
        internal float[] Render(float[] source,CancellationToken cancel){
            if(source.Length!=Frames)throw new ArgumentException();
            string engine=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayEngine.exe");
            var pcm=CallerRenderer.StreamPipe(engine,"--scene-audition",s=>Write(s,source,cancel),Frames*4,cancel);
            var samples=new float[Frames];var stereo=new float[Frames*2];
            try{
                if(pcm.Length!=Frames*4)throw new InvalidDataException();
                Buffer.BlockCopy(pcm,0,samples,0,pcm.Length);
                for(int i=0;i<Frames;i++){
                    if(!(Math.Abs(samples[i])<=1))throw new InvalidDataException();
                    stereo[2*i]=stereo[2*i+1]=samples[i];
                }
                var meter=Loudness.Measure(stereo,cancel);
                // Preserve the voice/pad balance. Lower the entire audition
                // together for comfort. Never boost silence or a quiet mix.
                float scale=(float)Media.Ratio(Math.Min(0,Math.Min(-23-meter.Integrated,-2-meter.TruePeak)));
                if(!(scale>=0&&scale<=1))throw new InvalidDataException();
                for(int i=0;i<Frames;i++)samples[i]*=scale;
                cancel.ThrowIfCancellationRequested();
                return samples;
            }catch{Array.Clear(samples,0,samples.Length);throw;}
            finally{Array.Clear(pcm,0,pcm.Length);Array.Clear(stereo,0,stereo.Length);}
        }
    }

    public partial class Controller
    {
        internal bool PreparingSceneMix=>rehearsal?.Mix!=null;
        internal async Task<string> HearScene(int id,int releaseMs,bool selectedVoice){
            if(!PhraseReady||PhrasePlaying)return "";
            var run=rehearsal;
            var scene=Settings.Scenes.FirstOrDefault(s=>s.Id==id);
            if(scene==null)return "Save a scene before mixing.";
            SceneAudition mix;
            try{
                mix=new SceneAudition(SceneForAudition(scene),releaseMs,selectedVoice?run.Desired:0,Pads,Settings,media);
            }catch(InvalidOperationException e){return e.Message;}
            catch(InvalidDataException){return "Check the scene sounds and voices.";}
            int generation=session;
            using(var timeout=new CancellationTokenSource(20000))
            using(var owner=CancellationTokenSource.CreateLinkedTokenSource(run.Stop.Token,timeout.Token)){
                run.Mix=owner;
                var cancel=owner.Token;
                var input=run.Audio.CopySource();
                float[] output=null;
                try{
                    output=await Task.Run(()=>mix.Render(input,cancel),cancel);
                    cancel.ThrowIfCancellationRequested();
                    if(rehearsal!=run||closing||generation!=session||State.Armed||State.Muted||!State.Attached||
                        connectedRoute!=RouteKey()||Settings.Channel!=run.Channel||Settings.Replay!=0||
                        time.ElapsedMilliseconds-run.Since>=90000||!Settings.Scenes.Contains(scene))return "";
                    timeout.CancelAfter(Timeout.Infinite);
                    if(nextToken>=999999999)nextToken=1;
                    run.Playing=++nextToken;
                    try{
                        PhraseAudio.StagePrivate(run.Key,output);
                        await engine.Send("PHRASE","PLAY",run.Key,run.Playing,PhraseAudio.Frames);
                    }catch{FailPhrase(run);}
                    return "";
                }catch(Exception e){
                    if(timeout.IsCancellationRequested)return "The scene took over 20 seconds to prepare. Try fewer voices.";
                    if(cancel.IsCancellationRequested)return "";
                    if(e is InvalidDataException&&e.Message=="Scene capacity exceeded")
                        return "Too many overlapping sounds. Shorten a loop or remove a cue.";
                    return "Check the scene sounds and voices.";
                }finally{
                    Array.Clear(input,0,input.Length);
                    if(output!=null)Array.Clear(output,0,output.Length);
                    run.Mix=null;
                }
            }
        }
    }
}
