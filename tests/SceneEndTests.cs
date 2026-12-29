using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {
        internal Task SceneWarm(Pad p){return Load(p,p.Id);}
        internal async Task BlockEndingLoad(Pad p){await loading.WaitAsync();loaded.Remove(p.Id);}
        internal void UnblockEndingLoad(){loading.Release();}
        internal int EndingsWaiting {get{return pendingEndings.Count;}}
        internal void FakeFocusLoss(){sequence.Focus=new IntPtr(2);}
        internal void FakeLateScene(){sequence.Start-=sequence.Plan.Duration+10;}
        internal int CurrentSceneVoice {get{return CurrentVoice();}}
        internal Pad EndingMarker(){
            // Dedicated procedural signal in the test database only.
            var cue=media.Generate(8,Boards[0],621);
            cue.Mode="Hold loop";cue.SceneVoice=6;cue.OtherPads=2;cue.Group="Layer";cue.DuckUnderSpeech=false;
            Append(new List<Pad>{cue},cue.Board);
            return cue;
        }
    }

    internal static class SceneEndTests
    {
        static Controller c;
        static int result=1;
        internal static void Check(bool success,string label){
            if(!success)throw new InvalidOperationException("FAIL "+label+" / "+c.State.Phase+" / "+c.State.Note);
            Console.WriteLine("PASS "+label);
        }
        internal static async Task Wait(Func<bool> ready,string label,int ms=4000){
            var watch=Stopwatch.StartNew();
            while(!ready()&&watch.ElapsedMilliseconds<ms)await Task.Delay(15);
            Check(ready(),label);
        }
        [STAThread] static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run();result=0;}catch(Exception e){Console.Error.WriteLine(e);}
                finally{c?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static async Task Run(){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            c=new Controller();c.Initialize(root,true);
            c.Notify+=msg=>Console.WriteLine("notice | "+msg);
            var marker=c.EndingMarker();
            var bed=c.Pads[7];bed.Mode="Loop";bed.Group=marker.Group;
            var plan=new Scene{Name="Test release",Hold=true,Duration=120000,ReleasePadId=marker.Id};
            plan.Cues.Add(new SceneCue{At=119000,Kind="Restore"});
            var invalid=plan.Copy();invalid.Hold=false;
            Check(c.SceneIssue(invalid)!=null,"reject release on ordinary scene");
            invalid=plan.Copy();invalid.ReleasePadId=Int32.MaxValue;
            Check(c.SceneIssue(invalid)!=null,"reject missing sound");
            invalid=plan.Copy();
            while(invalid.Cues.Count<64)invalid.Cues.Add(new SceneCue{Kind="Restore"});
            Check(c.SceneIssue(invalid)!=null,"ending counts within the 64-cue cap");
            invalid.Cues.RemoveAt(63);
            Check(c.SceneIssue(invalid)==null,"63 ordinary cues and one ending");
            Check(c.SaveScene(plan),"save release ID");
            c.Start();await Wait(()=>c.Fake&&c.State.Phase=="ready"&&c.State.Simulated,"private fake engine");
            Check(await c.ConnectAsync(),"connect simulated route");
            Check(c.PressScene(plan.Id)==null&&!c.HasScene(plan.Id),"disarmed press creates no owner");
            c.ConfirmInputChannel(1,false,true);c.ApplySettings();
            Check(await c.ArmAsync(true),"enable synthetic output");await Wait(()=>c.State.Armed,"ready");
            await c.SceneWarm(marker);
            var keyboard=new HotkeyService.SceneKey(c,plan.Id);
            int before=marker.Uses;
            var elapsed=Stopwatch.StartNew();
            for(int i=0;i<1000;i++){
                var previous=c.PressScene(plan.Id);
                if(previous==null)throw new Exception("first press missing");
                previous(false);
                var active=c.PressScene(plan.Id);
                previous(true);
                if(active==null||!c.HasScene(plan.Id))throw new Exception("late up took a newer owner");
                active(false);
                if(c.RunningScene!=null||c.EndingsWaiting!=0||c.CurrentSceneVoice!=0)throw new Exception("stuck scene");
            }
            Check(marker.Uses==before,"1000 cancel / re-press / stale up cycles in "+elapsed.ElapsedMilliseconds+" ms");
            keyboard.Press();keyboard.Lost();keyboard.Up();
            keyboard.Press();c.FakeFocusLoss();keyboard.Up();
            keyboard.Press();c.FakeLateScene();keyboard.Up();
            keyboard.Press();c.CancelScene();keyboard.Up();
            keyboard.Press();c.Stop();keyboard.Up();
            using(var inputs=new ControlInputs(c)){
                c.Settings.ControlMap["MIDI 1 note 43"]="scene/"+plan.Id;
                c.Settings.ControlMap["Gamepad A"]="scene/"+plan.Id;
                inputs.Midi(0x7f2b90);inputs.Release("MIDI ");inputs.Midi(0x002b80);
                inputs.Event("Gamepad A",127,false);inputs.Release("Gamepad ");inputs.Event("Gamepad A",0,false);
                inputs.Midi(0x7f2b90);c.Settings.ControlMap.Remove("MIDI 1 note 43");inputs.Midi(0x002b80);
                await Task.Delay(175);
                Check(!c.HasScene(plan.Id)&&marker.Uses==before&&!c.IsPlaying(marker),"lost key, focus, timeout, Stop, disconnect and remap stay silent");

                await c.BlockEndingLoad(marker);
                try{
                    inputs.Event("Gamepad A",127,false);inputs.Event("Gamepad A",0,false);
                    Check(c.EndingsWaiting==1,"controller release begins a cold load");
                    inputs.Release("Gamepad ");
                    Check(c.EndingsWaiting==0,"controller loss during load cancels the unsent cue");
                    keyboard.Press();keyboard.Up();
                    Check(c.EndingsWaiting==1,"one cold ending waits");
                    keyboard.Press();keyboard.Lost();
                    Check(c.EndingsWaiting==0,"a replacement cancels an unstarted ending");
                    keyboard.Press();keyboard.Up();c.Stop();
                    Check(c.EndingsWaiting==0,"panic cancels a cold ending");
                }finally{c.UnblockEndingLoad();}
                await c.SceneWarm(marker);await Task.Delay(150);
                Check(!c.IsPlaying(marker)&&marker.Uses==before,"loading completion cannot resurrect a canceled ending");

                // Observe actual processed right-plane samples, not just UI or
                // PLAY acknowledgements. The fake right mic is below -86 dB.
                var capture=c.CheckMix(ReviewTap.Mix,2);
                await Wait(()=>c.CheckSeconds>.15,"mix recording before key-up");
                keyboard.Press();keyboard.Press();await Task.Delay(150);
                Check(c.HasScene(plan.Id)&&marker.Uses==before,"repeated keydown ignored");
                keyboard.Up();keyboard.Up();
                await Wait(()=>c.IsPlaying(marker)&&marker.Uses==before+1,"explicit key-up plays once");
                var take=await capture;
                try{
                    var samples=take.Mix.Samples;
                    double first=0,peak=0,last=0;
                    for(int i=1;i<samples.Length;i+=2){
                        double amp=Math.Abs(samples[i]);
                        if(i<19200)first=Math.Max(first,amp);
                        if(i>samples.Length-19200)last=Math.Max(last,amp);
                        peak=Math.Max(peak,amp);
                    }
                    Console.WriteLine("right channel before / peak / after "+first+" / "+peak+" / "+last);
                    Check(first<.002&&peak>.025&&last<.002,"real marker in simulated live mix, no early or looping tail");
                }finally{take.Clear();}
                Check(!c.IsPlaying(marker)&&c.State.Voice==0&&marker.Uses==before+1,"ending ignores linked voice and hold loop");

                var layer=new Scene{Name="Newer layer",Hold=true,Duration=20000};
                layer.Cues.Add(new SceneCue{Kind="Voice",Id=4});layer.Cues.Add(new SceneCue{Kind="Play",Id=bed.Id});
                Check(c.SaveScene(layer),"save second layer");
                keyboard.Press();var newest=c.PressScene(layer.Id);
                await Wait(()=>c.State.Voice==4&&c.IsPlaying(bed),"newest voice and bed active");
                keyboard.Up();
                await Wait(()=>marker.Uses==before+2&&!c.IsPlaying(marker),"older ending completes");
                Check(c.State.Voice==4&&c.IsPlaying(bed),"group and stop-others on ending do not steal the newer bed or voice");
                newest(true);await Wait(()=>!c.IsPlaying(bed)&&c.State.Voice==0,"surviving owner released");
                c.Settings.ControlMap["MIDI 1 note 43"]="scene/"+plan.Id;
                inputs.Midi(0x7f2b90);c.Voice(0);inputs.Midi(0x002b80);
                await Wait(()=>marker.Uses==before+3&&!c.IsPlaying(marker),"MIDI note off plays one ending after Clean");
                Check(c.State.Voice==0,"Clean still suppresses linked voice");
                inputs.Event("Gamepad A",127,false);inputs.Event("Gamepad A",0,false);
                await Wait(()=>marker.Uses==before+4&&!c.IsPlaying(marker),"gamepad release plays once");
                keyboard.Press();c.Mute(true);keyboard.Up();
                await Wait(()=>c.State.Muted&&!c.State.Armed,"mute closes the scene");
                Check(marker.Uses==before+4&&!c.IsPlaying(marker),"mute suppresses ending");
                c.Mute(false);await Wait(()=>!c.State.Muted,"unmute remains disarmed");
                Check(await c.ArmAsync(true),"rearm for route test");await Wait(()=>c.State.Armed,"rearmed");
                keyboard.Press();c.Disconnect();keyboard.Up();
                await Wait(()=>!c.State.Attached,"route lost");
                Check(marker.Uses==before+4&&!c.IsPlaying(marker),"route loss suppresses ending");
            }
            Check(await c.ConnectAsync(),"reattach disarmed for private preview");
            await new MainWindow(c).SceneEndingUi(plan);
            Check(marker.Uses==before+4&&!c.IsPlaying(marker)&&!c.State.Armed,"editor preview never starts a live cue");
            c.Shutdown();c=new Controller();c.Initialize(root,true);
            Check(c.Settings.Scenes.Single(s=>s.Id==plan.Id).ReleasePadId==marker.Id&&!c.State.Armed&&c.RunningScene==null,
                "restart retains release ID only");
        }
    }
    public sealed partial class MainWindow
    {
        static IEnumerable<Button> SceneButtons(DependencyObject root){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is Button)yield return (Button)child;
                foreach(var b in SceneButtons(child))yield return b;
            }
        }
        internal async Task SceneEndingUi(Scene saved){
            Width=980;Height=690;Layout();RefreshBoard(true);
            foreach(var language in new[]{"de","fr","es","en"}){
                Loc.Select(this,language);
                var draft=saved.Copy();OpenSequence(draft);
                chrome.Measure(new Size(980,690));chrome.Arrange(new Rect(0,0,980,690));chrome.UpdateLayout();Layout();
                var controls=SceneButtons(openPanel).ToArray();
                var clear=controls.First(b=>AutomationProperties.GetName(b)==Loc.Text("Clear release sound"));
                var hear=controls.First(b=>AutomationProperties.GetName(b)==Loc.Text("Preview release sound"));
                SceneEndTests.Check(clear.IsEnabled&&hear.IsEnabled&&clear.ActualWidth>0,"release controls in "+language);
                if(language=="en"){
                    hear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await SceneEndTests.Wait(()=>Live.Preview&&Live.A1>.0001&&!Live.Armed&&Live.Playing==0,
                        "preview reaches simulated A1 only");
                }
                clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(language=="en")await SceneEndTests.Wait(()=>!Live.Preview,"clear stops private preview");
                SceneEndTests.Check(!hear.IsEnabled&&!clear.IsEnabled&&draft.ReleasePadId==0&&saved.ReleasePadId>0,"clear draft only in "+language);
                ClosePanel();
            }
        }
    }
}
