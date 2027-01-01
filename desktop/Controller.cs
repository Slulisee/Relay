using System;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Speech.Synthesis;

namespace Relay
{
    public partial class Controller
    {
        internal const string ReleaseVersion="0.10.2";
        public static string[] Effects=Media.Names;
        internal string Root;
        Media media;
        Storage db;
        Link engine,loader,emergency,voicePrep;
        Process audio;
        bool polling,closing,connecting,started,attached,simulated,loadingDevices;
        int revision,session,replayWrites,replayMode=-1;
        DispatcherTimer clock,saveTimer;
        readonly Stopwatch time=Stopwatch.StartNew();
        readonly SemaphoreSlim jobs=new SemaphoreSlim(1);
        readonly HashSet<int> recentChanges=new HashSet<int>();
        internal bool Fake { get{return simulated;} }
        string testTag=Guid.NewGuid().ToString("N");
        FileStream engineLease;
        bool retainedMute;
        string EngineArgs(){
            using(var owner=Process.GetCurrentProcess())
                return (simulated?"--fake-test "+testTag+" ":"")+"--owner "+owner.Id.ToString(CultureInfo.InvariantCulture);
        }
        internal event Action HotkeysChanged;
        bool hidden,trimmedStartup;
        int hideTicket;
        internal bool Hidden {
            get{return hidden;}
            set{
                if(hidden==value)return;
                hidden=value;
                int ticket=++hideTicket;
                if(hidden&&!trimmedStartup&&Pads.Count>=5000)ReleaseStartupScratch(ticket);
            }
        }
        async void ReleaseStartupScratch(int ticket){
            // After a large open, release temporary directory and row maps
            // once, only while idle and disconnected. Keep the search order
            // ready. Never collect during a query, on restore or in the mixer.
            await Task.Delay(1000);
            if(ticket!=hideTicket||closing||!hidden||connecting||State.Attached||State.Armed||
                Offline.Paused||State.Busy||State.Playing!=0||db==null||db.Warming||rank==null)return;
            trimmedStartup=true;
            db.ReleaseCache();
            GC.Collect(2,GCCollectionMode.Forced,true,true);
        }
        public Controller(){}
        internal void Initialize(string path,bool fake=false,Action buildShell=null){
            simulated=State.Simulated=fake;
            Root=Path.GetFullPath(path);Directory.CreateDirectory(Root);
            media=new Media(Root);
            ClearInterruptedChecks();
            db=new Storage(Path.Combine(Root,"Relay.db"),deferSchema:true);
            // Program always calls Shutdown, even when opening failed. Never save defaults
            // over a library whose settings could not be decoded or backed up.
            try{db.OpenLibrary(Root,ReleaseVersion,()=>OpenLibraryData(fake,buildShell));}catch{db.Dispose();db=null;throw;}
        }
        void OpenLibraryData(bool fake,Action buildShell){
            string opts=db.Read("settings");
            if(opts!=null)Settings=Wire.Read<Settings>(opts)??throw new InvalidDataException("Invalid Relay settings. Restore a known-good library backup.");
            else Settings.Standalone=!fake&&!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"VB","Voicemeeter","VoicemeeterRemote64.dll"));
            legacyInput=String.IsNullOrEmpty(Settings.InputBinding)&&(Settings.Channel!=0||Settings.Center||Settings.SpeechLevel!=null);
            if(fake)Settings.Standalone=false;
            Settings.Voice=0;Settings.Listen=false;Settings.Replay=0;
            if(Settings.Scenes==null)Settings.Scenes=new List<Scene>();
            Settings.Scenes.RemoveAll(x=>x==null||x.Id<=0||x.Cues==null||x.Cues.Any(c=>c==null));
            Settings.ValidateGestures();
            if(Settings.VoiceKeys==null)Settings.VoiceKeys=new string[Voices.Length];
            if(Settings.VoiceKeys.Length!=Voices.Length)Array.Resize(ref Settings.VoiceKeys,Voices.Length);
            if(db.Read("boards")!=null)Boards=Wire.Read<List<string>>(db.Read("boards"));
            if(Boards.Count==0)Boards.Add("Favorites");
            NormalizeCollections();
            Board=Settings.RememberBoard&&(Boards.Contains(Settings.SelectedBoard)||Virtual(Settings.SelectedBoard))?Settings.SelectedBoard:Boards[0];
            // The directory walk needs no database handle. For large desktop
            // opens give Load exclusive use of SQLite while the UI thread builds
            // controls from settings. Always join before another query or Dispose.
            Task<HashSet<string>> listing=db.LargeLibrary()?Task.Run(()=>media.ListAssets()):null;
            if(listing!=null&&buildShell!=null){
                var rows=Task.Run(()=>db.Load(true));
                try{buildShell();}
                finally{Pads=rows.GetAwaiter().GetResult();}
                buildShell=null;
            }else Pads=db.Load(true);
            var present=listing?.GetAwaiter().GetResult();
            foreach(var p in Pads){
                if(present!=null){
                    string asset=p.Hash;
                    if(!p.Deferred)Media.ValidateHash(asset); // DeferredShape already checked it.
                    p.Missing=!present.Contains(asset);
                    p.BindMedia(media);
                }else{
                    p.File=media.Content(p.Hash);p.Missing=!File.Exists(p.File);
                }
            }
            LoadPadSequence();
            NormalizeReady();
            db.EnablePadView();
            if(db.Read("seed")==null){
                // First run installs only original procedural effects.
                db.Tx(()=>{
                    for(int i=0;i<8;i++){
                        var p=media.Generate(i,Boards[0],702+i);
                        p.Id=AllocatePadId();p.Favorite=i<2;
                        if(i==7){p.Mode="Loop";p.GainDb=-5;}
                        Pads.Add(p);db.Put(p);
                    }
                    WriteOrder();db.Set("seed","1");
                });
            }
            PrimeSearch();
            buildShell?.Invoke();
        }
        internal void Start(){
            if(started)return;
            started=true;
            saveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
            saveTimer.Tick+=(s,e)=>{saveTimer.Stop();SaveSettings();};
            clock=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(38)};
            clock.Tick+=(s,e)=>Poll();
            BeginEngine();
            DiscoverVoices();StartWatching();
        }
        async void DiscoverVoices(){
            try{
                SpeechVoices=await Task.Run(()=>{using(var t=new SpeechSynthesizer())return t.GetInstalledVoices().Where(x=>x.Enabled).Select(x=>x.VoiceInfo.Name).ToList();});
                Refresh();
            }catch(Exception e){Message("Windows speech unavailable · "+e.Message);}
        }
        string EnginePath {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayEngine.exe");}}
        void SetEngine(Process process){
            SetShortcutRoute(null);
            engine?.Dispose();loader?.Dispose();emergency?.Dispose();voicePrep?.Dispose();audio?.Dispose();
            audio=process;
            string suffix=simulated?"-test-"+testTag:"";
            engine=new Link(suffix,audio);loader=new Link(suffix,audio);emergency=new Link(suffix,audio);
            voicePrep=new Link(suffix,audio);
            if(!retainedMute)SetShortcutRoute(emergency);
        }
        void StartChild(){
            var exe=EnginePath;
            var start=new ProcessStartInfo(exe,EngineArgs()){
                UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe)
            };
            start.EnvironmentVariables["RELAY_DATA"]=Root;
            SetEngine(Process.Start(start)??throw new IOException("Could not start the audio engine."));
            // Same library, same executable, same process lifetime. A stale
            // record is never enough to grant access by the pipe name alone.
            engineLease.Position=0;
            using(var record=new BinaryWriter(engineLease,System.Text.Encoding.UTF8,true)){
                record.Write(audio.Id);record.Write(audio.StartTime.ToUniversalTime().Ticks);
                record.Write(Guid.ParseExact(testTag,"N").ToByteArray());
            }
            engineLease.SetLength(28);engineLease.Flush(true);
            attached=false;connectedRoute="";interruptionCounter=-1;
        }
        async Task<bool> FindRetainedMute(){
            engineLease=new FileStream(Path.Combine(Root,simulated?"Simulation.engine":"Relay.engine"),
                                       FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            if(engineLease.Length!=28)return false;
            Process previous=null;
            try{
                using(var record=new BinaryReader(engineLease,System.Text.Encoding.UTF8,true)){
                    try{
                        previous=Process.GetProcessById(record.ReadInt32());
                        if(previous.HasExited||previous.StartTime.ToUniversalTime().Ticks!=record.ReadInt64()||
                           !String.Equals(previous.MainModule.FileName,EnginePath,StringComparison.OrdinalIgnoreCase))return false;
                    }catch(ArgumentException){return false;}
                    catch(InvalidOperationException){return false;}
                    catch(System.ComponentModel.Win32Exception){return false;}
                    if(simulated)testTag=new Guid(record.ReadBytes(16)).ToString("N");
                }
                // An armed or muted Potato insert survives owner loss to keep
                // the original microphone off the bus.
                if(await Task.Run(()=>previous.WaitForExit(250))||closing)return false;
                using(var probe=new Link(simulated?"-test-"+testTag:"",previous)){
                    string[] state;
                    try{state=await probe.Send("STATUS");}
                    catch(IOException){
                        // The old engine can exit during the handshake when
                        // it was still finishing an in-flight command.
                        if(await Task.Run(()=>previous.WaitForExit(1500)))return false;
                        throw;
                    }
                    if(closing)return false;
                    if(state.Length<32||state[31]!="1"||state[1]!="fault"||state[6]!="1"||state[5]!="0")
                        throw new IOException("Another audio session is active. Close it before reconnecting.");
                    retainedMute=true;
                    SetEngine(previous);previous=null;
                    ApplyState(state);Refresh();
                    return true;
                }
            }finally{previous?.Dispose();}
        }
        async Task RestartAfterMute(){
            if(!State.Muted)throw new IOException("Check the previous mute before reconnecting.");
            await engine.Send("QUIT");
            var previous=audio;
            if(!await Task.Run(()=>previous.WaitForExit(2500)))throw new IOException("The previous audio engine is still closing.");
            if(closing)throw new OperationCanceledException();
            retainedMute=false;
            StartChild();
            await InspectChild();
        }
        async Task InspectChild(){
            var r=await engine.Send("STATUS");
            if(closing)return;
            if(simulated!=r[2].Contains("SIMULATION"))throw new IOException("Unexpected audio engine mode.");
            ApplyState(r);
            if(!simulated)await engine.Send("BACKEND",Settings.Standalone?"WASAPI":"VM");
            try{await engine.Send("INSPECT");}catch(InvalidOperationException e){Message(e.Message);}
            RefreshDevices();
        }
        async void BeginEngine(){
            try{
                if(await FindRetainedMute()){if(!closing)clock.Start();return;}
                if(closing)return;
                StartChild();
                await InspectChild();
                if(closing)return;
                clock.Start();Poll();Refresh();
            }catch(Exception e){Fail(e);if(!closing&&engine!=null)clock.Start();}
        }
        static int I(string v){int x;int.TryParse(v,NumberStyles.Integer,CultureInfo.InvariantCulture,out x);return x;}
        static double D(string v){double x;double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out x);return x;}
        void ApplyState(string[] r){
            if(r.Length<16)throw new IOException("Incompatible Relay engine. Install matching files.");
            bool previous=State.Armed,was=State.Attached,wasMuted=State.Muted,wasStrip=State.StripMuted;
            string previousPads=padsTicket;
            State.Phase=r[1];State.Note=r[2];State.Rate=I(r[3]);State.Frames=I(r[4]);
            State.Armed=r[5]=="1";State.Muted=r[6]=="1";
            State.Left=D(r[7]);State.Right=D(r[8]);State.B1=D(r[9]);State.A1=D(r[10]);
            ReadInputMeters(r);
            State.Playing=I(r[11]);State.Voice=I(r[12]);State.Preview=r[13]=="1";State.Misses=I(r[14]);State.CallbackUs=D(r[15]);
            State.Attached=State.Phase=="attached";
            State.StripMuted=State.Attached&&r.Length>32&&r[32]=="1";
            State.PadsOnly=State.StripMuted&&State.Armed&&!State.Muted;
            padsTicket=State.PadsOnly&&r.Length>33?r[33]:null;
            if(State.PadsOnly&&(!UInt64.TryParse(padsTicket,NumberStyles.None,CultureInfo.InvariantCulture,out var stamp)||stamp==0))
                throw new IOException("Incompatible Relay engine. Install matching files.");
            if(r.Length>=18)State.Neural=I(r[17]);
            State.VoiceWaiting=State.Attached&&State.Armed&&!State.Muted&&!State.StripMuted&&r.Length>24&&r[24]=="1";
            if(State.VoiceWaiting)State.Note="Voice lock · waiting for the voice. Speech is muted.";
            if(State.Muted&&State.Loopback)CancelLoopback();
            bool interrupted=ReadInterruptions(r)||wasStrip!=State.StripMuted||previousPads!=padsTicket;
            if(interrupted||(was&&!State.Attached)||State.Muted&&!wasMuted)CancelCheck(true);
            if(interrupted||(previous&&!State.Armed)||(was&&!State.Attached)||State.Muted&&!wasMuted)
                ClearCaptureSession(previous&&!State.Armed&&State.Attached&&!State.Muted&&!interrupted);
            if(was&&!State.Attached)ClearReady();
            // A repeated mute can cancel a pending reservation without a
            // visible state transition. Reconcile once at the next valid poll.
            if(State.Attached&&!connecting&&(retryReady||interrupted||previous&&!State.Armed||State.Muted!=wasMuted)){
                retryReady=false;
                if(pinRequests.Count!=0||Settings.ReadyPads.Count!=0)Preload();
            }
            if(r.Length>16)SyncTokens(r[16]);
            ReadTransport(r);
            if(State.Recording&&!AppReplayActive&&CaptureSeconds>=29.9&&!capturePending)Capture();
            if(previous!=State.Armed||was!=State.Attached||State.Muted!=wasMuted||wasStrip!=State.StripMuted)Refresh();
            Meters?.Invoke();
        }
        async void Poll(){
            if(polling||closing||connecting)return;
            polling=true;++pollSerial;
            var source=engine;
            try{
                clock.Interval=TimeSpan.FromMilliseconds(Hidden?230:State.Attached?35:210);
                int requested=armGeneration,stamp=PollStamp(),choice=preparingVoice? -1:voiceRequest;
                var r=await source.Send("STATUS");
                if(!closing&&!connecting&&source==engine&&stamp==PollStamp()){observedArmGeneration=requested;observedVoice=choice;ApplyState(r);ConfirmShortcutState(stamp,State.Muted);}
            }catch(Exception e){if(!connecting&&source==engine)Fail(e);}
            finally{polling=false;}
        }
        void Fail(Exception e){
            if(closing)return;
            ResetShortcutConfirmation();
            if(State.Attached)CancelCheck(true);
            if(State.Attached||State.Armed||State.Recording||Settings.Replay!=0||HasCaptureReview||CaptureReviewBusy)ClearCaptureSession();
            ClearReady();
            padsTicket=null;State.StripMuted=State.PadsOnly=false;
            attached=false;State.Attached=State.Armed=State.Muted=State.Recording=false;
            State.Phase="offline";State.Note=e.Message;State.Left=State.Right=State.B1=State.A1=0;
            Refresh();Meters?.Invoke();
        }
        internal void Message(string text){if(!closing)Notify?.Invoke(text);}
        void Refresh(){if(!closing)Changed?.Invoke();}
        internal async Task<bool> Send(params object[] command){
            if(engine==null||closing)return false;
            try{await engine.Send(command);return true;}
            catch(Exception e){Message(e.Message);return false;}
        }
        static string Device(string id){return String.IsNullOrEmpty(id)?"-":id;}
        string RouteKey(){return Settings.Standalone?String.Join("/",Settings.MicDevice,Settings.MonitorDevice,Settings.OutputDevice):"VM";}
        string connectedRoute="";
        public async void RefreshDevices(){
            if(loadingDevices||engine==null)return;loadingDevices=true;
            try{
                var r=await engine.Send("WASAPI","DEVICES");
                Inputs.Clear();Outputs.Clear();Inputs["none"]="Pads only · no mic";
                for(int i=1;i+2<r.Length;i+=3)(r[i]=="in"?Inputs:Outputs)[r[i+1]]=r[i+2];
                Refresh();
            }catch(Exception e){if(Settings.Standalone)Message(e.Message);}
            finally{loadingDevices=false;}
        }
        bool legacyInput;
        internal int InputRevision {get;private set;}
        internal void ConfirmInputChannel(int channel,bool center,bool selected){
            if(connecting||channel<0||channel>3)return;
            if(Settings.Standalone&&Settings.MicDevice=="none"){
                Settings.Channel=0;Settings.Center=false;Settings.SpeechLevel=null;
                return;
            }
            if(selected){
                if(channel==3&&MonoUnsafe){Message(InputCalibration.PhaseWarning);return;}
                if(channel!=Settings.Channel)Settings.SpeechLevel=null;
                Settings.Channel=channel;
            }
            Settings.Center=Settings.Channel!=0&&center;
        }
        bool BindInput(string[] response){
            if(response.Length!=2||response[1].Length!=64||
               response[1].Any(c=>!(c>='0'&&c<='9'||c>='a'&&c<='f')))
                throw new IOException("Microphone identity unavailable. Reconnect before arming.");
            string prior=Settings.InputBinding;
            bool changed=prior!=response[1];
            bool stale=legacyInput||(changed&&!String.IsNullOrEmpty(prior));
            bool noInput=Settings.Standalone&&Settings.MicDevice=="none";
            if(stale||noInput&&(changed||Settings.Channel!=0||Settings.Center))InputRevision++;
            if(stale||noInput){
                Settings.Channel=0;Settings.Center=false;Settings.Listen=false;
                Settings.Voice=0;Settings.SpeechLevel=null;
            }
            Settings.InputBinding=response[1];legacyInput=false;
            return stale&&!noInput;
        }
        public async void Connect(){await ConnectAsync();}
        internal async Task<bool> ConnectAsync(){
            if(connecting||engine==null)return false;
            connecting=true;ResetShortcutConfirmation();CancelCheck(true);ClearCaptureSession();ClearReady();loaded.Clear();Settings.Listen=false;
            try {
                if(audio!=null&&audio.HasExited){retainedMute=false;StartChild();}
                else if(retainedMute){Message(RecoveryNotice);return false;}
                if(attached||State.Attached||State.Phase=="fault")await engine.Send("DETACH");
                var requestedRoute=RouteKey();
                connectedRoute="";
                if(!simulated)await engine.Send("BACKEND",Settings.Standalone?"WASAPI":"VM");
                if(Settings.Standalone&&!simulated)
                    await engine.Send("WASAPI","CONFIG",Device(Settings.MicDevice),Device(Settings.MonitorDevice),Device(Settings.OutputDevice));
                await engine.Send("ATTACH");
                attached=true;replayMode=-1;
                var proof=await engine.Send("INPUTID");
                if(closing||requestedRoute!=RouteKey())throw new IOException("Audio devices changed. Reconnect before arming.");
                bool chooseAgain=BindInput(proof);
                connectedRoute=requestedRoute;
                ApplyState(await engine.Send("STATUS"));
                await SendOptions();
                if(State.Attached){
                    Message(State.StripMuted?MutedStripNotice:chooseAgain?"Microphone changed. Choose the channel again in Audio setup.":
                        Settings.Standalone&&String.IsNullOrEmpty(Settings.OutputDevice)?"Headphone mode connected · no live output device selected.":"Connected · pads disarmed. The headphone button previews privately.");
                    SaveSettings();Preload();
                }
                return State.Attached;
            }catch(Exception e){Message(e.Message);State.Note=e.Message;return false;}
            finally{connecting=false;ResetShortcutConfirmation();Refresh();}
        }
        public async void Disconnect(){
            if(connecting)return;
            connecting=true;ResetShortcutConfirmation();CancelCheck(true);ClearCaptureSession();
            try{
                if(retainedMute)await RestartAfterMute();
                else await Send("DETACH");
                attached=false;
            }catch(Exception e){Message(e.Message);}
            finally{connecting=false;ResetShortcutConfirmation();Poll();Refresh();}
        }
        public async void Arm(bool yes){await ArmAsync(yes);}
        public const string MutedStripNotice="Mic strip muted. Only sound pads are available.";
        public bool CanUseMic=>!State.StripMuted;
        string padsTicket;
        bool requestingPads;
        public void SavePadsWhileMuted(bool enabled){
            if(!enabled&&(State.PadsOnly||requestingPads))Arm(false);
            Settings.PadsWhileMuted=enabled;
            try{SaveSettings(true);}
            catch(Exception e){
                if(enabled)Settings.PadsWhileMuted=false;
                Message(e.Message);
            }
            Refresh();
        }
        public async void SimulateStripMute(bool muted){
            if(!simulated||!State.Attached||connecting||closing)return;
            if(await Send("SIMSTRIP",muted?1:0))Poll();
        }
        public async void ArmPads(){await ArmPadsAsync();}
        internal async Task<bool> ArmPadsAsync(){
            if(!Settings.PadsWhileMuted){Message("Allow pads with strip 1 muted in Audio setup first.");return false;}
            if(Settings.Standalone||!State.StripMuted||State.Armed||armRequests!=0||closing)return false;
            requestingPads=true;
            ResetShortcutConfirmation();
            try{return await ArmAsync(true,true);}
            finally{requestingPads=false;}
        }
        int armRequests;
        internal Task<bool> ArmAsync(bool yes){return ArmAsync(yes,false);}
        async Task<bool> ArmAsync(bool yes,bool pads){
            if(yes&&!pads&&State.StripMuted){Message("Use Enable pads to send sounds to B1.");return false;}
            if(yes&&TestingHeadphones){Message("Stop the headphone test before enabling output.");return false;}
            if(yes&&CheckingChannel){Message(InputCalibration.Waiting);return false;}
            if(yes&&connecting){Message("Wait for the connection to finish.");return false;}
            if(yes&&!pads&&Settings.Channel==3&&MonoUnsafe){Message(InputCalibration.PhaseWarning);return false;}
            if(yes&&!State.Attached){Message("Connect your audio first.");return false;}
            if(yes&&State.Muted){Message("Unmute before enabling live pads.");return false;}
            if(yes&&RouteKey()!=connectedRoute){Message("Audio devices changed. Reconnect before arming.");return false;}
            if(yes&&CheckingMix){Message("Finish the current recording or preview first.");return false;}
            if(yes)EndReviewPreview();
            if(!yes)ClearCaptureSession(true);
            armRequests++;
            try{
                bool result=pads?await Send("ARM","PADS"):await Send("ARM",yes?1:0);
                if(pads&&result){
                    // The mode stays off until STATUS confirms its token.
                    // A revocation racing the reply still forces disarm.
                    lock(keyGate){checkMute=true;++muteChanges;canUnmute=false;}
                    if(!Settings.PadsWhileMuted){await Send("ARM",0);Poll();return false;}
                }
                if(result){
                    if(yes){armGeneration++;await SendOptions();}
                    Poll();
                }
                return result;
            }finally{armRequests--;}
        }
        int interruptionCounter=-1;
        bool ReadInterruptions(string[] r){
            if(r.Length<=30)return false;
            int id=I(r[29]);
            bool changed=interruptionCounter>=0&&interruptionCounter!=id;
            interruptionCounter=id;
            if(changed&&!State.StripMuted)Message("Session interrupted. Playback and replay cleared.");
            return changed;
        }
        internal void ClearCaptureSession(bool keepCompletedTake=false){
            InvalidateCaptureReview(keepCompletedTake);
            CancelCheck();EndReviewPreview();
            Purge();Settings.Listen=false;Settings.Voice=Settings.Replay=0;replayMode=-1;
            if(!State.Loopback)State.Recording=false;
        }
        public void Mute(bool yes){ChangeMute(yes,null);}
        async void ChangeMute(bool yes,int? expected){
            if(closing||emergency==null)return;
            if(retainedMute){Message(State.Note);return;}
            // Keep mute and explicit unmute ordered on a dedicated pipe. A
            // worker cold start, decoder, or status query must not stall mute.
            Task<string[]> pending=null;
            var source=emergency;
            lock(keyGate){
                if(!yes&&(activeCuts!=0||expected.HasValue&&muteChanges!=expected.Value))return;
                ++muteChanges;++mutePending;canUnmute=false;
                if(yes)checkMute=true;
                try{pending=source.Send("MUTE",yes?1:0);}
                catch(Exception e)when(e is IOException||e is InvalidOperationException){}
            }
            try{
                CancelCheck(true);ClearCaptureSession();
                if(pending==null)throw new IOException();
                await pending;
            }catch(Exception e){
                if(closing||source!=emergency)return;
                if(yes&&await Send("MUTE",1))return;
                Message(yes?"Mute not confirmed. Check hardware mute.":e.Message);
            }finally{
                if(!closing&&source==emergency){
                    lock(keyGate){--mutePending;++muteChanges;}
                    Poll();
                }
            }
        }
        public async void Stop(){
            ClearStoppedSounds();
            await Send("STOP");Meters?.Invoke();
        }
        void ClearStoppedSounds(){
            CancelCheck();EndReviewPreview();
            ClearTalk();ResetGestures();
            CancelSetlist(bulkStop:true);
            CancelScene(bulkStop:true);
            CancelShareRender();revision++;entries.Clear();previewToken=0;heldPads.Clear();pendingPads.Clear();
            submitted.Clear();launching.Clear();
            if(voiceHolds.Count>0){
                int previous=CurrentVoice();voiceHolds.Clear();
                if(previous!=CurrentVoice())UpdateVoice();
            }
        }
        long nextVoiceIntent,lastVoiceIntent;
        public void Voice(int id){
            if(id<0||id>=Voices.Length)return;
            if(id!=0&&!CanUseMic){Message(MutedStripNotice);return;}
            if(id!=0&&(!State.Armed||State.Muted||Settings.Channel==0)){Message("Confirm the mic channel and enable live output before changing voices.");return;}
            lastVoiceIntent=++nextVoiceIntent;
            voiceHolds.Clear();Settings.Voice=id;
            if(id==0){
                // Invalidate only voice intentions. Keep every sound's original
                // owner so a later key-up, scheduled stop or scene end still works.
                foreach(var run in activeScenes)run.SuppressVoice=true;
                if(performance!=null)performance.SuppressVoice=true;
                CancelVoiceGestures?.Invoke();
            }
            UpdateVoice();Refresh();
        }
        readonly List<KeyValuePair<string,int>> voiceHolds=new List<KeyValuePair<string,int>>();
        internal void HoldVoice(string source,int id,bool down,long intent=0){
            if(down){
                if(intent==0)intent=++nextVoiceIntent;
                if(intent<lastVoiceIntent||!CanUseMic||!State.Armed||Settings.Channel==0||State.Muted)return;
                lastVoiceIntent=intent;
            }
            int previous=CurrentVoice();
            voiceHolds.RemoveAll(x=>x.Key==source);
            if(down)voiceHolds.Add(new KeyValuePair<string,int>(source,id));
            // An unmatched or out-of-order release isn't a request to retry a paused worker.
            if(!down&&previous==CurrentVoice())return;
            UpdateVoice();
        }
        int CurrentVoice(){return voiceHolds.Count==0?Settings.Voice:voiceHolds.Last().Value;}
        async void UpdateVoice(){if(State.Attached)await SendVoice();}
        int voiceRequest,observedVoice;
        bool preparingVoice;
        // A retry belongs to exactly one failed selection. Never carry the
        // button across a new voice, a mute, a route change or a new session.
        internal struct RetryTarget {
            internal int Choice,Session,Arm,Mute,Channel,Id;
        }
        internal RetryTarget VoiceRetry(){
            int id=Settings.Voice;
            if(closing||connecting||preparingVoice||observedVoice!=voiceRequest||
               !State.Attached||!State.Armed||State.Muted||HasRetainedMute||!CanUseMic||
               Settings.Channel==0||RouteKey()!=connectedRoute||armRequests!=0||
               Settings.HoldVoiceButtons||voiceHolds.Count!=0||activeScenes.Count!=0||performance!=null||
               id<21||id>24||!(State.VoiceWaiting||State.VoicePaused&&State.Voice==id))
                return default;
            return new RetryTarget{Choice=voiceRequest,Session=session,Arm=armGeneration,
                Mute=PollStamp(),Channel=Settings.Channel,Id=id};
        }
        internal bool RetryVoice(RetryTarget target){
            if(target.Id==0||!target.Equals(VoiceRetry()))return false;
            UpdateVoice();
            return true;
        }
        async Task<bool> SendVoice(bool select=true){
            if(!CanUseMic)return false;
            int id=CurrentVoice();
            // The audio thread owns the pause latch. The polled status can be stale.
            // An adjustment never warms a worker or loads a replacement profile.
            string op=id>=21&&id<=24?(select?"VSTAGE":"VADJUST"):"VOICE";
            object[] command={op,id,Wire.F(Settings.Amount),Wire.F(Settings.Pitch),Wire.F(Settings.Tone),Wire.F(Settings.Room),Settings.VoiceLock?1:0,Settings.VoiceStudio?1:0,Wire.F(Settings.VoiceFormant),RackWire()};
            int request=op=="VADJUST"?voiceRequest:++voiceRequest;
            if(op!="VSTAGE"){
                if(select)preparingVoice=false;
                return await Send(command);
            }
            var preparation=voicePrep;
            int epoch=session;
            if(closing||preparation==null||engine==null)return false;
            try{
                preparingVoice=true;
                // Reserve in the same FIFO as Clean/disarm. Only the potentially
                // blocking worker startup travels on the preparation connection.
                var stage=await engine.Send(command);
                if(closing||request!=voiceRequest||epoch!=session||preparation!=voicePrep)return false;
                if(stage.Length!=2)throw new IOException("Incompatible Relay engine. Install matching files.");
                await preparation.Send("VCOMMIT",stage[1]);
                return true;
            }catch(Exception e){
                if(!closing&&request==voiceRequest&&epoch==session&&preparation==voicePrep)Message(e.Message);
                return false;
            }finally{if(request==voiceRequest)preparingVoice=false;}
        }
        async Task SendOptions(){
            if(!State.Attached)return;
            if(!CanUseMic){Settings.Listen=false;Settings.Voice=Settings.Replay=0;}
            await Send("OPTIONS",Settings.Channel,Settings.Monitor?1:0,Settings.Listen?1:0,
                Wire.F(Math.Min(4,Media.Ratio(Settings.LiveDb))),Wire.F(Math.Min(4,Media.Ratio(Settings.LocalDb))),
                Wire.F(Settings.DuckDb),Settings.Center?1:0);
            // A capture can start while OPTIONS awaits its reply. REPLAY 0
            // would clear the new mic buffer before BEGIN is acknowledged.
            if(!CanUseMic)return;
            if(replayMode!=Settings.Replay&&!State.Recording&&!capturePending){
                int s=Settings.Replay;
                replayWrites++;
                try{if(await Send("REPLAY",s))replayMode=s;}
                finally{replayWrites--;}
            }
            if(State.Armed)await SendVoice(select:false);
        }
        bool optionsDirty,updating;
        public async void ApplySettings(){
            if(AppReplayActive)Settings.Replay=0;
            ApplyWorkPolicy();
            if(saveTimer!=null){saveTimer.Stop();saveTimer.Start();}
            if(State.Attached&&connectedRoute!=RouteKey()){
                if(!connecting){Disconnect();Message("Devices changed. Reconnect to verify the new route.");}
                return;
            }
            if(Settings.Channel==0){Settings.Voice=0;voiceHolds.Clear();Settings.Listen=false;}
            if(updating){optionsDirty=true;return;}
            updating=true;
            try{do{optionsDirty=false;await SendOptions();}while(optionsDirty&&!closing);}
            finally{updating=false;}
            Meters?.Invoke();
        }
        void SaveSettings(bool strict=false){
            if(db==null)return;
            try{
                db.Tx(()=>{
                    db.Set("settings",Wire.Json(Settings));
                    foreach(int id in recentChanges){
                        var p=Pads.FirstOrDefault(x=>x.Id==id);if(p!=null)db.Put(p);
                    }
                });
                recentChanges.Clear();
            }catch(Exception e){if(strict)throw;Message(e.Message);return;}
            // A notification failure cannot reverse a committed SQLite transaction.
            try{HotkeysChanged?.Invoke();}catch(Exception e){Message(e.Message);}
        }
        // Keep failed changes out of both the visible list and the next settings save.
        void PersistPreset<T>(ref Dictionary<string,T> presets,string key,T value,string previous=null) where T:class{
            var original=presets;
            var next=original==null?new Dictionary<string,T>():new Dictionary<string,T>(original,original.Comparer);
            if(previous!=null)next.Remove(previous);
            if(value==null)next.Remove(key);else next[key]=value;
            presets=next;
            try{SaveSettings(true);}catch{presets=original;throw;}
        }
        public void SavePreset(string name){
            var value=new[]{(double)Settings.Voice,Settings.Amount,Settings.Pitch,Settings.Tone,Settings.Room,Settings.VoiceStudio?1.0:0,Settings.VoiceFormant};
            try{PersistPreset(ref Settings.Presets,Media.SafeName(name),value);}
            catch(Exception e){Message(e.Message);return;}
            Refresh();
        }
        public void LoadPreset(string name){
            double[] v;
            if(Settings.Presets.TryGetValue(name,out v)&&(v.Length==5||v.Length==7)){
                Settings.VoiceStudio=v.Length==7&&v[5]!=0;Settings.VoiceFormant=v.Length==7?v[6]:0;
                Settings.Amount=v[1];Settings.Pitch=v[2];Settings.Tone=v[3];Settings.Room=v[4];Voice((int)v[0]);ApplySettings();
            }
        }
        public void DeletePreset(string name){
            try{PersistPreset(ref Settings.Presets,name,null);}
            catch(Exception e){Message(e.Message);return;}
            Refresh();
        }
        public void Shutdown(){Shutdown(false);}
        internal void Shutdown(bool releaseConfirmed){
            if(closing)return;
            CancelCheck(true);
            InvalidateCaptureReview();
            closing=true;CancelExport();CancelShareRender();SetShortcutRoute(null);Offline.Close();preloading?.Cancel();clock?.Stop();saveTimer?.Stop();CloseWatchers();
            CancelSetlist(bulkStop:true);
            CancelScene(bulkStop:true);
            CancelLoopback();
            SaveSettings();
            if(engine!=null){
                if(audio!=null&&!audio.HasExited&&(!retainedMute||releaseConfirmed))try{
                    if(!retainedMute)engine.Send("STOP");
                    if(engine.Send("QUIT").Wait(3000)&&audio.WaitForExit(1500))engineLease?.SetLength(0);
                }catch(Exception){}
                engine.Dispose();loader.Dispose();emergency?.Dispose();voicePrep?.Dispose();
            }
            db?.Dispose();db=null;
            audio?.Dispose();audio=null;
            engineLease?.Dispose();engineLease=null;
            Offline.Drain();
        }
    }
}
