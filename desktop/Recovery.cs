using System;
using System.IO;
using System.Threading.Tasks;

namespace Relay
{
    public partial class Controller
    {
        internal const string RecoveryNotice="Previous session interrupted. Recover while muted in Audio setup.";
        internal bool RecoveryBusy {get{return connecting||closing;}}
        internal bool HasRetainedMute {get{return retainedMute;}}
        internal async Task<bool> RecoverMutedAsync(){
            if(!retainedMute||connecting||closing||engineLease==null||engine==null||audio==null||audio.HasExited)return false;
            connecting=true;ResetShortcutConfirmation();
            try{
                CancelCheck(true);ClearCaptureSession();ClearReady();loaded.Clear();
                if(Settings.Standalone&&!simulated)
                    throw new IOException("Recovery requires the previous Potato route.");
                var route=RouteKey();
                var current=await engine.Send("STATUS");
                if(current.Length>31&&current[31]=="1"&&current[1]=="fault"&&current[6]=="1"&&current[5]=="0"){
                    await engine.Send("RECOVER","VM");
                    current=await engine.Send("STATUS");
                }
                // A reply may have been lost. Only this process can prove
                // ownership by reading INPUTID on the new generation.
                if(current.Length<31||current[1]!="attached"||current[5]!="0"||current[6]!="1"||
                   current[11]!="0"||current[23]!="0"||current[30]=="1")
                    throw new IOException("No interrupted Potato session is ready.");
                var proof=await engine.Send("INPUTID");
                if(closing||route!=RouteKey())return false;
                bool reset=BindInput(proof);
                connectedRoute=route;attached=true;replayMode=-1;
                retainedMute=false;ApplyState(current);
                SetShortcutRoute(emergency);
                await SendOptions();
                SaveSettings();
                Message(reset?"Microphone changed. Choose the channel again in Audio setup.":
                    "Recovered with App mute on. Unmute and enable B1 separately.");
                return true;
            }catch(Exception e){Message(e.Message);return false;}
            finally{connecting=false;ResetShortcutConfirmation();Refresh();}
        }
    }
}
