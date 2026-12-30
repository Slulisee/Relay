using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Relay
{
    public partial class Controller
    {
        // Only the four control pipes and a unique generated host. No WPF,
        // saved preferences, library, device discovery or audio service.
        internal async Task OpenLatchFixture(string directory)
        {
            simulated=State.Simulated=true;
            SetEngine(Process.Start(new ProcessStartInfo(Path.Combine(directory,"RelayEngine.exe"),"--fake-test "+testTag){
                WorkingDirectory=directory,UseShellExecute=false,CreateNoWindow=true
            }));
            await engine.Send("INSPECT");
            if(!(await engine.Send("STATUS"))[2].Contains("SIMULATION"))throw new Exception("Expected simulation");
            await engine.Send("ATTACH");
            await engine.Send("OPTIONS",1,1,0,1,.25,0,0);
            await engine.Send("ARM",1);
            connectedRoute=RouteKey();
            State.Armed=State.Attached=true;Settings.Channel=1;Settings.VoiceLock=true;
            Settings.Amount=1;Settings.Tone=Settings.Room=.5;
        }
        internal Task<string[]> LatchCommand(params object[] command){return engine.Send(command);}
        internal Task<string[]> LatchLoad(string path){return loader.Send("LOAD",1,path);}
        internal Task<string[]> LatchEmergency(params object[] command){return emergency.Send(command);}
        internal Task<string[]> LatchCommit(string ticket){return voicePrep.Send("VCOMMIT",ticket);}
        internal async Task ReadVoiceStatus(){
            observedVoice=preparingVoice?-1:voiceRequest;
            ApplyState(await engine.Send("STATUS"));
        }
        internal Task RefreshLatchOptions(){return SendOptions();}
        internal async Task CloseLatchFixture()
        {
            if(audio!=null&&!audio.HasExited){
                try{await engine.Send("QUIT");}finally{
                    if(!audio.WaitForExit(3500))audio.Kill();
                }
            }
            audio?.Dispose();engine?.Dispose();loader?.Dispose();emergency?.Dispose();voicePrep?.Dispose();
        }
    }

    internal static class NeuralLatchTests
    {
        static readonly string Folder=AppDomain.CurrentDomain.BaseDirectory;
        static readonly string ProfileFile=Path.Combine(Folder,"Profiles","Active.rvcprofile");
        static readonly Controller App=new Controller();
        static readonly string GateName=@"Local\RelayLatchFixture-"+Guid.NewGuid().ToString("N");
        static readonly EventWaitHandle Gate=new EventWaitHandle(false,EventResetMode.ManualReset,GateName);
        static readonly EventWaitHandle Started=new EventWaitHandle(false,EventResetMode.ManualReset,GateName+".started");
        static readonly EventWaitHandle StopWorker=new EventWaitHandle(false,EventResetMode.AutoReset,GateName+".stop");
        static void Assert(bool ok,string label)
        {
            if(!ok)throw new Exception("FAIL "+label);
            Console.WriteLine("PASS "+label);
        }
        // The entire synthetic profile is a constant spectral adjustment.
        static void WriteProfile(float db)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ProfileFile));
            using(var bytes=new MemoryStream())
            using(var writer=new BinaryWriter(bytes)){
                writer.Write(0x31545652);writer.Write(1);writer.Write(144000);writer.Write(144000);writer.Write(50);
                writer.Write(.1f);writer.Write(.5f);
                for(int band=0;band<30;band++){
                    for(int i=0;i<48;i++)writer.Write(0f);
                    writer.Write(db);
                }
                uint sum=2166136261u;
                foreach(byte b in bytes.ToArray())sum=unchecked((sum^b)*16777619u);
                writer.Write(sum);
                File.WriteAllBytes(ProfileFile,bytes.ToArray());
            }
        }
        static int Workers(bool stop=false)
        {
            if(!EventWaitHandle.TryOpenExisting(GateName+".live",out var lifetime))return 0;
            lifetime.Dispose();
            if(!stop)return 1;
            StopWorker.Set();
            if(!SpinWait.SpinUntil(()=>Workers()==0,3000))throw new Exception("Fixture worker did not stop");
            return 1;
        }
        static async Task<double> Ratio(int voice,int neural=1,bool silent=false)
        {
            await Task.Delay(250);
            var ratios=new double[15];
            for(int i=0;i<ratios.Length;i++){
                var s=await App.LatchCommand("STATUS");
                if(s[5]!="1"||s[6]!="0"||s[12]!=voice.ToString()||s[17]!=neural.ToString())
                    throw new Exception("Unexpected host state "+String.Join(" ",s));
                var peak=double.Parse(s[9],CultureInfo.InvariantCulture);
                if(silent&&peak!=0)throw new Exception("Speech leaked through the latch "+peak);
                ratios[i]=peak/double.Parse(s[7],CultureInfo.InvariantCulture);
                await Task.Delay(18);
            }
            return ratios.OrderBy(x=>x).ElementAt(7);
        }
        static async Task<string[]> Until(Func<string[],bool> match,string description,int timeout=500){
            var elapsed=Stopwatch.StartNew();
            do{
                var s=await App.LatchCommand("STATUS");
                if(match(s))return s;
                await Task.Delay(7);
            }while(elapsed.ElapsedMilliseconds<timeout);
            throw new Exception("Timed out during "+description);
        }
        static async Task Stall(){
            Gate.Reset();Started.Reset();
            App.Voice(21);
            if(!await Task.Run(()=>Started.WaitOne(1200)))throw new Exception("Worker did not start");
            var state=await Until(s=>s[24]=="1"&&double.Parse(s[9],CultureInfo.InvariantCulture)==0,"locked warm-up");
            Assert(state[5]=="1"&&!Gate.WaitOne(0),"cold start is waiting with locked silence");
            await App.ReadVoiceStatus();
            Assert(App.State.VoiceWaiting&&App.VoiceRetry().Id==0,"pending request blocks repeated retry");
        }
        static async Task ColdControls()
        {
            string path=Path.Combine(Folder,"generated.f32");
            using(var output=new BinaryWriter(File.Create(path))){
                for(int i=0;i<48000;i++){output.Write(.125f);output.Write(-.125f);}
            }
            await App.LatchLoad(path);
            var stale=await App.LatchCommand("VSTAGE",21,1,0,.5,.5,1);
            App.Voice(0);
            await Until(s=>s[12]=="0"&&s[24]=="0","immediate Clean");
            bool rejected=false;
            try{await App.LatchCommit(stale[1]);}
            catch(InvalidOperationException e){rejected=e.Message.Contains("superseded");}
            Assert(rejected&&Workers()==0&&!Started.WaitOne(0),"Clean before preparation prevents even a worker start");
            await Stall();
            Assert((await App.LatchEmergency("STATUS"))[24]=="1","emergency link remains available with all four connections in use");
            var timer=Stopwatch.StartNew();
            await App.LatchCommand("PLAY",1,101,0,1,1,0,0,0,0,0,0,1,1,0,0,0,0);
            await Until(s=>s[11]=="1"&&s[24]=="1"&&s[16]=="101"&&s[9]=="0.125","PLAY");
            long play=timer.ElapsedMilliseconds;
            await App.LatchCommand("RELEASE",101);
            await Until(s=>s[11]=="0"&&s[24]=="1"&&s[9]=="0","RELEASE");
            long release=timer.ElapsedMilliseconds-play;
            await App.LatchCommand("PLAY",1,102,0,1,1,0,0,0,0,0,0,1,1,0,0,0,0);
            await Until(s=>s[11]=="1"&&s[16]=="102","second PLAY");
            long stop=timer.ElapsedMilliseconds;
            App.Stop();
            await Until(s=>s[11]=="0"&&s[24]=="1","STOP");
            stop=timer.ElapsedMilliseconds-stop;
            Assert(play<250&&release<250&&stop<250,"PLAY "+play+" ms, RELEASE "+release+" ms, STOP "+stop+" ms during a deterministic worker stall");
            App.Voice(1);
            await Until(s=>s[12]=="1"&&s[24]=="0","fast DSP");
            App.Voice(0);
            await Until(s=>s[12]=="0"&&s[24]=="0","Clean");
            Gate.Set();
            Assert(await Ratio(0)>.9,"late completion cannot override fast DSP then Clean");
            Assert(Workers(true)==1,"stopped the isolated worker before the disarm test");
            await Stall();
            await App.LatchEmergency("ARM",0);
            await App.LatchCommand("ARM",1);
            Gate.Set();
            Assert(await Ratio(0)>.9,"disarm and immediate re-arm invalidate the late completion");
            Assert(Workers(true)==1,"stopped the isolated worker before the replacement test");
            await Stall();
            App.Voice(22);App.Voice(24);
            App.Settings.Amount=0;
            await App.RefreshLatchOptions();
            Gate.Set();
            double edited=await Ratio(24);
            Assert(edited>.68&&edited<1.38,"latest selection and VADJUST during warm-up survive supersession");
            App.Settings.Amount=1;
            await App.RefreshLatchOptions();
        }
        static async Task Run()
        {
            string name=new DirectoryInfo(Folder).Name;
            if(!name.StartsWith("fixture-",StringComparison.Ordinal)||
                !Guid.TryParseExact(name.Substring(8),"N",out var id))throw new Exception("Use the isolated test launcher");
            Environment.SetEnvironmentVariable("RELAY_DATA",Folder);
            Environment.SetEnvironmentVariable("RELAY_LATCH_FIXTURE",GateName);
            App.Notify+=s=>Console.WriteLine("Notice "+s);
            WriteProfile(12);
            await App.OpenLatchFixture(Folder);
            await App.LatchCommand("VADJUST",24,1,0,.5,.5,1);
            Assert(await Ratio(0,0)>.9&&Workers()==0,"an adjustment cannot activate a model from Clean");
            bool rejected=false;
            try{await App.LatchCommand("VADJUST",0,1,0,.5,.5,1);}
            catch(InvalidOperationException){rejected=true;}
            Assert(rejected,"the adjustment command rejects non-neural IDs");
            await ColdControls();
            Assert(await Ratio(24)>1.5,"isolated personal profile active");
            WriteProfile(-12);
            App.Settings.Topmost=true;
            await App.RefreshLatchOptions();
            Assert(await Ratio(24)>1.5,"unrelated setting keeps the loaded profile after a valid file replacement");
            App.Settings.Amount=0;
            await App.RefreshLatchOptions();
            double dry=await Ratio(24);
            Assert(dry>.68&&dry<1.38,"continuous amount adjustment reaches the running effect");
            App.Settings.Amount=1;
            await App.RefreshLatchOptions();
            Assert(await Ratio(24)>1.5,"adjusting the amount still uses the original revision");
            App.Voice(24);
            Assert(await Ratio(24)<.66,"explicit reselection picks up the replacement");
            await App.LatchCommand("VADJUST",21,1,0,.5,.5,1);
            Assert(await Ratio(24)<.66,"adjustment cannot switch to a different voice");
            Assert(Workers(true)==1,"stopped the uniquely named fixture worker");
            Assert(await Ratio(24,2,true)==0,"late blocks latch silence");
            // Deliberately stale UI status. Only the native latch knows that
            // the worker stopped between polls.
            App.State.Neural=1;
            App.Settings.Monitor=!App.Settings.Monitor;
            App.Settings.Topmost=false;
            App.ApplySettings();
            App.HoldVoice("unmatched",21,false);
            await App.RefreshLatchOptions();
            Assert(await Ratio(24,2,true)==0&&Workers()==0,"pin, monitor and unmatched release never restart the paused worker");
            App.Settings.VoiceStudio=true;App.Settings.VoiceFormant=2.5;
            App.Settings.Tone=.8;App.Settings.Pitch=5;App.Settings.Room=.25;
            App.Settings.RackEnabled=true;App.Settings.RackData=RackPatch.Recipe(4).Encode();
            await App.RefreshLatchOptions();
            Assert(await Ratio(24,2,true)==0&&Workers()==0,"pitch transition, studio, tone, room and rack keep locked silence");
            App.Settings.RackEnabled=false;App.Settings.VoiceLock=false;
            await App.RefreshLatchOptions();
            Assert(await Ratio(24,2)>.001&&Workers()==0,"explicit unlock permits radio fallback without neural retry");
            App.Settings.VoiceLock=true;
            await App.RefreshLatchOptions();
            Assert(await Ratio(24,2,true)==0&&Workers()==0,"re-lock silences fallback without neural retry");
            await App.ReadVoiceStatus();
            var retry=App.VoiceRetry();
            Assert(retry.Id==24&&App.State.VoicePaused,"paused worker offers only the selected voice");
            App.Settings.HoldVoiceButtons=true;
            Assert(!App.RetryVoice(retry),"hold mode cannot become a latched selection");
            App.Settings.HoldVoiceButtons=false;
            App.Settings.Channel=2;
            Assert(!App.RetryVoice(retry),"retry expires on channel change");
            App.Settings.Channel=1;
            App.State.Muted=true;
            Assert(!App.RetryVoice(retry)&&Workers()==0,"mute prevents a stale voice action");
            App.State.Muted=false;
            Assert(App.RetryVoice(retry)&&!App.RetryVoice(retry),"only one click per retry");
            Assert(await Ratio(24)>.001&&Workers()==1,"explicit retry restores the worker with current settings");
            File.WriteAllBytes(ProfileFile,new byte[]{1,2,3});
            App.Voice(24);
            await App.RefreshLatchOptions();
            Assert(await Ratio(0,1,true)==0&&(await App.LatchCommand("STATUS"))[24]=="1",
                "adjustment cannot clear a failed locked selection");
            await App.ReadVoiceStatus();
            var failure=App.VoiceRetry();
            Assert(App.State.VoiceWaiting&&failure.Id==24,"invalid profile shows speech muted and permits manual retry");
            WriteProfile(-12);
            Assert(App.RetryVoice(failure)&&await Ratio(24)>.001,"repaired profile resumes from explicit retry");
            await App.ReadVoiceStatus();
            Assert(!App.State.VoiceWaiting&&App.VoiceRetry().Id==0,"successful retry clears speech warning");
            App.Voice(1);
            Assert(!App.RetryVoice(failure)&&await Ratio(1)>.001,"explicit DSP selection still works");
        }
        public static int Main()
        {
            try{Run().GetAwaiter().GetResult();return 0;}
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
            finally{Gate.Set();App.CloseLatchFixture().GetAwaiter().GetResult();Gate.Dispose();Started.Dispose();StopWorker.Dispose();}
        }
    }
}
