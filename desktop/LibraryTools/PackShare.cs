using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    // Review and export use the same snapshot, even after switching boards.
    internal sealed class PackPlan
    {
        internal const string SharedBoard="Shared sounds";
        public readonly List<Pad> Pads;
        public readonly string Board;
        public readonly long Frames;
        readonly int[] lengths;
        internal PackPlan(IEnumerable<Pad> items,string board){
            const string empty="Choose between 1 and 5,000 available sounds.";
            Board=Media.SafeName(board);
            Pads=new List<Pad>();
            foreach(var item in items){
                if(item==null||item.Missing||Pads.Count==5000)throw new InvalidDataException(empty);
                Media.ValidateHash(item.Hash);
                Pads.Add(item.Clone());
            }
            if(Pads.Count==0)throw new InvalidDataException(empty);
            lengths=new int[Pads.Count];
            for(int i=0;i<Pads.Count;i++){
                var p=Pads[i];
                lengths[i]=Media.SelectionFrames(p,(long)Math.Round(p.Duration*Media.Hz),out _,out _);
                Frames+=lengths[i];
            }
        }
        public long FramesAt(int index)=>lengths[index];
        public string Label(int index,bool keepNames)=>keepNames?Media.SafeName(Pads[index].Name):
            "Sound "+(index+1).ToString("D3",CultureInfo.InvariantCulture);
        internal Pad SharedPad(int index,bool keepNames){
            // A new pad prevents playback rules, text, file properties, usage,
            // source-level analysis and future fields from crossing the boundary.
            return new Pad{Id=index+1,Board=SharedBoard,Name=Label(index,keepNames),
                Duration=lengths[index]/(double)Media.Hz,FadeInMs=0,FadeOutMs=0,
                Artwork=index%8,Color=Media.Palette[index%Media.Palette.Length]};
        }
    }

    public partial class Controller
    {
        internal PackPlan ReviewExport(IEnumerable<Pad> pads)=>new PackPlan(pads,Board);
        sealed class PackJob : IDisposable
        {
            public readonly CancellationTokenSource Stop=new CancellationTokenSource();
            int state;
            internal bool Cancel(){
                if(Interlocked.CompareExchange(ref state,1,0)!=0)return false;
                Stop.Cancel();return true;
            }
            internal void Publish(){
                if(Interlocked.CompareExchange(ref state,2,0)!=0)throw new OperationCanceledException();
            }
            public void Dispose()=>Stop.Dispose();
        }
        PackJob exporting;
        internal bool ExportPending=>exporting!=null;
        internal bool CancelExport()=>exporting!=null&&exporting.Cancel();

        internal async void ExportReviewed(string path,PackPlan plan,bool editable,bool keepNames){
            await ExportReviewedAsync(path,plan,editable,keepNames);
        }
        internal async Task<bool> ExportReviewedAsync(string path,PackPlan plan,bool editable,bool keepNames){
            if(closing)return false;
            if(ExportPending){Message("Another pack is being prepared.");return false;}
            using(var owner=new PackJob()){
                exporting=owner;
                bool acquired=false;
                var cancel=owner.Stop.Token;
                try{
                    if(Below(path,Root))throw new IOException("Choose a location outside the Relay data folder.");
                    await jobs.WaitAsync(cancel);
                    acquired=true;
                    if(closing)return false;
                    State.Busy=true;State.Activity="Packing board";Refresh();
                    await Offline.Ready(cancel);
                    await Offline.Track(Task.Run(()=>WriteReviewed(path,plan,editable,keepNames,owner),cancel));
                    if(!closing)Message(editable?"Board exported with embedded media.":"Share copy saved.");
                    return true;
                }catch(OperationCanceledException){
                    if(!closing)Message("Export cancelled.");
                }catch(Exception e){
                    if(!closing)Message(e.GetBaseException().Message);
                }finally{
                    exporting=null;
                    if(acquired){State.Busy=false;State.Activity="";jobs.Release();}
                    if(!closing)Refresh();
                }
            }
            return false;
        }
        // Kept for library backup/round-trip tests and internal editable exports.
        internal void WritePack(string path,string board,List<Pad> selected){
            using(var job=new PackJob())WriteReviewed(path,new PackPlan(selected,board),true,true,job);
        }

        const long PackLimit=8L*1024*1024*1024;
        void WriteReviewed(string path,PackPlan plan,bool editable,bool keepNames,PackJob job){
            var cancel=job.Stop.Token;
            var target=Path.GetFullPath(path);
            string temp=Path.Combine(Path.GetDirectoryName(target),".relay-"+Guid.NewGuid().ToString("N")+".tmp");
            var board=editable?plan.Board:PackPlan.SharedBoard;
            var rows=new Pad[plan.Pads.Count];
            var added=new HashSet<string>();
            long bytes=0;
            var buffer=new byte[128*1024];
            try{
                using(var fs=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var zip=new ZipArchive(fs,ZipArchiveMode.Create)){
                    void AddAudio(FileStream file,string hash){
                        if(!added.Add(hash))return;
                        if(file.Length<=0||file.Length>Media.MaxAsset||file.Length%8!=0||(bytes+=file.Length)>PackLimit)
                            throw new InvalidDataException("Split this board into smaller packs.");
                        using(var output=zip.CreateEntry("Media/"+hash+".f32",CompressionLevel.Fastest).Open()){
                            int count;
                            while((count=file.Read(buffer,0,buffer.Length))>0){
                                Offline.Checkpoint(cancel);output.Write(buffer,0,count);
                            }
                        }
                    }
                    var groups=Enumerable.Range(0,rows.Length).GroupBy(i=>plan.Pads[i].Hash);
                    foreach(var group in groups){
                        Offline.Checkpoint(cancel);
                        using(var input=File.OpenRead(media.Content(group.Key))){
                            Media.VerifySource(input,group.Key,Offline,cancel);
                            if(editable)AddAudio(input,group.Key);
                            // The key includes every parameter used by WriteWindow.
                            // Labels, local sends and bindings don't change samples.
                            var renders=new Dictionary<Tuple<string,double,double,double,double,double,double>,string>();
                            foreach(var i in group){
                                Offline.Checkpoint(cancel);
                                var source=plan.Pads[i];
                                if(editable){
                                    var p=source.Clone();
                                    if(p.Artwork<0)p.Artwork=(p.Id-1)%8;
                                    p.Id=i+1;p.Board=board;p.File=p.Source=p.Key="";
                                    p.Uses=0;p.LastUsed=0;p.Peaks=Array.Empty<float>();rows[i]=p;
                                    continue;
                                }
                                var copy=plan.SharedPad(i,keepNames);
                                var key=Tuple.Create(Media.Version(source),source.Start,source.End,Media.Gain(source),
                                    source.Pan,source.FadeInMs,source.FadeOutMs);
                                if(!renders.TryGetValue(key,out var hash)){
                                    using(var clip=new FileStream(media.Temp(".f32"),FileMode.CreateNew,FileAccess.ReadWrite,
                                        FileShare.None,65536,FileOptions.DeleteOnClose|FileOptions.SequentialScan)){
                                        int frames=Media.WriteWindow(source,input,clip,false,Offline,cancel);
                                        if(frames!=plan.FramesAt(i)||clip.Length!=frames*8L)
                                            throw new InvalidDataException("Check the trim and length of this sound.");
                                        clip.Position=0;hash=Media.StreamHash(clip,Offline,cancel);
                                        clip.Position=0;AddAudio(clip,hash);
                                        renders.Add(key,hash);
                                    }
                                }
                                copy.Hash=hash;rows[i]=copy;
                            }
                        }
                    }
                    Offline.Checkpoint(cancel);
                    byte[] json=Encoding.UTF8.GetBytes(Wire.Json(new Pack{Version=1,Board=board,Pads=rows.ToList()}));
                    if(json.Length>16*1024*1024||bytes+json.Length>PackLimit)
                        throw new InvalidDataException("Split this board into smaller packs.");
                    using(var w=zip.CreateEntry("manifest.json").Open())w.Write(json,0,json.Length);
                }
                Offline.Checkpoint(cancel);job.Publish();
                if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
