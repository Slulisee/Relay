// Drives the actual panel and the synthetic SID-test pipe only. No window is shown.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Relay
{
    internal static class PriorityTests
    {
        static Controller app;
        static int result=1;
        static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label+" / "+app.State.Phase+" / "+app.State.Note+" / "+app.State.Activity+
                " · B1 "+app.State.B1+" · A1 "+app.State.A1+" · "+String.Join(",",app.TransportRows().Select(r=>r.Token+"@"+r.Position+"/"+r.Frames+"("+r.Flags+")")));
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label){
            for(int i=0;i<200&&!ready();i++)await Task.Delay(20);
            Check(ready(),label);
        }
        [STAThread] public static int Main(){
            var hidden=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{
                    app=new Controller();app.Initialize(root,true);app.Settings.Language="en";
                    await Run(root);result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{
                    app?.Shutdown();
                    dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                }
            }));
            Dispatcher.Run();
            return result;
        }
        static async Task Run(string root){
            var legacy=Wire.Read<Pad>("{\"Name\":\"existing\",\"Duration\":1}");
            Controller.Sanitize(legacy);
            Check(legacy.Priority==1&&!legacy.ProtectPlayback,"old pads keep normal priority and default replacement policy");
            legacy.Priority=7;
            Controller.Sanitize(legacy);
            Check(legacy.Priority==1,"invalid priority falls back to normal");
            var media=new Media(root);
            var pcm=new float[24000];
            for(int i=0;i<pcm.Length;i++)pcm[i]=.0035f;
            var sample=media.Store(pcm,"Test pad",app.Boards[0],"");
            while(app.Pads.Count<17)app.Duplicate(app.Pads[0]);
            for(int i=0;i<17;i++){
                var pad=sample.Clone();pad.Id=app.Pads[i].Id;
                pad.Priority=i==16?2:0;pad.ProtectPlayback=i<16;
                pad.Name="Sample "+(i+1);pad.Mode="Loop";pad.MonitorSend=0;pad.Normalize=false;
                app.Save(pad);
            }
            var saved=Wire.Read<Pad>(Wire.Json(app.Pads[0]));
            Check(saved.Priority==0&&saved.ProtectPlayback,"protected low-priority pad serializes");
            var window=new MainWindow(app);
            window.PriorityFixture(app.Pads[0]);
            Check(app.Pads[0].ProtectPlayback,"canceling the editor keeps the saved protection");
            string message="";
            app.Notify+=s=>{if(s.StartsWith("Playback full."))message=s;};
            app.Settings.Channel=1;app.Settings.Monitor=true;
            app.Start();
            await Wait(()=>app.State.Phase=="ready"&&app.State.Simulated,"dedicated synthetic host");
            Check(await app.ConnectAsync()&&await app.ArmAsync(true),"connected and armed fake host");
            await Wait(()=>app.State.Armed,"synthetic signal");
            for(int i=0;i<16;i++){
                var pad=app.Pads[i];app.Play(pad);
                await Wait(()=>app.TransportRows().Any(r=>r.Pad.Id==pad.Id),"protected slot "+(i+1));
            }
            var extra=app.Pads[16];
            extra.SceneVoice=3;
            int before=extra.Uses;
            bool changedVoice=false;
            app.Meters+=()=>changedVoice|=app.State.Voice!=0;
            app.Play(extra);
            await Wait(()=>message.Length>0&&!app.IsPlaying(extra),"17th sound blocked with visible message");
            await Task.Delay(420);
            Check(!changedVoice&&extra.Uses==before,"refused cue never changes linked voice or play count");
            Check(app.State.Playing==16,"no protected slot stolen by higher priority");
            app.Play(extra,true);
            await Wait(()=>app.State.Playing==16&&app.State.Preview&&app.State.A1>.0001,"independent preview stays available at capacity");
            app.StopPreview();
            app.StopPad(app.Pads[0]);
            await Wait(()=>!app.State.Preview&&app.State.Playing==15,"explicit stop still releases protected sounds");
            app.Play(extra);
            await Wait(()=>app.State.Playing==16&&app.State.Voice==3&&extra.Uses==before+1&&app.TransportRows().Any(r=>r.Pad.Id==extra.Id),"free slot reused by high priority sound and linked voice");
            message="";
            app.Play(app.Pads[0]);
            await Wait(()=>message.Length>0&&!app.IsPlaying(app.Pads[0]),"low priority cannot steal the only unprotected high priority sound");
            var accepted=app.Pads[0].Clone();
            accepted.Priority=2;accepted.SceneVoice=1;
            int prior=accepted.Uses;
            app.Play(accepted);
            await Wait(()=>app.State.Playing==16&&!app.IsPlaying(extra)&&app.State.Voice==1&&accepted.Uses==prior+1&&
                app.TransportRows().Any(r=>r.Pad.Id==accepted.Id),"eligible high-priority replacement commits its voice and usage exactly once");
            app.Stop();
            await Wait(()=>app.State.Playing==0&&!app.State.Preview,"emergency stop still takes precedence");
            Check(await app.ArmAsync(false),"disarm synthetic route");
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<T> PriorityNodes<T>(DependencyObject root) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is T)yield return (T)child;
                foreach(var sub in PriorityNodes<T>(child))yield return sub;
            }
        }
        internal void PriorityFixture(Pad pad){
            Width=1150;Height=830;
            Action layout=()=>{
                for(int i=0;i<3;i++){
                    chrome.Measure(new Size(1150,830));
                    chrome.Arrange(new Rect(0,0,1150,830));chrome.UpdateLayout();Layout();
                }
            };
            layout();RefreshBoard(true);OpenPad(pad);layout();
            var controls=PriorityNodes<Button>(openPanel).ToArray();
            if(!controls.Any(x=>AutomationProperties.GetName(x)=="Playback priority · Low"))
                throw new Exception("Priority selector did not reflect the saved value.");
            var protect=controls.Single(x=>AutomationProperties.GetName(x)=="Protect · On");
            protect.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(AutomationProperties.GetName(protect)!="Protect · Off")throw new Exception("Protect switch failed.");
            ClosePanel();
            foreach(string language in new[]{"de","fr","es"}){
                Loc.Init(this,language);
                if(Loc.Text("Playback priority")=="Playback priority")throw new Exception("Missing translation "+language);
            }
            Loc.Init(this,"en");
        }
    }
}
