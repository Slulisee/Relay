using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;

namespace Relay
{
    public partial class Controller
    {
        AppReplaySession appReplay;
        long appReplayAt=-1;
        internal bool AppReplayActive=>appReplay!=null;
        internal bool AppReplayReady=>AppReplayActive&&appReplayAt>=0&&!appReplay.Finishing;
        internal string AppReplayName=>appReplay?.Name??"";
        internal int AppReplayPid=>appReplay?.Pid??0;
        internal int AppReplaySeconds=>appReplay?.Seconds??0;
        internal double AppReplayBuffered=>appReplayAt<0?0:
            Math.Min(AppReplaySeconds,(time.ElapsedMilliseconds-appReplayAt)/1000d);

        internal void StartAppReplay(int pid,long creationFileTimeUtc,int seconds){
            if(AppReplayActive||CaptureBlocked()||State.Recording||State.Loopback||loop!=null)return;
            if(pid<=0||creationFileTimeUtc<=0||!(seconds==5||seconds==15||seconds==30)){
                Message("Choose a running app in this Windows session.");return;
            }
            if(!State.Attached||State.Muted||Settings.Replay!=0||replayMode>0||replayWrites!=0||RouteKey()!=connectedRoute){
                Message("Connect audio and turn off mic replay first.");return;
            }
            if(simulated&&String.IsNullOrEmpty(SyntheticCaptureHelper)){
                Message("App replay is unavailable in simulation.");return;
            }
            var exe=simulated?SyntheticCaptureHelper:Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayCapture.exe");
            try{
                var run=new AppReplaySession(pid,creationFileTimeUtc,seconds,exe,Destination(),simulated);
                BeginAppReplay(run);
            }catch(ArgumentException){Message(AppReplaySession.Gone);}
            catch(Win32Exception){Message(AppReplaySession.Unavailable);}
            catch(InvalidOperationException e){Message(e.Message);}
        }
        bool ReplayCurrent(AppReplaySession run,int current,int generation){
            return appReplay==run&&!closing&&!connecting&&!run.Cancelled&&current==session&&
                generation==captureGeneration&&State.Attached&&!State.Muted&&CanUseMic&&
                Settings.Replay==0&&connectedRoute==RouteKey();
        }
        async void BeginAppReplay(AppReplaySession run){
            int current=session,generation=++captureGeneration;
            appReplay=run;appReplayAt=-1;
            State.Recording=State.Loopback=true;recordAt=time.ElapsedMilliseconds;
            capturePending=true;ReviewRecording=true;
            Task<CaptureTake> capture=null;
            CaptureTake take=null;
            string message=null;
            try{
                Refresh();
                if(!ReplayCurrent(run,current,generation))return;
                capture=Task.Run(()=>run.Run());
                if(await Task.WhenAny(capture,run.Ready)==run.Ready&&!capture.IsCompleted){
                    if(!ReplayCurrent(run,current,generation))run.Forget();
                    else{
                        appReplayAt=recordAt=time.ElapsedMilliseconds;
                        capturePending=false;
                        Refresh();
                    }
                }
                try{take=await capture;}
                finally{capture=null;}
                if(!ReplayCurrent(run,current,generation))return;
                CaptureReview=take;take=null;
                message="Review your recording in Capture & replay.";
            }catch(OperationCanceledException){}
            catch(TimeoutException e){message=e.Message;}
            catch(InvalidOperationException e){message=e.Message;}
            catch(ArgumentException){message=AppReplaySession.Gone;}
            catch(InvalidDataException){message="This app replay is empty or incomplete.";}
            catch(EndOfStreamException){message="This app replay is empty or incomplete.";}
            catch(Exception){message=AppReplaySession.Stopped;}
            finally{
                // A failed indicator refresh must never leave a hidden worker.
                if(capture!=null){
                    run.Forget();
                    try{(await capture)?.Clear();}catch(Exception){}
                }
                take?.Clear();
                if(appReplay==run){
                    appReplay=null;appReplayAt=-1;
                    State.Recording=State.Loopback=capturePending=false;
                    if(!run.Cancelled&&message!=null&&current==session&&generation==captureGeneration)Message(message);
                    Refresh();
                }
            }
        }
        internal void ReviewAppReplay(){
            if(!AppReplayReady)return;
            if(closing||connecting||!State.Attached||!CanUseMic||State.Muted||
                Settings.Replay!=0||connectedRoute!=RouteKey()){ForgetAppReplay();return;}
            capturePending=true;
            appReplay.Snapshot();
            Refresh();
        }
        internal void ForgetAppReplay(){
            if(!AppReplayActive||appReplay.Cancelled)return;
            captureGeneration++;capturePending=true;
            appReplay.Forget();
            Refresh();
        }
    }
}
