using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows;
using System;
using static Relay.QuickCompareTests;

namespace Relay
{
    internal static class QuickCompareTests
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
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool SetKeyboardState(byte[] queue);
        static string verifiedDesktop;
        // A newly created queue can inherit a modifier, with no key-up
        // destined for this desktop. This alters only this test thread's
        // queue. Never send input, attach threads, or switch desktops.
        internal static void ModifierFixture(bool shift=false){
            var actual=new StringBuilder(160);int used;
            if(verifiedDesktop==null||!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,actual,actual.Capacity*2,out used)||
                actual.ToString()!=verifiedDesktop)throw new InvalidOperationException("Not the isolated desktop.");
            var queue=new byte[256];
            if(shift)queue[0x10]=queue[0xA0]=0x80;
            if(!SetKeyboardState(queue))throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        internal static readonly string Stage=AppDomain.CurrentDomain.BaseDirectory;
        static readonly string DesktopName="Relay_QuickEditor_"+Guid.NewGuid().ToString("N");
        static StreamWriter report;
        internal static int Checks,Defects;
        internal static void Log(string message){Console.WriteLine(message);report.WriteLine(message);}
        internal static void Check(bool success,string name){
            Checks++;
            if(!success)Defects++;
            Log((success?"PASS ":"FAIL ")+name);
        }
        static IntPtr desktop;
        static int result=1;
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
            var output=Path.Combine(Stage,"results.txt");
            if(args.Length==1&&System.Text.RegularExpressions.Regex.IsMatch(args[0],"^Relay_QuickEditor_[0-9a-f]{32}$")){
                using(report=new StreamWriter(output,false,new UTF8Encoding(false)){AutoFlush=true})Run(args[0]);
                return result;
            }
            if(args.Length==1&&args[0]=="--offline"){
                using(report=new StreamWriter(output,false,new UTF8Encoding(false)){AutoFlush=true}){
                    try{Offline();Log("Checks "+Checks+", defects "+Defects);return Defects==0?0:2;}
                    catch(Exception e){Log(e.ToString());return 1;}
                }
            }
            if(args.Length!=0)return 9;
            // Never bind a thread that has created windows on another desktop.
            // Start the whole test worker on a private noninteractive desktop.
            desktop=CreateDesktop(DesktopName,IntPtr.Zero,IntPtr.Zero,0,0x87,IntPtr.Zero);
            if(desktop==IntPtr.Zero){Console.Error.WriteLine(new Win32Exception(Marshal.GetLastWin32Error()));return 1;}
            Child child=new Child();
            try{
                var startup=new Startup{Size=Marshal.SizeOf(typeof(Startup)),Desktop=DesktopName};
                string exe=typeof(QuickCompareTests).Assembly.Location;
                if(!CreateProcess(exe,new StringBuilder("\""+exe+"\" "+DesktopName),IntPtr.Zero,IntPtr.Zero,false,0x08000000,IntPtr.Zero,Stage,ref startup,out child))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                if(WaitForSingleObject(child.Process,90000)!=0)throw new TimeoutException("Private UI timed out.");
                if(!GetExitCodeProcess(child.Process,out result))throw new Win32Exception(Marshal.GetLastWin32Error());
                if(File.Exists(output))Console.Write(File.ReadAllText(output));
                return result;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
            finally{
                if(child.Thread!=IntPtr.Zero)CloseHandle(child.Thread);
                if(child.Process!=IntPtr.Zero)CloseHandle(child.Process);
                CloseDesktop(desktop);
            }
        }
        static void Run(string expected){
            try{
                var actual=new StringBuilder(160);int used;
                if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,actual,actual.Capacity*2,out used)||actual.ToString()!=expected)
                    throw new InvalidOperationException("Desktop isolation not verified, no UI shown.");
                Log("Verified private desktop. No display switch or input injection.");
                verifiedDesktop=expected;
                Offline();
                Exercise();
                Log("Checks "+Checks+", defects "+Defects);
                result=Defects==0?0:2;
            }catch(Exception e){Log(e.ToString());result=1;}
        }

        static string Home()=>Path.Combine(Stage,"test-"+Guid.NewGuid().ToString("N"));
        static float[] Tone(int frames,double level=.23,bool stereo=true){
            var data=new float[frames*2];
            for(int i=0;i<frames;i++){
                double gain=level*(i<frames/2?.22:1);
                data[2*i]=(float)(gain*Math.Sin(2*Math.PI*320*i/48000));
                if(stereo)data[2*i+1]=(float)(gain*.66*Math.Cos(2*Math.PI*510*i/48000));
            }
            return data;
        }
        static void Reject(Action run,string label){
            try{run();Check(false,label);}
            catch(InvalidDataException){Check(true,label);}
        }
        static double Independent(Media media,Pad pad){
            var pcm=media.Render(pad);
            int n=pcm.Length/2,inFrames=(int)pad.FadeInMs*48,outFrames=(int)pad.FadeOutMs*48;
            for(int i=0;i<n;i++){
                double level=Media.Gain(pad);
                if(i<inFrames)level*=i/(double)inFrames;
                if(n-i<=outFrames)level*=(n-1-i)/(double)outFrames;
                pcm[i*2]*=(float)(level*Math.Min(1,1-pad.Pan));
                pcm[i*2+1]*=(float)(level*Math.Min(1,1+pad.Pan));
            }
            var value=Loudness.Measure(pcm,CancellationToken.None);
            return value.Frames<19200?value.Momentary:value.Integrated;
        }
        static void Verify(Media media,Pad source,string label){
            var original=Wire.Json(source);
            var pair=new QuickPair(media,source,0,CancellationToken.None);
            var a=pair.Cue(false);var b=pair.Cue(true);
            double aa=Independent(media,a),bb=Independent(media,b);
            Log(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0} A {1:F4} LUFS B {2:F4} LUFS target {3:F4}",label,aa,bb,pair.Target));
            Check(Math.Abs(aa-bb)<.08&&Math.Abs(aa-pair.Target)<.08,label+" independent matched levels");
            Check(Media.Gain(a)<=1.000001&&Media.Gain(b)<=Media.Gain(source)+.000001&&Wire.Json(source)==original,
                label+" no boost or source mutation");
            Check(a.Start==0&&a.End==0&&!a.Reverse&&a.Pitch==0&&a.Speed==1&&a.Pan==0&&
                a.FadeInMs==0&&a.FadeOutMs==0&&b.Start==source.Start&&b.End==source.End&&
                b.Pitch==source.Pitch&&b.Speed==source.Speed&&b.Pan==source.Pan&&b.Reverse==source.Reverse,
                label+" untouched A, transformed B");
            Check(!b.Normalize&&a.LiveSend==0&&b.LiveSend==0&&b.Group==""&&b.Key==""&&b.SceneVoice==-1&&b.OtherPads==0,
                label+" isolated cue clones");
        }
        static void Offline(){
            var media=new Media(Home());
            var p=media.Store(Tone(96000),"Synthetic","Fixture","");
            p.Id=1;p.Start=1;p.End=1.94;p.GainDb=-12;p.Pan=.72;p.FadeInMs=110;p.FadeOutMs=207;
            p.SceneVoice=3;p.OtherPads=2;p.Group="Exclusive";p.Key="Ctrl+F1";
            Verify(media,p,"asymmetric channels and fades");
            p.Speed=1.85;p.Pitch=-3;p.Reverse=true;p.Normalize=true;
            Verify(media,p,"pitch, speed, reverse and normalization");
            p.End=1.086;p.Pan=-.5;p.GainDb=6;p.FadeInMs=2;p.FadeOutMs=4;
            Verify(media,p,"sub-400 ms momentary");
            var loop=p.Clone();loop.Mode="Loop";loop.LoopCrossfadeMs=16;
            var repeated=new QuickPair(media,loop,0,CancellationToken.None);
            Check(repeated.Edited.Audio.Frames>=3*Media.Hz&&repeated.Cue(true).LoopCrossfadeMs==16&&
                !MatchRow.Loops(repeated.Cue(false))&&MatchRow.Loops(repeated.Cue(true)),"loop seams measured only for edited cue");
            var peak=media.Store(Tone(48000,.98),"Peak","Fixture","");
            peak.GainDb=9;
            var limited=new QuickPair(media,peak,7,CancellationToken.None);
            Check(limited.Original.Audio.TruePeak+limited.Cue(false).GainDb+7<=-2.999&&
                limited.Edited.Audio.TruePeak+limited.Cue(true).GainDb+7<=-2.999,"both protect true peak with monitor gain");
            Check(limited.Same(peak,7)&&!limited.Same(peak,8),"monitor gain invalidates measurement");
            peak.Pan=.6;Check(!limited.Same(peak,7),"pan invalidates measurement");
            var silence=media.Store(new float[96000],"Silent","Fixture","");
            Reject(()=>new QuickPair(media,silence,0,CancellationToken.None),"silent original never matched");
            var solo=media.Store(Tone(48000,.5,false),"Solo","Fixture","");
            solo.Pan=1;
            Reject(()=>new QuickPair(media,solo,0,CancellationToken.None),"headphone pan makes edit silent");
            var malformed=p.Clone();malformed.End=malformed.Start;
            Reject(()=>new QuickPair(media,malformed,0,CancellationToken.None),"inverted or empty trim rejected");
            malformed=p.Clone();malformed.Pan=Double.NaN;
            Reject(()=>new QuickPair(media,malformed,0,CancellationToken.None),"nonfinite control rejected");
            using(var f=File.OpenWrite(solo.File))f.SetLength(100);
            Reject(()=>new QuickPair(media,solo,0,CancellationToken.None),"shortened source rejected");
            var baked=media.Prepared(p);
            using(var f=File.OpenWrite(baked))f.SetLength(16);
            Reject(()=>new QuickPair(media,p,0,CancellationToken.None),"shortened transform cache rejected");
            var bad=media.Store(Tone(30000),"Bad","Fixture","");
            using(var w=new BinaryWriter(File.OpenWrite(bad.File)))w.Write(float.PositiveInfinity);
            Reject(()=>new QuickPair(media,bad,0,CancellationToken.None),"nonfinite input rejected");
            var longPad=new Pad{Hash=new string('d',64),Duration=360,Start=358.2,End=359.9};
            longPad.File=media.Content(longPad.Hash);
            try{
                using(var f=File.Create(longPad.File)){
                    f.SetLength(360L*Media.Hz*8);
                    f.Position=358L*Media.Hz*8;
                    var bytes=new byte[96000*8];Buffer.BlockCopy(Tone(96000),0,bytes,0,bytes.Length);
                    f.Write(bytes,0,bytes.Length);
                }
                var large=new QuickPair(media,longPad,0,CancellationToken.None);
                Check(large.Original.Audio.Frames==360*48000&&large.Edited.Audio.Frames==81600,
                    "six-minute original above 128 MiB streamed alongside short edit");
                longPad.Reverse=true;longPad.Start=0;longPad.End=0;
                Reject(()=>new QuickPair(media,longPad,0,CancellationToken.None),"transformed output above cache cap rejected early");
                longPad.Reverse=false;
                using(var cancel=new CancellationTokenSource(20)){
                    try{new QuickPair(media,longPad,0,cancel.Token);Check(false,"long comparison cancelled");}
                    catch(OperationCanceledException){Check(true,"long comparison cancelled");}
                }
            }finally{if(File.Exists(longPad.File))File.Delete(longPad.File);}
            Check(!File.Exists(Path.Combine(media.Root,"Relay.db")),"offline comparison needs no database");
        }
        internal static async Task Wait(Func<bool> ready,string label,int ms=5000){
            var timer=Stopwatch.StartNew();
            while(!ready()&&timer.ElapsedMilliseconds<ms)await Task.Delay(20);
            Check(ready(),label);
            if(!ready())throw new TimeoutException(label);
        }
        static void Exercise(){
            var folder=Home();
            Environment.SetEnvironmentVariable("RELAY_DATA",folder);
            var application=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            var engine=new Controller();
            MainWindow window=null;
            dispatcher.BeginInvoke((Action)(async ()=>{
                try{
                    engine.Initialize(folder,true);engine.Settings.Language="en";engine.Settings.GlobalKeys=false;
                    // Set unity monitor gain only inside this fake library so
                    // the measured level is the actual cue sample amplitude.
                    engine.Settings.LocalDb=0;
                    engine.Settings.MidiInput=engine.Settings.MidiLights="";engine.Settings.GamepadSlot=-1;
                    engine.Notify+=s=>Log("notice | "+s);
                    var sample=engine.QuickFixture(Tone(168000));
                    engine.Start();
                    await Wait(()=>engine.State.Phase=="ready","isolated synthetic engine ready");
                    if(!await engine.ConnectAsync())throw new Exception("Simulation did not connect");
                    await Wait(()=>engine.QuickReady,"monitor available");
                    window=new MainWindow(engine){
                        ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=0,Top=0,
                        Width=1152,Height=820,Topmost=false
                    };
                    window.Show();
                    await window.VerifyQuickEditor(sample);
                }catch(Exception e){Check(false,e.ToString());}
                finally{window?.Close();engine.Shutdown();application.Shutdown();}
            }));
            application.Run();
        }
    }

    public partial class Controller
    {
        internal Pad QuickFixture(float[] samples){
            var p=media.Store(samples,"Test pulse",Boards[0],"");
            p.Start=.24;p.End=3.15;p.GainDb=-5;p.SceneVoice=1;p.OtherPads=2;p.Group="Stage";
            Append(new List<Pad>{p},Boards[0]);
            return p;
        }
        internal Pad CurrentQuick{
            get{Instance current;return entries.TryGetValue(previewToken,out current)&&current.Preview?current.Pad:null;}
        }
        internal int QuickToken=>previewToken;
        internal Task LockQuick()=>loading.WaitAsync();
        internal void UnlockQuick()=>loading.Release();
        internal string QuickFingerprint()=>Wire.Json(db.Load(false));
        internal int QuickMedia=>Directory.GetFiles(media.Files,"*.f32").Length;
        internal async Task VerifyQuickIsolation(){
            if(!simulated||!State.Armed||!State.Preview||Settings.Channel!=0)
                throw new InvalidOperationException("Expected unmodified synthetic stereo input.");
            // The fake B1's right input is a quiet 0.00005 pilot. The synthetic
            // edit has substantial right-channel energy. Any leak is visible.
            string path=CheckFile(".wav");
            try{
                await loader.Send("MIX","START",1);
                var elapsed=Stopwatch.StartNew();
                double monitor=0;
                while((await loader.Send("MIX","STATUS"))[1]!="ready"){
                    if(elapsed.ElapsedMilliseconds>5000)throw new TimeoutException("Simulated mix never completed.");
                    if(State.Preview)monitor=Math.Max(monitor,State.A1);
                    await Task.Delay(20);
                }
                var info=await loader.Send("MIX","END",path);
                var audio=ReviewTake.Read(File.ReadAllBytes(path),"Simulation",I(info[1]),I(info[2])).Samples;
                double left=0,right=0;
                for(int k=0;k<audio.Length;k+=2){
                    left=Math.Max(left,Math.Abs(audio[k]));right=Math.Max(right,Math.Abs(audio[k+1]));
                }
                Log("Synthetic peaks: monitor "+monitor+", B1 left "+left+", B1 right "+right);
                Check(audio.Length==96000&&monitor>.01&&left>.01&&right<=2d/32768,
                    "48,000 simulated output frames preserve B1 pilot during audible headphone comparison");
            }finally{if(File.Exists(path))File.Delete(path);}
        }
    }

    public sealed partial class MainWindow
    {
        static IEnumerable<T> Nodes<T>(DependencyObject root) where T:DependencyObject{
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is T)yield return (T)child;
                foreach(var e in Nodes<T>(child))yield return e;
            }
        }
        static string ReadName(UIElement item)=>UIElementAutomationPeer.CreatePeerForElement(item)?.GetName()??"";
        Button QuickButton(string label)=>Nodes<Button>(openPanel).First(b=>ReadName(b)==Loc.Text(label));
        void QuickShot(string name){
            chrome.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)chrome.ActualWidth,(int)chrome.ActualHeight,96,96,PixelFormats.Pbgra32);
            bmp.Render(chrome);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(System.IO.Path.Combine(Stage,name+".png")))png.Save(f);
        }
        bool Press(Key key){
            var focused=Keyboard.FocusedElement as UIElement;
            if(focused==null)throw new InvalidOperationException("No focus for "+key);
            var target=PresentationSource.FromVisual(focused);
            if(target==null||Window.GetWindow(focused)!=this)throw new InvalidOperationException("Focus outside private window");
            bool handled=false;
            foreach(var pair in new[]{new[]{Keyboard.PreviewKeyDownEvent,Keyboard.KeyDownEvent},new[]{Keyboard.PreviewKeyUpEvent,Keyboard.KeyUpEvent}}){
                var ev=new KeyEventArgs(Keyboard.PrimaryDevice,target,Environment.TickCount,key){RoutedEvent=pair[0]};
                focused.RaiseEvent(ev);
                if(!ev.Handled){ev.RoutedEvent=pair[1];focused.RaiseEvent(ev);}
                if(pair[0]==Keyboard.PreviewKeyDownEvent)handled=ev.Handled;
            }
            return handled;
        }
        internal async Task VerifyQuickEditor(Pad source){
            var saved=app.QuickFingerprint();
            var files=app.QuickMedia;
            int count=app.Pads.Count;
            await Task.Delay(180);Layout();RefreshBoard(true);UpdateLayout();
            foreach(string lang in new[]{"de","es","fr","en"}){
                Loc.Select(this,lang);OpenPad(source);await Task.Delay(60);UpdateLayout();
                var label=QuickButton("B · Edited");
                Check((lang=="en"||ReadName(label)!="B · Edited")&&label.ActualWidth>=90&&
                      QuickButton("A · Original").IsEnabled&&!Live.Preview&&app.QuickToken==0,"silent and localized "+lang);
                QuickShot("editor-"+lang);
                if(lang!="en")ClosePanel();
            }
            ModifierFixture();
            var name=Nodes<TextBox>(openPanel).First(t=>ReadName(t)=="Pad name");
            Check(name.Focus(),"focus editor name");
            Press(Key.A);Press(Key.B);await Task.Delay(100);
            Check(app.QuickToken==0&&!Live.Preview&&!QuickButton("Stop comparison").IsEnabled,"typing A/B never starts audio");
            var a=QuickButton("A · Original");var b=QuickButton("B · Edited");
            Check(a.Focus()&&a.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next))&&b.IsKeyboardFocused,
                "Tab navigation from A to B");
            Check(b.MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous))&&a.IsKeyboardFocused,
                "reverse navigation from B to A");
            var wave=Nodes<Waveform>(openPanel).First(w=>w.Focusable);
            Check(wave.Focus(),"accessible waveform focus");
            wave.Set(.41,2.95,true);
            Nodes<Slider>(openPanel).First(s=>ReadName(s)=="Headphone pan").Value=.35;
            ModifierFixture(true);
            Check(Keyboard.Modifiers==ModifierKeys.Shift&&!Press(Key.A)&&!QuickButton("Stop comparison").IsEnabled,
                "modified A is left to the focused control");
            ModifierFixture();
            await Wait(()=>wave.IsKeyboardFocused&&Keyboard.Modifiers==ModifierKeys.None,"unmodified character key target");
            Check(Press(Key.A),"A shortcut consumed");
            await Wait(()=>app.CurrentQuick!=null&&Live.Preview,"original plays privately");
            var original=app.CurrentQuick;
            Check(!Live.Armed&&Live.Playing==0&&original.Start==0&&original.End==0&&original.Pan==0&&original.LiveSend==0,
                "full original, zero live instances");
            int first=app.QuickToken;
            Check(Press(Key.B),"B shortcut consumed");
            await Wait(()=>app.CurrentQuick!=null&&app.QuickToken!=first&&Live.Preview,"edited replaces original directly");
            var edit=app.CurrentQuick;
            Check(Math.Abs(edit.Start-.41)<.00001&&Math.Abs(edit.End-2.95)<.00001&&Math.Abs(edit.Pan-.35)<.00001&&
                edit.SceneVoice==-1&&edit.LiveSend==0&&Live.Playing==0&&!Live.Armed,"current edit, no scene or live send");
            QuickShot("comparison-active");
            Check(Press(Key.B),"repeat B to stop");await Wait(()=>!Live.Preview&&app.QuickToken==0,"repeat stops this comparison");
            Check(a.Focus(),"focus original");
            Press(Key.Space);
            await Wait(()=>app.CurrentQuick!=null&&Live.Preview,"Space activates focused button");
            Check(QuickButton("Stop comparison").Focus(),"stop button focus");Press(Key.Space);
            await Wait(()=>!Live.Preview,"explicit stop button");
            Check(b.Focus(),"focus edit");Press(Key.B);Press(Key.Escape);
            await Task.Delay(280);
            Check(openPanel==null&&app.QuickToken==0&&!Live.Preview,"Escape cancels pending comparison");
            OpenPad(source);await Task.Delay(100);
            Check(QuickButton("B · Edited").Focus(),"reopen comparison");
            await app.LockQuick();
            try{
                Press(Key.B);
                await Wait(()=>app.QuickToken!=0,"waiting for loader");
                ClosePanel();
            }finally{app.UnlockQuick();}
            await Task.Delay(300);
            Check(app.QuickToken==0&&!Live.Preview,"closing releases pending loader ownership");
            OpenPad(source);await Task.Delay(60);QuickButton("B · Edited").Focus();Press(Key.B);app.Stop();
            await Task.Delay(400);
            Check(app.QuickToken==0&&!Live.Preview,"global Stop prevents late playback");
            Check(await app.ArmAsync(true),"arm simulated route");
            await Wait(()=>Live.Armed,"synthetic output active");
            QuickButton("B · Edited").Focus();Press(Key.B);
            await Wait(()=>app.CurrentQuick!=null&&Live.Preview,"armed A/B stays on the preview route");
            await app.VerifyQuickIsolation();
            Check(Live.Playing==0&&Live.Voice==0&&source.Uses==0,"no play count or voice changes");
            var other=app.Pads.First(x=>x.Id!=source.Id&&x.Duration>1);
            app.Play(other,true);
            await Wait(()=>app.CurrentQuick?.Id==other.Id,"unrelated monitor preview takes ownership");
            ClosePanel();
            Check(app.CurrentQuick?.Id==other.Id,"closing editor leaves replacement preview alone");
            app.StopPreview();await Wait(()=>!Live.Preview,"stop unrelated cue");
            Check(app.Pads.Count==count&&app.QuickMedia==files&&app.QuickFingerprint()==saved,
                "no new pad, changed pad, or persistent audio asset");
        }
    }
}
