using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Relay
{
    public partial class Controller
    {
        internal void TestTag(string tag){if(!simulated||started)throw new Exception();testTag=tag;}
        internal Process TestEngine{get{return Process.GetProcessById(audio.Id);}}
        internal bool TestRetained{get{return retainedMute;}}
        internal Task<string[]> TestStatus(){return engine.Send("STATUS");}
        internal Task<string[]> TestInputKey(){return engine.Send("INPUTID");}
        internal bool TestInput(string key){return BindInput(new[]{"OK",key});}
        internal void TestQueueBurst(){
            foreach(var pipe in new[]{engine,loader,emergency})for(int i=0;i<256;i++)pipe.Send("STATUS");
        }
    }
    internal static class EngineLifetimeTests
    {
        static readonly string Folder=AppDomain.CurrentDomain.BaseDirectory;
        static string NewTag(){return Guid.NewGuid().ToString("N");}
        static string NewFolder(){return Path.Combine(Folder,"fixture-"+NewTag());}
        static void Check(bool value,string label){if(!value)throw new Exception(label);}
        static async Task Wait(Func<bool> done,string label){
            var timer=Stopwatch.StartNew();
            while(!done()&&timer.ElapsedMilliseconds<6500)await Task.Delay(20);
            Check(done(),label);
        }
        static Controller Open(string root,string fixedTag=null){
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            var app=new Controller();app.Initialize(root,true);
            if(fixedTag!=null)app.TestTag(fixedTag);
            app.Start();
            return app;
        }
        static async Task<Controller> Live(string root,string tag=null){
            var app=Open(root,tag);
            await Wait(()=>app.State.Phase=="ready","start simulation");
            Check(await app.ConnectAsync()&&await app.ArmAsync(true),"attach and arm");
            await Wait(()=>app.State.Armed,"arm reflected");
            app.Play(app.Pads.Last());
            await Wait(()=>app.State.Playing==1,"loop started");
            return app;
        }
        static async Task<Controller> Held(string root){
            var app=Open(root);
            await Wait(()=>app.TestRetained&&app.State.Muted,"recognize previous mute");
            Check(!app.State.Armed&&!app.State.Attached&&app.CheckMuteOnExit,"no blind readoption");
            return app;
        }
        static async Task Claim(Controller app,int pid){
            Check(!await app.ConnectAsync(),"Connect must never drop the previous mute");
            Check(await app.RecoverMutedAsync(),"in-place recovery");
            Check(!await app.RecoverMutedAsync(),"already adopted");
            using(var p=app.TestEngine)Check(pid==p.Id,"original process was replaced");
            var s=await app.TestStatus();
            Check(s[1]=="attached"&&s[5]=="0"&&s[6]=="1"&&s[11]=="0"&&s[12]=="0"&&s[13]=="0"&&
                s[16]==""&&s[23]=="0"&&app.State.Muted&&!app.Settings.Listen&&!app.TestRetained,"stale live state");
        }
        static async Task Crash(string root,string mode){
            Controller app;
            if(mode=="recover"){
                app=await Held(root);
                using(var p=app.TestEngine)await Claim(app,p.Id);
            }else{
                app=await Live(root);
                if(mode=="muted"){app.Mute(true);await Wait(()=>app.State.Muted,"mute latched");}
                if(mode=="dry"){await app.ArmAsync(false);await Wait(()=>!app.State.Armed,"disarm");}
            }
            using(var p=app.TestEngine)Console.WriteLine(p.Id);
            Console.Out.Flush();
            await Task.Run(()=>Console.ReadLine());
            app.TestQueueBurst();
            Environment.Exit(0);
        }
        static async Task<Process> EndOwner(string root,string mode){
            var info=new ProcessStartInfo(Path.Combine(Folder,"EngineLifetimeTests.exe"),
                mode+" \""+root+"\" run"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
            };
            using(var owner=Process.Start(info)){
                var line=owner.StandardOutput.ReadLineAsync();
                Check(await Task.WhenAny(line,Task.Delay(16000))==line&&await line!=null,"fixture owner startup");
                var child=Process.GetProcessById(Int32.Parse(await line));
                owner.StandardInput.WriteLine();owner.StandardInput.Flush();
                Check(owner.WaitForExit(4500)&&owner.ExitCode==0,"fixture owner exit");
                return child;
            }
        }
        static async Task OwnerLoss(string mode){
            string root=NewFolder();
            using(var child=await EndOwner(root,mode)){
                try{
                    if(mode=="dry"){
                        await Wait(()=>child.HasExited,"unarmed orphan must exit");
                        Console.WriteLine("PASS disarmed owner loss ends engine");
                        return;
                    }
                    var first=await Held(root);
                    try{
                        Check(!child.HasExited,"insert must survive owner loss");
                        var s=await first.TestStatus();
                        Check(s.Length>=32&&s[31]=="1"&&s[6]=="1"&&s[5]=="0"&&s[11]=="0"&&s[23]=="0","retained state");
                        Check(!await first.Send("MUTE",0)&&!await first.Send("ARM",1)&&!await first.Send("DETACH")&&
                            !await first.Send("RECOVER","WASAPI","m","a","b"),"reject old control or wrong mode");
                    }finally{first.Shutdown();}
                    Check(!child.HasExited,"unconfirmed close released prior mute");
                    using(var again=await EndOwner(root,"recover"))
                        Check(child.Id==again.Id&&!child.HasExited,"second crash retained same helper");
                    var reopened=await Held(root);
                    try{
                        await Claim(reopened,child.Id);
                        reopened.Mute(false);
                        await Wait(()=>!reopened.State.Muted,"explicit unmute");
                        Check(!reopened.State.Armed&&reopened.State.Playing==0,"unmute resumed playback");
                        Check(await reopened.ArmAsync(true),"new arm");
                        await Wait(()=>reopened.State.Armed,"new arm visible");
                    }finally{reopened.Shutdown();}
                    Check(child.WaitForExit(3000),"adopted engine shutdown");
                    Console.WriteLine("PASS "+mode+" loss twice, same process, no restored sounds, separate unmute and arm");
                }finally{
                    // Only the engine this fixture launched in its unique library.
                    if(!child.HasExited){child.Kill();child.WaitForExit(2500);}
                }
            }
        }
        static async Task Duplicate(){
            var tag=NewTag();
            var info=new ProcessStartInfo(Path.Combine(Folder,"RelayEngine.exe"),"--fake-test "+tag){
                UseShellExecute=false,CreateNoWindow=true
            };
            using(var standalone=Process.Start(info))
            using(var link=new Link("-test-"+tag,standalone)){
                try{
                    await link.Send("ATTACH");await link.Send("ARM",1);
                    using(var wrong=Process.GetCurrentProcess())
                    using(var unverified=new Link("-test-"+tag,wrong)){
                        bool refused=false;
                        try{await unverified.Send("MUTE",1);}catch(IOException){refused=true;}
                        Check(refused,"wrong pipe process accepted");
                    }
                    var duplicate=Open(NewFolder(),tag);
                    try{
                        await Wait(()=>duplicate.State.Phase=="offline"&&!String.IsNullOrEmpty(duplicate.State.Note)&&
                            (duplicate.State.Note.Contains("engine")||duplicate.State.Note.Contains("session")),"duplicate rejected");
                        await Task.Delay(350);
                        Check(!duplicate.State.Attached,"duplicate attached");
                        Check(!await duplicate.ConnectAsync(),"duplicate reconnect accepted");
                    }finally{duplicate.Shutdown();}
                    var status=await link.Send("STATUS");
                    Check(status[1]=="attached"&&status[5]=="1"&&status[6]=="0","unrelated helper received control");
                }finally{await link.Send("QUIT");}
                Check(standalone.WaitForExit(3500),"CLI shutdown");
            }
            Console.WriteLine("PASS manual synthetic CLI and unrelated server survive wrong-PID mute, duplicate startup, reconnect and close");
        }
        static async Task Inputs(){
            string root=NewFolder();
            var app=Open(root);
            try{
                await Wait(()=>app.State.Phase=="ready","initial microphone setup");
                var freshRevision=app.InputRevision;
                app.ConfirmInputChannel(2,true,true);
                Check(await app.ConnectAsync(),"initial attach");
                var s=app.Settings;
                string key=(await app.TestInputKey())[1];
                Check(key.Length==64&&s.InputBinding==key&&s.Channel==2&&s.Center&&app.InputRevision==freshRevision,
                      "fresh explicit channel or panel changed");
                Check((await app.TestStatus()).Length==31,"no input identity in status");
                s.SpeechLevel=new SpeechReference{Channel=2,Input=SpeechReference.InputOf(s),PeakDb=-18};
                var revision=app.InputRevision;
                Check(await app.ConnectAsync()&&app.InputRevision==revision&&s.Channel==2&&s.Center&&
                      s.SpeechLevel.Matches(s),"same input did not retain selection");
                Check(app.TestInput(new string('f',64))&&s.Channel==0&&!s.Center&&s.SpeechLevel==null&&
                      app.InputRevision!=revision,"changed input did not clear obsolete selection");
                s.Standalone=true;s.MicDevice="";
                app.ConfirmInputChannel(1,true,true);
                s.SpeechLevel=new SpeechReference{Channel=1,Input=SpeechReference.InputOf(s),PeakDb=-18};
                Check(app.TestInput(new string('d',64))&&s.Channel==0&&!s.Center&&s.SpeechLevel==null,
                      "new default input must invalidate the old channel");
                app.ConfirmInputChannel(2,true,true);
                s.SpeechLevel=new SpeechReference{Channel=2,Input=SpeechReference.InputOf(s),PeakDb=-19};
                app.ConfirmInputChannel(1,true,true);
                Check(s.SpeechLevel==null,"channel change did not invalidate speech level");
                s.MicDevice="none";app.ConfirmInputChannel(1,true,true);
                Check(!app.TestInput(new string('c',64))&&s.Channel==0&&!s.Center,"pads-only channel selection");
                bool malformed=false;
                try{app.TestInput("device-name");}catch(InvalidDataException){malformed=true;}catch(IOException){malformed=true;}
                Check(malformed,"accepted an unverified input identifier");
                // Simulate a saved selection from before input binding.
                s.Standalone=false;s.Channel=1;s.Center=true;s.InputBinding=null;
                s.SpeechLevel=new SpeechReference{Channel=1,Input="Voicemeeter",PeakDb=-18};
            }finally{app.Shutdown();}
            app=Open(root);
            try{
                await Wait(()=>app.State.Phase=="ready","open old settings");
                Check(await app.ConnectAsync()&&app.Settings.Channel==0&&!app.Settings.Center&&
                      app.Settings.SpeechLevel==null,"legacy selection was used automatically");
            }finally{app.Shutdown();}
            Console.WriteLine("PASS input binding, new explicit choice, same input, changed Windows default, malformed and legacy records");
        }
        static async Task Run(){
            await Inputs();
            var root=NewFolder();
            var active=await Live(root);
            using(var process=active.TestEngine){
                active.Shutdown();Check(process.WaitForExit(3000),"normal desktop shutdown");
            }
            var reopened=Open(root);
            try{
                await Wait(()=>reopened.State.Phase=="ready","reopen");
                Check(!reopened.State.Armed&&!reopened.State.Attached&&reopened.State.Playing==0,"ordinary reopen disarmed");
            }finally{reopened.Shutdown();}
            Console.WriteLine("PASS normal active shutdown and immediate disarmed reopen");
            await Duplicate();await OwnerLoss("dry");await OwnerLoss("live");await OwnerLoss("muted");
            Console.WriteLine("PASS both owner-loss paths require fresh action and restore no live content");
        }
        [STAThread] public static int Main(string[] args){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            int result=1;
            dispatcher.BeginInvoke(new Action(async()=>{
                try{
                    if(args.Length==3)await Crash(args[1],args[0]);else await Run();
                    result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
    }
}
