using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Speech.Synthesis;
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
    // The WPF window stays offscreen. All synthesis goes to memory and the
    // only audio host is the controller's isolated --fake-test process.
    internal static class SceneSpeechTests
    {
        static int result=1;
        internal static void Check(bool success,string label){
            if(!success)throw new InvalidOperationException("FAIL "+label);
            Console.WriteLine("PASS "+label);
        }
        internal static async Task Wait(Func<bool> ready,string label,int ms=8000){
            var watch=Stopwatch.StartNew();
            while(!ready()&&watch.ElapsedMilliseconds<ms)await Task.Delay(14);
            Check(ready(),label);
        }
        [STAThread] static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
                Environment.SetEnvironmentVariable("RELAY_DATA",root);
                var app=new Controller();
                try{
                    app.Initialize(root,true);app.Settings.Language="en";
                    var speechId=await new MainWindow(app).TestSpokenScene();
                    if(speechId>0){
                        app.Shutdown();app=new Controller();app.Initialize(root,true);
                        var scene=app.Settings.Scenes.Single(s=>s.Name=="Match intro");
                        var cue=scene.Cues.Single();
                        var pad=app.Pads.Single(p=>p.Id==speechId);
                        Check(cue.Kind=="Play"&&cue.Id==speechId&&cue.At==120&&
                            pad.Tags=="speech"&&pad.Transcript=="Welcome, Nova! Your match starts in 10 seconds."&&
                            !pad.Missing&&File.Exists(pad.File)&&!app.State.Attached,"restart restored the exact Play cue and speech audio");
                        Check(app.Settings.SpeechTemplates.Count==0,"scene no longer depends on a template");
                        app.Start();await Wait(()=>app.Fake&&app.State.Phase=="ready"&&app.State.Simulated,"second private simulation");
                        Check(await app.ConnectAsync(),"restart connects disarmed");
                        app.LaunchScene(scene.Id,true);
                        await Wait(()=>app.State.Preview&&app.State.A1>.001&&!app.State.Armed&&app.State.Playing==0,
                            "saved cue plays privately without rendering again");
                        app.CancelScene();await Wait(()=>!app.State.Preview,"stop restored rehearsal");
                    }
                    result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{app.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<T> SpeechTree<T>(DependencyObject root) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is T)yield return (T)child;
                foreach(var c in SpeechTree<T>(child))yield return c;
            }
        }
        void SpeechFrame(){
            chrome.Measure(new Size(Width,Height));chrome.Arrange(new Rect(0,0,Width,Height));
            chrome.UpdateLayout();Layout();UpdateStatus(false);panelTick?.Invoke();chrome.UpdateLayout();
        }
        Button SpokenAction(string label,bool prefix=false){
            SpeechFrame();
            var buttons=SpeechTree<Button>(openPanel);
            string key=Loc.Text(label);
            var button=buttons.FirstOrDefault(b=>prefix?AutomationProperties.GetName(b).StartsWith(key,StringComparison.Ordinal):
                AutomationProperties.GetName(b)==key);
            if(button==null||!button.IsEnabled)throw new Exception("Unavailable action "+key);
            return button;
        }
        void SpokenPress(string label,bool prefix=false){
            SpokenAction(label,prefix).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            SpeechFrame();
        }
        TextBox SpeechField(string label){
            return SpeechTree<TextBox>(openPanel).Single(b=>AutomationProperties.GetName(b)==label||
                AutomationProperties.GetName(b)==Loc.Text(label));
        }
        bool SpeechStatus(string text)=>SpeechTree<TextBlock>(openPanel).Any(x=>x.Text==Loc.Text(text));
        void SpokenPicture(string language){
            dismiss.Stop();NoteStatus();SpeechFrame();
            var start=SpeechField("Cue start in milliseconds");
            panelScroll.ScrollToVerticalOffset(Math.Max(0,start.TranslatePoint(new Point(),(FrameworkElement)panelScroll.Content).Y-32));
            SpeechFrame();
            var image=new RenderTargetBitmap((int)Width,(int)Height,96,96,PixelFormats.Pbgra32);
            image.Render(chrome);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
            using(var f=File.Create(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"speech-"+language+".png")))png.Save(f);
        }
        internal async Task<int> TestSpokenScene(){
            Width=1140;Height=970;Live.Note="";Layout();RefreshBoard(true);
            Action<bool,string> check=SceneSpeechTests.Check;
            var count=app.Pads.Count;
            var templates=S.SpeechTemplates;
            check(app.Fake&&!Live.Attached&&templates.Count==0,"private empty library settings");
            foreach(string language in new[]{"de","fr","es","en"}){
                Loc.Select(this,language);
                var plan=new Scene{Name="Starter"};
                OpenSequence(plan);SpeechFrame();
                SpokenPress("Use speech template");
                check(SpeechStatus("Welcome, {name}!")&&SpeechField("name").MaxLength==240&&
                    (language=="en"||Loc.Text("Add spoken cue")!="Add spoken cue"),"localized Welcome fallback "+language);
                SpeechField("name").Text="Nova";
                SpokenPress("Preview");
                check(SpeechStatus("Connect a monitor to hear the private preview.")&&!Live.Preview,"disconnected preview blocked "+language);
                SpokenPress("Use a pad");SpokenPress("Add cue");
                check(plan.Cues.Single().Kind=="Play"&&plan.Cues[0].Id==hits[0].Id&&app.Pads.Count==count,
                    "switch back to existing pad "+language);
                ClosePanel();
            }
            templates["Welcome"]=new SpeechTemplate{Text="Hello {name} and {NAME}."};
            templates["A blank"]=new SpeechTemplate{Text="  "};
            var bad=new Scene{Name="Validation"};
            OpenSequence(bad);SpokenPress("Use speech template");
            check(SpeechStatus("Hello {name} and {NAME}.")&&SpeechTree<TextBox>(openPanel).Count(t=>AutomationProperties.GetName(t)=="name")==1,
                "saved Welcome wins over built-in name, duplicate variable names share one field");
            SpokenPress("Add spoken cue");
            check(SpeechStatus("Fill in name.")&&bad.Cues.Count==0&&app.Pads.Count==count,"missing value rejects commit");
            SpokenPress("Save scene");
            check(S.Scenes.Count==0,"save blocked with uncommitted speech");
            ClosePanel();
            templates.Clear();
            foreach(string script in new[]{"{pause:100}","{a}{b}{c}{d}{e}{f}{g}{h}{i}",new string('a',3001)}){
                templates["Bad"]=new SpeechTemplate{Text=script};
                OpenSequence(bad);SpokenPress("Use speech template");SpokenPress("Add spoken cue");
                check(SpeechStatus(script.StartsWith("{a}")?"Use at most eight different fields.":"Use 1 to 3,000 characters for speech.")&&
                    app.Pads.Count==count&&bad.Cues.Count==0,"reject invalid template of length "+script.Length);
                ClosePanel();
            }
            templates.Clear();
            app.Start();
            await SceneSpeechTests.Wait(()=>app.Fake&&Live.Phase=="ready"&&Live.Simulated,"private simulated host");
            check(await app.ConnectAsync(),"connected without live sends");
            var available=await Task.Run(()=>{
                // A Windows runner can have System.Speech without SAPI or a
                // usable desktop voice. Only skip failures of this OS probe.
                try{
                    using(var speaker=new SpeechSynthesizer())return speaker.GetInstalledVoices().Any(v=>v.Enabled);
                }catch(Exception e)when(e is InvalidOperationException||e is PlatformNotSupportedException||
                    e is System.Runtime.InteropServices.COMException){
                    Console.WriteLine("Windows desktop voice discovery unavailable · "+e.Message);
                    return false;
                }
            });
            available|=app.SpeechVoices.Count!=0;
            if(available)await SceneSpeechTests.Wait(()=>app.SpeechVoices.Count!=0,"installed speech voice discovered");
            string text="Welcome, {name}! Your match starts in {seconds} seconds.";
            check(app.SaveSpeechTemplate("Z last",new SpeechTemplate{Text="Wrong template."})&&
                app.SaveSpeechTemplate("Match countdown",new SpeechTemplate{Text=text,Voice=available?app.SpeechVoices[0]:"",Rate=0}),
                "save both templates");
            Action fill=()=>{
                SpeechField("name").Text="Nova";
                SpeechField("seconds").Text="10";
            };
            foreach(var language in new[]{"de","fr","es","en"}){
                Loc.Select(this,language);
                OpenScenes();SpokenPress("New scene");
                SpeechField("Scene name").Text="Match intro";
                SpeechField("Cue start in milliseconds").Text="120";
                SpokenPress("Use speech template");
                check(SpeechStatus(text)&&SpeechStatus("★  Match countdown")&&SpokenAction("Add spoken cue")!=null,
                    "alphabetical saved template in fresh editor "+language);
                fill();SpokenPicture(language);
                if(language!="en")ClosePanel();
            }
            if(!available){
                Console.WriteLine("SKIP no enabled Windows desktop speech voice. Rendering, monitor test and restart require an installed voice.");
                ClosePanel();return 0;
            }
            SpeechField("Cue start in milliseconds").Text="6000";SpokenPress("Add spoken cue");
            check(notice.Text.Contains("start inside")&&app.Pads.Count==count,"invalid cue time blocks saving before rendering");
            SpeechField("Cue start in milliseconds").Text="120";
            SpokenPress("Preview");
            await SceneSpeechTests.Wait(()=>Live.Preview&&Live.A1>.001&&!Live.Armed&&Live.Playing==0,"speech on private monitor with live output off");
            check(app.Pads.Count==count&&S.Scenes.Count==0,"preview stored neither pad nor scene");
            SpokenPress("Stop");await SceneSpeechTests.Wait(()=>!Live.Preview,"preview stop");
            app.ConfirmInputChannel(1,false,true);app.ApplySettings();
            check(await app.ArmAsync(true),"enable only simulated live mix");
            await SceneSpeechTests.Wait(()=>Live.Armed,"armed simulated route");
            var capture=app.CheckMix(ReviewTap.Mix,3);
            await SceneSpeechTests.Wait(()=>app.CheckSeconds>.15,"start measurement of simulated B1");
            SpokenPress("Preview");
            await SceneSpeechTests.Wait(()=>Live.Preview&&Live.A1>.001&&Live.Playing==0&&app.CheckSeconds<2.8,
                "private speech overlaps armed capture");
            var take=await capture;
            try{
                float maximum=0;
                var samples=take.Mix.Samples;
                for(int i=1;i<samples.Length;i+=2)maximum=Math.Max(maximum,Math.Abs(samples[i]));
                Console.WriteLine("Simulated B1 right peak "+maximum.ToString("F7",System.Globalization.CultureInfo.InvariantCulture));
                check(samples.Length==3*48000*2&&maximum<.0002f&&app.Pads.Count==count,
                    "right plane contains only the simulated microphone floor during preview");
            }finally{take.Clear();}
            if(Live.Preview)SpokenPress("Stop");
            await SceneSpeechTests.Wait(()=>!Live.Preview,"armed preview finished");
            check(await app.ArmAsync(false),"disarm before saving");
            await SceneSpeechTests.Wait(()=>!Live.Armed,"disarmed");
            SpokenPress("Add spoken cue");
            await SceneSpeechTests.Wait(()=>app.Pads.Count==count+1,"exactly one speech pad added");
            var saved=app.Pads.Single(p=>p.Tags=="speech");
            check(saved.Transcript=="Welcome, Nova! Your match starts in 10 seconds."&&File.Exists(saved.File)&&
                saved.Duration>.2&&saved.Uses==0&&!Live.Preview&&Live.Playing==0,"filled text saved to audio without a live trigger");
            SpokenPress("Save scene");
            check(S.Scenes.Single().Cues.Single().Id==saved.Id,"fresh scene links new pad by ID");
            var duplicate=new Scene{Name="Match intro"};
            OpenSequence(duplicate);SpokenPress("Use speech template");fill();SpokenPress("Add spoken cue");
            await SceneSpeechTests.Wait(()=>duplicate.Cues.Count==1,"repeat line produced one new cue");
            var again=app.Pads.Single(p=>p.Id==duplicate.Cues[0].Id);
            check(again.Id!=saved.Id&&again.Name==saved.Name&&app.Pads.Count==count+2,"duplicate pad names retain distinct ownership");
            SpokenPress("Save scene");
            check(S.Scenes.Count==1&&S.Scenes[0].Cues[0].Id==saved.Id&&notice.Text.Contains("already has that name"),
                "duplicate scene name cannot overwrite saved line");
            ClosePanel();
            app.ProfileActive=true;
            try{
                var canceled=new Scene{Name="Cancel test"};
                OpenSequence(canceled);SpokenPress("Use speech template");fill();SpokenPress("Preview");
                check(app.Offline.Paused&&SpeechStatus("Rendering speech"),"park preview before synthesis");
                SpokenPress("Stop");
                await SceneSpeechTests.Wait(()=>SpeechStatus("Cancelled."),"cancel paused preview");
                SpokenPress("Add spoken cue");
                check(app.Offline.Paused&&SpeechStatus("Rendering speech")&&SpokenAction("Cancel speech").IsEnabled,
                    "paused speech save keeps cancellation available");
                SpokenPress("Cancel speech");
                await SceneSpeechTests.Wait(()=>SpeechStatus("Cancelled."),"cancel paused speech save");
                check(canceled.Cues.Count==0&&app.Pads.Count==count+2&&SpeechField("name").Text=="Nova",
                    "cancelled save keeps filled fields and creates no pad");
                SpokenPress("Add spoken cue");ClosePanel();
                check(canceled.Cues.Count==0,"closing editor while rendering discards the cue");
            }finally{app.ProfileActive=false;}
            await Task.Delay(250);
            check(!Live.Preview&&Live.Playing==0&&app.Pads.Count==count+2,"no late preview or pad after disposal");
            foreach(string name in S.SpeechTemplates.Keys.ToList())check(app.SaveSpeechTemplate(name,null),"delete template "+name);
            return saved.Id;
        }
    }
}
