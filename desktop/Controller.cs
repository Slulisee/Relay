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
        public static string[] Effects=Media.Names;
        internal string Root;
        Media media;
        Storage db;
        Link engine,loader,emergency;
        Process audio;
        bool polling,closing,connecting,started,attached,simulated,loadingDevices;
        int revision,session,replayMode=-1;
        DispatcherTimer clock,saveTimer;
        readonly Stopwatch time=Stopwatch.StartNew();
        readonly SemaphoreSlim jobs=new SemaphoreSlim(1);
        readonly HashSet<int> recentChanges=new HashSet<int>();
        internal bool Fake { get{return simulated;} }
        readonly string testTag=Guid.NewGuid().ToString("N");
        string EngineArgs(){return simulated?"--fake-test "+testTag:"";}
        internal event Action HotkeysChanged;
        internal bool Hidden;
        public Controller(){}
        internal void Initialize(string path,bool fake=false){
            simulated=State.Simulated=fake;
            Root=Path.GetFullPath(path);Directory.CreateDirectory(Root);
            media=new Media(Root);
            ClearInterruptedChecks();
            db=new Storage(Path.Combine(Root,"Relay.db"));
            // Program always calls Shutdown, even when opening failed. Never save defaults
            // over a library whose settings could not be decoded or backed up.
            try{OpenLibraryData(fake);}catch{db.Dispose();db=null;throw;}
        }
        void OpenLibraryData(bool fake){
            string opts=db.Read("settings");
            if(opts!=null&&String.IsNullOrEmpty(db.Read("release"))){
                var folder=Directory.CreateDirectory(Path.Combine(Root,"Backups"));
                db.Backup(Path.Combine(folder.FullName,"Before-0.2-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+".db"));
            }
            if(opts!=null)Settings=Wire.Read<Settings>(opts)??throw new InvalidDataException("Invalid Relay settings. Restore a known-good library backup.");
            else Settings.Standalone=!fake&&!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"VB","Voicemeeter","VoicemeeterRemote64.dll"));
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
            Pads=db.Load();
            var resolved=new Dictionary<string,string>(StringComparer.Ordinal);
            var absent=new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> files=null;
            if(Pads.Count>=500){
                // One directory listing for large libraries. Do not open each
                // media file or load audio into memory to verify presence.
                try{files=new HashSet<string>(Directory.EnumerateFiles(media.Files,"*.f32"),StringComparer.OrdinalIgnoreCase);}
                catch(Exception e)when(e is IOException||e is UnauthorizedAccessException){}
            }
            foreach(var p in Pads){
                string path;
                if(!resolved.TryGetValue(p.Hash,out path)){
                    path=media.Content(p.Hash);
                    resolved.Add(p.Hash,path);
                    if(files!=null?!files.Contains(path):!File.Exists(path))absent.Add(p.Hash);
                }
                p.File=path;p.Missing=absent.Contains(p.Hash);
                nextId=Math.Max(nextId,p.Id+1);
            }
            db.EnablePadView();
            if(db.Read("seed")==null){
                // First run installs only original procedural effects.
                db.Tx(()=>{
                    for(int i=0;i<8;i++){
                        var p=media.Generate(i,Boards[0],702+i);
                        p.Id=nextId++;p.Favorite=i<2;
                        if(i==7){p.Mode="Loop";p.GainDb=-5;}
                        Pads.Add(p);db.Put(p);
                    }
                    WriteOrder();db.Set("seed","1");
                });
            }
            if(db.Read("release")!="0.5.0")db.Set("release","0.5.0");
            PrimeSearch();
        }
        internal void Start(){
            if(started)return;
            started=true;
            var suffix=simulated?"-test-"+testTag:"";
            engine=new Link(suffix);loader=new Link(suffix);emergency=new Link(suffix);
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
        async void BeginEngine(){
            try{
                var exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayEngine.exe");
                audio=Process.Start(new ProcessStartInfo(exe,EngineArgs()){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe)});
                var r=await engine.Send("STATUS");
                if(simulated!=r[2].Contains("SIMULATION") && (simulated||r[2].Contains("SIMULATION"))){
                    // Probe also returns a tagged route on the simulator.
                    try{await engine.Send("INSPECT");}catch(InvalidOperationException){}
                    r=await engine.Send("STATUS");
                    if(simulated!=r[2].Contains("SIMULATION"))throw new IOException("Another engine mode is active. Close that Relay instance first.");
                }
                if(closing)return;
                ApplyState(r);
                if(!State.Attached){
                    if(!simulated)await engine.Send("BACKEND",Settings.Standalone?"WASAPI":"VM");
                    try{await engine.Send("INSPECT");}catch(InvalidOperationException e){Message(e.Message);}
                }else{attached=true;Message("Reconnected to the existing engine. Check its active route.");}
                RefreshDevices();
                clock.Start();Poll();Refresh();
            }catch(Exception e){Fail(e);clock.Start();}
        }
        static int I(string v){int x;int.TryParse(v,NumberStyles.Integer,CultureInfo.InvariantCulture,out x);return x;}
        static double D(string v){double x;double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out x);return x;}
        void ApplyState(string[] r){
            if(r.Length<16)throw new IOException("Incompatible Relay engine. Install matching files.");
            bool previous=State.Armed,was=State.Attached,wasMuted=State.Muted;
            State.Phase=r[1];State.Note=r[2];State.Rate=I(r[3]);State.Frames=I(r[4]);
            State.Armed=r[5]=="1";State.Muted=r[6]=="1";
            State.Left=D(r[7]);State.Right=D(r[8]);State.B1=D(r[9]);State.A1=D(r[10]);
            State.Playing=I(r[11]);State.Voice=I(r[12]);State.Preview=r[13]=="1";State.Misses=I(r[14]);State.CallbackUs=D(r[15]);
            State.Attached=State.Phase=="attached";
            if(r.Length>=18)State.Neural=I(r[17]);
            if(r.Length>24&&r[24]=="1"&&State.Armed)State.Note="Voice lock · waiting for the voice. Speech is muted.";
            if(State.Muted&&State.Loopback)CancelLoopback();
            bool interrupted=ReadInterruptions(r);
            if(interrupted||(was&&!State.Attached)||State.Muted&&!wasMuted)CancelCheck(true);
            if(interrupted||(previous&&!State.Armed)||(was&&!State.Attached))ClearCaptureSession();
            if(r.Length>16)SyncTokens(r[16]);
            ReadTransport(r);
            if(State.Recording&&CaptureSeconds>=29.9&&!capturePending)Capture();
            if(previous!=State.Armed||was!=State.Attached)Refresh();
            Meters?.Invoke();
        }
        async void Poll(){
            if(polling||closing)return;
            polling=true;
            try{
                clock.Interval=TimeSpan.FromMilliseconds(Hidden?230:State.Attached?35:210);
                var r=await engine.Send("STATUS");
                if(!closing)ApplyState(r);
            }catch(Exception e){Fail(e);}
            finally{polling=false;}
        }
        void Fail(Exception e){
            if(closing)return;
            if(State.Attached)CancelCheck(true);
            if(State.Attached||State.Armed||State.Recording||Settings.Replay!=0)ClearCaptureSession();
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
        public async void Connect(){await ConnectAsync();}
        internal async Task<bool> ConnectAsync(){
            if(connecting||engine==null)return false;
            connecting=true;CancelCheck(true);ClearCaptureSession();Settings.Listen=false;
            try {
                if(audio!=null&&audio.HasExited){
                    var exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayEngine.exe");
                    audio=Process.Start(new ProcessStartInfo(exe,EngineArgs()){UseShellExecute=false,CreateNoWindow=true});
                }
                if(attached||State.Attached||State.Phase=="fault")await engine.Send("DETACH");
                connectedRoute=RouteKey();
                if(!simulated)await engine.Send("BACKEND",Settings.Standalone?"WASAPI":"VM");
                if(Settings.Standalone&&!simulated)
                    await engine.Send("WASAPI","CONFIG",Device(Settings.MicDevice),Device(Settings.MonitorDevice),Device(Settings.OutputDevice));
                await engine.Send("ATTACH");
                attached=true;replayMode=-1;
                ApplyState(await engine.Send("STATUS"));
                await SendOptions();
                if(State.Attached){
                    Message(Settings.Standalone&&String.IsNullOrEmpty(Settings.OutputDevice)?"Headphone mode connected · no live output device selected.":"Connected · pads disarmed. The headphone button previews privately.");
                    SaveSettings();Preload();
                }
                return State.Attached;
            }catch(Exception e){Message(e.Message);State.Note=e.Message;return false;}
            finally{connecting=false;Refresh();}
        }
        public async void Disconnect(){
            if(connecting)return;
            connecting=true;CancelCheck(true);ClearCaptureSession();
            try{await Send("DETACH");attached=false;Poll();}finally{connecting=false;}
        }
        public async void Arm(bool yes){await ArmAsync(yes);}
        internal async Task<bool> ArmAsync(bool yes){
            if(yes&&!State.Attached){Message("Connect your audio first.");return false;}
            if(yes&&State.Muted){Message("Unmute before enabling live pads.");return false;}
            if(yes&&RouteKey()!=connectedRoute){Message("Audio devices changed. Reconnect before arming.");return false;}
            if(yes&&CheckingMix){Message("Finish the current recording or preview first.");return false;}
            if(yes)EndReviewPreview();
            if(!yes)ClearCaptureSession();
            bool result=await Send("ARM",yes?1:0);
            if(result){if(yes)await SendOptions();Poll();}
            return result;
        }
        int interruptionCounter=-1;
        bool ReadInterruptions(string[] r){
            if(r.Length<=30)return false;
            int id=I(r[29]);
            bool changed=interruptionCounter>=0&&interruptionCounter!=id;
            interruptionCounter=id;
            if(changed)Message("Session interrupted. Playback and replay cleared.");
            return changed;
        }
        internal void ClearCaptureSession(){
            CancelCheck();EndReviewPreview();
            Purge();Settings.Voice=Settings.Replay=0;replayMode=-1;
            if(!State.Loopback)State.Recording=false;
        }
        public async void Mute(bool yes){
            if(closing||emergency==null)return;
            // Keep mute and explicit unmute ordered on a dedicated pipe. A
            // worker cold start, decoder, or status query must not stall mute.
            Task<string[]> pending=null;
            try{pending=emergency.Send("MUTE",yes?1:0);}catch(IOException){}
            CancelCheck(true);ClearCaptureSession();
            try{
                if(pending==null)throw new IOException();
                await pending;Poll();
            }catch(Exception e){
                if(closing)return;
                if(yes&&await Send("MUTE",1)){Poll();return;}
                Message(yes?"Mute not confirmed. Check hardware mute.":e.Message);
            }
        }
        public async void Stop(){
            CancelCheck();EndReviewPreview();
            ResetGestures();
            CancelSetlist(bulkStop:true);
            CancelScene(bulkStop:true);
            revision++;entries.Clear();previewToken=0;heldPads.Clear();pendingPads.Clear();
            if(voiceHolds.Count>0){voiceHolds.Clear();UpdateVoice();}
            await Send("STOP");Meters?.Invoke();
        }
        public void Voice(int id){
            if(id<0||id>=Voices.Length)return;
            if(id==0){ResetGestures();if(!PrivateScene)CancelScene();}
            if(id!=0&&(!State.Armed||State.Muted||Settings.Channel==0)){Message("Confirm the mic channel and enable live output before changing voices.");return;}
            voiceHolds.Clear();Settings.Voice=id;UpdateVoice();Refresh();
        }
        readonly List<KeyValuePair<string,int>> voiceHolds=new List<KeyValuePair<string,int>>();
        internal void HoldVoice(string source,int id,bool down){
            voiceHolds.RemoveAll(x=>x.Key==source);
            if(down){if(!State.Armed||Settings.Channel==0||State.Muted)return;voiceHolds.Add(new KeyValuePair<string,int>(source,id));}
            UpdateVoice();
        }
        int CurrentVoice(){return voiceHolds.Count==0?Settings.Voice:voiceHolds.Last().Value;}
        async void UpdateVoice(){if(State.Attached)await SendVoice();}
        Task<bool> SendVoice(){
            return Send("VOICE",CurrentVoice(),Wire.F(Settings.Amount),Wire.F(Settings.Pitch),Wire.F(Settings.Tone),Wire.F(Settings.Room),Settings.VoiceLock?1:0,Settings.VoiceStudio?1:0,Wire.F(Settings.VoiceFormant),RackWire());
        }
        async Task SendOptions(){
            if(!State.Attached)return;
            await Send("OPTIONS",Settings.Channel,Settings.Monitor?1:0,Settings.Listen?1:0,
                Wire.F(Math.Min(4,Media.Ratio(Settings.LiveDb))),Wire.F(Math.Min(4,Media.Ratio(Settings.LocalDb))),
                Wire.F(Settings.DuckDb),Settings.Center?1:0);
            if(replayMode!=Settings.Replay&&!State.Recording){
                int s=Settings.Replay;
                if(await Send("REPLAY",s))replayMode=s;
            }
            if(State.Armed)await SendVoice();
        }
        bool optionsDirty,updating;
        public async void ApplySettings(){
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
                recentChanges.Clear();HotkeysChanged?.Invoke();
            }catch(Exception e){if(strict)throw;Message(e.Message);}
        }
        public void SavePreset(string name){
            Settings.Presets[Media.SafeName(name)]=new[]{(double)Settings.Voice,Settings.Amount,Settings.Pitch,Settings.Tone,Settings.Room,Settings.VoiceStudio?1.0:0,Settings.VoiceFormant};
            SaveSettings();Refresh();
        }
        public void LoadPreset(string name){
            double[] v;
            if(Settings.Presets.TryGetValue(name,out v)&&(v.Length==5||v.Length==7)){
                Settings.VoiceStudio=v.Length==7&&v[5]!=0;Settings.VoiceFormant=v.Length==7?v[6]:0;
                Settings.Amount=v[1];Settings.Pitch=v[2];Settings.Tone=v[3];Settings.Room=v[4];Voice((int)v[0]);ApplySettings();
            }
        }
        public void DeletePreset(string name){Settings.Presets.Remove(name);SaveSettings();Refresh();}
        public void Shutdown(){
            if(closing)return;
            CancelCheck(true);
            closing=true;clock?.Stop();saveTimer?.Stop();CloseWatchers();
            CancelSetlist(bulkStop:true);
            CancelScene(bulkStop:true);
            CancelLoopback();
            SaveSettings();
            if(engine!=null){
                if(audio!=null&&!audio.HasExited)try{engine.Send("STOP");engine.Send("QUIT").Wait(3000);}catch(Exception){}
                engine.Dispose();loader.Dispose();emergency?.Dispose();
            }
            db?.Dispose();db=null;
            audio?.Dispose();audio=null;
        }
    }
}
