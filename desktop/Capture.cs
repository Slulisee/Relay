using System;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
namespace Relay
{
    public partial class Controller
    {
        bool capturePending;
        long recordAt;
        Process loop;
        bool discardLoop;
        public double CaptureSeconds {get{return State.Recording?(time.ElapsedMilliseconds-recordAt)/1000d:0;}}
        internal bool PreparingCapture {get{return capturePending||CaptureReviewBusy;}}
        bool CaptureBlocked(){
            if(!CanUseMic){Message(MutedStripNotice);return true;}
            if(closing||connecting||PreparingCapture||CheckingMix)return true;
            if(!HasCaptureReview)return false;
            Message("Review or discard your pending recording first.");
            return true;
        }
        void RemoveCaptureFile(string path){
            try{if(File.Exists(path))File.Delete(path);}
            catch(Exception e)when(e is IOException||e is UnauthorizedAccessException){Message("Could not remove temporary audio. Restart Relay to retry.");}
        }
        public async void Capture(){
            if(AppReplayActive)return;
            if(CaptureBlocked())return;
            if(State.Loopback){StopLoopback(true);return;}
            int current=session,generation=++captureGeneration;
            capturePending=true;
            try{
                if(!State.Recording){
                    if(!State.Attached||State.Muted){Message("Connect an unmuted microphone to record.");return;}
                    ReviewRecording=Settings.ReviewCaptures;
                    if(await Send("CAPTURE","BEGIN")&&current==session&&generation==captureGeneration&&!closing){
                        State.Recording=true;recordAt=time.ElapsedMilliseconds;
                        // BEGIN has already replaced the replay ring. A later
                        // settings refresh must not send a redundant REPLAY 0.
                        replayMode=Settings.Replay=0;
                    }
                }else{
                    string tmp=CheckFile(".wav");
                    try{
                        await loader.Send("CAPTURE","END",tmp);
                        State.Recording=false;
                        if(current==session)await FinishCapture(tmp,"Voice",ReviewRecording,generation);
                    }catch(Exception e){
                        if(current==session&&generation==captureGeneration){Message(e.Message);await Send("CAPTURE","CANCEL");}
                    }finally{State.Recording=false;RemoveCaptureFile(tmp);}
                }
            }finally{capturePending=false;Refresh();}
        }
        public async void CaptureCancel(){
            if(AppReplayActive){ForgetAppReplay();return;}
            if(State.Loopback){StopLoopback(false);return;}
            if(!State.Recording&&!capturePending)return;
            captureGeneration++;
            State.Recording=false;await Send("CAPTURE","CANCEL");Refresh();
        }
        public async void SaveReplay(int seconds){
            if(AppReplayActive){ReviewAppReplay();return;}
            if(CaptureBlocked())return;
            if(!State.Attached||State.Muted||State.Recording||Settings.Replay==0){Message("Enable replay before saving a clip.");return;}
            int current=session,generation=++captureGeneration;
            string path=CheckFile(".wav");
            bool review=Settings.ReviewCaptures;
            capturePending=true;
            try{
                await loader.Send("SAVE",Math.Min(Settings.Replay,seconds),path);
                if(current==session)await FinishCapture(path,"Replay",review,generation);
            }catch(Exception e){if(current==session&&generation==captureGeneration)Message(e.Message);}
            finally{RemoveCaptureFile(path);capturePending=false;Refresh();}
        }
        // The simulation build can exercise the same stdin/stdout protocol
        // with an injected fixture. Never launch a hardware capture in it.
        internal string SyntheticCaptureHelper {private get;set;}
        public async void StartLoopback(int pid){
            if(AppReplayActive||CaptureBlocked()||loop!=null||State.Recording||State.Muted)return;
            if(simulated&&String.IsNullOrEmpty(SyntheticCaptureHelper)){Message("App recording is unavailable in simulation.");return;}
            int current=session,generation=++captureGeneration;
            ReviewRecording=Settings.ReviewCaptures;
            capturePending=true;string tmp=CheckFile(".wav");
            try{
                using(var p=Process.GetProcessById(pid)){
                    string name=p.ProcessName.ToLowerInvariant();
                    if(name.StartsWith("relay")||name.StartsWith("voicemeeter")||name=="audiodg"||p.SessionId!=Process.GetCurrentProcess().SessionId)
                        throw new InvalidOperationException("Choose another application in this session.");
                }
                string exe=simulated?SyntheticCaptureHelper:Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayCapture.exe");
                discardLoop=false;
                loop=Process.Start(new ProcessStartInfo(exe,pid+" \""+tmp+"\""){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
                });
                State.Loopback=true;State.Recording=true;recordAt=time.ElapsedMilliseconds;Refresh();
                string status=await loop.StandardOutput.ReadLineAsync();
                if(status!="READY")throw new IOException("App capture requires Windows 11 or newer Windows 10 audio services and an accessible process.");
                capturePending=false;
                var worker=loop;
                await Task.Run(()=>worker.WaitForExit());
                if(!closing&&!discardLoop&&session==current&&generation==captureGeneration){
                    capturePending=true;
                    if(worker.ExitCode==0&&File.Exists(tmp)){
                        State.Recording=State.Loopback=false;
                        await FinishCapture(tmp,"App",ReviewRecording,generation);
                    }
                    else Message(worker.ExitCode==7?"No audio was playing in the selected process.":"Application stopped or capture failed.");
                }
            }catch(Exception e){Message(e.Message);}
            finally{
                loop?.Dispose();loop=null;
                State.Loopback=State.Recording=capturePending=false;
                RemoveCaptureFile(tmp);
                Refresh();
            }
        }
        public void StopLoopback(bool save){
            if(AppReplayActive){if(!save)ForgetAppReplay();return;}
            if(loop==null)return;
            if(!save){discardLoop=true;captureGeneration++;}
            try{
                if(!loop.HasExited){loop.StandardInput.Write(save?"S":"C");loop.StandardInput.Flush();}
            }catch(IOException){}
            catch(InvalidOperationException){}
        }
        void CancelLoopback(){StopLoopback(false);}
    }
}
