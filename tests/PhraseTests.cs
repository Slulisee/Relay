using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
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
        internal Task<string[]> PhraseProbe(params object[] command){return loader.Send(command);}
        internal string CurrentPhraseKey {get{return rehearsal?.Key;}}
        internal void FakePending(bool pending){capturePending=pending;}
        internal void ExpirePhrase(){rehearsal.Since-=91000;}
    }

    internal static class PhraseTests
    {
        static Controller c;
        static int result=1;
        internal static void Assert(bool ok,string check){
            if(!ok)throw new Exception("FAIL "+check+" / "+c.State.Phase+" / "+c.State.Note);
            Console.WriteLine("PASS "+check);
        }
        internal static async Task Wait(Func<bool> ready,string check,int limit=4700){
            var elapsed=Stopwatch.StartNew();
            while(!ready()&&elapsed.ElapsedMilliseconds<limit)await Task.Delay(20);
            Assert(ready(),check);
        }
        static async Task Refuse(string reason,params object[] command){
            try{await c.PhraseProbe(command);}
            catch(InvalidOperationException){Assert(true,reason);return;}
            throw new Exception("Accepted "+reason);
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
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            Directory.CreateDirectory(root);
            c=new Controller();c.Notify+=s=>Console.WriteLine("notice | "+s);c.Initialize(root,true);c.Start();
            await Wait(()=>c.State.Phase=="ready"&&c.Fake,"private synthetic host");
            using(var silence=new PhraseAudio(new float[PhraseAudio.Frames])){
                try{silence.Render(1,c.Settings,CancellationToken.None);throw new Exception("silence accepted");}
                catch(InvalidDataException){Assert(silence.Voice==0,"silent input blocked");}
                try{silence.Render(1,c.Settings,new CancellationToken(true));throw new Exception("canceled render accepted");}
                catch(OperationCanceledException){Assert(silence.Voice==0,"canceled render blocked");}
            }
            await Refuse("refuse offline capture","PHRASE","BEGIN",1);
            Assert(await c.ConnectAsync(),"disarmed attachment");
            c.ConfirmInputChannel(0,false,true);c.ApplySettings();
            Assert(c.PhraseRequirement()!="","unconfirmed channel blocked");
            await Refuse("reject channel zero","PHRASE","BEGIN",0);
            c.ConfirmInputChannel(1,false,true);c.ApplySettings();
            await Task.Delay(220);
            await Refuse("reject other channel","PHRASE","BEGIN",2);
            c.FakePending(true);
            Assert((await c.RecordPhrase(1))!=""&&!c.InPhrase,"pending capture interlock");
            c.FakePending(false);
            await c.PhraseProbe("CAPTURE","BEGIN");
            await Refuse("preserve ordinary capture","PHRASE","BEGIN",1);
            await c.PhraseProbe("CAPTURE","CANCEL");
            await c.PhraseProbe("REPLAY",5);
            await Refuse("preserve replay","PHRASE","BEGIN",1);
            await c.PhraseProbe("REPLAY",0);
            var early=c.RecordPhrase(1);c.DiscardPhrase();await early;
            Assert(!c.InPhrase&&!c.CheckingMix,"cancel pending start");
            var arm=c.ArmAsync(true);
            Assert(c.PhraseRequirement()!="","pending arm blocks new recording");
            await arm;await Wait(()=>c.State.Armed,"armed");
            await Refuse("refuse armed recording","PHRASE","BEGIN",1);
            await c.PhraseProbe("OPTIONS",1,1,1,1,1,0,0);
            await Wait(()=>c.State.A1>0,"live Listen reaches monitor");
            await c.PhraseProbe("ARM",0);
            await Wait(()=>!c.State.Armed&&c.State.A1==0,"monitor clears on disarm");
            // Do not refresh OPTIONS between the two transitions.
            await c.PhraseProbe("ARM",1);
            await Wait(()=>c.State.Armed,"raw engine rearm");
            await Task.Delay(250);
            Assert(c.State.A1==0,"old Listen cannot resume on rearm");
            await c.ArmAsync(false);await Wait(()=>!c.State.Armed,"disarmed");

            var filesBefore=Directory.GetFiles(root,"*",SearchOption.AllDirectories)
                .Where(x=>x.EndsWith(".f32")||x.EndsWith(".wav")).OrderBy(x=>x).ToArray();
            int pads=c.Pads.Count;
            var session=c.RecordPhrase(1);
            await Wait(()=>c.CurrentPhraseKey!=null,"explicit microphone tap");
            string key=c.CurrentPhraseKey;
            await Refuse("reject stale key","PHRASE","TAKE",new string('0',32));
            await Refuse("reject simultaneous capture","CAPTURE","BEGIN");
            await Refuse("reject automatic arm","ARM",1);
            await Refuse("no early playback","PHRASE","PLAY",key,123,144000);
            await Refuse("snapshot cannot be saved as a recording","CAPTURE","END",Path.Combine(root,"unexpected.wav"));
            await Refuse("snapshot cannot be saved as replay","SAVE",5,Path.Combine(root,"unexpected.wav"));
            Assert(!(await c.ArmAsync(true)),"controller arm interlock");
            await Wait(()=>c.PhraseReady||session.IsCompleted,"first conversion finished",8500);
            if(session.IsCompleted)throw new Exception("Recording failed: "+await session);
            Assert(!c.State.Preview&&c.State.A1==0&&!c.State.Armed&&c.State.Playing==0,"explicit playback only");
            await c.PlayPhrase(false);
            await Wait(()=>c.State.Preview&&c.State.A1>.0005,"Clean on monitor");
            Assert(!c.State.Armed&&c.State.Playing==0&&Math.Abs(c.State.B1-c.State.Left)<.00001,"raw B1 unmodified in simulator");
            await c.StopPhrase();await Wait(()=>!c.PhrasePlaying&&!c.State.Preview,"stop private playback");
            c.ChangePhraseVoice(21);
            await Wait(()=>c.PhraseReady,"same phrase through offline CPU timbre");
            await c.PlayPhrase(true);
            await Wait(()=>c.State.Preview&&c.State.A1>.0005,"voice on monitor");
            Assert(!c.State.Armed&&c.State.Playing==0&&c.State.Voice==0,"no live selection");
            await Refuse("disallow forced rearm during preview","ARM",1);
            await Refuse("no live cache key","PLAY",int.MaxValue,91,0,0,1,0,0,0,0,0,0,1);
            c.Mute(true);await session;
            await Wait(()=>c.State.Muted&&!c.State.Preview&&!c.InPhrase,"mute discards playing phrase");
            await Refuse("reject old session","PHRASE","CHECK",key);
            await Refuse("reject muted capture","PHRASE","BEGIN",1);
            try{using(var map=MemoryMappedFile.OpenExisting(@"Local\RelayPhrase-"+key))throw new Exception("retained mapping");}
            catch(FileNotFoundException){Assert(true,"mapped audio closed after mute");}
            c.Mute(false);await Wait(()=>!c.State.Muted&&!c.State.Armed,"explicit unmute stays disarmed");
            var failed=c.RecordPhrase(2);
            await Wait(()=>c.PhraseReady,"fresh recording after mute",8500);
            string badKey=c.CurrentPhraseKey;
            await Refuse("reject invalid playback length","PHRASE","PLAY",badKey,48,999999999);
            await failed;
            Assert(!c.InPhrase&&!c.State.Preview,"invalid payload releases take");
            var altered=c.RecordPhrase(1);await Wait(()=>c.CurrentPhraseKey!=null,"begin before channel change");
            c.ConfirmInputChannel(2,false,true);c.ApplySettings();await altered;
            Assert(!c.InPhrase,"channel change cancels");
            c.ConfirmInputChannel(1,false,true);c.ApplySettings();await Task.Delay(160);
            var dropped=c.RecordPhrase(1);await Wait(()=>c.CurrentPhraseKey!=null,"begin before disconnect");
            c.Disconnect();await dropped;await Wait(()=>!c.State.Attached&&!c.InPhrase,"disconnect wipes temporary session");
            Assert(await c.ConnectAsync(),"reconnect after interrupted take");
            await Task.Delay(225);
            var locked=c.RecordPhrase(1);await Wait(()=>c.CurrentPhraseKey!=null,"begin before workstation lock");
            await c.PhraseProbe("LOCK");await c.PhraseProbe("UNLOCK");await locked;
            Assert(!c.InPhrase,"session lock discards phrase");
            var expired=c.RecordPhrase(1);await Wait(()=>c.CurrentPhraseKey!=null,"begin before timer expires");
            c.ExpirePhrase();await expired;Assert(!c.InPhrase,"expiry clears the interlock");
            await new MainWindow(c).PhraseUi();
            Assert(c.Pads.Count==pads&&!c.State.Recording&&c.Settings.Replay==0&&!c.CheckingMix,"no persistent draft or capture");
            Assert(Directory.GetFiles(root,"*",SearchOption.AllDirectories).Where(x=>x.EndsWith(".f32")||x.EndsWith(".wav"))
                .OrderBy(x=>x).SequenceEqual(filesBefore),"no phrase audio files");
        }
    }
    public sealed partial class MainWindow
    {
        static IEnumerable<Button> PhraseButtons(DependencyObject root){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is Button)yield return (Button)child;
                foreach(var b in PhraseButtons(child))yield return b;
            }
        }
        internal async Task PhraseUi(){
            Width=1080;Height=740;Layout();RefreshBoard(true);
            Action frame=()=>{
                chrome.Measure(new Size(1080,740));chrome.Arrange(new Rect(0,0,1080,740));chrome.UpdateLayout();
                Layout();UpdateStatus(false);panelTick?.Invoke();
            };
            Func<string,Button> button=k=>PhraseButtons(openPanel).FirstOrDefault(b=>AutomationProperties.GetName(b)==Loc.Text(k));
            Action<string> press=k=>{
                var b=button(k);if(b==null||!b.IsEnabled)throw new Exception("Missing "+k);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));frame();
            };
            foreach(var language in new[]{"de","fr","es","en"}){
                Loc.Select(this,language);OpenStudio();frame();press("Try my voice");
                PhraseTests.Assert(!listen.IsEnabled&&!S.Listen&&button("Record 3 seconds")?.IsEnabled==true&&
                    !app.InPhrase,"disarmed and idle in "+language);
                ClosePanel();
            }
            OpenPhrase();frame();press("Record 3 seconds");
            await PhraseTests.Wait(()=>app.InPhrase&&app.PhraseCapturing&&!arm.IsEnabled,"UI starts only on click and locks arming");
            ClosePanel();
            await PhraseTests.Wait(()=>!app.InPhrase,"UI close cancels");
            await app.ArmAsync(true);await PhraseTests.Wait(()=>Live.Armed,"UI rearm after close");frame();
            PhraseTests.Assert(listen.IsEnabled,"Listen available live");
            S.Listen=true;app.ApplySettings();
            await app.ArmAsync(false);await PhraseTests.Wait(()=>!Live.Armed,"UI disarm");frame();
            PhraseTests.Assert(!listen.IsEnabled&&!S.Listen,"disarm removes latent Listen");
        }
    }
}
