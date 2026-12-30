using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        bool wasAppReplay;
        enum CapturePage { Mic, App, Replay }
        sealed class CaptureSource {
            public string Name;
            public int Pid;
            public long Created;
            public string Title=>"PID "+Pid+"   ·   "+Name;
        }

        void OpenCapture(){
            ShowCapture(app.AppReplayActive?CapturePage.Replay:Live.Loopback?CapturePage.App:CapturePage.Mic);
        }
        internal void ReviewTrayReplay(){
            if(!app.AppReplayActive||!app.AppReplayReady)return;
            OpenCapture();
            app.ReviewAppReplay();
        }
        void ShowCapture(CapturePage page,Action<Action<CaptureSource>> picker=null){
            if(app.HasCaptureReview&&!app.AppReplayActive){OpenCaptureReview(app.CaptureReview);return;}
            var panel=PanelView("Capture & replay");
            var tabs=Columns(-.72,5,-.95,5,-1.47);
            string[] labels={"Mic","App","App replay"};
            for(int i=0;i<labels.Length;i++){
                var next=(CapturePage)i;
                bool selected=next==page;
                var tab=Btn(labels[i],()=>{
                    if(!selected&&!Live.Recording&&!app.AppReplayActive&&!app.PreparingCapture)
                        ShowCapture(next,picker);
                },null,selected?Ink:Tile,selected?Bg:Muted);
                tab.Padding=new Thickness(3,0,3,0);
                AutomationProperties.SetItemStatus(tab,Loc.Text(selected?"On":"Off"));
                Put(tabs,tab,i*2);
            }
            Add(panel,tabs,0);
            var contents=Col();Add(panel,contents,12);
            if(page==CapturePage.Mic)OpenMicCapture(contents);
            else AppCaptureControls(contents,page==CapturePage.Replay,picker);
            var update=panelTick;
            panelTick=()=>{
                if(app.HasCaptureReview&&!app.AppReplayActive){OpenCaptureReview(app.CaptureReview);return;}
                tabs.IsEnabled=!Live.Recording&&!app.AppReplayActive&&!app.PreparingCapture;
                Ui.Show(tabs,!app.AppReplayActive);
                update();
            };
            // Startup, review and cancellation also change state while the
            // window is minimized and meters are paused.
            if(page==CapturePage.Replay){
                var refresh=panelTick;
                void Changed(){
                    if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke((Action)Changed);return;}
                    if(panelTick==refresh)refresh();
                }
                app.Changed+=Changed;
                panelCleanup=()=>app.Changed-=Changed;
            }
            panelTick();
        }

        // Refresh on each explicit open. Only the displayed process and its
        // creation timestamp go to the replay controller, never a window title.
        void ChooseCaptureSource(Button anchor,bool replay,Action<CaptureSource> apply){
            if(app.Fake){Message(replay?"App replay is unavailable in simulation.":"App recording is unavailable in simulation.");return;}
            var options=new SortedDictionary<string,CaptureSource>(StringComparer.OrdinalIgnoreCase);
            int session;
            using(var current=Process.GetCurrentProcess())session=current.SessionId;
            foreach(var proc in Process.GetProcesses())
            using(proc){
                try{
                    if(proc.MainWindowHandle==IntPtr.Zero||proc.SessionId!=session)continue;
                    var name=proc.ProcessName;
                    if(name.StartsWith("Relay",StringComparison.OrdinalIgnoreCase)||
                       name.StartsWith("voicemeeter",StringComparison.OrdinalIgnoreCase)||
                       name.Equals("audiodg",StringComparison.OrdinalIgnoreCase))continue;
                    var item=new CaptureSource{Name=name,Pid=proc.Id,Created=replay?proc.StartTime.ToUniversalTime().ToFileTimeUtc():0};
                    options[name+"   (PID "+item.Pid+")"]=item;
                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            }
            if(options.Count==0){Message("Choose a running app in this Windows session.");return;}
            Pop(anchor,options.Select(entry=>Item(entry.Key,()=>apply(entry.Value))).ToList());
        }
        void AppCaptureControls(StackPanel panel,bool replay,Action<Action<CaptureSource>> picker){
            CaptureSource chosen=null;
            var source=Btn("",null,null,Bg,Ink,"Application to record");
            source.BorderBrush=B(Line);source.Padding=new Thickness(11,0,11,0);
            source.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            void Select(CaptureSource value){
                chosen=value;
                string text=value==null?Loc.Text("Choose an app…"):value.Title;
                source.Content=Split(Loc.Raw(text),Space(Icon("down",Muted,15),7));
                Loc.RawAction(source,Loc.Text("Application to record")+" · "+text,text);
            }
            Select(app.AppReplayActive?new CaptureSource{Pid=app.AppReplayPid,Name=app.AppReplayName}:null);
            source.Click+=(s,e)=>{
                if(app.AppReplayActive||Live.Recording)return;
                Action<CaptureSource> apply=value=>{
                    if(!app.AppReplayActive&&!Live.Recording){Select(value);panelTick?.Invoke();}
                };
                if(picker!=null)picker(apply);else ChooseCaptureSource(source,replay,apply);
            };
            var sourceBlock=Col(Labeled("Application to record",source),
                Space(Note("Includes this app and its child processes.",Muted,12),0,5));
            Add(panel,sourceBlock,0);
            var issue=Note("",Gold,13);LiveRegion(issue);
            string Blocked(){
                if(!app.CanUseMic)return Controller.MutedStripNotice;
                if(Live.Muted)return "App mute is active. For privacy, use your mixer master or hardware mute.";
                if(replay&&(!Live.Attached||S.Replay!=0))return "Connect audio and turn off mic replay first.";
                if(app.Fake&&picker==null&&!app.AppReplayActive)return replay?"App replay is unavailable in simulation.":"App recording is unavailable in simulation.";
                return "";
            }
            bool Available(){
                string reason=Blocked();
                if(issue.Text!=Loc.Text(reason))issue.Text=reason;
                Ui.Show(issue,reason!="");
                source.IsEnabled=!Live.Recording&&!app.AppReplayActive&&!app.PreparingCapture&&!app.CheckingMix;
                return source.IsEnabled&&chosen!=null&&reason=="";
            }
            if(!replay){
                var mode=Switch("Review before saving",S.ReviewCaptures,v=>{S.ReviewCaptures=v;app.ApplySettings();});
                var hint=Note("",Muted,12);
                Add(panel,mode,16);Add(panel,hint,5);
                var elapsed=T("",22,Ink,true);Add(panel,elapsed,15);Add(panel,issue);
                var launch=Btn("Record app",()=>{
                    if(app.AppReplayActive)return;
                    if(Live.Loopback)app.StopLoopback(true);
                    else if(Available())app.StartLoopback(chosen.Pid);
                },"record",RedDim,Red);
                var discard=Btn("Discard",()=>{if(!app.AppReplayActive)app.StopLoopback(false);});
                launch.Padding=discard.Padding=new Thickness(3,0,3,0);
                Footer(Pair(launch,discard,7));
                bool active=!Live.Loopback,review=!S.ReviewCaptures;
                panelTick=()=>{
                    bool available=Available();
                    bool running=Live.Loopback&&!app.AppReplayActive;
                    mode.IsEnabled=source.IsEnabled;
                    launch.IsEnabled=running?!app.PreparingCapture:available;
                    discard.IsEnabled=running;
                    if(active!=running||review!=S.ReviewCaptures){
                        active=running;review=S.ReviewCaptures;
                        Look(launch,active?(app.ReviewRecording?"Finish & review":"Finish & save"):"Record app",active?"stop":"record",RedDim,Red);
                        hint.Text=review?"Trim recordings before adding a pad. No automatic playback.":"Finish adds a pad immediately. New clips never play automatically.";
                    }
                    elapsed.Text=running?"●  "+Time(app.CaptureSeconds):app.PreparingCapture?"Preparing draft":"";
                };
                return;
            }

            int seconds=app.AppReplayActive?app.AppReplaySeconds:5;
            var options=Columns(-1,5,-1,5,-1);
            int[] spans={5,15,30};
            var times=new Button[spans.Length];
            void Paint(){
                for(int i=0;i<times.Length;i++){
                    bool selected=spans[i]==seconds;
                    Look(times[i],spans[i]+" s",selected?"check":null,selected?Ink:Tile,selected?Bg:Ink);
                    AutomationProperties.SetItemStatus(times[i],Loc.Text(selected?"On":"Off"));
                }
            }
            for(int i=0;i<times.Length;i++){
                int length=spans[i];
                times[i]=Btn(length+" s",()=>{if(!app.AppReplayActive){seconds=length;Paint();}});
                times[i].Padding=new Thickness(3,0,3,0);
                Put(options,times[i],i*2);
            }
            Paint();
            var durations=Labeled("Keep the last",options);
            Add(panel,durations,14);
            var phase=T("",14,Red,true);LiveRegion(phase);
            var clock=T("",14,Ink,true);
            var target=Loc.Raw("",16,Ink,true);
            var track=Box(null,Tile,0,4);track.Height=6;
            var fill=Box(null,Red,0,4);fill.HorizontalAlignment=HorizontalAlignment.Left;track.Child=fill;
            var progress=Col(Split(Row(Icon("record",Red),Space(phase,6)),clock),Space(track,0,8),
                Space(target,0,14),Space(Note("Includes this app and its child processes.",Muted,12),0,3));
            Add(panel,progress,0);
            Add(panel,Note("Closing this panel keeps replay running in memory. Review stops recording. Nothing is saved automatically.",Muted,13),12);
            Add(panel,issue,8);
            var start=Btn("Start app replay",()=>{
                if(!Available())return;
                app.StartAppReplay(chosen.Pid,chosen.Created,seconds);
                panelTick?.Invoke();
            },"record",RedDim,Red);
            var reviewBtn=Btn("Stop & review",()=>{
                if(app.AppReplayActive&&app.AppReplayReady)app.ReviewAppReplay();
            },null,LilacDim,Lilac);
            var forget=Btn("Stop & forget",()=>{if(app.AppReplayActive)app.ForgetAppReplay();},null,RedDim,Red);
            reviewBtn.Padding=forget.Padding=new Thickness(3,0,3,0);
            var actions=Pair(reviewBtn,forget,6);
            Footer(Col(start,actions));
            bool wasOn=false;
            double previous=-1;
            var culture=CultureInfo.GetCultureInfo(Loc.Current);
            panelTick=()=>{
                bool on=app.AppReplayActive;
                if(on&&!wasOn){
                    target.Text=new CaptureSource{Pid=app.AppReplayPid,Name=app.AppReplayName}.Title;
                    target.ToolTip=target.Text;
                }
                if(wasOn&&!on)Select(null);
                wasOn=on;
                start.IsEnabled=Available();
                options.IsEnabled=source.IsEnabled;
                Ui.Show(sourceBlock,!on);Ui.Show(durations,!on);
                Ui.Show(start,!on);Ui.Show(actions,on);Ui.Show(progress,on);
                if(!on)return;
                reviewBtn.IsEnabled=app.AppReplayReady;
                phase.Text=app.AppReplayReady?"Replay running":"App replay";
                double elapsed=Math.Round(Math.Min(seconds,Math.Max(0,app.AppReplayBuffered)),1);
                if(elapsed!=previous){
                    clock.Text="≈ "+elapsed.ToString("0.0",culture)+" / "+seconds+" s";
                    previous=elapsed;
                }
                fill.Width=track.ActualWidth*elapsed/seconds;
            };
        }
    }
}
