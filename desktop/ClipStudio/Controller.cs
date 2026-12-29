using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    public partial class Controller
    {
        const string StaleClip="The source changed. Reopen Clip Studio.";
        internal long StudioEpoch=>((long)revision<<32)|(uint)previewSeq;
        internal Task<StudioAudio> StudioLoad(Pad source,CancellationToken cancel)
        {
            var pad=source.Clone();
            return Task.Run(()=>new StudioAudio(media,pad,cancel),cancel);
        }
        static string DraftKey(StudioAudio audio)
        {
            return "clip:1:"+audio.Source.Id+":"+audio.Source.Hash+":"+audio.First+":"+audio.Frames;
        }
        Pad StudioCurrent(StudioAudio audio)
        {
            if(closing||db==null)throw new OperationCanceledException();
            var x=audio.Source;
            var p=Pads.FirstOrDefault(item=>item.Id==x.Id);
            if(p==null||p.Hash!=x.Hash||p.Missing||p.Start!=x.Start||p.End!=x.End||p.Speed!=x.Speed||
               p.Pitch!=x.Pitch||p.Reverse!=x.Reverse||p.Normalize!=x.Normalize||p.GainDb!=x.GainDb||
               p.FadeInMs!=x.FadeInMs||p.FadeOutMs!=x.FadeOutMs)throw new InvalidOperationException(StaleClip);
            return p;
        }
        internal StudioProject StudioRestore(StudioAudio audio)
        {
            StudioCurrent(audio);
            var text=db.Read(DraftKey(audio));
            if(String.IsNullOrEmpty(text))return null;
            if(text.Length>128*1024)throw new InvalidDataException(StudioProject.Invalid);
            var plan=Wire.Read<StudioProject>(text);
            if(plan==null)throw new InvalidDataException(StudioProject.Invalid);
            plan.Validate(audio.Frames);
            return plan;
        }
        internal void StudioPersist(StudioAudio audio,StudioProject plan)
        {
            StudioCurrent(audio);
            plan.Validate(audio.Frames);
            db.Set(DraftKey(audio),Wire.Json(plan));
        }
        internal Task StudioPlay(StudioAudio audio,CallerResult cue,long epoch,CancellationToken cancel,out int token)
        {
            token=0;
            cancel.ThrowIfCancellationRequested();
            StudioCurrent(audio);
            if(epoch!=StudioEpoch)throw new OperationCanceledException();
            if(!State.Attached||connecting||RouteKey()!=connectedRoute)
                throw new InvalidOperationException("Connect a headphone monitor to preview.");
            if(PrivateSetlist)CancelSetlist();
            var task=PreviewCaller(cue);
            token=previewToken;
            return task;
        }
        internal bool StudioPlaying(int token){return token!=0&&previewToken==token;}
        internal int StudioPosition(int token){
            Instance instance;
            if(!StudioPlaying(token)||!entries.TryGetValue(token,out instance)||!instance.Preview)return -1;
            return instance.Transport?.Position??(int)Math.Min(StudioProject.MaxFrames,Math.Max(0,time.ElapsedMilliseconds-instance.Time)*48);
        }
        internal async Task<List<Pad>> StudioSave(StudioAudio audio,StudioProject project,bool slices,CancellationToken cancel)
        {
            var source=StudioCurrent(audio).Clone();
            project.Validate(audio.Frames);
            var snapshot=project.Copy();
            var made=await Task.Run(()=>{
                var pads=new List<Pad>();
                int count=slices?snapshot.Cuts.Count:1;
                for(int i=0;i<count;i++)
                {
                    cancel.ThrowIfCancellationRequested();
                    var result=audio.Render(snapshot,cancel,slices?i:-1);
                    var p=media.Store(result.Samples,result.Variant.Name,source.Board,"");
                    p.FadeInMs=p.FadeOutMs=0;
                    p.Color=source.Color;p.Artwork=source.Artwork;p.Tags=source.Tags;
                    p.LiveSend=source.LiveSend;p.MonitorSend=source.MonitorSend;p.Pan=source.Pan;
                    p.DuckUnderSpeech=source.DuckUnderSpeech;
                    Sanitize(p);pads.Add(p);
                }
                return pads;
            },cancel);
            cancel.ThrowIfCancellationRequested();
            var current=StudioCurrent(audio);
            Append(made,current.Board);
            if(made.Any(x=>!Pads.Contains(x)))throw new IOException("Could not save edited pads.");
            return made;
        }
    }
}
