using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    public sealed partial class Settings
    {
        public bool ReviewCaptures;
    }

    // The sample array belongs only to the current review. No database or
    // library identity is allocated before the user chooses Save selection.
    internal sealed class CaptureTake
    {
        internal readonly Pad Info;
        readonly float[] samples;
        internal int Frames {get{return samples.Length/2;}}
        internal int Start,End;
        internal string Name;
        internal CaptureTake(float[] audio,string name,string board){
            samples=audio;
            End=Frames;
            Name=name;
            Info=new Pad{Name=name,Board=board,Color=Media.Palette[3],Duration=Frames/48000d,Tags="recording",Source=""};
            Media.Analyse(Info,audio);
        }
        internal void Clear(){Array.Clear(samples,0,samples.Length);}
        internal float[] Selection(){
            if(Start<0||End>Frames||Start>=End)throw new InvalidDataException("Check the start and end times.");
            var copy=new float[(End-Start)*2];
            Array.Copy(samples,Start*2,copy,0,copy.Length);
            return copy;
        }

        // CAPTURE END, SAVE and RelayCapture all emit the same bounded,
        // fixed-format stereo PCM16 header. Do not feed this to a media
        // importer, which would retain the complete original on disk.
        internal static CaptureTake Read(string path,string name,string board){
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None))
                return Read(stream,name,board);
        }
        internal static CaptureTake Read(Stream stream,string name,string board){
            const string invalid="The recording is empty or incomplete.";
            float[] output=null;
            try{
                using(var r=new BinaryReader(stream)){
                    long bytes=stream.Length-44;
                    if(bytes<4||bytes>30L*96000*4||bytes%4!=0||
                       r.ReadInt32()!=0x46464952||r.ReadInt32()!=bytes+36||
                       r.ReadInt32()!=0x45564157||r.ReadInt32()!=0x20746d66||
                       r.ReadInt32()!=16||r.ReadInt32()!=0x00020001)
                        throw new InvalidDataException(invalid);
                    int rate=r.ReadInt32();
                    if((rate!=44100&&rate!=48000&&rate!=96000)||bytes>30L*rate*4||
                        r.ReadInt32()!=rate*4||r.ReadInt32()!=0x00100004||
                        r.ReadInt32()!=0x61746164||r.ReadInt32()!=bytes)
                        throw new InvalidDataException(invalid);
                    output=new float[(int)bytes/2];
                    for(int i=0;i<output.Length;i++)output[i]=r.ReadInt16()/32768f;
                    if(rate!=48000){
                        var normal=ReviewTake.ConvertRate(output,rate);
                        Array.Clear(output,0,output.Length);output=normal;
                    }
                    var result=new CaptureTake(output,name,board);
                    output=null;return result;
                }
            }finally{if(output!=null)Array.Clear(output,0,output.Length);}
        }
    }

    public partial class Controller
    {
        internal CaptureTake CaptureReview {get;private set;}
        internal bool HasCaptureReview {get{return CaptureReview!=null;}}
        internal bool CaptureReviewBusy {get;private set;}
        internal bool ReviewRecording {get;private set;}
        int captureGeneration;
        CancellationTokenSource takePreview;
        internal void StopCapturePreview(){
            var pending=takePreview;takePreview=null;
            if(pending!=null){pending.Cancel();pending.Dispose();EndReviewPreview();}
        }
        internal void InvalidateCaptureReview(bool keepCompletedTake=false){
            captureGeneration++;
            StopCapturePreview();
            if(!keepCompletedTake&&CaptureReview!=null){
                CaptureReview.Clear();CaptureReview=null;
            }
        }
        internal void DiscardCaptureReview(){
            InvalidateCaptureReview();
            Refresh();
        }
        internal bool CanHearCapture {
            get{return HasCaptureReview&&!closing&&!connecting&&armRequests==0&&State.Attached&&!State.Muted&&!State.Armed&&
                !State.Recording&&!State.Loopback&&!CheckingMix&&!CaptureReviewBusy&&connectedRoute==RouteKey();}
        }
        internal async Task HearCapture(CaptureTake source){
            if(!CanHearCapture||source!=CaptureReview)throw new InvalidOperationException("Disarm output before listening.");
            StopCapturePreview();
            var copy=source.Selection();
            var cts=takePreview=new CancellationTokenSource();
            var pad=source.Info.Clone();pad.Duration=copy.Length/96000d;
            try{
                await HearCheck(new CallerResult{Samples=copy,Variant=pad},0,cts.Token);
            }catch{
                if(cts==takePreview)StopCapturePreview();
                throw;
            }finally{Array.Clear(copy,0,copy.Length);}
        }

        // Keep unpublished audio in the interrupted-review cleanup namespace.
        // A delayed save or cancellation must not leave the original in Media.
        async Task<Pad> StoreCapture(CaptureTake source,int generation){
            var data=source.Selection();
            var path=CheckFile(".f32");
            string board=Boards.Contains(source.Info.Board)?source.Info.Board:Destination();
            var pad=new Pad{Name=Media.SafeName(source.Name),Duration=data.Length/96000d,
                Board=board,Tags="recording",Color=source.Info.Color,Source=""};
            try{
                await Task.Run(()=>{
                    Media.Analyse(pad,data);
                    using(var f=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        var block=new byte[65536];
                        try{
                            for(int i=0;i<data.Length*4;i+=block.Length){
                                int n=Math.Min(block.Length,data.Length*4-i);
                                Buffer.BlockCopy(data,i,block,0,n);f.Write(block,0,n);
                            }
                        }finally{Array.Clear(block,0,block.Length);}
                    }
                    pad.Hash=Media.Digest(path);pad.File=media.Content(pad.Hash);
                    if(File.Exists(pad.File)&&Media.Digest(pad.File)!=pad.Hash)
                        throw new IOException("Stored asset failed integrity check. Relink it.");
                });
                if(closing||generation!=captureGeneration)return null;
                bool created=false;
                try{
                    if(!File.Exists(pad.File)){File.Move(path,pad.File);created=true;}
                    Append(new List<Pad>{pad},Boards.Contains(board)?board:Destination());
                    return Pads.Contains(pad)?pad:null;
                }finally{
                    if(created&&!Pads.Contains(pad)&&!Pads.Exists(p=>p.Hash==pad.Hash))File.Delete(pad.File);
                }
            }finally{
                Array.Clear(data,0,data.Length);
                if(File.Exists(path))File.Delete(path);
            }
        }
        internal async Task<bool> SaveCaptureReview(CaptureTake source){
            if(source==null||source!=CaptureReview||CaptureReviewBusy||closing)return false;
            CaptureReviewBusy=true;
            try{
                StopCapturePreview();
                if(await StoreCapture(source,captureGeneration)==null)return false;
                if(CaptureReview==source)InvalidateCaptureReview();
                Message("Saved the selection to your board.");
                return true;
            }finally{CaptureReviewBusy=false;Refresh();}
        }
        async Task FinishCapture(string path,string label,bool review,int generation){
            if(closing||captureGeneration!=generation)return;
            string board=Destination();
            var name=label+" "+DateTime.Now.ToString("HH.mm.ss");
            CaptureTake take=null;
            CaptureReviewBusy=true;
            try{
                take=await Task.Run(()=>CaptureTake.Read(path,name,board));
                File.Delete(path);
                if(closing||captureGeneration!=generation)return;
                if(review){
                    CaptureReview=take;take=null;
                    Message("Review your recording in Capture & replay.");
                }else if(await StoreCapture(take,generation)!=null)
                    Message("Saved a private draft. Use headphones to review it.");
            }finally{
                take?.Clear();CaptureReviewBusy=false;
            }
        }
    }
}
