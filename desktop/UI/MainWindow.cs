using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow : Window
    {
        readonly Controller app;
        Settings S { get {return app.Settings;} }
        State Live { get {return app.State;} }
        bool HeadphonesOnly {get{return S.Standalone&&String.IsNullOrEmpty(S.OutputDevice);}}
        bool StripMuted=>Live.Attached&&Live.Phase!="fault"&&Live.StripMuted&&(!S.Standalone||app.Fake);
        bool RouteFault=>Live.Phase=="fault";
        string Send {get{return HeadphonesOnly?"local playback":S.Standalone?"output":"B1";}}
        string Monitor {get{return S.Standalone?"monitor":"A1";}}
        readonly DockPanel chrome=new DockPanel();
        readonly Grid body=Columns(-1,0);
        readonly TextBlock notice=T("",13,Muted), status=T("",13,Muted), detail=T("",12,Soft);
        readonly LevelMeter left=new LevelMeter("Left mic"), right=new LevelMeter("Right mic"), sendMeter=new LevelMeter("Broadcast"), cueMeter=new LevelMeter("Headphones",Lilac);
        readonly List<Button> favorites=new List<Button>();
        readonly List<string> messages=new List<string>();
        readonly DispatcherTimer dismiss=new DispatcherTimer{Interval=TimeSpan.FromSeconds(6)};
        // Coalesce same-turn edits without an extra timer delay or waiting for idle.
        readonly DispatcherTimer filtering=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.Zero};
        readonly DispatcherTimer refresh=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(55)};
        Button arm,mute,setup,settingsBtn,miniBtn,stop,record,voiceBtn,listen,more,monitor,boardBtn,hotkeys,pin;
        Button nowPlaying,add,star,speech,shuffle,undo,noticeBtn;
        TextBlock soundCount,levelName;
        Border voiceArea,tools,transport,routeBar,header;
        StackPanel mark,meters;
        TextBlock product;
        UniformGrid meterGrid;
        TextBox find;
        TextBlock placeholder;
        Button clear;
        bool compact=false, dirtyBoard, wasArmed, wasMuted, wasAttached, wasRecording, wasBusy, wasStandalone, wasMonitor, wasListen, wasSimulation;
        bool wasStripMuted,wasPadsOnly,wasAllowed,wasFault;
        int previousVoice=-1;
        string previousBoard="",previousNote="";
        int previousRate=-1,previousFrames=-1;
        string previousStatus="";
        Rect beforeCompact;
        bool previousMax;
        internal static MainWindow Open(Controller controller,string folder,bool simulated)
        {
            MainWindow window=null;
            try{
                controller.Initialize(folder,simulated,()=>{
                    // Set this before creating WPF controls. It affects only this process.
                    if(!controller.Settings.GpuDrawing)
                        RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
                    window=new MainWindow(controller,true);
                });
                window.BindLibrary();
                return window;
            }catch{
                window?.Close();
                throw;
            }
        }
        public MainWindow(Controller controller):this(controller,false){}
        MainWindow(Controller controller,bool shellOnly)
        {
            app=controller??throw new ArgumentNullException("controller");
            Loc.Init(this,S.Language);
            Title=Loc.Text("Relay  ·  Soundboard & voice changer");
            ApplyTheme(S,this);Chrome(this);
            Width=Math.Min(1168,SystemParameters.WorkArea.Width);Height=Math.Min(816,SystemParameters.WorkArea.Height);
            MinWidth=612;MinHeight=482;WindowStartupLocation=WindowStartupLocation.CenterScreen;Topmost=S.Topmost;AllowDrop=true;
            chrome.Background=B(Bg);
            Ui.Scrollbars(chrome);
            Content=chrome;
            // During a large open only settings and board names are available.
            // No pad queries, input devices, callbacks or audio until Load returns.
            BuildRail();BuildHeader();BuildVoices();BuildTransport();BuildBoard();
            if(!shellOnly)BindLibrary();
        }
        void BindLibrary()
        {
            app.ReviewPack=ConfirmPack;
            InstallScenePrompts();
            StartControlSupport();
            app.Notify+=Message;app.Changed+=Changed;app.Meters+=Tick;
            dismiss.Tick+=(s,e)=>{dismiss.Stop();NoteStatus();};
            filtering.Tick+=(s,e)=>{filtering.Stop();RefreshBoard(true);};
            refresh.Tick+=(s,e)=>{refresh.Stop();if(dirtyBoard){dirtyBoard=false;RefreshBoard(false);}};
            Loaded+=(s,e)=>{Layout();UpdateStatus(true);RefreshBoard(true);};
            SizeChanged+=(s,e)=>Layout();
            StateChanged+=(s,e)=>{if(WindowState==WindowState.Minimized)EndVoiceButton();else{Layout();UpdateStatus(true);}};
            IsVisibleChanged+=(s,e)=>{if(IsVisible)UpdateStatus(true);else EndVoiceButton();};
            Deactivated+=(s,e)=>{EndVoiceButton();ReleaseHeld();};
            PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&heldVoiceButton!=null){e.Handled=true;EndVoiceButton();}};
            Closed+=(s,e)=>{
                app.ReviewPack=null;
                EndVoiceButton();
                app.Notify-=Message;app.Changed-=Changed;app.Meters-=Tick;
                ReleaseHeld();dismiss.Stop();filtering.Stop();refresh.Stop();CleanupPanel();
            };
            PreviewKeyDown+=KeyPressed;PreviewKeyUp+=KeyReleased;
            PreviewDragOver+=(s,e)=>{if(e.Data.GetDataPresent("Relay.FromLibrary")){e.Effects=DragDropEffects.None;e.Handled=true;return;}if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effects=DragDropEffects.Copy;e.Handled=true;}};
            PreviewDrop+=(s,e)=>{
                if(e.Data.GetDataPresent("Relay.FromLibrary")||!e.Data.GetDataPresent(DataFormats.FileDrop))return;
                e.Handled=true;var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(files!=null&&files.Length>0)app.Import(files);
            };
            UpdateStatus(true);
        }
        void BuildHeader()
        {
            var g=Columns(0,-1,0);
            var logo=Logo();
            product=Space(T("Relay",24,Ink,true),11);
            product.FontWeight=FontWeights.Bold;
            mark=Row(logo,product);
            Put(g,mark);
            setup=Btn("Audio setup",OpenRoutes,"link",Sheet,Muted,"Audio route and devices");
            Put(g,Space(setup,0),1).HorizontalAlignment=HorizontalAlignment.Left;
            arm=Btn("Connect",ToggleArm,"mic",Mint,MintInk);
            mute=Btn("Mute B1",()=>app.Mute(!Live.Muted),"mute",Tile,Ink,"Mute the app's output while the engine is connected");
            pin=Btn("",()=>{S.Topmost=!S.Topmost;Topmost=S.Topmost;app.ApplySettings();UpdateStatus(true);},"pin",Clear,Muted,"Always on top");
            miniBtn=Btn("",ToggleCompact,"compact",Clear,Muted,"Toggle compact board  ·  Ctrl+M");
            settingsBtn=Btn("",OpenSettings,"tune",Clear,Muted,"Mixer and preferences");
            Put(g,Row(arm,Space(mute,8),Space(pin,10),miniBtn,settingsBtn),2);
            header=Box(g,Bg,0,0);header.Padding=new Thickness(25,18,23,14);
            Ui.Dock(chrome,header);
        }
        void BuildVoices()
        {
            var g=Columns(0,-1,0);
            voiceBtn=Btn("Voice studio",OpenStudio,"wave",Clear,Muted,"Voice presets and tuning");
            Put(g,voiceBtn);
            var f=Row();
            S.ValidateGestures();
            foreach(int i in new[]{0}.Concat(S.Pins))
            {
                int slot=favorites.Count;
                var b=Btn(Controller.Voices[i],()=>ActivateVoice((int)favorites[slot].Tag),null,Tile,Ink);
                b.Tag=i;favorites.Add(b);f.Children.Add(Space(b,6));
                if(slot!=0)WireVoiceButton(b,()=>(int)b.Tag);
            }
            more=Btn("",OpenStudio,"more",Tile,Muted,"All voices and custom presets");f.Children.Add(Space(more,6));
            Put(g,f,1);
            listen=Btn("Listen",ToggleListen,"mic",Tile,Muted,"Monitor the microphone locally");
            monitor=Btn("Monitor",ToggleMonitor,"phones",LilacDim,Lilac,"Hear live pads on your monitor");
            Put(g,Row(listen,Space(monitor,7)),2);
            voiceArea=Box(g,Tile,5,8);
            Ui.Dock(chrome,Space(voiceArea,25,0,25));
        }
        void BuildTransport()
        {
            var main=Columns(-1,0,0);
            status.FontSize=14;status.FontWeight=FontWeights.SemiBold;status.Foreground=B(Ink);
            var transportText=Col(status,Space(detail,0,3));
            transportText.VerticalAlignment=VerticalAlignment.Center;
            transportText.MouseLeftButtonUp+=(a,b)=>OpenRoutes();transportText.Cursor=Cursors.Hand;
            Put(main,transportText);
            levelName=T("B1",11,Muted,true);
            var inputs=Col(left,Space(right,0,3));inputs.VerticalAlignment=VerticalAlignment.Center;
            var outputs=Col(sendMeter,Space(cueMeter,0,3));outputs.VerticalAlignment=VerticalAlignment.Center;
            var mic=T("MIC",11,Muted,true);
            var cueLabel=T("A1",11,Lilac,true);cueLabel.Name="CueLabel";
            meterGrid=new UniformGrid{Columns=2,Width=312};
            var inputGrid=Columns(36,-1); Put(inputGrid,mic);Put(inputGrid,inputs,1);
            var outputGrid=Columns(38,-1);Put(outputGrid,Col(levelName,cueLabel)); Put(outputGrid,outputs,1);
            meterGrid.Children.Add(Space(inputGrid,0,0,18));meterGrid.Children.Add(outputGrid);
            meters=Row(meterGrid);Loc.Tip(meters,"Mic input L/R · Relay output above, local monitor below");
            Put(main,Space(meters,12,0,20),1);
            stop=Btn("Stop sounds",app.Stop,"stop",RedDim,Red,"Stop all sounds and previews. Keep the current voice.");nowPlaying=Btn("",OpenPlaying,"wave",Tile,Ink,"Now playing · Ctrl+J");
            Put(main,Row(nowPlaying,Space(stop,8)),2);
            transport=Box(main,Sheet,0,0);transport.Padding=new Thickness(25,11,25,13);
            Ui.Dock(chrome,transport,System.Windows.Controls.Dock.Bottom);
            noticeBtn=Btn("",OpenActivity,null,Clear,Muted,"Activity and recent messages");
            Ui.LiveRegion(noticeBtn);Ui.LiveRegion(status);
            noticeBtn.HorizontalContentAlignment=HorizontalAlignment.Stretch;noticeBtn.Height=34;noticeBtn.Content=notice;
            routeBar=Box(PackActivity(noticeBtn),Bg,0,0);routeBar.Padding=new Thickness(26,0,24,1);
            Ui.Dock(chrome,routeBar,System.Windows.Controls.Dock.Bottom);
        }
        void ToggleArm()
        {
            if(Live.Armed){app.Arm(false);return;}
            if(Live.Muted){Message("Unmute before enabling "+Send+".");return;}
            if(!Live.Attached||RouteFault){OpenRoutes();return;}
            if(StripMuted){
                if(S.PadsWhileMuted)app.ArmPads();
                else OpenRoutes();
                return;
            }
            app.Arm(true);
        }
        void ToggleMonitor(){S.Monitor=!S.Monitor;app.ApplySettings();UpdateStatus(true);}
        bool CanListen(){return Live.Attached&&Live.Armed&&!Live.Muted&&app.CanUseMic&&S.Channel!=0;}
        void ToggleListen()
        {
            if(!CanListen())return;
            if(!S.Listen&&MessageBox.Show(this,Loc.Text("Use headphones and turn off direct monitoring first to avoid feedback or hearing two copies. Listen locally now?"),
                Loc.Text("Listen to the mic"),MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
            if(!CanListen())return;
            S.Listen=!S.Listen;app.ApplySettings();UpdateStatus(true);
        }
        void ActivateVoice(int id)
        {
            if(!app.CanUseMic){Message(Controller.MutedStripNotice);return;}
            if(id!=0&&S.HoldVoiceButtons){Message(HoldVoiceTip);return;}
            if(id!=0&&S.Channel==0){OpenRoutes();Message("Choose the microphone channel before using a voice.");return;}
            if(id!=0&&!Live.Armed){Message("Enable "+Send+" before switching voices. Nothing is queued.");return;}
            app.Voice(id);UpdateStatus(true);
        }
        void Changed()
        {
            if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke((Action)Changed);return;}
            UpdateStatus(false);
            UpdatePackActivity();
            if(S.Topmost!=Topmost&&!compact)Topmost=S.Topmost;
            dirtyBoard=true;
            if(!refresh.IsEnabled)refresh.Start();
        }
        void Message(string text)
        {
            if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action<string>(Message),text);return;}
            if(String.IsNullOrWhiteSpace(text))return;
            messages.Insert(0,DateTime.Now.ToString("HH:mm:ss")+"   "+text);
            if(messages.Count>80)messages.RemoveAt(80);
            notice.Text=text.Replace("\r"," ").Replace("\n","  ");Loc.Tip(notice,text);notice.Foreground=B(Gold);
            NameActivity();
            if(compact){
                AutomationProperties.SetName(status,status.Text+" · "+notice.Text);
                Ui.Announce(status);
            }else Ui.Announce(noticeBtn);
            dismiss.Stop();dismiss.Start();
        }
        void NameActivity()
        {
            AutomationProperties.SetName(noticeBtn,Loc.Text("Activity and recent messages")+" · "+notice.Text);
        }
        void NoteStatus()
        {
            status.ClearValue(AutomationProperties.NameProperty);
            var s=Live;
            string msg=s.Note??"";
            if(RouteFault)msg=String.IsNullOrWhiteSpace(msg)?"Route fault":msg;
            else if(s.Muted)msg="App mute is active. For privacy, use your mixer master or hardware mute.";
            else if(StripMuted)msg=StripHint;
            else if(app.InPhrase)msg="Temporary phrase. Close the panel to discard.";
            else if(app.CheckingMix)msg="Checking the mix. Close the panel to discard.";
            else if(app.AppReplayActive)msg="App replay is on. Open Capture & replay to review or stop.";
            else if(s.Loopback)msg="Recording selected app · Finish or discard in Capture & replay.";
            else if(s.Recording)msg="Recording microphone · Finish or discard in Capture & replay.";
            else if(app.HasCaptureReview)msg="Review your recording in Capture & replay.";
            else if(!s.Attached&&String.IsNullOrWhiteSpace(msg))msg="Open Audio setup to connect. Editing and import are available offline.";
            else if(s.Armed&&String.IsNullOrWhiteSpace(msg))msg="Pads send to "+Send+". Use the headphones button for a private "+Monitor+" preview.";
            else if(!s.Armed&&String.IsNullOrWhiteSpace(msg))msg="Original mic passes through. Enable "+Send+" to perform.";
            notice.Text=msg;Loc.Tip(notice,msg);notice.Foreground=B(RouteFault||s.Muted||s.Recording||app.CheckingMix?Red:StripMuted?Gold:Muted);
            NameActivity();
        }
        static string VoiceName(int i){return i>=0&&i<Controller.Voices.Length?Controller.Voices[i]:"Clean";}
        void UpdateStatus(bool force)
        {
            CheckVoiceButton();
            var s=Live;
            arm.IsEnabled=!s.Muted&&!app.InPhrase;
            bool stripChange=wasStripMuted!=StripMuted||wasPadsOnly!=s.PadsOnly||wasAllowed!=S.PadsWhileMuted||wasFault!=RouteFault;
            bool recording=s.Recording||s.Loopback||app.AppReplayActive;
            bool reportRoute=stripChange||wasArmed!=s.Armed||wasMuted!=s.Muted||wasAttached!=s.Attached||
                previousVoice!=s.Voice||wasRecording!=recording;
            if(force||reportRoute||wasStandalone!=S.Standalone||wasSimulation!=s.Simulated)
            {
                bool wasLive=wasArmed;
                wasArmed=s.Armed;wasMuted=s.Muted;wasAttached=s.Attached;wasStandalone=S.Standalone;wasSimulation=s.Simulated;
                wasStripMuted=StripMuted;wasPadsOnly=s.PadsOnly;wasAllowed=S.PadsWhileMuted;wasFault=RouteFault;
                if(wasLive&&!s.Armed)ReleaseHeld();
                var outName=HeadphonesOnly?"Local":S.Standalone?"Send":"B1";
                if(StripMuted){
                    Look(arm,s.Muted?"App mute":s.Armed?"Disarm pads":S.PadsWhileMuted?"Enable pads":"Preview only",
                        s.Armed?"stop":S.PadsWhileMuted?"board":"phones",s.Armed?MintDim:Ink,s.Armed?Mint:Bg);
                    Loc.Tip(arm,s.Muted?"App mute":StripHint);
                }else{
                    string label=s.Attached?(s.Armed?(s.Simulated?"Test active":outName+" active"):"Enable "+outName):"Connect";
                    Look(arm,label,s.Armed?"check":"mic",s.Armed?MintDim:Ink,s.Armed?Mint:Bg);
                    Loc.Tip(arm,s.Armed?"Disarm live playback and restore the original mic":"Connect and enable live sound separately");
                }
                Look(mute,compact?"":(s.Muted?"Unmute":"Mute "+outName),s.Muted?"mic":"mute",s.Muted?RedDim:Tile,s.Muted?Red:Ink);
                Ui.Name(mute,s.Muted?"Unmute":"Mute "+outName);
                mute.IsEnabled=s.Attached||s.Muted;
                mute.Width=compact?40:Double.NaN;
                Look(setup,s.Simulated?"Simulation":S.Standalone?"Windows audio":"Potato", "link",Sheet,s.Attached?Mint:Ink);
                previousVoice=s.Voice;
                foreach(var b in favorites)
                {
                    bool current=(int)b.Tag==s.Voice;
                    b.Background=B(current?Ink:Clear);b.Foreground=B(current?Bg:Ink);
                    b.BorderBrush=B(Clear);
                    int idx=(int)b.Tag;
                    b.IsEnabled=app.CanUseMic;
                    if(!b.IsEnabled){Loc.Tip(b,Controller.MutedStripNotice);ToolTipService.SetShowOnDisabled(b,true);continue;}
                    Loc.Tip(b,Loc.Text(VoiceName(idx))+(idx<S.VoiceKeys.Length&&!String.IsNullOrEmpty(S.VoiceKeys[idx])?"   "+S.VoiceKeys[idx]:"")+
                        (idx<DefaultOnsets.Length?"  ·  "+PresetTime(idx)+"\n"+Loc.Text(TimingHint):""));
                    if(idx!=0)VoiceButtonHint(b,(string)b.ToolTip);
                }
                levelName.Text=S.Standalone?"OUT":"B1";
                ((TextBlock)((StackPanel)levelName.Parent).Children[1]).Text=S.Standalone?"MON":"A1";
                LayoutVoice();
            }
            bool canListen=CanListen();
            if(!canListen&&S.Listen){S.Listen=false;app.ApplySettings();}
            if(force||stripChange||listen.IsEnabled!=canListen||S.Listen!=wasListen||S.Monitor!=wasMonitor)
            {
                listen.IsEnabled=canListen;
                Loc.Tip(listen,StripMuted?Controller.MutedStripNotice:canListen?"Monitor the microphone locally":"Listen needs a selected mic channel and live output. Try my voice works with output off.");
                ToolTipService.SetShowOnDisabled(listen,true);
                wasListen=S.Listen;wasMonitor=S.Monitor;
                Look(listen,"Listen","mic",S.Listen?LilacDim:Tile,S.Listen?Lilac:Muted);
                Ui.Name(listen,"Listen · "+(S.Listen?"On":"Off"));
                Look(monitor,S.Monitor?"Monitor on":"Monitor off","phones",S.Monitor?LilacDim:Tile,S.Monitor?Lilac:Muted);
            }
            bool reviewChanged=wasReviewPending!=app.HasCaptureReview;
            if(force||recording!=wasRecording||reviewChanged||wasAppReplay!=app.AppReplayActive)
            {
                if(app.AppReplayActive&&!wasAppReplay)dismiss.Stop();
                wasRecording=recording;wasAppReplay=app.AppReplayActive;
                wasReviewPending=app.HasCaptureReview;
                Loc.Tip(record,app.AppReplayActive?"App replay is on. Open Capture & replay to review or stop.":
                    wasReviewPending?"Review recording":"Capture, replay or record a mic clip");
                Look(record,wasRecording&&!app.AppReplayActive?"Finish":"",wasReviewPending?"phones":"record",
                    wasRecording?RedDim:wasReviewPending?LilacDim:Tile,wasRecording?Red:wasReviewPending?Lilac:Muted);
                if(app.AppReplayActive){
                    string source="PID "+app.AppReplayPid+" · "+app.AppReplayName;
                    Loc.RawAction(record,Loc.Text("App replay")+" · "+source,
                        Loc.Text("App replay is on. Open Capture & replay to review or stop.")+"\n"+source);
                }
                Ui.Show(record,!Side(WindowWidth())&&WindowWidth()>700||wasRecording||wasReviewPending);
            }
            if(force||s.Busy!=wasBusy){wasBusy=s.Busy;Loc.Tip(add,s.Busy?"Library tasks in progress":"Import files or drop a folder"); }
            if(force||reportRoute||previousNote!=s.Note||s.Recording||s.Muted||reviewChanged)
            {
                previousNote=s.Note;
                if(reportRoute&&(RouteFault||s.Muted||stripChange))dismiss.Stop();
                if(!dismiss.IsEnabled)NoteStatus();else NameActivity();
            }
            if(force)
            {
                Look(pin,"","pin",Topmost?MintDim:Clear,Topmost?Mint:Muted);
                Ui.Name(pin,"Always on top · "+(Topmost?"On":"Off"));
                Look(miniBtn,"",compact?"board":"compact",Clear,Muted);
                Look(hotkeys,"","tune",S.GlobalKeys?MintDim:Tile,S.GlobalKeys?Mint:Muted);
            }
            if(force||reportRoute||s.Rate!=previousRate||s.Frames!=previousFrames)
            {
                previousRate=s.Rate;previousFrames=s.Frames;
                detail.Text=RouteFault?"Open Audio setup":StripMuted?(s.Muted||s.PadsOnly?"Mic strip muted":"A1 preview available"):
                    !s.Attached?"Import or edit offline":(s.Simulated?"Simulation   ·   ":"")+(s.Rate/1000.0).ToString("0.#",Inv)+" kHz   ·   "+s.Frames+" frames   ·   "+(s.Frames*1000.0/Math.Max(1,s.Rate)).ToString("0.00",Inv)+" ms period";
            }
            UpdateTransport();
            if(reportRoute){status.ClearValue(AutomationProperties.NameProperty);Ui.Announce(status);}
            UpdateTiles();
        }
        void UpdateTransport()
        {
            var s=Live;
            string current=RouteFault?(s.Muted?"App mute · Route fault":"Route fault"):s.Muted?"App mute":!s.Attached?"Audio disconnected":
                StripMuted?(s.Simulated?"Simulation · ":"")+(s.PadsOnly?"B1 · Pads only":"Mic strip muted"):
                s.Armed?(s.Simulated?"Test • ":"")+VoiceName(s.Voice)+"   ·   "+(HeadphonesOnly?"Headphones only":S.Standalone?"Output active":"B1 active"):"Clean mic   ·   Pads disarmed";
            if(s.Preview)current+="   ·   Preview";
            if(s.Playing>0)current+="   ·   "+s.Playing+" playing";
            if(app.RunningScene!=null)current+="   ·   "+(app.PrivateScene?"Rehearsal":"Scene")+" · "+app.RunningScene.Name;
            if(app.ActiveSetlist!=null)current=app.PerformanceTitle+"   ·   "+current;
            if(app.InPhrase)current=Loc.Text(app.PhraseCapturing?"Recording phrase":"Try my voice")+"   ·   "+current;
            else if(app.CheckingMix)current="●  "+Loc.Text("Mix check")+"    "+Time(app.CheckSeconds)+"   ·   "+current;
            if(s.Recording&&!app.AppReplayActive)current=(s.Loopback?"●  Recording app   ":"●  Recording mic   ")+Time(app.CaptureSeconds)+"   ·   "+current;
            if(!RouteFault&&!s.Muted&&!StripMuted&&!String.IsNullOrEmpty(s.Activity)&&(s.Busy||s.Playing>0))current=s.Activity+"   ·   "+current;
            int remaining=app.TalkRemaining;
            if(remaining>0&&s.Armed&&!s.Muted&&!StripMuted&&!s.Recording&&!app.CheckingMix)
                current=Loc.Text("Hold talk")+" · "+((remaining+24)/25*25)+" ms   ·   "+current;
            if(app.Offline.Paused)current+="   ·   "+Loc.Text("Background work paused");
            bool stalled=s.Neural==2&&s.Voice>=21&&s.Voice<=24&&s.Armed&&!s.Muted&&!StripMuted;
            if(stalled)current=(S.VoiceLock?"Voice paused":"Radio fallback")+" · reselect to retry    "+current;
            if(app.AppReplayActive)current="● "+Loc.Text("App replay")+" "+app.AppReplaySeconds+" s   ·   "+current;
            if(current!=previousStatus)
            {
                previousStatus=current;status.Text=current;Loc.Tip(status,current);
                status.Foreground=B(RouteFault||s.Muted||s.Recording||s.Loopback||app.AppReplayActive||app.CheckingMix?Red:stalled||StripMuted&&!s.PadsOnly?Gold:s.Armed?Mint:Ink);
            }
        }
        long lastMeter;
        void Tick()
        {
            if(!Dispatcher.CheckAccess()||!IsVisible||WindowState==WindowState.Minimized)return;
            if(S.QuietMotion&&DateTime.UtcNow.Ticks/2500000==lastMeter){UpdateStatus(false);panelTick?.Invoke();return;}
            lastMeter=DateTime.UtcNow.Ticks/2500000;
            left.Sample(StripMuted?0:Live.Left);right.Sample(StripMuted?0:Live.Right);sendMeter.Sample(Live.B1);cueMeter.Sample(Live.A1);
            UpdateStatus(false);panelTick?.Invoke();
        }
        void ToggleCompact()
        {
            status.ClearValue(AutomationProperties.NameProperty);
            compact=!compact;
            if(compact)
            {
                if(selecting)SelectionMode(false);
                ClosePanel();
                previousMax=WindowState==WindowState.Maximized;
                beforeCompact=WindowState==WindowState.Normal?new Rect(Left,Top,Width,Height):RestoreBounds;
                WindowState=WindowState.Normal;
                MinWidth=396;MinHeight=288;Width=446;Height=360;
                Topmost=true;
            }
            else
            {
                MinWidth=612;MinHeight=482;Width=beforeCompact.Width;Height=beforeCompact.Height;
                Left=beforeCompact.Left;Top=beforeCompact.Top;Topmost=S.Topmost;
                if(previousMax)WindowState=WindowState.Maximized;
            }
            Layout();UpdateStatus(true);RefreshBoard(true);
        }
        void LayoutVoice()
        {
            if(voiceArea==null)return;
            double w=WindowWidth();
            if(Side(w))w-=sidebar.Width;
            int n=w>1170?6:w>1060?5:w>946?4:w>828?3:w>754?2:1;
            Ui.Show(listen,w>=820); Ui.Show(monitor,w>=685);Ui.Show(more,w>=690);
            for(int i=0;i<favorites.Count;i++)Ui.Show(favorites[i],i<n);
            bool overflow=Live.Voice!=0&&!favorites.Take(n).Any(b=>(int)b.Tag==Live.Voice);
            Look(voiceBtn,overflow?VoiceName(Live.Voice):"Voice studio","wave",overflow?MintDim:Clear,overflow?Mint:Muted);
        }
        double WindowWidth(){return chrome.ActualWidth>0?chrome.ActualWidth:ActualWidth>0?ActualWidth:Width;}
        bool Side(double w){return !compact&&S.Sidebar&&w>=1010;}
        void Layout()
        {
            if(header==null||tools==null)return;
            double w=WindowWidth();
            bool rail=Side(w);Ui.Show(sidebar,rail);if(rail)w-=sidebar.Width;
            Ui.Show(product,!compact&&w>765);Ui.Show(mark,!compact&&!rail);setup.Margin=new Thickness(rail?0:22,0,0,0);
            Ui.Show(setup,!compact&&(rail||w>775));Ui.Show(pin,!compact&&w>890);
            Ui.Show(settingsBtn,!compact);Ui.Show(voiceArea,!compact&&S.QuickVoices);Ui.Show(tools,!compact);
            Ui.Show(routeBar,!compact);Ui.Show(meters,!compact&&S.ShowMeters&&w>800);
            header.Padding=compact?new Thickness(11,7,11,6):new Thickness(25,18,23,14);
            transport.Padding=compact?new Thickness(12,5,12,5):new Thickness(25,11,25,13);
            Ui.Show(nowPlaying,!compact||w>=540);Ui.Show(detail,!compact);Ui.Show(undo,w>1110);Ui.Show(speech,!rail&&w>1050);Ui.Show(selectPads,w>793);
            Ui.Show(star,!rail&&w>900);Ui.Show(shuffle,w>790);Ui.Show(hotkeys,!rail&&w>720);
            Ui.Show(soundCount,w>1030);Ui.Show(record,!rail&&w>700||Live.Recording||Live.Loopback||app.AppReplayActive||app.HasCaptureReview);
            boardBtn.MaxWidth=w>1080?218:w>820?175:138;
            LayoutVoice();LayoutPanel();LayoutBoard();
        }
    }
}
