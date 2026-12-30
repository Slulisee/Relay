using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    public partial class Controller
    {
        const string ReviewPrefix="RelayMixCheck-";
        string CheckFile(string ext){return Path.Combine(media.Work,ReviewPrefix+Guid.NewGuid().ToString("N")+ext);}
        // If a process exited between the engine handoff and finally, clear
        // only uniquely named review files in our own single-instance cache.
        void ClearInterruptedChecks(){
            try{
                if((File.GetAttributes(media.Work)&FileAttributes.ReparsePoint)!=0)return;
                foreach(string path in Directory.EnumerateFiles(media.Work,ReviewPrefix+"*",SearchOption.TopDirectoryOnly)){
                    var name=Path.GetFileNameWithoutExtension(path);
                    var ext=Path.GetExtension(path);
                    if((ext==".wav"||ext==".f32")&&name.StartsWith(ReviewPrefix,StringComparison.Ordinal)&&
                       Guid.TryParseExact(name.Substring(ReviewPrefix.Length),"N",out var id)&&
                       name==ReviewPrefix+id.ToString("N")){
                        try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
                    }
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        CancellationTokenSource checkCancel;
        internal event Action ForgetCheck;
        internal bool CheckingMix {get{return checkCancel!=null;}}
        internal double CheckSeconds {get{return checkingSince<0?0:(time.ElapsedMilliseconds-checkingSince)/1000d;}}
        long checkingSince=-1;
        internal void CancelCheck(bool forget=false){
            checkCancel?.Cancel();
            if(forget)ForgetCheck?.Invoke();
        }
        internal string CheckRequirement(ReviewTap tap){
            if(!CanUseMic)return MutedStripNotice;
            if(closing||connecting||!State.Attached||State.Muted||connectedRoute!=RouteKey())
                return "Connect an unmuted route first.";
            if(tap!=ReviewTap.Mix&&Settings.Standalone)return "The B1 receiver needs Potato.";
            if(tap!=ReviewTap.Receiver&&!State.Armed)return "Enable output to check the processed mix.";
            if(HasCaptureReview||CaptureReviewBusy||State.Recording||State.Loopback||capturePending||State.Preview||previewToken!=0||
               PrivateScene||PrivateSetlist||CheckingMix)return "Finish the current recording or preview first.";
            return "";
        }

        internal async Task<ReviewTake> CheckMix(ReviewTap tap,int seconds){
            if(seconds<1||seconds>10||!Enum.IsDefined(typeof(ReviewTap),tap))throw new ArgumentOutOfRangeException();
            string missing=CheckRequirement(tap);
            if(missing!="")throw new InvalidOperationException(missing);
            int epoch=session;
            bool armed=State.Armed,needMix=tap!=ReviewTap.Receiver,started=false;
            var stop=new CancellationTokenSource(TimeSpan.FromSeconds(seconds+8));
            var token=stop.Token;
            var result=new ReviewTake();
            Task<CallerResult> receive=null;
            bool keep=false;
            Action require=()=>{
                token.ThrowIfCancellationRequested();
                if(closing||epoch!=session||!State.Attached||State.Muted||State.Armed!=armed||RouteKey()!=connectedRoute)
                    throw new OperationCanceledException();
            };
            checkCancel=stop;checkingSince=-1;Refresh();
            try{
                if(tap!=ReviewTap.Mix){
                    var ready=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    receive=CheckReceiver.Capture(seconds,simulated,ready,token);
                    await ready.Task;
                    require();
                }
                if(needMix){
                    await engine.Send("MIX","START",seconds);
                    started=true;require();
                }
                checkingSince=time.ElapsedMilliseconds;
                if(needMix){
                    while(true){
                        await Task.Delay(65,token);require();
                        if(receive!=null&&receive.IsCompleted)result.Receiver=await receive;
                        var r=await engine.Send("MIX","STATUS");require();
                        if(r.Length!=5||r[1]=="idle")throw new IOException("The mix changed. This take was discarded.");
                        if(r[1]=="ready")break;
                        if(r[1]!="capturing")throw new InvalidDataException("Invalid check audio.");
                    }
                    // Snapshot writing and file I/O use the loader, leaving
                    // the UI control channel and the separate mute pipe free.
                    string path=CheckFile(".wav");
                    try{
                        var end=await loader.Send("MIX","END",path);
                        require();
                        if(end.Length!=3)throw new InvalidDataException("Invalid check audio.");
                        result.Mix=await Task.Run(()=>{
                            var file=new FileInfo(path);
                            if(file.Length>3840044)throw new InvalidDataException("Invalid check audio.");
                            var bytes=File.ReadAllBytes(path);
                            try{return ReviewTake.Read(bytes,"Relay mix",I(end[1]),I(end[2]));}
                            finally{Array.Clear(bytes,0,bytes.Length);}
                        },token);
                    }finally{if(File.Exists(path))File.Delete(path);}
                }
                if(receive!=null)result.Receiver=await receive;
                require();
                // Do not publish a result against stale UI data after an
                // interruption that landed between normal status polls.
                var status=await engine.Send("STATUS");
                if(status.Length<31||status[1]!="attached"||status[5]!=(armed?"1":"0")||
                   status[6]!="0"||status[30]!="0"||I(status[29])!=interruptionCounter)
                    throw new OperationCanceledException();
                require();
                keep=true;return result;
            }finally{
                if(!keep)stop.Cancel();
                if(started&&!keep&&!closing)await Send("MIX","CANCEL");
                if(!keep){
                    if(receive!=null)try{result.Receiver=await receive;}catch(Exception){}
                    result.Clear();
                }
                bool revoked=keep&&(token.IsCancellationRequested||closing||epoch!=session);
                checkCancel=null;checkingSince=-1;stop.Dispose();
                if(!closing)Refresh();
                if(revoked){result.Clear();throw new OperationCanceledException();}
            }
        }

        internal void EndReviewPreview(){
            if(!reviewPlayback)return;
            reviewPlayback=false;
            // A pending replacement can own previewToken before it produces
            // any sound. Release this take even if another loader is waiting.
            int token=reviewToken;reviewToken=0;
            if(token>0){
                if(previewToken==token){previewToken=0;previewSeq++;}
                _=Send("RELEASE",token);
            }
            if(!closing&&engine!=null)UnloadReview();
        }
        bool reviewPlayback;
        int reviewToken;
        const int CheckKey=999999997;
        async void UnloadReview(){
            await loading.WaitAsync();
            try{if(!closing&&!reviewPlayback&&State.Attached)await Send("UNLOAD",CheckKey);}
            finally{loading.Release();}
        }
        internal async Task HearCheck(CallerResult source,int mode,CancellationToken cancel){
            if(source==null||CheckingMix||State.Armed||State.Muted||!State.Attached)
                throw new InvalidOperationException("Disarm output before listening.");
            if(mode<0||mode>7)throw new ArgumentOutOfRangeException();
            int epoch=session,stamp=revision;
            EndReviewPreview();
            var job=mode==0?source:await Task.Run(()=>CallerRenderer.ForReview(source,mode-1,cancel),cancel);
            cancel.ThrowIfCancellationRequested();
            if(closing||epoch!=session||stamp!=revision||CheckingMix||State.Armed||State.Muted||!State.Attached)
                throw new OperationCanceledException();
            reviewPlayback=true;
            var start=PreviewCaller(job,true);
            int startingToken=reviewToken=previewToken;
            try{await start;cancel.ThrowIfCancellationRequested();}
            catch{if(reviewToken==startingToken)EndReviewPreview();throw;}
        }
    }
}
