using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class Settings
    {
        public int PadDelayMs;
    }

    public partial class Controller
    {
        internal const int MaxTalkDelay=1500;
        internal int TalkDelay=>Settings.PadDelayMs>=0&&Settings.PadDelayMs<=MaxTalkDelay?Settings.PadDelayMs:0;
        internal int DirectDelay(Pad pad)=>CanUseMic&&pad.LiveSend>0&&(!Settings.Standalone||!String.IsNullOrEmpty(Settings.OutputDevice))?TalkDelay:0;

        sealed class WaitingPad
        {
            internal int Id;
            internal long Due;
            internal readonly CancellationTokenSource Cancel=new CancellationTokenSource();
        }
        // Only direct sends get a lead-in. Each run owns its token through
        // both preparation and the last part of the wait on the UI dispatcher.
        readonly Dictionary<int,WaitingPad> talkWaits=new Dictionary<int,WaitingPad>();
        internal int TalkRemaining{
            get{
                if(talkWaits.Count==0)return 0;
                long due=long.MaxValue;
                foreach(var pending in talkWaits.Values)due=Math.Min(due,pending.Due);
                return (int)Math.Max(0,due-time.ElapsedMilliseconds);
            }
        }
        void CancelTalk(int token){
            WaitingPad item;
            if(!talkWaits.TryGetValue(token,out item))return;
            talkWaits.Remove(token);
            launching.Remove(token);
            int held;
            if(heldPads.TryGetValue(item.Id,out held)&&held==token)heldPads.Remove(item.Id);
            item.Cancel.Cancel();
        }
        void ClearTalk(){
            if(talkWaits.Count>0)foreach(int token in talkWaits.Keys.ToArray())CancelTalk(token);
        }
        internal void SaveTalkDelay(int ms){
            if(ms<0||ms>MaxTalkDelay||Settings.PadDelayMs==ms)return;
            int old=Settings.PadDelayMs;
            Settings.PadDelayMs=ms;
            try{SaveSettings(true);}
            catch(Exception e){Settings.PadDelayMs=old;Message(e.Message);return;}
            ClearTalk();
        }
        bool CanWait(Pad p,bool cooling){
            if(talkWaits.Count!=0&&p.Mode!="Overlap"){
                var previous=talkWaits.Where(x=>x.Value.Id==p.Id).Select(x=>x.Key).ToArray();
                if(previous.Length!=0){
                    if(p.Mode=="One shot"||cooling&&(p.Mode=="Restart"||Hold(p)))return false;
                    foreach(int token in previous)CancelTalk(token);
                    if(p.Mode=="Play / stop"||p.Mode=="Loop"||p.Mode=="Pause / resume")return false;
                }
            }
            if(talkWaits.Count<16)return true;
            Message("Already waiting for 16 sounds.");
            return false;
        }
        async Task WaitForTalk(WaitingPad item){
            // Short Windows timers can finish a little early. Check against
            // the same monotonic clock that controls the late-start cutoff.
            while(true){
                item.Cancel.Token.ThrowIfCancellationRequested();
                int ms=(int)(item.Due-time.ElapsedMilliseconds);
                if(ms<=0)return;
                await Task.Delay(ms,item.Cancel.Token);
            }
        }
    }

    public sealed partial class MainWindow
    {
        void OpenTalkTiming(){
            var panel=PanelView("Push-to-talk");
            var delay=app.TalkDelay;
            var timing=Loc.Raw("",24,Ink,true);
            var outcome=Note("");
            Ui.LiveRegion(outcome);
            var practice=Btn("Hold Space or press here",null,"mic",MintDim,Mint);
            var watch=new Stopwatch();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(35)};
            bool mouse=false;
            Action draw=()=>{
                long left=Math.Max(0,delay-watch.ElapsedMilliseconds);
                timing.Text=left>0?left+" ms":Loc.Text("Start");
                timing.Foreground=B(left>0?Ink:Mint);
                if(left==0)timer.Stop();
            };
            Action reset=()=>{
                timer.Stop();watch.Reset();
                if(practice.IsMouseCaptured)practice.ReleaseMouseCapture();
                timing.Text=delay+" ms";timing.Foreground=B(Ink);
                outcome.Text=Live.Armed?"Turn off live output to practice.":"Test with output off. This exercise is silent.";
            };
            Action<bool> begin=fromMouse=>{
                if(watch.IsRunning||Live.Armed)return;
                if(fromMouse&&!practice.CaptureMouse())return;
                mouse=fromMouse;
                outcome.Text="Hold talk";watch.Restart();timer.Start();draw();
            };
            Action<bool> end=fromMouse=>{
                if(!watch.IsRunning||mouse!=fromMouse)return;
                timer.Stop();watch.Stop();
                if(practice.IsMouseCaptured)practice.ReleaseMouseCapture();
                timing.Text=watch.ElapsedMilliseconds+" ms";
                bool early=watch.ElapsedMilliseconds<delay;
                timing.Foreground=B(early?Gold:Mint);
                outcome.Text=early?"Released before the start. Try holding longer.":"You held through the start. Keep holding until the sound ends.";
                Ui.Announce(outcome);
            };
            timer.Tick+=(o,e)=>draw();
            practice.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Space){e.Handled=true;if(!e.IsRepeat)begin(false);}};
            practice.PreviewKeyUp+=(o,e)=>{if(e.Key==Key.Space){e.Handled=true;end(false);}};
            practice.PreviewMouseLeftButtonDown+=(o,e)=>{e.Handled=true;practice.Focus();begin(true);};
            practice.PreviewMouseLeftButtonUp+=(o,e)=>{e.Handled=true;end(true);};
            practice.LostKeyboardFocus+=(o,e)=>{if(watch.IsRunning)reset();};
            practice.LostMouseCapture+=(o,e)=>{if(watch.IsRunning&&mouse)reset();};
            EventHandler lost=(o,e)=>{if(watch.IsRunning)reset();};
            Deactivated+=lost;
            Add(panel,Note("If chat cuts off the start, hold your talk key as you trigger a pad. Try 150 ms, then adjust with a listener."),0);
            Add(panel,Tune("Pad delay",0,Controller.MaxTalkDelay,delay,25,x=>x==0?Loc.Text("Off"):x+" ms",x=>{delay=(int)x;reset();}));
            Add(panel,Note("Only direct sends wait. Previews, local-only playback, scenes and setlists keep their own timing.",Muted,12),6);
            Section(panel,"Try the timing");
            Add(panel,Box(Col(timing,Space(outcome,0,6)),Bg,12,10));
            Add(panel,practice);
            Add(panel,Note("Space stands in for your talk key here. Relay cannot open or verify a game’s voice gate.",Muted,12),6);
            Footer(Btn("Save delay",()=>{app.SaveTalkDelay(delay);if(app.TalkDelay==delay)OpenSettings();},null,Mint,MintInk));
            reset();
            panelTick=()=>{
                if(Live.Armed&&practice.IsEnabled){reset();practice.IsEnabled=false;outcome.Text="Turn off live output to practice.";}
                if(!Live.Armed&&!practice.IsEnabled){practice.IsEnabled=true;reset();}
            };
            panelCleanup=()=>{Deactivated-=lost;reset();};
            panelTick();
        }
    }
}
