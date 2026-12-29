using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using System.IO.Compression;

namespace Relay
{
    internal static class GestureTests
    {
        static Controller c;
        static int result=1;
        static void Assert(bool ok,string label){
            if(!ok)throw new Exception("FAIL "+label+" / "+c.State.Phase+" / "+c.State.Note);
            Console.WriteLine("PASS "+label);
        }
        static async Task Wait(Func<bool> ready,string label,int ms=4500){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<ms)await Task.Delay(20);
            Assert(ready(),label);
        }
        [STAThread] public static int Main(string[] args){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                try{await Run(args);result=0;}catch(Exception e){Console.Error.WriteLine(e);}
                finally{c?.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        static async Task Run(string[] args){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            c=new Controller();
            c.Notify+=s=>Console.WriteLine("notice | "+s);
            var startup=Stopwatch.StartNew();c.Initialize(root,true);
            Console.WriteLine("Fresh library milliseconds "+startup.ElapsedMilliseconds);
            Assert(c.Pads.Count==8&&c.Pads.All(x=>File.Exists(x.File)&&x.Peaks.Length==320),"Generated starter library");
            var p=c.Pads.First();
            var docs=Article.Read(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Handbook.md"));
            Assert(docs.Any(x=>x.Title=="Voicemeeter Potato"&&x.Rank(new[]{"B1","A1"})>0)&&
                   docs.Any(x=>x.Page=="Relay einrichten")&&docs.Any(x=>x.Page=="Primeros pasos con Relay")&&docs.Any(x=>x.Page=="Prendre en main Relay"),
                   "Offline search includes Potato routing and localized setup");
            int starts=0,stops=0;
            Func<Action> trigger=()=>{starts++;return ()=>stops++;};
            var latch=new GestureLatch("Double tap",320,trigger);
            latch.Press(0);latch.Press(50);latch.Up();latch.Press(321);latch.Up();
            Assert(starts==0,"repeat and expired double tap ignored");
            latch.Press(641);latch.Up();
            Assert(starts==1,"double tap at boundary");
            latch.Press(700);latch.Up();latch.Cancel();latch.Press(800);latch.Up();
            Assert(starts==1,"device loss drops double tap");
            latch=new GestureLatch("On release",320,trigger);
            latch.Press(1000);latch.Cancel();latch.Up();Assert(starts==1,"missed up never dispatches action");
            latch.Press(1100);latch.Up();latch.Up();Assert(starts==2,"exactly one real release");
            latch=new GestureLatch("While held",320,trigger);
            latch.Press(1200);latch.Press(1210);latch.Cancel();latch.Up();
            Assert(starts==3&&stops==1,"lost hold ends exactly once");
            latch=new GestureLatch("Toggle",320,trigger);
            latch.Press(1300);latch.Up();latch.Press(1400);latch.Up();
            Assert(starts==4&&stops==2,"toggle pairs without repeat");
            var log=new List<string>();
            Action<int,bool> mouse=(vk,down)=>log.Add(vk+(down?"D":"U"));
            HotkeyService.MouseFlags(0x003f,mouse);HotkeyService.MouseFlags(0xc0,mouse);HotkeyService.MouseFlags(0x300,mouse);
            Assert(String.Join("/",log)=="5D/5U/6D/6U","XButton1 and XButton2 ignore other mouse flags");
            Assert(MainWindow.ReservedChord("Ctrl+Shift+F12")&&!MainWindow.ReservedChord("Ctrl+Shift+F9"),"reserved F12");
            var bad=new Settings{Pins=new[]{0,5,5,999,-1,25},Gestures=new List<Gesture>{null,new Gesture()},DoubleTapMs=9999};
            bad.ValidateGestures();
            Assert(bad.Pins.SequenceEqual(new[]{5,25,1,7,4})&&bad.Gestures.Count==0&&bad.DoubleTapMs==700,"normalize settings");
            var preview=new Gesture{Target="Preview pad",Key="Mouse 4",Mode="While held",Id=p.Id};
            var pad=new Gesture{Target="Play pad",Key="Mouse 5",Mode="Toggle",Id=p.Id};
            var voice=new Gesture{Target="Switch voice",Key="Ctrl+F6",Mode="While held",Id=7};
            c.Settings.Gestures.AddRange(new[]{preview,pad,voice});
            c.Start();await Wait(()=>c.State.Phase=="ready","isolated host");
            Assert(await c.ConnectAsync(),"connect");await Wait(()=>c.State.Attached,"attached");
            Assert(c.RunGesture(pad)==null&&c.State.Playing==0,"no disarmed live dispatch");
            var stop=c.RunGesture(preview);await Wait(()=>c.State.Preview&&c.State.A1>0,"local gesture preview");
            stop();await Wait(()=>!c.State.Preview,"preview release");
            c.Settings.Channel=1;c.ApplySettings();
            Assert(await c.ArmAsync(true),"arm simulation");await Wait(()=>c.State.Armed,"armed");
            stop=c.RunGesture(pad);await Wait(()=>c.State.Playing==1,"pad start");
            stop();await Wait(()=>c.State.Playing==0,"pad release");
            c.Voice(3);await Wait(()=>c.State.Voice==3,"base voice");
            var end=c.RunGesture(voice);await Wait(()=>c.State.Voice==7,"hold voice");
            end();await Wait(()=>c.State.Voice==3,"release restores base voice");
            var loop=c.Pads.Last();
            var heldPad=new Gesture{Target="Play pad",Key="Ctrl+F5",Mode="Toggle",Id=loop.Id};
            var toggle=new GestureLatch("Toggle",320,()=>c.RunGesture(heldPad));
            var pending=new GestureLatch("On release",320,()=>c.RunGesture(new Gesture{Target="Switch voice",Mode="On release",Id=6,Key="Ctrl+F4"}));
            c.CancelGestures+=toggle.Cancel;c.CancelVoiceGestures+=pending.Cancel;
            toggle.Press(1);toggle.Up();pending.Press(2);
            await Wait(()=>c.IsPlaying(loop)&&c.State.Playing==1,"toggled loop active");
            var nested=c.RunGesture(voice);
            await Wait(()=>c.State.Voice==7,"held voice above toggled pad");
            c.Voice(0);pending.Up();nested();
            await Wait(()=>c.State.Voice==0&&c.IsPlaying(loop)&&c.State.Playing==1,"Clean silences pending and held voices only");
            toggle.Press(3);toggle.Up();
            await Wait(()=>c.State.Playing==0,"next toggle press still releases the original pad");
            c.CancelGestures-=toggle.Cancel;c.CancelVoiceGestures-=pending.Cancel;
            var key=new GestureLatch("On release",320,()=>c.RunGesture(voice));
            c.CancelGestures+=key.Cancel;key.Press(1);c.Mute(true);await Wait(()=>c.State.Muted,"mute");
            Assert(c.RunGesture(pad)==null&&c.RunGesture(voice)==null,"mute blocks voice and pad");
            c.Mute(false);await Wait(()=>!c.State.Muted,"unmute");
            Assert(await c.ArmAsync(true),"rearm");await Wait(()=>c.State.Armed,"rearmed");key.Up();
            await Task.Delay(150);Assert(c.State.Voice==0,"no stale release after rearm");
            c.Shutdown();c=new Controller();c.Initialize(root,true);
            Assert(c.Settings.Gestures.Count==3&&c.Settings.Gestures[2].Signature==voice.Signature,"gesture round trip");
        }
    }
}
