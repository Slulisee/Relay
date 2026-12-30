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
    internal static class Integration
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
            var library=new Media(root);
            for(int i=0;i<Media.Names.Length;i++){
                var cue=library.Generate(i,"TEST",19);if(cue.PeakDb>=-5||cue.Loudness <= -65)throw new Exception("Invalid generated pad "+cue.Name);
            }
            Assert(true,"All procedural effects finite and audible");
            var p=c.Pads.First();
            c.Start();
            await Wait(()=>c.State.Phase=="ready","Independent fake server and named pipe");
            Assert(await c.ConnectAsync(),"Attach to synthetic 64-plane host");
            await Wait(()=>c.State.Attached&&c.State.Rate==48000&&c.State.Left>0,"Stereo input metering");
            c.Play(p);await Task.Delay(145);
            Assert(!c.State.Armed&&c.State.Playing==0,"Disarmed click blocked");
            c.Play(p,true);await Wait(()=>c.State.Preview&&c.State.A1>0,"Private headphone audition");
            c.Settings.Channel=1;c.ApplySettings();
            Assert(await c.ArmAsync(true),"Arm live output");
            await Wait(()=>c.State.Armed,"Live state");
            Assert(c.State.Playing==0,"No preview escalation");
            c.StopPreview();await Wait(()=>!c.State.Preview,"Stop private only");
            var loop=c.Pads.Last();c.Play(loop);
            await Wait(()=>c.State.Playing==1&&c.IsPlaying(loop),"Loop pad loaded and playing");
            c.Voice(1);await Wait(()=>c.State.Voice==1,"Voice switch under live pad");
            c.HoldVoice("a",3,true);c.HoldVoice("b",7,true);c.HoldVoice("a",3,false);
            await Wait(()=>c.State.Voice==7,"Nested voice holds");
            c.HoldVoice("b",7,false);await Wait(()=>c.State.Voice==1,"Release restores prior voice");
            c.Stop();await Wait(()=>c.State.Playing==0&&c.State.Voice==1,"Stop preserves voice");
            c.Voice(21);await Wait(()=>c.State.Voice==21&&c.State.Neural==1,"Local neural worker",10000);
            c.Voice(0);
            c.Play(loop);
            c.Mute(true);await Wait(()=>c.State.Muted&&!c.State.Armed&&c.State.B1==0,"App mute latches");
            c.Mute(false);await Wait(()=>!c.State.Muted&&!c.State.Armed&&!c.State.Playing.Equals(1),"Unmute stays disarmed");
            c.Settings.Replay=5;c.ApplySettings();await Task.Delay(600);
            c.SaveReplay(5);await Wait(()=>c.Pads.Count==9,"Replay to private clip");
            c.Capture();await Wait(()=>c.State.Recording,"Explicit mic record");
            await Task.Delay(450);c.Capture();
            await Wait(()=>c.Pads.Count==10&&!c.State.Recording,"Synthetic recording stored as pad");
            var edit=p.Clone();edit.End=.9;edit.Start=.1;edit.FadeInMs=50;edit.Pitch=-3;edit.Speed=1.5;edit.Reverse=true;edit.Group="FX";
            c.Save(edit);c.PreviewEdit(edit);
            await Wait(()=>c.State.Preview,"Audition time, pitch, reverse, trim and fades");
            var wave=Path.Combine(root,"Edited.wav");library.Export(edit,wave);
            var imported=library.Import(wave,c.Board);
            Assert(Math.Abs(imported.Duration-.8/1.5)<.004&&imported.PeakDb<0,"WAV encode and decode");
            var lng=new Pad{Duration=365,Start=1,End=361};
            string rawSilence=library.Temp(".f32");
            using(var f=File.Create(rawSilence))f.SetLength(365L*48000*8);
            lng.Hash=Media.Digest(rawSilence);
            string huge=library.Content(lng.Hash);
            File.Move(rawSilence,huge);
            try{
                library.Export(lng,wave);
                Assert(new FileInfo(wave).Length==44+360L*48000*4,"Streaming WAV export beyond render cache");
                lng.Start=359.5;lng.Reverse=true;
                Assert(library.Render(lng).Length==144000,"Trim near end of long media before processing");
            }finally{File.Delete(huge);File.Delete(wave);}
            c.Duplicate(edit);Assert(c.Pads.Count==11,"Duplicate");
            c.Undo();Assert(c.Pads.Count==10,"Undo");
            var pack=Path.Combine(root,"Board.relaypack");c.WritePack(pack,c.Board,c.Pads);
            var check=c.ReadPack(pack);
            Assert(check.Count==10&&check.All(x=>x.Source==""&&x.Key==""),"Portable board and privacy defaults");
            using(var zip=ZipFile.Open(pack,ZipArchiveMode.Update)){zip.CreateEntry("../escape");}
            bool rejected=false;try{c.ReadPack(pack);}catch(InvalidDataException){rejected=true;}
            Assert(rejected&&!File.Exists(Path.Combine(root,"escape")),"Reject path escape");
            c.SaveBoard("Second");c.Generate("Thunder");await Wait(()=>c.Search("").Count()==1,"Second board");
            Assert(c.Search("tag:effect <3s").Any(),"Search tags and duration");
            c.SetBoard("Favorites");c.RenameBoard("Second","Archive");
            c.Settings.Theme="Graphite";c.Settings.Language="de";c.Settings.QuietMotion=true;c.Settings.GpuDrawing=true;c.Settings.PadDesign="Waveforms";
            c.Disconnect();await Wait(()=>!c.State.Attached,"Clean shutdown of stream");
            await Task.Delay(200);
            c.Shutdown();c=new Controller();c.Initialize(root,true);
            Assert(c.Pads.Count==11&&c.Boards.Contains("Archive")&&c.Pads[0].Reverse,"SQLite persistence including edit");
            Assert(!c.State.Armed&&c.Settings.Voice==0&&!c.Settings.Listen&&c.Settings.Replay==0,"Reopen without sending, recording or listening");
            Assert(c.Settings.Theme=="Graphite"&&c.Settings.Language=="de"&&c.Settings.QuietMotion&&c.Settings.GpuDrawing&&c.Settings.PadDesign=="Waveforms","Persist appearance, language and accessibility");
            Console.WriteLine("PASS integration complete");
        }
    }
}
