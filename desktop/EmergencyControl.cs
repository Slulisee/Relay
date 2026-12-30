using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {
        // Only this small gate and Link.Send (nonblocking TryAdd) are shared
        // with the key thread. All scenes, inputs, meters and WPF stay on UI.
        readonly object keyGate=new object();
        Link shortcutRoute;
        Dispatcher shortcutUI;
        int nextCut,activeCuts,muteChanges,mutePending,confirmedAt;
        bool canUnmute,checkMute;
        internal bool CheckMuteOnExit {get{lock(keyGate)return retainedMute||checkMute||State.Muted||State.PadsOnly||requestingPads;}}
        void SetShortcutRoute(Link route){
            lock(keyGate){
                shortcutRoute=route;
                shortcutUI=route==null?null:Dispatcher.CurrentDispatcher;
                activeCuts=mutePending=0;
                canUnmute=checkMute=false;
                ++muteChanges;
            }
        }
        // A reconnect can reuse the same engine and pipes. An observation
        // from the previous route must never turn its first Mute into Unmute.
        void ResetShortcutConfirmation(){
            lock(keyGate){canUnmute=false;++muteChanges;}
        }
        int PollStamp(){lock(keyGate)return muteChanges;}
        void ConfirmShortcutState(int stamp,bool muted){
            lock(keyGate){
                if(connecting||stamp!=muteChanges||activeCuts!=0||mutePending!=0)return;
                if(muted&&!canUnmute)confirmedAt=Environment.TickCount;
                canUnmute=muted&&State.Attached;
                checkMute=muted||State.PadsOnly;
            }
        }

        // Called by the global hotkey thread. A second press can only request
        // unmute after a fresh poll, never as the other half of a pending cut.
        internal void EmergencyPress(bool mute,int timestamp,Func<bool> stillEnabled){
            Link route;
            Dispatcher ui;
            int ticket=0,unmuteStamp=0;
            Task<string[]> sent=null;
            lock(keyGate){
                route=shortcutRoute;ui=shortcutUI;
                if(route==null)return;
                if(mute&&canUnmute&&unchecked(timestamp-confirmedAt)>=0){
                    // Consume this confirmation. A second press before the
                    // dispatcher sees this one must reinforce mute instead.
                    canUnmute=false;
                    unmuteStamp=++muteChanges;
                }else{
                    if(nextCut==Int32.MaxValue)nextCut=0;
                    ticket=++nextCut;
                    activeCuts++;++muteChanges;canUnmute=false;
                    if(mute)checkMute=true;
                    try{sent=route.Send("CUT",ticket,mute?1:0);}
                    catch(Exception e)when(e is IOException||e is InvalidOperationException){}
                }
            }
            // DispatcherPriority.Send runs before ordinary scene timers and
            // queued continuations. The engine is already enforcing the cut.
            if(ui.HasShutdownStarted)return;
            ui.BeginInvoke(DispatcherPriority.Send,new Action(()=>{
                if(route!=emergency||closing)return;
                if(ticket!=0)FinishCut(route,ticket,mute,sent);
                else if(State.Muted&&stillEnabled()&&unchecked((uint)(Environment.TickCount-timestamp))<=250)
                    ChangeMute(false,unmuteStamp);
            }));
        }
        async void FinishCut(Link route,int ticket,bool mute,Task<string[]> sent){
            try{
                if(mute){CancelCheck(true);ClearCaptureSession();}
                else ClearStoppedSounds();
                if(sent==null)throw new IOException();
                await sent;
            }catch(Exception){
                if(closing||route!=emergency)return;
                // An older engine, broken pipe or lost reply still gets the
                // original command through the ordinary control connection.
                bool ok=mute?await Send("MUTE",1):await Send("STOP");
                if(!ok&&mute)Message("Mute not confirmed. Check hardware mute.");
            }finally{
                if(!closing&&route==emergency)EndCut(route,ticket);
            }
        }
        async void EndCut(Link route,int ticket){
            // Behind all previously submitted starts on the normal FIFO.
            // A late completion must never lift a newer barrier.
            for(int i=0;i<3;i++){
                if(closing||route!=emergency)return;
                try{await engine.Send("CUTEND",ticket);break;}
                catch(Exception e){
                    if(i==2){Message(e.Message);break;}
                    await Task.Delay(50);
                }
            }
            if(closing||route!=emergency)return;
            lock(keyGate){activeCuts--;muteChanges++;}
            Poll();Meters?.Invoke();
        }
    }
}
