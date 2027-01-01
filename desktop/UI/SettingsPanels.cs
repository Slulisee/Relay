using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        public bool IsCapturingKey {get{return keyGrab;}}
        const string StripPermission="Allow pads with strip 1 muted";
        const string StripConsent="Allow pads with strip 1 muted?\n\n"+
            "This does not go live. Choose Enable pads to send only sound pads to B1. The mic stays muted. Use the headphones button for A1 preview.\n\n"+
            "Disarm pads turns on App mute. Choose Unmute in Relay before using B1 again.\n\n"+
            "Route changes can take a polling interval to detect. If the audio host stops, your original mic may reach B1. For privacy, mute the hardware mic or Potato’s master output.";
        string StripHint=>Live.PadsOnly?"Disarm pads turns on App mute. Choose Unmute in Relay before using B1 again.":
            S.PadsWhileMuted?"Use Enable pads to send sounds to B1.":"Allow pads with strip 1 muted in Audio setup first.";
        void OpenRoutes(){RoutePanel(Confirm);}
        void RoutePanel(Func<string,bool> allowPads)
        {
            if(app.HasRetainedMute){RecoveryPanel(allowPads);return;}
            var panel=PanelView("Audio setup");
            bool windows=S.Standalone, center=S.Center;
            string mic=S.MicDevice??"", cue=S.MonitorDevice??"", output=S.OutputDevice??"";
            int channel=S.Channel;
            bool channelSelected=false;
            var inputRevision=app.InputRevision;
            bool MatchesRoute()=>windows==S.Standalone&&(!windows||mic==S.MicDevice&&cue==S.MonitorDevice&&output==S.OutputDevice);
            var statusText=Note("",Mint);
            var metrics=Note("",Muted,12);
            Add(panel,Box(Col(statusText,Space(metrics,0,5)),Bg,12,10),0);
            var mixCheck=Btn("Mix check",OpenMixReview,"phones");
            Add(panel,Pair(Btn("Signal check",OpenSignal,"wave",MintDim,Mint),mixCheck),6);
            Add(panel,Btn("Soundcheck",()=>{
                if(!MatchesRoute()||center!=S.Center||channelSelected){Message("Apply your route edits first.");return;}
                OpenSoundcheck();
            },"phones",LilacDim,Lilac),6);
            var routes=Col();
            var simulator=app.Fake?Btn("Mute test strip",()=>{
                if(app.Fake&&Live.Attached)app.SimulateStripMute(!Live.StripMuted);
            },"mute"):null;
            var choose=Col();
            var defaults=new[]{"Voicemeeter Potato","Windows audio"};
            Action drawDevices=null,drawChannel=null;
            string lastList="";
            Func<string> signature=()=>String.Join("|",app.Inputs.Select(x=>x.Key+x.Value).Concat(app.Outputs.Select(x=>x.Key+x.Value)));
            Func<string,Dictionary<string,string>,string,string,Action<string>,StackPanel> device=(name,map,current,empty,save)=>{
                var choices=new Dictionary<string,string>{{empty,""}};
                foreach(var dev in map)
                {
                    if(String.IsNullOrEmpty(dev.Key))continue;
                    string label=dev.Value;int i=1;
                    while(choices.ContainsKey(label))label=dev.Value+" ("+(++i).ToString()+")";
                    choices.Add(label,dev.Key);
                }
                string title=choices.Where(x=>x.Value==current).Select(x=>x.Key).FirstOrDefault()??"Device missing · choose another";
                return Labeled(name,Pick(name,choices.Keys.ToList(),title,n=>save(choices[n])));
            };
            drawDevices=()=>{
                lastList=signature();
                routes.Children.Clear();
                if(windows)
                {
                    Add(routes,Note("No Voicemeeter required. B1 means the broadcast output. A1 means your local monitor."),0);
                    Add(routes,device("Microphone",app.Inputs,mic,"Default microphone",id=>mic=id),6);
                    Add(routes,device("Monitor · A1",app.Outputs,cue,"Default playback device",id=>cue=id),4);
                    Add(routes,device("Broadcast output · B1",app.Outputs,output,"No output · local only",id=>output=id),4);
                    Add(routes,Btn("Refresh devices",()=>{app.RefreshDevices();drawDevices();},"undo"));
                    Add(routes,Note("For chat, choose a virtual cable playback endpoint such as CABLE Input. In your chat app select its recording partner, such as CABLE Output. A speaker output plays aloud. Avoid sending the mic back to itself.",Muted));
                }
                else
                {
                    Add(routes,Switch(StripPermission,S.PadsWhileMuted,enable=>{
                        app.SavePadsWhileMuted(enable);
                        if(S.PadsWhileMuted!=enable)drawDevices();
                    },enable=>!enable||allowPads(StripConsent)),0);
                    Add(routes,Note("With strip 1 muted, use the headphones button to preview on A1. Sending pads to B1 requires a separate click.",Muted,12),5);
                    if(simulator!=null)Add(routes,simulator);
                    Add(routes,Note("Route the mic on strip 1 to B1 alone. Set A1 to your headphones. Choose Voicemeeter Out B1 in your game or chat app."));
                    Add(routes,Note("Relay uses the pre-master output insert. It keeps existing mixer assignments. Route changes can take a polling interval to detect."));
                }
            };
            Add(panel,Labeled("Audio system",Pick("Audio system",defaults.ToList(),defaults[windows?1:0],x=>{windows=x==defaults[1];drawDevices();})),6);
            Add(panel,routes);drawDevices();
            Section(panel,"Microphone channel");
            Controller.MicChoice suggested=null;
            var confirmMic=Btn("Use left mic",null,"check",Mint,MintInk);
            void ClearChoice(){suggested=null;Ui.Show(confirmMic,false);}
            ClearChoice();
            drawChannel=()=>{
                choose.Children.Clear();
                var choices=Channels.Take(app.MonoUnsafe?3:4).ToList();
                choose.Children.Add(Pick("Voice input",choices,Channels[Math.Max(0,Math.Min(3,channel))],x=>{
                    ClearChoice();channel=Array.IndexOf(Channels,x);channelSelected=true;
                }));
                Add(choose,Switch("Center mic in Clean",center,v=>center=v));
            };
            drawChannel();Add(panel,choose);
            var l=new LevelMeter("Left channel");
            var r=new LevelMeter("Right channel");
            var levels=Columns(18,-1,22,18,-1);Put(levels,T("L",12,Muted));Put(levels,l,1);Put(levels,T("R",12,Muted),3);Put(levels,r,4);
            Add(panel,levels,14);
            var calText=Note(app.MonoUnsafe?InputCalibration.PhaseWarning:InputCalibration.Intro,app.MonoUnsafe?Gold:Muted);
            Ui.LiveRegion(calText);
            void calResult(string message,string color){
                calText.Text=message;calText.Foreground=B(color);Ui.Announce(calText);
            }
            confirmMic.Click+=(o,e)=>{
                var choice=suggested;ClearChoice();
                if(!MatchesRoute()||!app.UseMicChoice(choice,center)){
                    calResult(InputCalibration.Changed,Gold);return;
                }
                channel=S.Channel;channelSelected=false;drawChannel();
                calResult(channel==1?"Left mic confirmed. Output is still off.":"Right mic confirmed. Output is still off.",Mint);
            };
            bool prompted=false;
            var cal=Btn("Check microphone",null,"mic");
            var clock=new Stopwatch();InputCalibration check=null;long lastReading=0;
            void EndCheck(){
                if(clock.IsRunning)app.EndChannelCheck();
                clock.Reset();cal.IsEnabled=true;
            }
            cal.Click+=(o,e)=>{
                if(!Live.Attached){Message("Connect to your audio system first.");return;}
                if(!app.CanUseMic){Message(Controller.MutedStripNotice);return;}
                if(windows!=S.Standalone||windows&&(mic!=S.MicDevice||cue!=S.MonitorDevice||output!=S.OutputDevice))
                {Message("Connect the new devices before checking the channel.");return;}
                if(Live.Muted){Message(InputCalibration.Unmute);return;}
                if(!app.BeginChannelCheck()){Message(InputCalibration.Disable);return;}
                ClearChoice();check=new InputCalibration();lastReading=app.InputSample;calText.Foreground=B(Muted);
                clock.Restart();cal.IsEnabled=false;calText.Text="Stay quiet for 2 seconds…";
                prompted=false;Ui.Announce(calText);
            };
            var checkB1=Btn("Check B1",OpenRouteCheck,"link");
            Add(panel,calText);Add(panel,confirmMic,6);Add(panel,Pair(cal,checkB1));
            var reference=Btn("Speech reference",()=>{
                if(!app.CanUseMic){Message(Controller.MutedStripNotice);return;}
                if(channel==3&&app.MonoUnsafe){Message(InputCalibration.PhaseWarning);return;}
                if(windows!=S.Standalone||channel!=S.Channel||center!=S.Center||
                   windows&&(mic!=S.MicDevice||cue!=S.MonitorDevice||output!=S.OutputDevice)){
                    Message("Connect the new devices before checking the channel.");return;
                }
                OpenSpeechLevel();
            },"wave");
            Add(panel,reference);
            Section(panel,"What the mute covers");
            Add(panel,Note("App mute works only while the host is attached. For privacy, use your hardware mic mute or Potato's master mute. Recording the monitor or desktop can capture local previews.",Gold));
            var apply=Btn("Connect",()=>{
                if(clock.IsRunning){Message(InputCalibration.Busy);return;}
                if(channel==3&&app.MonoUnsafe){Message(InputCalibration.PhaseWarning);return;}
                if(inputRevision!=app.InputRevision){Message(InputCalibration.Changed);return;}
                if(windows&&output!=""&&output==cue){Message("Choose different devices for monitor and broadcast to avoid double playback.");return;}
                if(windows&&((output!=""&&!app.Outputs.ContainsKey(output))||(cue!=""&&!app.Outputs.ContainsKey(cue))||(mic!=""&&!app.Inputs.ContainsKey(mic))))
                { Message("A selected device is unavailable. Refresh the list and choose a device.");return; }
                bool changedRoute=windows!=S.Standalone||windows&&(mic!=S.MicDevice||cue!=S.MonitorDevice||output!=S.OutputDevice);
                if(app.CheckMuteOnExit&&(changedRoute||!Live.Attached)&&!Confirm("Reconnecting can expose the original mic. Mute the physical mic or the mixer's master output before continuing."))return;
                if(Live.Armed)app.Arm(false);
                S.Standalone=windows;S.MicDevice=mic;S.MonitorDevice=cue;S.OutputDevice=output;
                app.ConfirmInputChannel(channel,center,channelSelected);channelSelected=false;
                if(changedRoute||!Live.Attached)app.Connect();else app.ApplySettings();
                UpdateStatus(true);
            },"link",Mint,MintInk);
            var detach=Btn("Disconnect",()=>{
                if(app.CheckMuteOnExit&&!Confirm("Disconnecting can restore the original mic. Check hardware or mixer mute first."))return;
                app.Disconnect();
            });
            Footer(Pair(detach,apply));
            bool attachedBefore=!Live.Attached;
            bool? stripBefore=null;
            string statusBefore="";
            panelTick=()=>{
                if(app.HasRetainedMute){RecoveryPanel(allowPads);return;}
                if(lastList!=signature())drawDevices();
                if(suggested!=null&&(!MatchesRoute()||!app.CanConfirmMic(suggested)))ClearChoice();
                var st=Live;
                if(inputRevision!=app.InputRevision){
                    inputRevision=app.InputRevision;EndCheck();
                    channel=S.Channel;center=S.Center;channelSelected=false;drawChannel();
                    calText.Text=InputCalibration.Changed;calText.Foreground=B(Gold);Ui.Announce(calText);
                }
                if(stripBefore!=StripMuted){
                    stripBefore=StripMuted;
                    if(StripMuted&&clock.IsRunning)EndCheck();
                    cal.IsEnabled=checkB1.IsEnabled=reference.IsEnabled=mixCheck.IsEnabled=!StripMuted;
                    calText.Text=StripMuted?Controller.MutedStripNotice:app.MonoUnsafe?InputCalibration.PhaseWarning:InputCalibration.Intro;
                    calText.Foreground=B(StripMuted||app.MonoUnsafe?Gold:Muted);
                    if(simulator!=null)Look(simulator,StripMuted?"Unmute test strip":"Mute test strip",StripMuted?"mic":"mute",Tile,Ink);
                }
                if(simulator!=null)Ui.Show(simulator,st.Attached&&!RouteFault);
                string msg=(st.Simulated?"SIMULATION  ·  ":"")+(st.Muted?"App mute · ":"")+
                    (StripMuted&&st.PadsOnly?"B1 · Pads only · ":"")+(st.Note??st.Phase);
                if(msg!=statusBefore){
                    statusBefore=msg;statusText.Text=msg;
                    statusText.Foreground=B(RouteFault||st.Muted?Red:StripMuted&&!st.PadsOnly?Gold:Mint);
                }
                if(attachedBefore!=st.Attached)
                {
                    attachedBefore=st.Attached;detach.IsEnabled=st.Attached||st.Phase=="fault";
                    Look(apply,st.Attached?"Apply route":"Connect","link",Mint,MintInk);
                }
                string info=st.Attached?st.Rate.ToString("N0",Inv)+" Hz   ·   "+st.Frames+" frames   ·   "+st.CallbackUs.ToString("0.#",Inv)+" µs   ·   "+st.Misses+" misses":"Audio engine  ·  "+st.Phase;
                if(metrics.Text!=info)metrics.Text=info;
                l.Sample(StripMuted?0:st.Left);r.Sample(StripMuted?0:st.Right);
                if(!clock.IsRunning)return;
                if(!st.Attached){EndCheck();calText.Text="Disconnected. Reconnect and start again.";Ui.Announce(calText);return;}
                long ms=clock.ElapsedMilliseconds;
                if(!app.CanCheckChannel||!app.CheckingChannel||windows!=S.Standalone||windows&&(mic!=S.MicDevice||cue!=S.MonitorDevice||output!=S.OutputDevice)){
                    EndCheck();calText.Text=InputCalibration.Changed;Ui.Announce(calText);return;
                }
                if(ms<InputCalibration.Duration){
                    if(lastReading!=app.InputSample){
                        lastReading=app.InputSample;
                        check.Add(ms,st.Left,st.Right,st.InputCorrelation);
                    }
                    bool quiet=ms<InputCalibration.Quiet;
                    double remaining=((quiet?InputCalibration.Quiet:InputCalibration.Duration)-ms)/1000d;
                    calText.Text=(quiet?"Stay quiet":"Speak normally")+"   ·   "+remaining.ToString("0.0",Inv)+" s";
                    if(!quiet&&!prompted){prompted=true;Ui.Announce(calText);}
                }else{
                    EndCheck();
                    var verdict=check.Finish();
                    app.RecordMicAssessment(verdict);
                    suggested=app.RecommendMic(verdict);
                    if(suggested!=null){
                        Look(confirmMic,suggested.Channel==1?"Use left mic":"Use right mic","check",Mint,MintInk);
                        Ui.Show(confirmMic,true);
                    }
                    calText.Text=app.MonoUnsafe?InputCalibration.PhaseWarning:InputCalibration.Describe(verdict);
                    calText.Foreground=B(app.MonoUnsafe||verdict==InputVerdict.Ambiguous||verdict==InputVerdict.Insufficient?Gold:Mint);
                    Ui.Announce(calText);
                    drawChannel();
                }
            };
            panelTick();
            panelCleanup=EndCheck;
            if(windows&&app.Outputs.Count==0)app.RefreshDevices();
        }
        void OpenSettings()
        {
            var panel=PanelView("Mixer & preferences");
            Add(panel,Btn("Appearance & language",OpenAppearance,"edit",Ink,Bg),0);
            Add(panel,Pair(Btn("Library tools",OpenLibrary,"board"),Btn("Remote control",OpenRemote,"link")));
            Add(panel,Pair(Btn("Audio setup",OpenRoutes,"link"),Btn("Hotkeys",OpenHotkeys,"tune")));
            Add(panel,Pair(Btn("MIDI & gamepad",()=>OpenControls()),Btn("Scenes",OpenScenes,"board")));
            Add(panel,Pair(Btn("Setlists",OpenSetlists,"loop"),Btn("OBS Studio",OpenObs,"link")));
            Section(panel,"Sound levels");
            // These controls must remain reachable with the shortcut strip
            // hidden or too narrow, including to switch mic monitoring off.
            Action sync=null;
            var mic=Btn("Listen",()=>{ToggleListen();sync();},"mic",Tile,Muted,"Monitor the microphone locally");
            var pads=Btn("Monitor",()=>{ToggleMonitor();sync();},"phones",Tile,Muted,"Hear live pads on your monitor");
            var local=Pair(mic,pads);Add(panel,local);
            bool? previousListen=null,previousMonitor=null,previousAvailable=null;
            sync=()=>{
                bool visible=!Ui.Visible(voiceArea)||!Ui.Visible(listen)||!Ui.Visible(monitor);
                if(Ui.Visible(local)!=visible)Ui.Show(local,visible);
                if(!visible)return;
                mic.IsEnabled=CanListen();
                if(previousAvailable!=mic.IsEnabled){
                    previousAvailable=mic.IsEnabled;
                    Loc.Tip(mic,mic.IsEnabled?"Monitor the microphone locally":"Listen needs a selected mic channel and live output. Try my voice works with output off.");
                    ToolTipService.SetShowOnDisabled(mic,true);
                }
                if(previousListen!=S.Listen){
                    previousListen=S.Listen;
                    Look(mic,"Listen · "+(S.Listen?"On":"Off"),"mic",S.Listen?LilacDim:Tile,S.Listen?Lilac:Muted);
                }
                if(previousMonitor!=S.Monitor){
                    previousMonitor=S.Monitor;
                    Look(pads,S.Monitor?"Monitor on":"Monitor off","phones",S.Monitor?LilacDim:Tile,S.Monitor?Lilac:Muted);
                }
            };
            DependencyPropertyChangedEventHandler visibilityChanged=(s,e)=>sync();
            listen.IsVisibleChanged+=visibilityChanged;
            panelTick=sync;sync();
            var update=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(85)};
            Action change=()=>{update.Stop();update.Start();};
            update.Tick+=(s,e)=>{update.Stop();app.ApplySettings();};
            panelCleanup=()=>{
                listen.IsVisibleChanged-=visibilityChanged;
                if(update.IsEnabled){update.Stop();app.ApplySettings();}
            };
            Add(panel,Tune("Live pads · "+Send,-48,12,S.LiveDb,.5,Db,x=>{S.LiveDb=x;change();}));
            Add(panel,Tune("Local headphones · "+Monitor,-60,6,S.LocalDb,.5,Db,x=>{S.LocalDb=x;change();},Lilac));
            Add(panel,Tune("Duck sounds under speech",0,24,S.DuckDb,.5,Db,x=>{S.DuckDb=x;change();}));
            Add(panel,Note("Ducking lowers live pads while you speak. Set it to 0 dB to keep pad levels constant."));
            var talk=Btn("Push-to-talk",OpenTalkTiming,"mic");
            talk.Content=Split(T("Push-to-talk",14,Ink,true),T(app.TalkDelay>0?app.TalkDelay+" ms":"Off",13,app.TalkDelay>0?Mint:Muted));
            Ui.Name(talk,Loc.Text("Push-to-talk")+" · "+(app.TalkDelay>0?app.TalkDelay+" ms":Loc.Text("Off")));
            Add(panel,talk);
            Section(panel,"Window");
            Add(panel,Switch("Always on top",S.Topmost,v=>{S.Topmost=v;Topmost=v;app.ApplySettings();UpdateStatus(true);}));
            Add(panel,Switch("Minimize to tray",S.MinimizeToTray,v=>{S.MinimizeToTray=v;app.ApplySettings();}));
            Add(panel,Btn("Compact board",ToggleCompact,"compact"));
            Section(panel,"Library");
            Add(panel,Pair(Btn("Import pack",ImportPack),Btn("Export pack…",ExportPack)));
            Add(panel,Pair(Btn("Text to speech",OpenSpeech),Btn("Create effect",OpenEffects)));
            Add(panel,Pair(Btn("Capture",OpenCapture),Btn("Activity",OpenActivity)));
            Add(panel,Note("Ctrl+K searches all boards. Space previews a focused pad. Enter sends it when active. F2 edits it. Ctrl+V imports files, Ctrl+Z undoes a library change and Ctrl+M toggles compact view."));
        }
        // Higher of the quiet and background p95 offsets in the synthetic
        // default-voice fixture. No driver, network, rack or user pitch offset.
        static readonly int[] DefaultOnsets={0,0,0,0,1,8,1,1168,957,720,0,1167,882,0,0,0,1,0,0,10,0};
        static string PresetTime(int index){
            if(index<0||index>=DefaultOnsets.Length)return "";
            int frames=DefaultOnsets[index];
            return frames<48?"<1 ms":(frames/48.0).ToString("0.#",Inv)+" ms";
        }
        const string TimingHint="Default effect onset · simulated p95 at 48 kHz / 512. Device and chat delay excluded.";
        void OpenStudio()
        {
            var panel=PanelView("Voice studio");
            var all=new List<Button>();
            var current=Note("",Mint);
            Add(panel,current,0);
            Controller.RetryTarget retryTarget=default;
            Button retry=null;
            retry=Btn("Retry voice",()=>{
                if(app.RetryVoice(retryTarget))Ui.Show(retry,false);
            },"wave",Mint,MintInk);
            Add(panel,retry);
            var phrase=Btn("Try my voice",OpenPhrase,"phones",MintDim,Mint);
            Add(panel,phrase);
            var bank=new UniformGrid{Columns=3};var neural=new UniformGrid{Columns=3};
            Add(panel,Switch("Hold voice buttons",S.HoldVoiceButtons,hold=>{
                SetVoiceButtonMode(hold);
                for(int i=1;i<all.Count;i++)VoiceButtonHint(all[i],i<DefaultOnsets.Length?Loc.Text(TimingHint):"");
            }));
            Add(panel,Note("Hold a favorite or studio voice with the mouse, Space or Enter. Release to return. Clean always resets the voice.",Muted,12),4);
            for(int i=0;i<Controller.Voices.Length;i++)
            {
                int id=i;
                var b=Btn(VoiceName(i),()=>ActivateVoice(id));b.Padding=new Thickness(3,0,3,0);
                b.FontSize=13;b.MinWidth=42;b.Margin=new Thickness(2);
                if(i<DefaultOnsets.Length){
                    string ms=PresetTime(i);
                    var name=T(VoiceName(i),13,Ink,true);name.HorizontalAlignment=HorizontalAlignment.Center;
                    var hint=T(ms,11,Muted);hint.HorizontalAlignment=HorizontalAlignment.Center;
                    b.Height=48;b.Content=Col(name,Space(hint,0,1));
                    Ui.Name(b,VoiceName(i)+" · "+ms);
                    Loc.Tip(b,TimingHint);
                }
                if(i!=0){
                    WireVoiceButton(b,()=>id);
                    VoiceButtonHint(b,i<DefaultOnsets.Length?Loc.Text(TimingHint):"");
                }
                all.Add(b);(i<21||i==25?bank:neural).Children.Add(b);
            }
            var update=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(55)};
            Action change=()=>{update.Stop();update.Start();};
            update.Tick+=(s,e)=>{update.Stop();app.ApplySettings();};
            panelCleanup=()=>{
                if(heldVoiceButton!=null&&all.Contains(heldVoiceButton))EndVoiceButton();
                if(update.IsEnabled){update.Stop();app.ApplySettings();}
            };
            var macros=Col();
            Add(macros,Pair(Tune("Amount",0,1,S.Amount,.01,Pct,x=>{S.Amount=x;change();}),Tune("Pitch",-12,12,S.Pitch,.5,Semitones,x=>{S.Pitch=x;change();})),14);
            Add(macros,Pair(Tune("Tone",0,1,S.Tone,.01,Pct,x=>{S.Tone=x;change();}),Tune("Room",0,1,S.Room,.01,Pct,x=>{S.Room=x;change();})));
            Add(panel,macros,0);
            Add(panel,Pair(Btn("Reset controls",()=>{S.Amount=1;S.Pitch=0;S.Room=S.Tone=.5;S.VoiceStudio=false;S.VoiceFormant=0;app.ApplySettings();OpenStudio();}),Btn("Save preset",()=>Prompt("Save voice","Preset name","",n=>{app.SavePreset(n);OpenStudio();}),"plus")));
            var presetButtons=new List<Button>();
            if(S.Presets.Count>0)
            {
                Section(panel,"My presets");
                foreach(var n in S.Presets.Keys.OrderBy(x=>x))
                {
                    string preset=n;
                    var select=Btn(preset,()=>{if(app.CanUseMic&&CanSend()){app.LoadPreset(preset);OpenStudio();}});
                    presetButtons.Add(select);
                    Add(panel,Split(select,Space(Btn("",()=>{if(Confirm("Remove "+preset+"?")){app.DeletePreset(preset);OpenStudio();}},"close",Tile,Muted,"Delete "+preset),6)),6);
                }
            }
            Add(panel,Pair(Btn("Voice rack",OpenRack,"tune",MintDim,Mint),Btn("Pin favorite voices",EditPins,"wave")));
            Section(panel,"Live effects");Add(panel,Note(TimingHint,Muted,12),4);Add(panel,bank,6);
            Section(panel,"Neural color");
            var worker=Note("",Lilac);Add(panel,worker,6);Add(panel,neural);
            Add(panel,Pair(Btn("Voice lab",OpenVoiceLab,"tune",Ink,Bg),Btn("Listening test",OpenListening,"phones")));
            Add(panel,Btn("My timbres",OpenTraining,"wave"));
            Add(panel,Switch("Voice lock",S.VoiceLock,v=>{S.VoiceLock=v;app.ApplySettings();}));
            Add(panel,Note("Voice lock silences missed neural audio. Turn it off for a radio effect during worker stalls. Disconnecting Relay can restore the original microphone."));
            int voice=-1,lastWorker=-1,previousFrames=-1,previousRate=-1;
            bool wasReady=false,wasPitched=false,waiting=false,paused=false,locked=false,wasSilent=false;
            panelTick=()=>{
                var offered=app.VoiceRetry();
                if(offered.Id!=retryTarget.Id&&offered.Id!=0)
                    Look(retry,Loc.Text("Retry voice")+" · "+Loc.Text(VoiceName(offered.Id)),"wave",Mint,MintInk);
                retryTarget=offered;
                Ui.Show(retry,offered.Id!=0);
                if(voice!=Live.Voice||wasReady!=Live.Armed||phrase.IsEnabled!=app.CanUseMic||
                   waiting!=Live.VoiceWaiting||paused!=Live.VoicePaused||locked!=S.VoiceLock||wasSilent!=Live.Muted)
                {
                    voice=Live.Voice;wasReady=Live.Armed;wasSilent=Live.Muted;
                    waiting=Live.VoiceWaiting;paused=Live.VoicePaused;locked=S.VoiceLock;
                    Ui.Show(macros,voice!=25);
                    phrase.IsEnabled=bank.IsEnabled=neural.IsEnabled=macros.IsEnabled=app.CanUseMic;
                    foreach(var b in presetButtons)b.IsEnabled=app.CanUseMic;
                    current.Foreground=B(app.CanUseMic&&!waiting&&!paused?Mint:Gold);
                    current.Text=!app.CanUseMic?Controller.MutedStripNotice:
                        waiting?Loc.Text("Speech muted")+" · "+Loc.Text("Voice lock"):
                        paused?Loc.Text(locked?"Voice paused":"Radio fallback")+" · "+Loc.Text(VoiceName(voice)):
                        Live.Armed?Loc.Text("Live voice")+" · "+Loc.Text(VoiceName(voice)):"Select a mic channel and enable "+Send+" to perform.";
                    for(int i=0;i<all.Count;i++){
                        DescribeVoice(all[i],i);
                        all[i].Background=B(!waiting&&i==voice?MintDim:Tile);
                        all[i].Foreground=B(!waiting&&i==voice?Mint:Ink);
                    }
                }
                bool pitched=Math.Abs(S.Amount*S.Pitch)>.015;
                if(lastWorker!=Live.Neural||previousFrames!=Live.Frames||previousRate!=Live.Rate||wasPitched!=pitched){
                    previousFrames=Live.Frames;previousRate=Live.Rate;lastWorker=Live.Neural;wasPitched=pitched;
                    worker.Foreground=B(Live.Neural==2||VoiceCompare.PitchMayExceedBudget(Live.Rate,Live.Frames,pitched)?Gold:Lilac);
                    worker.Text=(Live.Neural==1?"Active":Live.Neural==2?"Worker paused, reselect to retry":"Offline")+
                        " · "+VoiceDelay(Live.Rate,Live.Frames,pitched);
                }
            };
            panelTick();
        }
        void OpenMicCapture(StackPanel panel)
        {
            var stripWarning=Note(Controller.MutedStripNotice,Gold);Add(panel,stripWarning,0);
            var mode=Switch("Review before saving",S.ReviewCaptures,v=>{S.ReviewCaptures=v;app.ApplySettings();});
            Add(panel,mode,0);
            var hint=Note("",Muted,12);Add(panel,hint,5);
            var elapsed=T("Ready",24,Ink,true); Add(panel,elapsed);
            var capture=Btn("Start recording",app.Capture,"record",RedDim,Red);
            capture.Padding=new Thickness(4,0,4,0);
            var cancel=Btn("Discard",app.CaptureCancel);
            Add(panel,Pair(capture,cancel));
            var mix=Btn("Mix check",OpenMixReview,"phones");Add(panel,mix);
            Section(panel,"Instant replay");
            Add(panel,Note("Keep only the selected number of seconds of microphone history in memory. Choose Off to disable the replay buffer."));
            var modes=new[]{0,5,15,30};
            var buttons=new UniformGrid{Columns=4};
            var choices=new List<Button>();
            Action repaint=()=>{for(int j=0;j<modes.Length;j++){choices[j].Background=B(modes[j]==S.Replay?MintDim:Tile);choices[j].Foreground=B(modes[j]==S.Replay?Mint:Ink);}};
            foreach(int seconds in modes)
            {
                int n=seconds;
                var b=Btn(n==0?"Off":n+" s",()=>{
                    if(app.AppReplayActive||app.PreparingCapture||app.CheckingMix||Live.Recording||app.HasCaptureReview)return;
                    if(n!=0&&(!Live.Attached||Live.Muted||!app.CanUseMic))return;
                    S.Replay=n;app.ApplySettings();repaint();
                });
                choices.Add(b);buttons.Children.Add(Space(b,2,0,2));
            }
            Add(panel,buttons);repaint();
            var save=Btn("Save recent audio",()=>{if(S.Replay>0&&!app.AppReplayActive)app.SaveReplay(S.Replay);},"plus");
            Add(panel,save);
            Section(panel,"Make a sound");
            Add(panel,Pair(Btn("Text to speech",OpenSpeech),Btn("Create effect",OpenEffects)));
            int replayBefore=-1;
            bool rec=!Live.Recording,review=!S.ReviewCaptures;
            panelTick=()=>{
                bool busy=app.AppReplayActive||app.PreparingCapture||app.CheckingMix;
                Ui.Show(stripWarning,!app.CanUseMic);
                mode.IsEnabled=!Live.Recording&&!busy;
                mix.IsEnabled=mode.IsEnabled&&app.CanUseMic;
                if(review!=S.ReviewCaptures){
                    review=S.ReviewCaptures;
                    hint.Text=review?"Trim recordings before adding a pad. No automatic playback.":
                        "Finish adds a pad immediately. New clips never play automatically.";
                    Look(save,review?"Review recent audio":"Save recent audio",review?"phones":"plus",Tile,Ink);
                }
                if(rec!=Live.Recording)
                {
                    rec=Live.Recording;
                    Look(capture,rec&&!Live.Loopback?(app.ReviewRecording?"Finish & review":"Finish & save"):"Record mic",
                        rec&&!Live.Loopback?"stop":"record",RedDim,Red);
                }
                cancel.IsEnabled=rec&&!Live.Loopback;
                bool available=app.CanUseMic&&Live.Attached&&!Live.Muted&&!Live.Recording&&!busy;
                buttons.IsEnabled=!busy&&!rec;
                if(choices[1].IsEnabled!=available)for(int i=1;i<choices.Count;i++)choices[i].IsEnabled=available;
                if(replayBefore!=S.Replay){replayBefore=S.Replay;repaint();}
                save.IsEnabled=S.Replay>0&&available;
                elapsed.Text=rec?"●  "+Time(app.CaptureSeconds):app.PreparingCapture?"Preparing draft":StripMuted?"Mic strip muted":Live.Attached?"Ready":"Offline";
                capture.IsEnabled=app.CanUseMic&&!busy&&!Live.Muted&&(Live.Attached||rec)&&!Live.Loopback;
            };
        }
        void OpenEffects()
        {
            var panel=PanelView("Create effect");
            Add(panel,Note("Choose a generated sound to add a new pad. Use the private preview before sending."),0);
            var bank=new UniformGrid{Columns=2};
            foreach(var value in Controller.Effects){string effect=value;bank.Children.Add(Space(Btn(effect,()=>app.Generate(effect),"plus"),3,3,3,3));}
            Add(panel,bank);
        }
    }
}
