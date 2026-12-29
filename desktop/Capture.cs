using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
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
        void Draft(string path,string name){
            string board=Destination();
            Job("Preparing draft",async ()=>{
                try{
                    var pad=await Task.Run(()=>media.Import(path,board));
                    pad.Name=name+" "+DateTime.Now.ToString("HH.mm.ss");
                    pad.Source="";pad.Tags="recording";pad.Color=Media.Palette[3];
                    Append(new List<Pad>{pad},board);
                    Message("Saved a private draft. Use headphones to review it.");
                }finally{if(File.Exists(path))File.Delete(path);}
            });
        }
        public async void Capture(){
            if(capturePending||CheckingMix)return;
            if(State.Loopback){StopLoopback(true);return;}
            int current=session;
            capturePending=true;
            try{
                if(!State.Recording){
                    if(!State.Attached||State.Muted){Message("Connect an unmuted microphone to record.");return;}
                    if(await Send("CAPTURE","BEGIN")&&current==session&&!closing){
                        State.Recording=true;recordAt=time.ElapsedMilliseconds;
                        replayMode=-1;Settings.Replay=0;
                    }
                }else{
                    string tmp=media.Temp(".wav");
                    try{await loader.Send("CAPTURE","END",tmp);if(current==session&&!closing)Draft(tmp,"Voice");else File.Delete(tmp);}
                    catch(Exception e){Message(e.Message);await Send("CAPTURE","CANCEL");if(File.Exists(tmp))File.Delete(tmp);}
                    finally{State.Recording=false;}
                }
            }finally{capturePending=false;Refresh();}
        }
        public async void CaptureCancel(){
            if(State.Loopback){StopLoopback(false);return;}
            State.Recording=false;await Send("CAPTURE","CANCEL");Refresh();
        }
        public async void SaveReplay(int seconds){
            if(!State.Attached||State.Recording||Settings.Replay==0){Message("Enable replay before saving a clip.");return;}
            int current=session;
            string path=media.Temp(".wav");
            try{await loader.Send("SAVE",Math.Min(Settings.Replay,seconds),path);if(current==session&&!closing)Draft(path,"Replay");else File.Delete(path);}
            catch(Exception e){if(File.Exists(path))File.Delete(path);Message(e.Message);}
        }
        public async void StartLoopback(int pid){
            if(CheckingMix||loop!=null||State.Recording||capturePending)return;
            capturePending=true;string tmp=media.Temp(".wav");
            try{
                using(var p=Process.GetProcessById(pid)){
                    string name=p.ProcessName.ToLowerInvariant();
                    if(name.StartsWith("relay")||name.StartsWith("voicemeeter")||name=="audiodg"||p.SessionId!=Process.GetCurrentProcess().SessionId)
                        throw new InvalidOperationException("Choose another application in this session.");
                }
                string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayCapture.exe");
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
                if(!closing&&!discardLoop){
                    if(worker.ExitCode==0&&File.Exists(tmp)){Draft(tmp,"App");tmp=null;}
                    else Message(worker.ExitCode==7?"No audio was playing in the selected process.":"Application stopped or capture failed.");
                }
            }catch(Exception e){Message(e.Message);}
            finally{
                loop?.Dispose();loop=null;
                State.Loopback=State.Recording=capturePending=false;
                if(tmp!=null&&File.Exists(tmp))File.Delete(tmp);
                Refresh();
            }
        }
        public void StopLoopback(bool save){
            if(loop==null)return;
            if(!save)discardLoop=true;
            try{
                if(!loop.HasExited){loop.StandardInput.Write(save?"S":"C");loop.StandardInput.Flush();}
            }catch(IOException){}
            catch(InvalidOperationException){}
        }
        void CancelLoopback(){StopLoopback(false);}
    }
}
