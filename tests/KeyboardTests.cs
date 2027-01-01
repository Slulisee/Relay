using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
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
using static Relay.KeyboardTrial;

namespace Relay
{
    internal static partial class KeyboardTrial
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
        static extern bool GetKeyboardState([Out] byte[] state);
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool SetKeyboardState([In] byte[] state);
        internal static readonly string Stage=AppDomain.CurrentDomain.BaseDirectory;
        static readonly string DesktopName="Relay_Keyboard_"+Guid.NewGuid().ToString("N");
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
            if(args.Length==1&&System.Text.RegularExpressions.Regex.IsMatch(args[0],"^Relay_Keyboard_[0-9a-f]{32}$")){
                using(report=new StreamWriter(output,false,new UTF8Encoding(false)){AutoFlush=true})Run(args[0]);
                return result;
            }
            // Never bind a thread that has created windows on another desktop.
            // Start the whole test worker on a private noninteractive desktop.
            desktop=CreateDesktop(DesktopName,IntPtr.Zero,IntPtr.Zero,0,0x87,IntPtr.Zero);
            if(desktop==IntPtr.Zero){Console.Error.WriteLine(new Win32Exception(Marshal.GetLastWin32Error()));return 1;}
            Child child=new Child();
            try{
                var startup=new Startup{Size=Marshal.SizeOf(typeof(Startup)),Desktop=DesktopName};
                string exe=typeof(KeyboardTrial).Assembly.Location;
                if(!CreateProcess(exe,new StringBuilder("\""+exe+"\" "+DesktopName),IntPtr.Zero,IntPtr.Zero,false,0x08000000,IntPtr.Zero,Stage,ref startup,out child))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
#if RELAY_ACCESS_LAYOUT
                const int timeout=240000; // Four languages and optional 192-DPI image encodes.
#else
                const int timeout=90000;
#endif
                if(WaitForSingleObject(child.Process,timeout)!=0)throw new TimeoutException("Private UI timed out.");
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
#if RELAY_ACCESS_LAYOUT
                WithKeyboardState(false,ExerciseAccessLayout);
#else
                WithKeyboardState(false,Exercise);
#endif
                Log("Checks "+Checks+", defects "+Defects);
                result=Defects==0?0:2;
            }catch(Exception e){Log(e.ToString());result=1;}
        }
        // Even a new private desktop can inherit held modifiers. Only change
        // the verified worker's input queue. Nested Shift gestures restore
        // the plain state before the next unmodified action.
        internal static void WithKeyboardState(bool shift,Action action){
            var saved=new byte[256];
            if(!GetKeyboardState(saved))throw new Win32Exception(Marshal.GetLastWin32Error());
            var keys=new byte[256];
            if(shift)keys[0x10]=keys[0xa0]=0x80; // VK_SHIFT and VK_LSHIFT
            try{
                if(!SetKeyboardState(keys))throw new Win32Exception(Marshal.GetLastWin32Error());
                action();
            }finally{
                if(!SetKeyboardState(saved))throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Exercise(){
            var root=Path.Combine(Stage,"library-"+Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("RELAY_DATA",root);
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            var engine=new Controller();
            MainWindow window=null;
            try{
                engine.Initialize(root,true);engine.Settings.Language="en";engine.Settings.GlobalKeys=false;
                engine.State.Note="Keyboard test fixture · no audio service";
                engine.Settings.MidiInput=engine.Settings.MidiLights="";engine.Settings.GamepadSlot=-1;
                window=new MainWindow(engine){
                    ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=0,Top=0,
                    Width=1152,Height=768,Topmost=false
                };
                window.Show();window.VerifyKeyboard();
                window.Close();window=null;
                foreach(int scale in new[]{1,2}){
                    window=new MainWindow(engine){ShowInTaskbar=false,Width=960,Height=540};
                    window.VerifyScale(scale);
                    window.Close();window=null;
                }
            }finally{
                window?.Close();engine.Shutdown();app.Shutdown();
            }
        }
    }

    public sealed partial class MainWindow
    {
        static void Pump(){
            var frame=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,(Action)(()=>frame.Continue=false));
            Dispatcher.PushFrame(frame);
        }
    }
}

namespace Relay
{
    // Test-only visual position. No loader, engine process or device connection.
    public partial class Controller
    {
        internal void ReadOnlyLibrary(bool enabled){
            var sql=typeof(Storage).GetMethod("Sql",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            sql.Invoke(db,new object[]{"PRAGMA query_only="+(enabled?"ON":"OFF"),new string[0]});
        }
        internal void PaintPosition(Pad p,int n){
            if(n<0){entries.Remove(-9);return;}
            entries[-9]=new Instance{Pad=p,Started=true,Token=-9,
                Transport=new TransportRow{Pad=p,Token=-9,Frames=1000,Position=n}};
        }
        internal bool Disconnected()=>!started&&engine==null&&loader==null&&audio==null&&!State.Attached&&
            !State.Armed&&!State.Preview&&entries.Count==0&&launching.Count==0;
    }
    public sealed partial class MainWindow
    {
        static IEnumerable<T> Descend<T>(DependencyObject root) where T:DependencyObject{
            if(root==null)yield break;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is T)yield return (T)child;
                foreach(var e in Descend<T>(child))yield return e;
            }
        }
        static AutomationPeer Peer(UIElement item)=>UIElementAutomationPeer.CreatePeerForElement(item);
        static string ReadName(UIElement item)=>item==null?"(no focus)":Peer(item)?.GetName()??"";
        static string Current()=>ReadName(Keyboard.FocusedElement as UIElement);
        static void Settle(){Pump();Pump();}
        bool Press(Key key){
            var focused=Keyboard.FocusedElement as UIElement;
            if(focused==null)throw new InvalidOperationException("No keyboard focus for "+key);
            var target=PresentationSource.FromVisual(focused);
            if(target==null||Window.GetWindow(focused)!=this)throw new InvalidOperationException("Focus outside the private test window");
            return RaiseKey(focused,target,key);
        }
        static bool RaiseKey(UIElement focused,PresentationSource target,Key key){
            bool handled=false;
            foreach(var pair in new[]{new[]{Keyboard.PreviewKeyDownEvent,Keyboard.KeyDownEvent},new[]{Keyboard.PreviewKeyUpEvent,Keyboard.KeyUpEvent}}){
                var ev=new KeyEventArgs(Keyboard.PrimaryDevice,target,Environment.TickCount,key){RoutedEvent=pair[0]};
                focused.RaiseEvent(ev);
                if(!ev.Handled){ev.RoutedEvent=pair[1];focused.RaiseEvent(ev);}
                if(pair[0]==Keyboard.PreviewKeyDownEvent)handled=ev.Handled;
            }
            Settle();
            return handled;
        }
        static void Invoke(Button button){
            var invoke=Peer(button)?.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
            if(invoke==null)throw new InvalidOperationException("No Invoke pattern for "+ReadName(button));
            invoke.Invoke();Settle();
        }
        void Audit(DependencyObject root,string area){
            var actions=Descend<Control>(root).Where(c=>c.IsVisible&&c.IsEnabled&&c.IsTabStop&&c.Focusable&&
                (c is Button||c is TextBox||c is Slider||c is ComboBox||c is CheckBox)).ToList();
            var unnamed=actions.Where(c=>String.IsNullOrWhiteSpace(ReadName(c))).ToArray();
            Log("UIA "+area+" · "+actions.Count+" actions");
            foreach(var item in unnamed){
                Log("  Unnamed "+item.GetType().Name+" text="+String.Join("/",Descend<TextBlock>(item).Select(t=>t.Text))+" tip="+item.ToolTip);
            }
            Check(actions.Count>0&&unnamed.Length==0,area+" actionable controls expose names");
            Check(actions.OfType<Button>().All(b=>Peer(b)?.GetPattern(PatternInterface.Invoke) is IInvokeProvider),
                area+" button peers expose Invoke");
            Check(actions.OfType<TextBox>().All(t=>Peer(t)?.GetPattern(PatternInterface.Value) is IValueProvider),
                area+" text fields expose Value");
            Check(actions.OfType<Slider>().All(t=>Peer(t)?.GetPattern(PatternInterface.RangeValue) is IRangeValueProvider),
                area+" sliders expose RangeValue");
        }
        List<UIElement> Traverse(FocusNavigationDirection direction){
            if(!find.Focus())throw new InvalidOperationException("Search refused focus");
            var list=new List<UIElement>();
            for(int i=0;i<200;i++){
                var current=Keyboard.FocusedElement as FrameworkElement;
                if(current==null||list.Contains(current)||Window.GetWindow(current)!=this)break;
                list.Add(current);
                bool moved=current.MoveFocus(new TraversalRequest(direction));
                Settle();if(!moved)break;
            }
            Log(direction+" traversal "+list.Count+" elements. Ends at "+Current());
            File.WriteAllLines(System.IO.Path.Combine(Stage,"focus-"+direction+".txt"),list.Select((item,index)=>
                (index+1)+"  "+item.GetType().Name+"  "+ReadName(item)),new UTF8Encoding(false));
            return list;
        }
        void CheckTraversal(){
            Audit(chrome,"Main board");
            var first=cells[0];
            Check(Peer(first.Body).GetAutomationControlType()==AutomationControlType.Button&&
                ReadName(first.Body).Contains(first.Pad.Name)&&ReadName(first.Cue).Contains("Private preview")&&
                ReadName(first.Edit)=="Pad menu for "+first.Pad.Name,"Distinct play, private cue and pad menu names");
            var forward=Traverse(FocusNavigationDirection.Next);
            var back=Traverse(FocusNavigationDirection.Previous);
            foreach(var ctrl in new UIElement[]{find,add,settingsBtn,setup,arm,mute,stop,monitor,first.Body,first.Cue,first.Edit}){
                if(!ctrl.IsVisible||!ctrl.IsEnabled){Log("Unavailable offline · "+ReadName(ctrl));continue;}
                Check(forward.Contains(ctrl)&&back.Contains(ctrl),"Next and Previous both reach "+ReadName(ctrl));
            }
            Check(forward.Contains(first.Body)&&forward.IndexOf(first.Body)<forward.IndexOf(first.Cue)&&
                forward.IndexOf(first.Cue)<forward.IndexOf(first.Edit),"Pad order is play, private cue and menu");
            bool before=S.Monitor;
            monitor.Focus();Press(Key.Return);
            Check(S.Monitor!=before,"Return activates focused monitor button");
            if(S.Monitor!=before)Invoke(monitor);
            Check(S.Monitor==before,"UIA Invoke restores monitor preference");
        }
        // Observe the actual WPF popup. Calling PadMenu directly would miss
        // an ellipsis accidentally wired to the editor or another pad.
        ContextMenu openedMenu;
        void ChooseFromPadMenu(int index,string action,bool withKeyboard){
            var button=cells[index].Edit;
            button.Focus();openedMenu=null;
            if(withKeyboard)Press(Key.Enter);else Invoke(button);
            var menu=openedMenu;
            bool visible=menu!=null&&menu.IsOpen&&menu.PlacementTarget==button;
            Check(visible&&openPanel==null&&app.Disconnected(),
                (withKeyboard?"Return":"UIA Invoke")+" opens the selected pad menu silently");
            if(!visible){if(openPanel!=null)ClosePanel();Settle();return;}
            var entries=menu.Items.OfType<MenuItem>().ToArray();
            var command=entries.FirstOrDefault(x=>x.Header as string==action);
            Check(command!=null&&entries.Count(x=>x.Header as string=="Edit pad   ·   F2")==1,
                "Pad menu offers "+action);
            if(command!=null){
                var invoke=Peer(command)?.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
                Check(invoke!=null,"Menu item exposes Invoke for "+action);
                invoke?.Invoke();Settle();
            }
            Check(!menu.IsOpen&&app.Disconnected(),"Menu action closes without playback · "+action);
            if(menu.IsOpen){menu.IsOpen=false;Settle();}
        }
        void CheckBoardJumps(){
            var originals=app.Pads.ToArray();
            int rows=0;
            void At(int index,string reason){
                Card c;
                bool focused=selected==index&&cells.TryGetValue(index,out c)&&c.Body.IsKeyboardFocused&&c.Pad==hits[index];
                double top=index/columns*cellHeight-viewport.VerticalOffset;
                Check(focused&&top>=-1&&top+cellHeight<=viewport.ViewportHeight+1,reason+" · "+index);
            }
            try{
                var template=originals[0];
                // A virtual grid, including a partial final row. Never start the host.
                for(int n=originals.Length;n<50000;n++){
                    var p=template.Clone();p.Id=n+500;p.Name="Jump "+n;
                    app.Pads.Add(p);
                }
                find.Focus();RefreshBoard(true);Settle();
                if(hits.Count!=50000)throw new Exception("Jump fixture did not load");
                rows=Math.Max(1,(int)Math.Floor(viewport.ViewportHeight/cellHeight));
                int page=rows*columns;
                FocusIndex(1);Settle();
                Press(Key.PageDown);At(1+page,"Page Down retains column and visible focus");
                if(cells.ContainsKey(1+page)&&cells[1+page].Body.IsKeyboardFocused){
                    Press(Key.PageUp);At(1,"Page Up returns to the first visible row");
                }
                FocusIndex(0);Settle();
                Press(Key.End);At(hits.Count-1,"End reaches last virtualized pad");
                FocusIndex(hits.Count-1);Settle();
                Press(Key.Home);At(0,"Home returns to first pad");
                FocusIndex(0);Settle();Press(Key.PageUp);At(0,"Page Up clamps to first pad");
                FocusIndex(hits.Count-1);Settle();Press(Key.PageDown);At(hits.Count-1,"Page Down clamps to last pad");
                FocusIndex(0);Settle();
                WithKeyboardState(true,()=>Press(Key.PageDown));
                At(page,"Shift+Page Down keeps visible focus");
                // Keep one full overscan row in the tree. Enter must reveal
                // the invisible action without even attempting a send.
                FocusIndex(0);Settle();
                viewport.ScrollToVerticalOffset(cellHeight+1);Settle();
                int before=messages.Count;
                Check(cells.ContainsKey(0)&&cells[0].Body.IsKeyboardFocused&&viewport.VerticalOffset>=cellHeight-1,
                    "Overscan retains a fully hidden focused card");
                if(cells.ContainsKey(0)&&cells[0].Body.IsKeyboardFocused){
                    var card=cells[0];
                    var parts=new UIElement[]{card.Body,card.Cue,card.Edit,card.Name};
                    Check(parts.All(x=>Peer(x).IsOffscreen()),"Automation identifies clipped pad actions and name");
                    Press(Key.Enter);At(0,"Enter brings the hidden pad back into view");
                    Check(parts.All(x=>!Peer(x).IsOffscreen()),"Automation identifies the revealed pad");
                    Check(messages.Count==before&&app.Disconnected(),"First Enter on hidden card is silent");
                }
                Check(cells.Count<=64&&app.Disconnected(),"Jumping keeps a bounded grid and never starts audio");
            }finally{
                find.Focus();
                app.Pads.RemoveRange(originals.Length,app.Pads.Count-originals.Length);
                RefreshBoard(true);Settle();
            }
            foreach(string role in new[]{"body","cue","menu"}){
                find.Focus();find.Text="Airlock";Settle();Press(Key.Down);
                var first=cells[0];int id=first.Pad.Id;
                if(role=="cue")first.Cue.Focus();
                if(role=="menu")first.Edit.Focus();
                Press(Key.Escape);
                Check(find.Text==""&&cells.Values.Any(c=>c.Pad?.Id==id&&
                    (role=="body"?c.Body:role=="cue"?c.Cue:c.Edit).IsKeyboardFocused),
                    "Escape retains the "+role+" of the same sound after clearing search");
            }
            find.Focus();find.Text="Airlock";Settle();Press(Key.Escape);
            Check(find.IsKeyboardFocused&&find.Text==""&&app.Disconnected(),"Escape in the search box keeps text focus");
        }
        void CheckVoiceStatus(){
            OpenStudio();Settle();
            var voices=Descend<Button>(openPanel).Where(b=>b.Parent is System.Windows.Controls.Primitives.UniformGrid).ToArray();
            int id=(int)favorites.First(b=>(int)b.Tag!=0).Tag;
            var pinned=favorites.First(b=>(int)b.Tag==id);
            var active=voices.Single(b=>ReadName(b).Split('·')[0].TrimEnd()==VoiceName(id));
            string name=ReadName(active);
            bool original=S.VoiceLock;
            try{
                void Status(string expected){
                    UpdateStatus(false);panelTick?.Invoke();Settle();
                    Check(Peer(active).GetItemStatus()==expected&&Peer(pinned).GetItemStatus()==expected&&
                        Peer(voices[0]).GetItemStatus()=="Not selected"&&ReadName(active)==name,
                        "Studio and favorite expose "+expected+" with stable names");
                }
                Live.Voice=id;Status("Selected");
                Live.Muted=true;Status("Muted");Live.Muted=false;
                Live.VoiceWaiting=true;Status("Speech muted");Live.VoiceWaiting=false;
                Live.Attached=Live.Armed=true; // Fixture state only. The controller was never started.
                Live.Voice=21;Live.Neural=2;S.VoiceLock=true;UpdateStatus(false);panelTick?.Invoke();
                var worker=voices.Single(b=>ReadName(b).Split('·')[0].TrimEnd()==VoiceName(21));
                Check(Peer(worker).GetItemStatus()=="Voice paused","Paused studio worker reports voice lock");
                var amount=Descend<Slider>(openPanel).First();
                Check(Peer(worker).IsOffscreen()&&!Peer(amount).IsOffscreen(),"Studio reports its initial visible controls");
                worker.Focus();Settle();
                Check(worker.IsKeyboardFocused&&!Peer(worker).IsOffscreen()&&Peer(amount).IsOffscreen(),
                    "Automation follows focus as the studio scrolls");
                S.VoiceLock=false;UpdateStatus(false);panelTick?.Invoke();
                Check(Peer(worker).GetItemStatus()=="Radio fallback","Unlock without voice change refreshes status");
            }finally{
                Live.Voice=Live.Neural=0;Live.Attached=Live.Armed=Live.VoiceWaiting=Live.Muted=false;S.VoiceLock=original;
                ClosePanel();UpdateStatus(true);Settle();
            }
        }
        void CheckResults(){
            var findValue=(IValueProvider)Peer(find).GetPattern(PatternInterface.Value);
            find.Focus();findValue.SetValue("Airlock");Settle();
            Check(hits.Count==1&&hits[0].Name=="Airlock"&&ReadName(cells[0].Body).Contains("Airlock"),"UIA search and recycled card name");
            find.Focus();bool jump=Press(Key.Down);
            Check(jump&&selected==0&&cells[0].Body.IsKeyboardFocused,"Down moves search focus to the result");
            bool cue=Press(Key.Space);
            Check(cue&&messages.Count>0&&messages[0].Contains("Connect an audio route first")&&app.Disconnected(),"Space routes to private preview guard");
            bool send=Press(Key.Enter);
            Check(send&&messages.Count>0&&messages[0].Contains("Open Audio setup")&&app.Disconnected(),"Enter routes to disarmed send guard");
            Press(Key.Escape);
            Check(find.Text==""&&hits.Count==8,"Escape clears the active search");
            find.Focus();Press(Key.Enter);Press(Key.Right);
            Check(selected==1&&cells[1].Body.IsKeyboardFocused,"Right arrow moves to next pad");
            Press(Key.Down);
            Check(selected==1+columns&&cells[1+columns].Body.IsKeyboardFocused,"Down arrow moves one grid row");
            Press(Key.Up);Press(Key.Left);
            Check(selected==0&&cells[0].Body.IsKeyboardFocused,"Up and Left return to the first pad");
            bool f2=Press(Key.F2);
            Check(f2&&openPanel!=null,"F2 opens editor");
            if(openPanel!=null){
                Audit(openPanel,"Editor");
                Log("Focus after F2 · "+Current());
                Check(openPanel.IsKeyboardFocusWithin,"Opening editor puts keyboard focus inside it");
                int before=messages.Count;
                Press(Key.Enter);Press(Key.Space);
                Check(messages.Count==before&&openPanel!=null&&openPanel.IsKeyboardFocusWithin,"Enter and Space after F2 avoid underlying play and preview");
                bool moved=((FrameworkElement)Keyboard.FocusedElement).MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                Check(moved&&openPanel.IsKeyboardFocusWithin,"Tab from editor heading reaches a panel control");
                var name=Descend<TextBox>(openPanel).First(t=>ReadName(t)=="Pad name");
                name.Focus();name.SelectAll();name.SelectedText="Keyboard proof";
                var save=Descend<Button>(openPanel).First(b=>ReadName(b)=="Save");
                var original=app.Pads[0].Name;
                var editor=openPanel;
                app.ReadOnlyLibrary(true);
                try{save.Focus();Press(Key.Enter);}
                finally{app.ReadOnlyLibrary(false);}
                Check(openPanel==editor&&name.Text=="Keyboard proof"&&app.Pads[0].Name==original&&
                    messages.Any(m=>m.Contains("Library unchanged")),"Rejected write keeps draft and original pad intact");
                save.Focus();Press(Key.Enter);
                Check(openPanel==null&&app.Pads[0].Name=="Keyboard proof","Keyboard editor save updates an isolated pad");
                Check(cells[0].Body.IsKeyboardFocused,"Save returns focus to the same pad after card recreation");
                if(openPanel!=null)ClosePanel();
                if(app.Pads[0].Name=="Keyboard proof")app.Undo();
                RefreshBoard(true);Settle();
            }
            ChooseFromPadMenu(0,"Edit pad   ·   F2",true);
            Check(openPanel!=null&&Current()=="Edit sound","Menu Edit opens the pad editor");
            if(openPanel!=null){
                var name=Descend<TextBox>(openPanel).First(t=>ReadName(t)=="Pad name");
                name.Focus();Press(Key.Escape);
                Check(openPanel==null,"Escape dismisses editor from its text field");
                Log("Focus after editor closes · "+Current());
                Check(cells[0].Edit.IsKeyboardFocused||cells[0].Body.IsKeyboardFocused,"Dismissal restores the invoking pad or menu button");
            }
            int target=hits[1].Id;
            ChooseFromPadMenu(1,"Keep ready",false);
            Check(openPanel!=null&&Current()=="Ready list"&&S.ReadyPads.SequenceEqual(new[]{target}),
                "Keep ready targets the second pad only");
            if(openPanel!=null)Press(Key.Escape);
            ChooseFromPadMenu(1,"Remove from ready list",true);
            Check(openPanel!=null&&S.ReadyPads.Count==0,"Pad menu removes the same reservation");
            if(openPanel!=null)Press(Key.Escape);
        }
        void CheckTransitions(){
            cells[1].Body.Focus();Press(Key.F2);
            var listenAsCaller=Descend<Button>(openPanel).First(b=>ReadName(b)=="Listen as caller");
            listenAsCaller.Focus();Press(Key.Enter);
            Check(openPanel.IsKeyboardFocusWithin&&Current()=="Listen as caller","Edit to caller, replacement panel receives focus");
            var back=Descend<Button>(openPanel).First(b=>ReadName(b)=="Back to edit");
            back.Focus();Press(Key.Enter);
            Check(openPanel.IsKeyboardFocusWithin&&Current()=="Edit sound","Caller back to Edit keeps panel focus");
            Press(Key.Escape);
            Check(cells[1].Body.IsKeyboardFocused,"Nested panels restore the original pad action");
            settingsBtn.Focus();Press(Key.Return);
            Check(openPanel.IsKeyboardFocusWithin&&Current()=="Mixer & preferences","Preferences gets initial focus");
            var appearance=Descend<Button>(openPanel).First(b=>ReadName(b)=="Appearance & language");
            appearance.Focus();Press(Key.Return);
            Check(openPanel.IsKeyboardFocusWithin&&Current()=="Appearance & language","Preferences to Appearance keeps panel focus");
            Press(Key.Escape);
            Check(settingsBtn.IsKeyboardFocused,"Escape from Appearance restores the header action");
            cells[0].Body.Focus();FocusIndex(1);OpenRoutes();Settle();
            Check(Current()=="Audio setup"&&openPanel.IsKeyboardFocusWithin,"Pending arrow navigation cannot steal route panel focus");
            Audit(openPanel,"Audio setup");
            Press(Key.Escape);
            Check(cells[0].Body.IsKeyboardFocused,"Route panel restores active board action");
            Width=900;Settle();
            ChooseFromPadMenu(0,"Edit pad   ·   F2",true);
            Check(!viewport.IsVisible&&openPanel!=null&&openPanel.IsKeyboardFocusWithin,"Narrow drawer replaces board and receives focus");
            if(openPanel!=null)Press(Key.Escape);
            Check(viewport.IsVisible&&cells[0].Edit.IsKeyboardFocused,"Narrow drawer restores board and menu focus");
            Width=1152;Settle();
            cells[0].Body.Focus();OpenPad(hits[0]);ClosePanel();OpenSettings();Settle();
            Check(Current()=="Mixer & preferences"&&openPanel.IsKeyboardFocusWithin,"Immediate replacement cancels old focus return");
            Press(Key.Escape);
            Check(cells[0].Body.IsKeyboardFocused,"Immediate replacement still remembers original pad");
        }
        void CheckAccessibleBoard(){
            Width=900;Settle();
            settingsBtn.Focus();Press(Key.Enter);find.Focus();
            var input=(IValueProvider)Peer(find).GetPattern(PatternInterface.Value);
            input.SetValue("___not_a_pad___");Settle();Press(Key.Down);
            Check(openPanel!=null&&find.IsKeyboardFocused&&hits.Count==0,"Empty search keeps narrow panel and search focus");
            input.SetValue("Airlock");Settle();Press(Key.Down);
            Check(openPanel==null&&viewport.IsVisible&&hits.Count==1&&cells[0].Body.IsKeyboardFocused,"Narrow search reveals result and focuses its action");
            find.Focus();input.SetValue("");Width=1152;Settle();
            var body=cells[0].Body;
            Invoke(selectPads);body.Focus();
            Check(ReadName(body).StartsWith("Select ")&&Peer(body).GetItemStatus()=="Not selected","Selection mode changes automation action before marking");
            Press(Key.Enter);
            Check(marked.Count==1&&ReadName(body).StartsWith("Deselect ")&&Peer(body).GetItemStatus()=="Selected"&&
                AutomationProperties.GetLiveSetting(selectedLabel)==AutomationLiveSetting.Polite,"Selected sound exposes state and live count");
            Invoke(body);
            Check(marked.Count==0&&Peer(body).GetItemStatus()=="Not selected"&&app.Disconnected(),"Invoke deselects without routing sound");
            body.Focus();Press(Key.Enter);
            cells[2].Body.Focus();
            WithKeyboardState(true,()=>Press(Key.Enter));
            Check(marked.SetEquals(hits.Take(3).Select(p=>p.Id))&&Peer(cells[1].Body).GetItemStatus()=="Selected"&&
                Keyboard.Modifiers==ModifierKeys.None&&app.Disconnected(),"Shift+Enter selects the inclusive range without playback");
            body.Focus();
            Press(Key.Escape);
            Check(!selecting&&ReadName(body).StartsWith("Play ")&&String.IsNullOrEmpty(Peer(body).GetItemStatus()),"Leaving selection restores play action and clears state");
            Check(body.IsKeyboardFocused,"Escape from a selected pad keeps the active pad focused");
            foreach(var key in new[]{Key.Enter,Key.Escape}){
                Invoke(selectPads);
                var done=Descend<Button>(selectionBar).Single(b=>ReadName(b)=="Done");
                done.Focus();Press(key);
                Check(!selecting&&selectPads.IsKeyboardFocused&&app.Disconnected(),
                    key+" from Done returns to the selection control without starting playback");
            }
            body.Focus();Press(Key.F2);
            var wave=Descend<Waveform>(openPanel).Single();
            wave.Focus();string before=ReadName(wave);Press(Key.Right);
            Check(wave.IsKeyboardFocused&&ReadName(wave)!=before&&Peer(wave).GetItemStatus().Contains("Start in seconds 0.01"),
                "Keyboard trim exposes precise endpoints through an automation peer");
            double end=wave.High;
            WithKeyboardState(true,()=>Press(Key.Left));
            Check(wave.IsKeyboardFocused&&wave.Low==.01&&Math.Abs(wave.High-(end-.01))<1e-8&&
                Peer(wave).GetItemStatus().EndsWith("End in seconds "+wave.High.ToString("0.#####",Ui.Inv))&&
                Keyboard.Modifiers==ModifierKeys.None,"Shift+Left trims only the end and announces its new value");
            var zoom=Descend<Button>(openPanel).First(b=>ReadName(b)=="1×");Invoke(zoom);
            Check(ReadName(zoom)=="2×"&&zoom.Content.ToString()==ReadName(zoom),"Zoom label follows displayed scale");
            Press(Key.Escape);
            left.Sample(.5);
            Check(ReadName(left).Contains("Left mic")&&Peer(left).GetItemStatus()=="-6 dBFS"&&
                new[]{left,right,sendMeter,cueMeter}.All(x=>Peer(x)!=null),"Four meters expose current values on demand");
            left.Sample(0);
            Check(Peer(left).GetItemStatus()=="No signal","Meter clears when signal ends");
            Check(AutomationProperties.GetLiveSetting(status)==AutomationLiveSetting.Polite&&
                AutomationProperties.GetLiveSetting(noticeBtn)==AutomationLiveSetting.Polite,"Transport and notices provide polite live regions");
        }
        void CheckLocalizedActions(){
            string[] labels={"Deselect ","Auswahl von ","Désélectionner ","Deseleccionar "};
            string[] menus={"Pad menu for ","Pad-Menü für ","Menu du pad ","Menú del pad "};
            int i=-1;
            foreach(var language in new[]{"en","de","fr","es"}){
                ++i;S.Language=language;Loc.Select(this,language);RefreshBoard(true);Settle();
                var c=cells[0];
                var literal=c.Pad.Clone();literal.Name="Save · Preview";
                BindCard(c,literal,0);UpdateTiles();
                Check(new[]{c.Body,c.Cue,c.Edit}.All(b=>ReadName(b).Contains(literal.Name))&&c.Name.Text==literal.Name,
                    "Names containing UI words and separators survive localization · "+language);
                Check(ReadName(c.Edit)==menus[i]+literal.Name&&c.Edit.ToolTip as string==ReadName(c.Edit),
                    "Translated pad menu preserves the exact sound name · "+language);
                SelectionMode(true);Mark(0,false);
                Check(ReadName(c.Body).StartsWith(labels[i])&&ReadName(c.Body).Contains(literal.Name),"Localized selection action · "+language);
                SelectionMode(false);
                foreach(int code in new[]{5,6,8,13}){
                    string retry=Storage.LibraryError(code);
                    string translated=Loc.Text(retry);
                    Message(retry);
                    Check(!String.IsNullOrWhiteSpace(translated)&&(language=="en"||translated!=retry)&&ReadName(noticeBtn).EndsWith(translated),
                        "Activity announces the translated storage error "+code+" · "+language);
                }
                const string warning="Choose the microphone channel before using a voice.";
                Message(warning);
                string text=Loc.Text(warning);
                Check(ReadName(noticeBtn).Contains(text),"Notice exposes its localized content · "+language);
                OpenActivity();Settle();
                Check(Descend<TextBlock>(openPanel).Any(x=>x.Text.EndsWith(text)),"Activity translates timestamped entries · "+language);
                ClosePanel();Settle();
            }
            S.Language="en";Loc.Select(this,"en");RefreshBoard(true);Settle();
        }
        void CheckMonitoring(){
            bool original=S.Monitor;
            S.QuickVoices=false;Layout();Settle();OpenSettings();Settle();
            var options=Descend<Button>(openPanel).Where(x=>x.IsVisible).ToList();
            var pads=options.FirstOrDefault(b=>ReadName(b)==(original?"Monitor on":"Monitor off"));
            Check(!voiceArea.IsVisible&&pads!=null&&options.Any(b=>ReadName(b)=="Listen · Off"),
                "Hidden shortcuts leave monitor and mic controls in Preferences");
            if(pads!=null){
                Invoke(pads);
                Check(S.Monitor!=original&&ReadName(pads)==(original?"Monitor off":"Monitor on"),"Preferences monitor announces changes");
                Invoke(pads);
            }
            ClosePanel();S.QuickVoices=true;Layout();Settle();
            Check(S.Monitor==original&&voiceArea.IsVisible&&ReadName(listen)=="Listen · Off","Shortcut monitoring state restored");
        }
        void CheckQuiet(){
            OpenAppearance();Settle();
            Audit(openPanel,"Appearance");
            var draw=Descend<Button>(openPanel).First(b=>ReadName(b).StartsWith("GPU drawing after restart"));
            Check(!S.GpuDrawing&&ReadName(draw).EndsWith("Off"),"Software drawing default");
            Invoke(draw);
            Check(S.GpuDrawing&&ReadName(draw).EndsWith("On"),"GPU preference exposed after UIA Invoke");
            Invoke(draw);
            var quiet=Descend<Button>(openPanel).First(b=>ReadName(b).StartsWith("Reduce motion"));
            Check(!S.QuietMotion&&ReadName(quiet).EndsWith("Off"),"Reduced motion default exposed");
            Invoke(quiet);
            Check(S.QuietMotion&&ReadName(quiet).EndsWith("On"),"Reduced motion state exposed after UIA Invoke");
            ClosePanel();Settle();
            var c=cells[0];
            try{
                app.PaintPosition(c.Pad,650);S.QuietMotion=false;UpdateTiles();
                double moving=c.Position.Width;
                S.QuietMotion=true;UpdateTiles();
                Check(moving>0&&c.Position.Width==0&&c.Name.Text.Contains("▶"),"Reduced motion hides the progress bar and retains the play symbol");
            }finally{app.PaintPosition(c.Pad,-1);UpdateTiles();}
        }
        internal void VerifyKeyboard(){
            EventManager.RegisterClassHandler(typeof(ContextMenu),ContextMenu.OpenedEvent,
                new RoutedEventHandler((sender,e)=>openedMenu=(ContextMenu)sender));
            Settle();
            Log("Board size "+chrome.ActualWidth+" x "+chrome.ActualHeight);
            Check(app.Disconnected()&&hits.Count==8,"Starter library, no audio links or processes");
            CheckTraversal();CheckBoardJumps();CheckVoiceStatus();CheckResults();CheckTransitions();CheckAccessibleBoard();CheckLocalizedActions();CheckMonitoring();CheckQuiet();
            Check(app.Disconnected()&&!S.GlobalKeys,"No connections, hotkeys or queued playback");
        }
    }
}

namespace Relay
{
    public sealed partial class MainWindow
    {
        const int W=960,H=540;
        static readonly Dictionary<string,Rect> referenceLayout=new Dictionary<string,Rect>();
        void LayoutTree(){
            for(int i=0;i<4;i++){
                chrome.Measure(new Size(W,H));chrome.Arrange(new Rect(0,0,W,H));chrome.UpdateLayout();
                Layout();UpdateStatus(false);Pump();
            }
        }
        void VerifyBounds(int scale,string panel,string id,FrameworkElement visual){
            string key=panel+"."+id;
            var bounds=visual.TransformToAncestor(chrome).TransformBounds(new Rect(0,0,visual.ActualWidth,visual.ActualHeight));
            if(scale==1)referenceLayout[key]=bounds;
            else{
                var old=referenceLayout[key];
                double delta=new[]{old.Left-bounds.Left,old.Top-bounds.Top,old.Right-bounds.Right,old.Bottom-bounds.Bottom}.Max(d=>Math.Abs(d));
                if(delta>2)Log("  Measured DIP change "+key+" "+delta.ToString("0.0"));
            }
            bool fits=visual.Visibility==Visibility.Visible&&bounds.Left>=-1&&bounds.Top>=-1&&bounds.Right<=W+1&&bounds.Bottom<=H+1&&
                bounds.Width>8&&bounds.Height>8;
            Check(fits,scale+"x "+key+" in bounds · "+Math.Round(bounds.X)+","+Math.Round(bounds.Y)+" "+Math.Round(bounds.Width)+"x"+Math.Round(bounds.Height));
        }
        void Snapshot(int scale,string panel){
            var bitmap=new RenderTargetBitmap(W*scale,H*scale,96*scale,96*scale,PixelFormats.Pbgra32);
            bitmap.Render(chrome);
            var file=System.IO.Path.Combine(Stage,panel+"-"+(100*scale)+".png");
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var f=File.Create(file))encoder.Save(f);
            using(var f=File.OpenRead(file)){
                var image=BitmapFrame.Create(f,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                Check(image.PixelWidth==W*scale&&image.PixelHeight==H*scale&&Math.Abs(image.DpiX-96*scale)<.25,scale+"x "+panel+" PNG dimensions and DPI");
            }
        }
        internal void VerifyScale(int scale){
            // A detached visual root can be assigned a real WPF layout DPI.
            // No display configuration, registry preferences or OS scaling changed.
            Content=null;
            VisualTreeHelper.SetRootDpi(chrome,new DpiScale(scale,scale));
            Layout();UpdateStatus(true);RefreshBoard(true);LayoutTree();
            Check(Math.Abs(VisualTreeHelper.GetDpi(chrome).PixelsPerInchX-96*scale)<.01&&
                  Math.Abs(VisualTreeHelper.GetDpi(find).PixelsPerInchY-96*scale)<.01,
                  scale+"x DPI on root and search textbox");
            Check(chrome.ActualWidth==W&&chrome.ActualHeight==H&&hits.Count==8,scale+"x 960 by 540 DIP board");
            VerifyBounds(scale,"board","route",setup);
            VerifyBounds(scale,"board","connect",arm);
            VerifyBounds(scale,"board","mute",mute);
            VerifyBounds(scale,"board","stop",stop);
            VerifyBounds(scale,"board","import",add);
            VerifyBounds(scale,"board","search",find);
            VerifyBounds(scale,"board","pad",cells[0].Body);
            VerifyBounds(scale,"board","cue",cells[0].Cue);
            VerifyBounds(scale,"board","menu",cells[0].Edit);
            Check(cells.Values.Where(c=>c.Pad!=null).All(c=>
                c.Name.ActualHeight>0&&c.Name.TransformToAncestor(c.Root).Transform(new Point(0,c.Name.ActualHeight)).Y<=c.Root.ActualHeight+1),
                scale+"x pad labels fit vertically");
            Snapshot(scale,"board");
            OpenRoutes();LayoutTree();
            VerifyBounds(scale,"route","close",Descend<Button>(openPanel).First(b=>ReadName(b).StartsWith("Close panel")));
            VerifyBounds(scale,"route","stop",stop);
            Snapshot(scale,"route");
            OpenPad(hits[0]);LayoutTree();
            VerifyBounds(scale,"editor","save",Descend<Button>(openPanel).First(b=>ReadName(b)=="Save"));
            VerifyBounds(scale,"editor","stop",stop);
            Check(panelScroll.ScrollableHeight>0,scale+"x editor can scroll to additional controls");
            Snapshot(scale,"editor");
            ClosePanel();
            Check(app.Disconnected(),scale+"x no engine activity");
        }
    }
}
