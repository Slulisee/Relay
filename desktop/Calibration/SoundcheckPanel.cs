using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        void OpenSoundcheck(){
            if(app.HasRetainedMute){OpenRoutes();return;}
            var panel=PanelView("Soundcheck");
            var cancel=new CancellationTokenSource();
            bool closed=false,starting=false,seen=false;
            int owner=0,stage=-1;
            var destination=Loc.Raw("",14,Bright,true);
            var connection=T("",12,RailSoft);
            var emblem=Icon("phones",Brand,25);
            var line=Columns(37,-1);
            Put(line,emblem);Put(line,Col(destination,Space(connection,0,2)),1);
            Add(panel,Box(line,Rail,13,10),0);

            var receiver=Note("",Gold,13);
            LiveRegion(receiver);
            if(!S.Standalone){
                receiver.Text="Checking B1…";
                Add(panel,receiver,7);
            }
            if(app.Fake)Add(panel,Note("Simulation · example results",Gold,12),6);
            var connect=Btn("Audio setup",OpenRoutes,"link");
            var route=Btn(S.Standalone?"Signal check":"Check B1",()=>{if(S.Standalone)OpenSignal();else OpenRouteCheck();},"wave");
            var actions=Pair(connect,route);
            bool connected=Live.Attached&&!RouteFault;
            if(!connected)Add(panel,actions,9);
            Add(panel,T("Headphone test",15,Ink,true),14);
            var indicators=Columns(-1,-1,-1);
            var lamps=new Border[3];
            var captions=new TextBlock[3];
            var pins=new Border[3];
            string[] ears={"Left","Center","Right"};
            for(int i=0;i<3;i++){
                var cap=captions[i]=T(ears[i],14,Muted,true);
                cap.HorizontalAlignment=HorizontalAlignment.Center;
                var track=Columns(-1,14,-1);
                for(int end=0;end<=2;end+=2){
                    if(i==0&&end==0||i==2&&end==2)continue;
                    Put(track,new Border{Height=1,Background=B(Line)},end);
                }
                pins[i]=Put(track,new Border{Width=9,Height=9,Background=B(Muted),CornerRadius=new CornerRadius(5)},1);
                var lamp=lamps[i]=Box(Col(track,Space(cap,0,3)),Clear,0,5);
                lamp.Padding=new Thickness(0,7,0,5);
                AutomationProperties.SetAutomationId(lamp,"Ear"+i);
                Put(indicators,lamp,i);
            }
            Add(panel,Box(indicators,Tile,2,7),7);
            var audioText=Note("",Muted,13);LiveRegion(audioText);
            Add(panel,audioText,6);
            var test=Btn("Test headphones",null,"phones",LilacDim,Lilac);
            var stopTest=Btn("Stop preview",null,"stop");
            AutomationProperties.SetAutomationId(test,"StereoTest");
            AutomationProperties.SetAutomationId(stopTest,"StereoStop");
            Add(panel,Pair(test,stopTest),8);
            Add(panel,T("Microphone channel",15,Ink,true),14);
            var levelL=new LevelMeter("Left channel");
            var levelR=new LevelMeter("Right channel");
            var levels=Columns(19,-1,15,19,-1);
            Put(levels,T("L",12,Muted));Put(levels,levelL,1);Put(levels,T("R",12,Muted),3);Put(levels,levelR,4);
            Add(panel,levels,8);
            var micText=Note("",Muted,13);LiveRegion(micText);
            Add(panel,micText,6);
            var checkMic=Btn("Check microphone",null,"mic");
            var use=Btn("Use left mic",null,"check",Mint,MintInk);
            var tryVoice=Btn("Try my voice",OpenPhrase,"wave");
            AutomationProperties.SetAutomationId(checkMic,"MeasureMic");
            AutomationProperties.SetAutomationId(use,"ConfirmMic");
            Add(panel,Pair(checkMic,tryVoice),8);Add(panel,use,6);Ui.Show(use,false);
            var warning=Note("Potato can still send your dry mic to B1. Leave calls first and make sure your headphone monitor is private.",Gold,12);
            if(!S.Standalone)Add(panel,warning);
            if(connected)Add(panel,actions,9);
            var timer=new Stopwatch();
            long last=0;
            InputCalibration measuring=null;
            Controller.MicChoice suggestion=null;
            string feedback=null,micResult=null;
            bool speaking=false;
            int startInput=0;
            int startRoute=app.SoundcheckSession;

            void Mark(int selected){
                if(stage==selected)return;
                stage=selected;
                for(int i=0;i<3;i++){
                    bool active=i==selected;
                    lamps[i].Background=B(active?Ink:Clear);
                    pins[i].Background=B(active?Bg:Muted);
                    pins[i].CornerRadius=new CornerRadius(active?1:5);
                    captions[i].Foreground=B(active?Bg:Muted);
                    captions[i].Text=(active?"▶  ":"")+Loc.Text(ears[i]);
                }
                if(selected>=0){seen=true;audioText.Text=ears[selected]+" · "+Monitor;Announce(audioText);}
            }
            void ClearChoice(){suggestion=null;Ui.Show(use,false);}
            void EndMic(){
                if(timer.IsRunning)app.EndChannelCheck();
                timer.Reset();measuring=null;
            }
            void StopTest(){
                int token=owner;owner=0;seen=false;Mark(-1);
                app.StopDraft(token);
            }
            void Status(){
                if(closed)return;
                if(app.HasRetainedMute){OpenRoutes();return;}
                bool ready=Live.Attached&&!RouteFault;
                if(startRoute!=app.SoundcheckSession){
                    startRoute=app.SoundcheckSession;EndMic();StopTest();ClearChoice();
                    feedback=micResult=null;
                }
                string title=S.Standalone?Loc.Text("Default playback device"):"Voicemeeter Potato  →  A1";
                string device;
                if(S.Standalone&&!string.IsNullOrEmpty(S.MonitorDevice))
                    title=app.Outputs.TryGetValue(S.MonitorDevice,out device)?device:Loc.Text("Device missing · choose another");
                if(destination.Text!=title){destination.Text=title;destination.ToolTip=title;}
                string msg=!ready?"Audio disconnected":Live.Armed?"Disarm output before listening.":Live.Muted?"App mute":S.Standalone?"Windows audio":"Original mic can still reach B1";
                if(connection.Text!=Loc.Text(msg))connection.Text=msg;
                bool listen=app.HeadphoneReady;
                if(owner!=0){
                    int next=app.HeadphonePosition(owner);
                    if(next==-1||!listen){
                        feedback=seen&&stage==2&&next==-1?"Did you hear left, center, then right? Check your monitor if a side is missing.":null;
                        StopTest();
                    }else if(next>=0)Mark(next);
                }
                if(owner==0){
                    string info=!ready?"Connect your monitor in Audio setup.":Live.Muted?"Unmute Relay to test your headphones.":Live.Armed?"Finish playback and disarm the output first.":
                        feedback??"Lower your headphone volume. Three quiet pulses play only on the monitor.";
                    if(audioText.Text!=Loc.Text(info))audioText.Text=info;
                }
                bool available=ready&&app.CanCheckChannel&&!app.InPhrase&&!app.CheckingMix&&!Live.Recording&&!Live.Loopback&&!app.PreparingCapture&&
                    !(S.Standalone&&S.MicDevice=="none")&&owner==0&&!starting&&!Live.Preview;
                if(timer.IsRunning){
                    if(!available||!app.CheckingChannel||startInput!=app.InputRevision){
                        EndMic();micResult=InputCalibration.Changed;
                    }else{
                        long ms=timer.ElapsedMilliseconds;
                        if(last!=app.InputSample){
                            last=app.InputSample;measuring.Add(ms,Live.Left,Live.Right,Live.InputCorrelation);
                        }
                        if(ms>=InputCalibration.Duration){
                            var result=measuring.Finish();EndMic();
                            app.RecordMicAssessment(result);
                            suggestion=app.RecommendMic(result);
                            micResult=app.MonoUnsafe?InputCalibration.PhaseWarning:suggestion==null?InputCalibration.Describe(result):
                                result==InputVerdict.Mirrored?"Both sides match. Confirm left if this is your mic.":
                                result==InputVerdict.Left?"Speech is strongest on the left.":"Speech is strongest on the right.";
                            if(suggestion!=null){
                                Look(use,suggestion.Channel==1?"Use left mic":"Use right mic","check",Mint,MintInk);
                                Ui.Show(use,true);
                                Dispatcher.BeginInvoke(DispatcherPriority.Loaded,(Action)(()=>{
                                    if(!closed&&suggestion!=null&&use.IsVisible&&checkMic.IsKeyboardFocusWithin)use.BringIntoView();
                                }));
                            }
                            micText.Text=micResult;Announce(micText);
                        }else{
                            bool now=ms>=InputCalibration.Quiet;
                            string next=(now?"Speak normally":"Stay quiet")+" · "+((now?6000:2000)-ms+999)/1000+" s";
                            if(micText.Text!=Loc.Text(next))micText.Text=next;
                            if(now!=speaking){speaking=now;Announce(micText);}
                        }
                    }
                }
                if(suggestion!=null&&!app.CanConfirmMic(suggestion)){ClearChoice();micResult=InputCalibration.Changed;}
                if(!timer.IsRunning){
                    string detail=StripMuted?Controller.MutedStripNotice:S.Standalone&&S.MicDevice=="none"?"No microphone selected.":
                        !ready?"Connect to your audio system first.":Live.Armed?InputCalibration.Disable:Live.Muted?InputCalibration.Unmute:
                        micResult??(S.Channel==0?InputCalibration.Intro:Channels[S.Channel]);
                    if(micText.Text!=Loc.Text(detail))micText.Text=detail;
                }
                levelL.Sample(ready&&!StripMuted?Live.Left:0);levelR.Sample(ready&&!StripMuted?Live.Right:0);
                test.IsEnabled=listen&&owner==0&&!Live.Preview&&!starting&&!app.AnyPreview;
                stopTest.IsEnabled=owner>0;
                checkMic.IsEnabled=available&&!timer.IsRunning&&!app.AnyPreview;
                tryVoice.IsEnabled=checkMic.IsEnabled&&S.Channel!=0&&(S.Channel!=3||!app.MonoUnsafe);
            }
            test.Click+=async(s,e)=>{
                if(closed||!test.IsEnabled)return;
                starting=true;seen=false;feedback=null;test.IsEnabled=false;
                try{
                    var playback=app.PlayHeadphones(out owner);
                    stopTest.IsEnabled=owner>0;
                    await playback;
                }catch(Exception){if(!closed){StopTest();feedback="Preview unavailable. Check your monitor in Audio setup.";}}
                finally{starting=false;if(!closed)Status();}
            };
            stopTest.Click+=(s,e)=>{StopTest();feedback=null;Status();};
            checkMic.Click+=(s,e)=>{
                if(closed||!checkMic.IsEnabled||!app.BeginChannelCheck())return;
                ClearChoice();last=app.InputSample;startInput=app.InputRevision;
                measuring=new InputCalibration();micResult=null;speaking=false;
                timer.Restart();Status();Announce(micText);
            };
            use.Click+=(s,e)=>{
                if(closed)return;
                var choice=suggestion;ClearChoice();
                micResult=app.UseMicChoice(choice,S.Center)?S.Channel==1?"Left mic confirmed. Output is still off.":"Right mic confirmed. Output is still off.":InputCalibration.Changed;
                Status();Announce(micText);
            };
            async Task CheckSessions(){
                try{
                    var sample=await Task.Run(()=>B1Report.Query(false,app.Fake,cancel.Token));
                    if(closed)return;
                    receiver.Text=sample.Status!="ok"?"B1 status unavailable.":sample.Partial?"Partial snapshot":
                        sample.Sessions==0?"No active sessions reported":"Active sessions reported"+" · "+sample.Sessions;
                    receiver.Foreground=B(sample.Status=="ok"&&!sample.Partial&&sample.Sessions==0?Muted:Gold);
                    Announce(receiver);
                }catch(Exception){if(!closed)receiver.Text="B1 status unavailable.";}
            }
            panelTick=Status;
            panelCleanup=()=>{closed=true;cancel.Cancel();EndMic();StopTest();};
            Status();
            if(!S.Standalone)_=CheckSessions();
        }
    }
}
