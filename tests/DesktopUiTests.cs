using System;
using System.IO;
using System.Text;
using System.ComponentModel;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Relay
{
    // An isolated library and offscreen WPF visual tree. The audio service is never
    // started and no global shortcut, MIDI or gamepad device is registered.
    internal static class UiProof
    {
        [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,uint flags,uint access,IntPtr security);
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool CloseDesktop(IntPtr hDesktop);
        [DllImport("user32.dll",SetLastError=true)]
        static extern IntPtr GetThreadDesktop(uint thread);
        [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool GetUserObjectInformation(IntPtr handle,int index,StringBuilder buffer,int bytes,out int used);
        [DllImport("kernel32.dll")]
        static extern uint GetCurrentThreadId();
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Startup {
            public int Size;
            public string Reserved,Desktop,Title;
            public int X,Y,Width,Height,CharsX,CharsY,Fill,Flags;
            public short Show,Unused;
            public IntPtr Buffer,Input,Output,Error;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Child { public IntPtr Process,Thread;public int Id,Tid; }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool CreateProcess(string app,StringBuilder cmd,IntPtr process,IntPtr thread,bool inherit,int flags,IntPtr environment,string dir,ref Startup si,out Child child);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle,uint milliseconds);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr process,out int exit);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [STAThread] public static int Main(string[] args){
            var Stage=Path.GetFullPath(args[0]);
            var DesktopName="Relay_Offscreen_"+Guid.NewGuid().ToString("N");
            int result;

            if(args.Length==2&&System.Text.RegularExpressions.Regex.IsMatch(args[1],"^Relay_Offscreen_[0-9a-f]{32}$")){
                var actual=new StringBuilder(160);int used;
                if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,actual,actual.Capacity*2,out used)||actual.ToString()!=args[1])return 1;
                var output=Path.Combine(Stage,args[1]+".log");
                using(var report=new StreamWriter(output,false,new UTF8Encoding(false)){AutoFlush=true}){
                    Console.SetOut(report);Console.SetError(report);
                    result=Run(args);
                }
                return result;
            }
            // Never bind a thread that has created windows on another desktop.
            // Start the whole test worker on a private noninteractive desktop.
            var desktop=CreateDesktop(DesktopName,IntPtr.Zero,IntPtr.Zero,0,0x87,IntPtr.Zero);
            if(desktop==IntPtr.Zero){Console.Error.WriteLine(new Win32Exception(Marshal.GetLastWin32Error()));return 1;}
            Child child=new Child();
            try{
                var startup=new Startup{Size=Marshal.SizeOf(typeof(Startup)),Desktop=DesktopName};
                string exe=typeof(UiProof).Assembly.Location;
                if(!CreateProcess(exe,new StringBuilder("\""+exe+"\" \""+Stage+"\" "+DesktopName),IntPtr.Zero,IntPtr.Zero,false,0x08000000,IntPtr.Zero,Stage,ref startup,out child))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                if(WaitForSingleObject(child.Process,90000)!=0)throw new TimeoutException("Private UI timed out.");
                if(!GetExitCodeProcess(child.Process,out result))throw new Win32Exception(Marshal.GetLastWin32Error());
                Console.Write(File.ReadAllText(Path.Combine(Stage,DesktopName+".log")));
                return result;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
            finally{
                if(child.Thread!=IntPtr.Zero)CloseHandle(child.Thread);
                if(child.Process!=IntPtr.Zero)CloseHandle(child.Process);
                CloseDesktop(desktop);
            }
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int Run(string[] args)
        {
            try
            {
                string output=Path.GetFullPath(args[0]);
                var runtime=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                foreach(int count in new[]{499,500})CheckDesktopOpen(output,count);
                var controller=new Controller();
                controller.Initialize(Path.Combine(output,"fixtures-"+Guid.NewGuid().ToString("N")),true);
                controller.Settings.Language="en";
                try{new MainWindow(controller).RunUiTests(output);}
                finally{controller.Shutdown();}
                return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
        static void CheckDesktopOpen(string output,int count)
        {
            string root=Directory.CreateDirectory(Path.Combine(output,"open-"+Guid.NewGuid().ToString("N"))).FullName;
            string path=Path.Combine(root,"Relay.db");
            var prefs=new Settings{Language="de",RememberBoard=true,SelectedBoard="Zwei",Voice=3,Listen=true,
                ReadyPads=new List<int>{count,1,count,1000}};
            using(var db=new Storage(path)){
                db.Load();db.EnablePadView();
                db.Tx(()=>{
                    db.Set("seed","1");db.Set("release","previous");db.Set("settings",Wire.Json(prefs));
                    db.Set("boards",Wire.Json(new[]{"Eins","Zwei"}));
                    db.Set("order",Wire.Json(Enumerable.Range(1,count).Reverse().ToArray()));
                    for(int i=1;i<=count;i++)db.Put(new Pad{Id=i,Name="Klang "+i,Board="Zwei",Hash=i.ToString("x64"),Peaks=new float[320]});
                });
            }
            var c=new Controller();
            MainWindow window=null;
            try{
                window=MainWindow.Open(c,root,true);
                if(c.State.Armed||c.State.Attached||c.Settings.Listen||c.Settings.Voice!=0||
                    window.IsVisible||Loc.Current!="de"||c.Board!="Zwei"||c.Pads.Count!=count||
                    !c.Pads.Select(p=>p.Id).SequenceEqual(Enumerable.Range(1,count).Reverse())||
                    !c.Settings.ReadyPads.SequenceEqual(new[]{count,1})||c.Pads[0].Hash!=count.ToString("x64")||
                    !c.Pads[0].Missing||c.Pads[0].Peaks.Length!=320)throw new Exception("Desktop open "+count);
            }finally{window?.Close();c.Shutdown();}
            if(count==500){
                string expected;
                using(var db=new Storage(path)){
                    expected=db.Read("settings");
                    db.Tx(()=>db.Put(new Pad{Id=-1}));
                }
                int windows=Application.Current.Windows.Count;
                c=new Controller();
                try{
                    MainWindow.Open(c,root,true);
                    throw new Exception("Desktop accepted an invalid ID");
                }catch(InvalidDataException){}
                finally{c.Shutdown();}
                using(var db=new Storage(path)){
                    if(db.Read("settings")!=expected||Application.Current.Windows.Count!=windows)
                        throw new Exception("Failed desktop open leaked a window or overwrote preferences");
                }
            }
            Console.WriteLine("PASS desktop open "+count+" pads, saved order, pins, disarmed, offline");
        }
    }

    // Test-only driver for the control clock. There is deliberately no Link or
    // audio process here. All simulated live scenes below contain only voices.
    public partial class Controller
    {
        internal void FixtureRoute(bool up)
        {
            connectedRoute=up?RouteKey():"";
            State.Armed=State.Attached=up;State.Muted=false;
            Settings.Channel=up?1:0;
            if(!up)Purge();
        }
        internal int FixtureVoice {get{return CurrentVoice();}}
        internal void FixtureAdvance(int ms)
        {
            if(sequence==null)throw new InvalidOperationException("No scene");
            sequence.Start=time.ElapsedMilliseconds-ms;
            RunCues();
        }
    }

    public sealed partial class MainWindow
    {
        int screenCount,checks;
        string folder;
        // WPF reads modifiers from this offscreen STA's input queue even on
        // RaiseEvent. Set only that queue's state, without sending any input.
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool GetKeyboardState([Out] byte[] state);
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool SetKeyboardState(byte[] state);
        void CheckDetachedClicks()
        {
            var original=new byte[256];
            if(!GetKeyboardState(original))throw new System.ComponentModel.Win32Exception();
            try
            {
                foreach(var modifier in new[]{ModifierKeys.Control,ModifierKeys.Shift,ModifierKeys.None})
                {
                    var state=new byte[256];
                    // Set both the generic virtual key and its left-hand variant.
                    if(modifier==ModifierKeys.Control)state[0x11]=state[0xA2]=0x80;
                    if(modifier==ModifierKeys.Shift)state[0x10]=state[0xA0]=0x80;
                    if(!SetKeyboardState(state))throw new System.ComponentModel.Win32Exception();
                    var actual=Keyboard.Modifiers;
                    Require(actual==modifier,"fixture modifier "+modifier+" observed "+actual);
                    Require(!selecting&&marked.Count==0,"fresh click outside selection "+modifier);
                    notice.Text="";
                    cells[0].Body.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Require(!Live.Armed&&!Live.Attached&&!app.IsPlaying(hits[0]),"disarmed trigger "+modifier);
                    if(modifier==ModifierKeys.None)
                    {
                        Require(!selecting&&marked.Count==0,"plain click must not select");
                        Require(notice.Text.IndexOf("connect",StringComparison.OrdinalIgnoreCase)>=0,"disarmed message");
                    }
                    else
                    {
                        Require(selecting&&marked.SetEquals(new[]{hits[0].Id}),modifier+" click starts selection");
                        cells[2].Body.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        var expected=modifier==ModifierKeys.Shift?new[]{0,1,2}:new[]{0,2};
                        Require(marked.SetEquals(expected.Select(i=>hits[i].Id)),modifier+" selection after second click");
                        Require(notice.Text.Length==0&&!Live.Armed&&!Live.Attached&&!app.IsPlaying(hits[2]),
                            modifier+" selection stays offline without a connection warning");
                    }
                    Console.WriteLine("Detached click "+modifier+" selected="+marked.Count+" notice="+notice.Text);
                    if(selecting)SelectionMode(false);
                }
            }
            finally
            {
                if(!SetKeyboardState(original))throw new System.ComponentModel.Win32Exception();
            }
        }
        void Require(bool ok,string detail)
        {
            if(!ok)throw new InvalidOperationException(detail);
            checks++;
        }
        static void Frame()
        {
            var f=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,(Action)(()=>f.Continue=false));
            Dispatcher.PushFrame(f);
        }
        static IEnumerable<T> Tree<T>(DependencyObject root) where T:DependencyObject
        {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
            {
                var node=VisualTreeHelper.GetChild(root,i);
                if(node is T)yield return (T)node;
                foreach(var child in Tree<T>(node))yield return child;
            }
        }
        void PanelPress(string name)
        {
            Tree<Button>(openPanel).First(b=>AutomationProperties.GetName(b)==name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void RenderView(string file,int x=1150,int y=765)
        {
            Width=x;Height=y;
            for(int j=0;j<4;j++)
            {
                chrome.Measure(new Size(x,y));chrome.Arrange(new Rect(0,0,x,y));chrome.UpdateLayout();Layout();UpdateStatus(false);Frame();
            }
            Require(chrome.ActualWidth==x&&chrome.ActualHeight==y,file+" logical size");
            Require(arm.ActualWidth>=40&&stop.ActualWidth>=40,file+" critical controls");
            Require(mute.TransformToAncestor(chrome).Transform(new Point(mute.ActualWidth,0)).X<=x,file+" mute overflow");
            Require(stop.TransformToAncestor(chrome).Transform(new Point(stop.ActualWidth,0)).X<=x,file+" stop overflow");
            if(!compact)
                Require(add.TransformToAncestor(chrome).Transform(new Point(add.ActualWidth,0)).X<=x,file+" import overflow");
            Require(cells.Count<=64,file+" view created too many pads");
            foreach(var c in cells.Values.Where(t=>t.Pad!=null&&viewport.Visibility==Visibility.Visible))
            {
                Require(c.Root.ActualWidth>120,file+" pad width");
                var labelY=c.Name.TransformToAncestor(c.Root).Transform(new Point(0,c.Name.ActualHeight)).Y;
                Require(labelY<=c.Root.ActualHeight+1,file+" cropped label "+labelY+"/"+c.Root.ActualHeight);
                Require(!String.IsNullOrEmpty(AutomationProperties.GetName(c.Body)),file+" accessible pad name");
                Require(!String.IsNullOrEmpty(AutomationProperties.GetName(c.Cue)),file+" accessible private cue name");
            }
            var bmp=new RenderTargetBitmap(x,y,96,96,PixelFormats.Pbgra32);
            bmp.Render(chrome);
            var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(bmp));
            using(var s=File.Create(Path.Combine(folder,file+".png")))e.Save(s);
            screenCount++;
        }
        internal void RunUiTests(string output)
        {
            folder=output;
            Live.Note="Simulation fixture · no audio service";
            Layout();RefreshBoard(true);RenderView("board");
            Require(hits.Count>=8,"first-run pads");
            foreach(string item in new[]{"Graphite","Blueprint","Frost","Plum","System","Paper"}){
                S.Theme=item;S.PadDesign=item=="Graphite"?"Waveforms":item=="Plum"?"Plain":"Print";
                S.PadDensity=item=="Plum"?0:item=="Frost"?2:1;
                RedrawPreferences();RenderView("theme-"+item.ToLowerInvariant());
                Require(Ui.B(Ui.Bg).Color!=Ui.B(Ui.Ink).Color,"theme contrast");
            }
            OpenAppearance();RenderView("appearance");ClosePanel();
            S.Sidebar=S.QuickVoices=S.ShowMeters=false;S.QuietMotion=true;RedrawPreferences();
            RenderView("minimal",920,650);
            Require(!Ui.Visible(sidebar)&&!Ui.Visible(voiceArea)&&!Ui.Visible(meters),"optional chrome");
            S.Sidebar=S.QuickVoices=S.ShowMeters=true;S.QuietMotion=false;RedrawPreferences();RenderView("default");
            string sourceName=hits[0].Name;
            hits[0].Name="Save";
            foreach(var pair in new[]{new[]{"de","Import","Speichern","Sprache"},new[]{"fr","Importer","Enregistrer","Langue"},new[]{"es","Importar","Guardar","Idioma"}})
            {
                S.Language=pair[0];Loc.Select(this,S.Language);RedrawPreferences();
                RenderView("board-"+pair[0]);
                Require(AutomationProperties.GetName(add)==pair[1],"localized accessible import action "+pair[0]);
                Require(cells[0].Name.Text=="Save","preserve user pad names "+pair[0]);
                Require(Loc.Text("Save")==pair[2],"translate action "+pair[0]);
                OpenAppearance();RenderView("language-"+pair[0]);
                Require(Tree<TextBlock>(openPanel).Any(x=>x.Text==pair[3]),"language chooser "+pair[0]);
                OpenRoutes();RenderView("route-"+pair[0],850,640);
                Require(!Tree<TextBlock>(openPanel).Any(x=>x.Text.StartsWith("Route the mic")),"localized routing instructions "+pair[0]);
                OpenSpeech();RenderView("speech-"+pair[0],1024,720);
                Require(!Tree<TextBlock>(openPanel).Any(x=>x.Text.StartsWith("Preview goes")),"localized speech panel "+pair[0]);
                OpenRecovery();RenderView("recover-"+pair[0],850,640);
                Require(Loc.Text("Recover missing audio")!="Recover missing audio"&&Loc.Text("Choose archive")!="Choose archive","translated recovery controls "+pair[0]);
                OpenPhrase();RenderView("phrase-"+pair[0],850,640);
                Require(Loc.Text("Try my voice")!="Try my voice"&&Loc.Text("Record 3 seconds")!="Record 3 seconds","translated phrase controls "+pair[0]);
                ClosePanel();
            }
            hits[0].Name=sourceName;
            S.Language="en";Loc.Select(this,"en");RedrawPreferences();
            Require(AutomationProperties.GetName(add)=="Import","switch back to invariant English");
            RenderView("language-return");
            bool missingBefore=app.Pads[0].Missing;
            app.Pads[0].Missing=true;
            OpenRecovery();RenderView("recover-en",850,640);
            Require(Tree<TextBlock>(openPanel).Any(x=>x.Text.Contains(app.Pads[0].Name)),"recovery lists affected pad before choosing a backup");
            ClosePanel();app.Pads[0].Missing=missingBefore;
            OpenPhrase();RenderView("phrase-en",1150,765);
            Require(!app.InPhrase&&!listen.IsEnabled&&!S.Listen,"opening the phrase panel keeps Listen and recording off");
            ClosePanel();
            Require(!Live.Armed&&!Live.Attached,"disarmed startup");
            CheckDetachedClicks();
            bool before=S.Monitor;
            monitor.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(S.Monitor!=before,"monitor action");
            monitor.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            OpenRoutes();RenderView("potato");OpenSignal();RenderView("signal-offline");
            S.Standalone=true;S.MicDevice="none";app.Inputs["none"]="Pads only · no mic";
            app.Outputs["dummy"]="Local monitor · simulated";
            OpenRoutes();RenderView("windows");
            Require(Tree<TextBlock>(openPanel).Any(x=>x.Text.Contains("Windows audio")),"standalone chooser");
            OpenPad(hits[0]);RenderView("edit");
            var wave=Tree<Waveform>(openPanel).Single();
            wave.Set(.1,.45,true);wave.Magnify(4);
            Require(Math.Abs(wave.High-.45)<1e-6&&wave.Low==.1&&wave.Zoom==4,"waveform trim and zoom");
            var save=Tree<Button>(openPanel).First(b=>AutomationProperties.GetName(b)=="Save");
            save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(openPanel==null&&app.Pads[0].Start==.1&&app.Pads[0].End==.45,"save clip edit");
            app.Undo();RefreshBoard(false);
            Require(app.Pads[0].Start==0,"undo edit");
            OpenCaller(hits[0]);RenderView("caller");
            PanelPress("Back to edit");RenderView("caller-back");
            Require(Tree<Waveform>(openPanel).Any(),"return from caller simulator to editor");
            OpenDiscover(hits[0]);RenderView("discover");
            OpenAssist(hits[0]);RenderView("assist");
            OpenVst(hits[0]);RenderView("vst3");
            if(File.Exists(VstWorker.Exe))Require(Tree<Button>(openPanel).Any(x=>AutomationProperties.GetName(x)=="Choose trusted VST3…"),"VST3 worker selector");
            ClosePanel();
            Mark(1,false);Mark(3,true);RenderView("selection");
            Require(marked.Count==3&&selecting,"select range");
            MarkAll();Require(marked.Count==hits.Count,"select all hits");
            SelectionMode(false);Mark(0,false);Mark(2,true);
            BulkEditor();RenderView("bulk");
            Tree<TextBox>(openPanel).First(b=>AutomationProperties.GetName(b)=="Add name prefix").Text="Batch ";
            PanelPress("Apply to 3 pads");
            Require(!selecting&&app.Pads.Count(x=>x.Name.StartsWith("Batch "))==3,"bulk change and finish selection");
            app.Undo();RefreshBoard(false);
            Require(app.Pads.All(p=>!p.Name.StartsWith("Batch ")),"undo entire batch");
            OpenGuide();RenderView("guide");OpenManual();RenderView("manual");
            var help=Tree<TextBox>(openPanel).First(x=>AutomationProperties.GetName(x)=="Search handbook");
            help.Text="Voicemeeter Potato";Frame();RenderView("help-search");
            PanelPress("Voicemeeter Potato");Frame();RenderView("help-open");
            Require(Tree<TextBlock>(openPanel).Any(x=>x.Visibility==Visibility.Visible&&x.Text.Contains("Voicemeeter Out B1")),"offline search expands Potato article");
            OpenStudio();RenderView("voices");
            Require(S.VoiceLock,"voice lock on by default");
            PanelPress("Voice lock · On");
            Require(!S.VoiceLock,"voice lock setting off");
            PanelPress("Voice lock · Off");
            Require(S.VoiceLock,"voice lock restored");
            int originalChannel=S.Channel,originalVoice=S.Voice;
            app.FixtureRoute(true);S.Voice=21;
            Live.Neural=2;Live.Voice=21;UpdateTransport();
            Require(status.Text.Contains("Voice paused"),"neural stall visible");
            Live.Neural=0;Live.Voice=0;Live.VoiceWaiting=true;UpdateTransport();panelTick();
            Require(status.Text.Contains("Speech muted")&&!status.Text.Contains("Clean")&&
                Tree<TextBlock>(openPanel).Any(x=>x.Text=="Speech muted · Voice lock"),"waiting for a voice never indicates Clean");
            Require(Tree<Button>(openPanel).Any(x=>AutomationProperties.GetName(x)=="Retry voice · Ember"&&x.Visibility==Visibility.Visible),
                "selected voice has a named recovery button");
            NoteStatus();RenderView("voices-waiting");
            Live.VoiceWaiting=false;app.FixtureRoute(false);S.Channel=originalChannel;S.Voice=originalVoice;UpdateTransport();
            OpenRack();RenderView("rack");OpenTraining();RenderView("training");
            OpenSettings();RenderView("settings");
            OpenCapture();RenderView("capture");
            OpenSpeech();RenderView("speech");
            var spoken=Tree<TextBox>(openPanel).First(x=>AutomationProperties.GetName(x)=="Text to synthesize");
            spoken.Text="Welcome {name}. {pause:500} Good luck, {name}!";
            RenderView("speech-fields");
            Require(Tree<TextBox>(openPanel).Count(x=>AutomationProperties.GetName(x)=="name")==1,"one value field for repeated variable");
            var example=SpeechText.Fill(spoken.Text,new Dictionary<string,string>{{"name","Relay"}});
            Require(example=="Welcome Relay. {pause:500} Good luck, Relay!","speech variable expansion");
            string rewritten=SpeechText.Pronounce("FX FX1. Hello FX! {pause:500}",new Dictionary<string,string>{{"fx","effects"},{"hello fx","greetings"},{"pause","stop"}});
            Require(rewritten=="effects FX1. greetings! {pause:500}","whole words, longer phrases first, preserve pauses");
            bool missing=false;
            try{SpeechText.Fill("Hi {name}",new Dictionary<string,string>());}catch(ArgumentException){missing=true;}
            Require(missing,"missing variable requires explicit value");
            Tree<TextBox>(openPanel).First(x=>AutomationProperties.GetName(x)=="Written word").Text="FX";
            Tree<TextBox>(openPanel).First(x=>AutomationProperties.GetName(x)=="Say instead").Text="effects";
            PanelPress("Save pronunciation");
            Require(S.Pronunciations["FX"]=="effects","save custom pronunciation");
            OpenSpeechLevel();RenderView("speech-reference");
            OpenObs();RenderView("obs");OpenVoiceLab();RenderView("voice-lab");OpenRouteCheck();RenderView("b1-check");
            OpenLibrary();RenderView("library");RenderView("library-small",650,544);
            OpenPlaying();RenderView("playing");
            EditPins();RenderView("pinned");OpenHotkeys();RenderView("hotkeys");
            OpenEffects();RenderView("effects");
            OpenSetlists();RenderView("setlists");
            PanelPress("Intro, loop and outro");RenderView("setlist-editor");
            var expandTrack=Tree<Button>(openPanel).First(x=>AutomationProperties.GetName(x)=="Edit track · "+hits[1].Name);
            expandTrack.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            RenderView("setlist-track");
            Require(Tree<Button>(openPanel).Any(x=>AutomationProperties.GetName(x)=="Add take"),"setlist track options");
            PanelPress("Add take");Frame();RenderView("setlist-alt");
            PanelPress("Save setlist");RenderView("setlist-saved");
            Require(S.Setlists.Count==1&&S.Setlists[0].Tracks[1].Loops==3&&S.Setlists[0].Tracks[1].Alternates.Single()==hits[0].Id,"setlist save with alternate and loop");
            PanelPress("Live");Require(app.ActiveSetlist==null&&!Live.Armed,"offline setlist does not arm or queue");
            PanelPress("Rehearse");Require(app.ActiveSetlist==null,"disconnected rehearsal does not queue");
            PanelPress("From board");RenderView("setlist-board",735,540);
            Require(Tree<Button>(openPanel).Count(x=>AutomationProperties.GetName(x).StartsWith("Edit track · "))==hits.Count,"from board builds a finite playlist");
            OpenRemote();RenderView("remote");
            Require(remote==null,"remote opt-in defaults off");
            OpenScenes();RenderView("scenes");
            PanelPress("Radio dispatch");RenderView("scene-editor");
            PanelPress("Add cue");
            PanelPress("Save scene");RenderView("scene-saved");
            var stored=S.Scenes.Single();Require(stored.Cues.Count==4,"save scene draft");
            app.LaunchScene(stored.Id);
            Require(app.RunningScene==null,"no queued scene from disconnected route");
            var invalid=stored.Copy();invalid.Cues[0].At=invalid.Duration;
            Require(app.SceneIssue(invalid)!=null,"reject cue beyond scene");
            invalid=stored.Copy();invalid.Cues.Add(new SceneCue{Id=Int32.MaxValue});
            Require(app.SceneIssue(invalid)!=null,"reject missing pad");
            var chain=ChainSounds(hits.Take(4).ToList());
            Require(chain.Cues.Count==4&&chain.Cues[0].At==0&&chain.Cues[3].At>chain.Cues[2].At,"chain sounds in order");
            var plan=new Scene{Name="Test voice",Key="Ctrl+Alt+F9",Hold=true,Duration=4000};
            plan.Cues.Add(new SceneCue{Kind="Restore",At=3000});
            plan.Cues.Add(new SceneCue{Kind="Voice",Id=4,At=0});
            plan.Cues.Add(new SceneCue{Kind="Voice",Id=6,At=1500});
            Require(app.SaveScene(plan),"save voice scene");
            Require(KeyConflict(plan.Key,-1)!=null&&KeyConflict(plan.Key,-1,plan)==null,"scene shortcut conflict check");
            app.FixtureRoute(true);
            app.StartScene(plan,true);
            Require(app.RunningScene==null,"voice cues excluded from preview");
            app.LaunchScene(plan.Id);
            Require(app.FixtureVoice==4,"initial voice in sorted cues");
            app.FixtureAdvance(1500);Require(app.FixtureVoice==6,"second cue");
            app.FixtureAdvance(3000);Require(app.FixtureVoice==0,"restore previous voice");
            app.FixtureAdvance(4000);Require(app.RunningScene==null,"natural end");
            app.LaunchScene(plan.Id);app.FixtureAdvance(2100);
            Require(app.RunningScene==null&&app.FixtureVoice==0,"do not flush a delayed backlog");
            app.LaunchScene(plan.Id);app.Stop();Require(app.RunningScene==null&&app.FixtureVoice==0,"panic cancels scene");
            S.ControlMap["Gamepad A"]="scene/"+plan.Id;
            controls.Event("Gamepad A",127,false);
            Require(app.FixtureVoice==4,"gamepad launches scene");
            controls.Event("Gamepad A",0,false);
            Require(app.RunningScene==null&&app.FixtureVoice==0,"release cancels held scene");
            var layer=new Scene{Name="Layer B",Id=7351,Hold=true,Duration=5000};
            layer.Cues.Add(new SceneCue{Kind="Voice",Id=7,At=0});
            for(int i=0;i<1000;i++){
                app.LaunchScene(plan.Id);app.StartScene(layer,false);
                if(!app.HasScene(plan.Id)||!app.HasScene(layer.Id)||app.FixtureVoice!=7)throw new Exception("second layer");
                bool first=(i%2)==0;
                app.ReleaseSceneKey(first?plan.Id:layer.Id);
                if(app.FixtureVoice!=(first?7:4))throw new Exception("hold order");
                app.ReleaseSceneKey(first?layer.Id:plan.Id);
                if(app.RunningScene!=null||app.FixtureVoice!=0)throw new Exception("stuck scene");
            }
            Require(true,"1,000 pairs of held scenes released in alternating orders");
            app.StartScene(layer,false);app.LaunchScene(plan.Id);app.Voice(0);
            Require(app.HasScene(plan.Id)&&app.HasScene(layer.Id)&&app.FixtureVoice==0,"Clean clears held voices without ending either scene");
            app.FixtureAdvance(1500);
            Require(app.HasScene(plan.Id)&&app.HasScene(layer.Id)&&app.FixtureVoice==0,"scheduled scene voices stay cleared");
            app.Stop();
            Require(app.RunningScene==null&&app.FixtureVoice==0,"Stop ends both cleaned scenes");
            app.LaunchScene(plan.Id);app.FixtureRoute(false);
            Require(app.RunningScene==null&&app.FixtureVoice==0,"route purge clears active scene");
            app.DeleteScene(plan.Id);
            Require(!S.ControlMap.ContainsKey("Gamepad A"),"remove stale map after deleting scene");
            OpenControls(hits[0]);RenderView("controllers");
            ClosePanel();
            Require(S.MidiInput==""&&S.MidiLights==""&&S.GamepadSlot==-1,"external controls off by default");
            string learned="";
            controls.LearnNext(k=>learned=k);
            controls.Midi(0x7f4092);
            Require(learned=="MIDI 3 note 64","learn note channel 3");
            Require(ControlInputs.LightMessage(learned,127)==0x7f4092,"note light packet");
            controls.LearnNext(k=>learned=k);
            controls.Midi(0x004092);
            Require(controls.Learn!=null,"velocity zero releases rather than learning");
            controls.Midi(0x7f01b0);
            Require(learned=="MIDI 1 CC 1","learn MIDI continuous controller");
            S.ControlMap[learned]="level/sounds";controls.Midi(0x0001b0);
            Require(S.LiveDb==-48,"CC low bound");
            controls.Midi(0x7f01b0);
            Require(S.LiveDb==0,"CC high bound");
            controls.LearnNext(k=>learned=k);
            controls.GameBits(4096);
            Require(controls.Learn!=null,"held at connect must not trigger");
            controls.GameBits(0);controls.GameBits(4096);
            Require(learned=="Gamepad A","learn gamepad button");
            controls.GameBits(0);
            controls.Dispose();
            Require(!Live.Armed&&!Live.Attached,"control tests stayed offline");
            find.Text="Airlock";filtering.Stop();RefreshBoard(true);
            Require(hits.Any(p=>p.Name=="Airlock"),"search by imported sound name");
            find.Clear();filtering.Stop();RefreshBoard(true);
            RenderView("narrow",640,530);Require(columns==2,"two columns at 640");
            OpenSettings();RenderView("narrow-settings",640,535);
            Require(viewport.Visibility==Visibility.Collapsed,"drawer replaces narrow grid");
            ClosePanel();compact=true;RefreshBoard(true);RenderView("compact",420,314);
            Require(cells.Count==4&&columns==2,"compact 2x2");
            compact=false;
            var prototype=app.Pads[0].Clone();
            while(app.Pads.Count<50000){var p=prototype.Clone();p.Id=1000+app.Pads.Count;p.Name="Test "+p.Id;app.Pads.Add(p);}
            RefreshBoard(true);RenderView("large",1470,910);
            Require(hits.Count==50000&&cells.Count<50,"50k bounded grid");
            viewport.ScrollToBottom();Frame();RenderView("large-end",1470,910);
            Require(cells.ContainsKey(49999),"last virtualized pad");
            Console.WriteLine("PASS "+screenCount+" offscreen WPF views, "+checks+" checks, 50,000 rows, simulated MIDI and gamepad messages.");
            Console.WriteLine("Audio, hardware shortcuts and device connections were not opened.");
            Console.WriteLine("Screens: "+folder);
        }
    }
}
