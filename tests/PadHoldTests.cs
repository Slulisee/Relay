using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {
        internal int HoldPressNumber=>nextToken;
        internal int PendingHoldDelays=>talkWaits.Count;
        internal int PendingHoldStarts=>launching.Count;
        internal Task<string[]> HoldStatus()=>engine.Send("STATUS");
        internal async Task<Pad> PrepareHoldPad(){
            var p=media.Store(Enumerable.Repeat(.54f,48000*8).ToArray(),"Hold marker",Boards[0],"");
            p.Mode="Hold loop";p.FadeInMs=p.FadeOutMs=0;p.DuckUnderSpeech=false;
            Append(new List<Pad>{p},Boards[0]);
            await Load(p,p.Id);
            return p;
        }
        internal async Task<Action> BlockHoldLoad(Pad p){
            await loading.WaitAsync();
            loaded.Remove(p.Id);
            return ()=>loading.Release();
        }
    }

    // All keys, MIDI messages and button bit masks in this test stay in process.
    // ControlInputs.Open / Configure are deliberately never called.
    internal static class PadHoldTests
    {
        static Controller app;
        static Pad pad;
        static int result=1;

        [STAThread] static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}catch(Exception e){Console.Error.WriteLine(e);}
                finally{app?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static void Check(bool success,string label){
            if(!success)throw new InvalidOperationException("FAIL "+label+" / "+app.State.Phase+" / "+app.State.Note);
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            var watch=Stopwatch.StartNew();
            while(!ready()&&watch.ElapsedMilliseconds<5500)await Task.Delay(14);
            Check(ready(),label);
        }
        // Read the engine's active tokens, independently of the desktop's
        // predicted play state. Require the exact owner across several blocks.
        static async Task Playing(int token,string label,int voice=0){
            var watch=Stopwatch.StartNew();
            long first=-1;
            string[] row;
            do{
                row=await app.HoldStatus();
                long block=Int64.Parse(row[21],CultureInfo.InvariantCulture);
                bool match=row[16]==token.ToString(CultureInfo.InvariantCulture)&&row[11]=="1"&&
                    row[12]==voice.ToString(CultureInfo.InvariantCulture)&&
                    Double.Parse(row[9],CultureInfo.InvariantCulture)>.3;
                if(!match)first=-1;
                else if(first<0)first=block;
                else if(block-first>=5){Check(true,label);return;}
                await Task.Delay(13);
            }while(watch.ElapsedMilliseconds<3500);
            throw new InvalidOperationException("FAIL "+label+" / wanted token "+token+", got ["+row[16]+"] voice "+row[12]+" peak "+row[9]);
        }
        static async Task Stopped(string label){
            await Wait(()=>!app.IsPlaying(pad)&&app.State.Playing==0&&app.PendingHoldDelays==0,label);
            var row=await app.HoldStatus();
            if(row[16]!=""||row[11]!="0")throw new InvalidOperationException("Stale engine token after "+label);
        }
        static async Task Arm(){
            Check(await app.ArmAsync(true),"arm simulated route");
            await Wait(()=>app.State.Armed&&app.State.Simulated,"active simulation");
        }
        static async Task Devices(){
            using(var inputs=new ControlInputs(app)){
                const uint on=0x7f2b90,off=0x002b80;
                const int button=1<<12;
                app.Settings.ControlMap["MIDI 1 note 43"]="pad/"+pad.Id;
                app.Settings.ControlMap["Gamepad A"]="pad/"+pad.Id;
                inputs.GameBits(0);
                inputs.Midi(on);int midi=app.HoldPressNumber;
                await Playing(midi,"MIDI starts hold loop");
                inputs.GameBits(button);int game=app.HoldPressNumber;
                Check(game!=midi,"gamepad retriggers same loop");
                await Playing(game,"second press has its own token");
                inputs.Midi(off);
                await Playing(game,"stale MIDI note off leaves gamepad loop playing");
                inputs.GameBits(0);
                await Stopped("gamepad up stops its own loop");

                pad.Mode="Hold";
                inputs.GameBits(button);
                await Playing(app.HoldPressNumber,"gamepad starts finite hold");
                inputs.Midi(on);midi=app.HoldPressNumber;
                inputs.Midi(on);
                Check(app.HoldPressNumber==midi,"duplicate note on ignored");
                inputs.Release("Gamepad ");inputs.GameBits(0);
                await Playing(midi,"gamepad loss cannot stop newer finite MIDI hold");
                inputs.Midi(0x002b90);
                await Stopped("zero velocity note releases MIDI hold");

                pad.Mode="Hold loop";
                inputs.Midi(on);midi=app.HoldPressNumber;
                pad.CooldownMs=60000;
                inputs.GameBits(button);inputs.GameBits(0);
                Check(app.PressPad(pad)==null,"cooldown rejection owns no release");
                await Playing(midi,"rejected gamepad press and up preserve previous owner");
                pad.CooldownMs=0;
                inputs.Release("MIDI ");
                await Stopped("losing the actual owner still stops playback");

                var scene=new Scene{Duration=30000,Name="Take over",Hold=true,Cues=new List<SceneCue>{new SceneCue{Id=pad.Id}}};
                Check(app.SaveScene(scene),"save same-pad scene");
                inputs.GameBits(button);
                await Playing(app.HoldPressNumber,"manual hold before scene");
                var finish=app.PressScene(scene.Id);
                Check(finish!=null,"scene acquired a release");
                int sceneToken=app.HoldPressNumber;
                inputs.GameBits(0);
                await Playing(sceneToken,"old manual release leaves same-pad scene playing");
                finish(false);
                await Stopped("scene cancellation releases scene playback");
                finish=app.PressScene(scene.Id);
                await Playing(app.HoldPressNumber,"held scene before manual press");
                inputs.Midi(on);midi=app.HoldPressNumber;
                finish(false);
                await Playing(midi,"old scene cancellation leaves newer manual hold playing");
                inputs.Midi(off);
                await Stopped("MIDI releases after scene cancellation");
            }
        }
        static async Task Pending(){
            var live=app.PressPad(pad);
            await Playing(app.HoldPressNumber,"audible loop before delayed replacement");
            int played=pad.Uses;
            app.SaveTalkDelay(1500);
            var pending=app.PressPad(pad);
            live();
            await Wait(()=>!app.IsPlaying(pad)&&app.State.Playing==0,"first up stops audible loop before replacement starts");
            Check(pending!=null&&app.PendingHoldDelays==1,"first up leaves replacement waiting");
            pending();
            await Stopped("second up cancels delayed replacement");
            Check(pad.Uses==played,"no replacement counted");
            app.SaveTalkDelay(0);
            live=app.PressPad(pad);
            var liveToken=app.HoldPressNumber;
            await Playing(liveToken,"live hold before unavailable loader");
            played=pad.Uses;
            var resume=await app.BlockHoldLoad(pad);
            try{
                pending=app.PressPad(pad);
                Check(pending!=null&&app.PendingHoldStarts==1,"second hold queued behind loader");
                pending();
                await Playing(liveToken,"cancelling new cold press preserves older live hold");
                live();
                await Stopped("older owner can still release after cold cancellation");
            }finally{resume();}
            await Wait(()=>app.PendingHoldStarts==0,"released cold launch drains");
            Check(pad.Uses==played,"cancelled cold launch neither played nor counted");
            app.SaveTalkDelay(275);
            int before=pad.Uses;
            var first=app.PressPad(pad);
            var later=app.PressPad(pad);
            int token=app.HoldPressNumber;
            first();first();
            Check(later!=null&&app.PendingHoldDelays==1,"old release leaves replacement countdown");
            await Playing(token,"newest delayed press reaches mixer");
            Check(pad.Uses==before+1,"superseded countdown did not play");
            later();later();
            await Stopped("duplicate release harmless");
            app.SaveTalkDelay(1500);
            before=pad.Uses;
            // Hold the loader so the test cannot pass just because the audio
            // happened to finish before key up. No artificial clock advances.
            var unblock=await app.BlockHoldLoad(pad);
            try{
                for(int i=0;i<1000;i++){
                    first=app.PressPad(pad);later=app.PressPad(pad);
                    first();
                    if(later==null||app.PendingHoldDelays!=1)throw new Exception("Stale up took cycle "+i);
                    later();
                    if(app.PendingHoldDelays!=0)throw new Exception("Unreleased delay at cycle "+i);
                    if(i%50==49)await Task.Delay(1);
                }
            }finally{unblock();}
            await Task.Delay(100);
            Check(pad.Uses==before&&app.State.Playing==0,"1000 blocked-load retriggers, no orphaned delay or playback");
            app.SaveTalkDelay(0);
            var gesture=new Gesture{Key="Ctrl+F7",Target="Play pad",Id=pad.Id,Mode="While held"};
            var up=app.RunGesture(gesture);
            await Playing(app.HoldPressNumber,"paired gesture plays a clone");
            var direct=app.PressPad(pad);
            token=app.HoldPressNumber;
            up();
            await Playing(token,"stale gesture up leaves direct press playing");
            direct();
            await Stopped("manual up after gesture");

            int remote;
            Check(app.RemoteDown(pad,out remote)&&remote!=0,"remote command owns a live hold");
            await Playing(remote,"remote marker reaches mixer");
            app.SaveTalkDelay(1500);
            direct=app.PressPad(pad);
            app.RemoteRelease(pad,remote);
            await Wait(()=>!app.IsPlaying(pad)&&app.State.Playing==0,"remote release retires earlier audible loop");
            Check(app.PendingHoldDelays==1,"remote release leaves manual countdown intact");
            direct();
            await Stopped("direct up cancels countdown after remote release");
            app.SaveTalkDelay(0);
        }
        static async Task Interrupt(){
            pad.SceneVoice=1;
            var old=app.PressPad(pad);int token=app.HoldPressNumber;
            await Playing(token,"linked voice with held pad",1);
            app.Voice(0);
            await Playing(token,"Clean removes voice and preserves pad ownership");
            old();
            await Stopped("release after Clean");
            pad.SceneVoice=-1;
            old=app.PressPad(pad);
            await Playing(app.HoldPressNumber,"hold before Stop");
            app.Stop();
            var next=app.PressPad(pad);token=app.HoldPressNumber;
            old();
            await Playing(token,"Stop and immediate re-press reject previous key up");
            app.Mute(true);
            await Wait(()=>app.State.Muted&&!app.State.Armed,"mute latch");
            await Stopped("mute clears live hold");
            Check(app.PressPad(pad)==null,"muted press rejected");
            app.Mute(false);await Wait(()=>!app.State.Muted&&!app.State.Armed,"unmute remains disarmed");
            await Arm();
            old=app.PressPad(pad);token=app.HoldPressNumber;
            next();
            await Playing(token,"old release after unmute and rearm ignored");
            app.Disconnect();
            await Wait(()=>!app.State.Attached,"route disconnected");
            Check(await app.ConnectAsync(),"reconnect simulation");
            await Arm();
            next=app.PressPad(pad);token=app.HoldPressNumber;
            old();
            await Playing(token,"release from prior connection ignored");
            next();
            await Stopped("current release works after reconnect");
            pad.Mode="Restart";
            Check(app.PressPad(pad)==null,"ordinary press returns no release handle");
            await Playing(app.HoldPressNumber,"ordinary press plays");
            app.Stop();await Stopped("ordinary stop");
        }
        static async Task Run(){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            app=new Controller();app.Initialize(root,true);app.Start();
            await Wait(()=>app.Fake&&app.State.Phase=="ready"&&app.State.Simulated,"isolated host ready");
            Check(await app.ConnectAsync(),"connect simulation");
            app.ConfirmInputChannel(1,false,true);
            pad=await app.PrepareHoldPad();
            Check(app.PressPad(pad)==null,"disarmed press owns no release");
            await Arm();
            await Devices();
            await Pending();
            await Interrupt();
            app.Shutdown();
            app=new Controller();app.Initialize(root,true);
            Check(!app.State.Armed&&app.State.Playing==0&&app.PendingHoldDelays==0&&!app.IsPlaying(pad),"restart has no pending or active pad");
        }
    }
}
