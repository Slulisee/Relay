using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Relay.KeyboardTrial;

namespace Relay
{
    // Use the same non-input desktop, process launcher and WPF event helpers
    // as KeyboardTests. Never call Controller.Start or use a physical device.
    internal static partial class KeyboardTrial
    {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern bool GetUserObjectInformation(IntPtr handle,int index,out int value,int bytes,out int used);
        static void ExerciseAccessLayout(){
            int input,used;
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),6,out input,4,out used)||input!=0)
                throw new InvalidOperationException("The private desktop receives input.");
            var application=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            EventManager.RegisterClassHandler(typeof(ContextMenu),ContextMenu.OpenedEvent,
                new RoutedEventHandler((sender,e)=>{
                    var menu=(ContextMenu)sender;
                    if(menu.PlacementTarget!=null&&Window.GetWindow(menu.PlacementTarget) is MainWindow window)
                        window.RememberAccessMenu(menu);
                }));
            try{
                foreach(string code in new[]{"en","de","fr","es"}){
                    string root=Path.Combine(Stage,"library-"+Guid.NewGuid().ToString("N"));
                    Environment.SetEnvironmentVariable("RELAY_DATA",root);
                    var app=new Controller();MainWindow window=null;
                    try{
                        app.Initialize(root,true);
                        var s=app.Settings;
                        s.Language=code;s.Theme=code=="de"||code=="es"?"Graphite":"Paper";
                        s.QuietMotion=true;s.GlobalKeys=false;s.MidiInput=s.MidiLights="";s.GamepadSlot=-1;
                        if(!app.Fake||!app.Disconnected())throw new Exception("Expected a disconnected simulator");
                        foreach(int width in new[]{1150,612}){
                            window=new MainWindow(app){
                                ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,
                                Left=0,Top=0,Width=width,Height=width==612?482:810,Topmost=false
                            };
                            window.Show();window.AccessKeyboard(code+" "+width);
                            if(width==612)window.CheckSmallWindow(code);
                            window.Close();window=null;
                        }
                        foreach(var size in new[]{new Size(612,482),new Size(960,540),new Size(1000,620),new Size(1150,810)}){
                            window=new MainWindow(app){ShowInTaskbar=false,Width=size.Width,Height=size.Height};
                            window.AccessScale(code,size);
                            window.Close();window=null;
                        }
                        Check(!s.GlobalKeys&&app.Disconnected(),code+" no audio, global keys or queued playback");
                    }finally{window?.Close();app.Shutdown();}
                }
            }finally{application.Shutdown();}
        }
    }

    public sealed partial class MainWindow
    {
        static bool Shown(DependencyObject item){
            for(var node=item;node!=null;node=VisualTreeHelper.GetParent(node))
                if(node is UIElement element&&element.Visibility!=Visibility.Visible)return false;
            return true;
        }
        static Rect BoundsIn(FrameworkElement child,Visual root){
            return child.TransformToAncestor(root).TransformBounds(new Rect(0,0,child.ActualWidth,child.ActualHeight));
        }
        bool InViewport(FrameworkElement item){
            var root=panelScroll.IsAncestorOf(item)?(FrameworkElement)panelScroll:openPanel;
            var r=BoundsIn(item,root);
            return r.Width>=12&&r.Height>=12&&r.Left>=-1&&r.Right<=root.ActualWidth+1&&
                r.Top>=-1&&r.Bottom<=root.ActualHeight+1;
        }
        Button AccessButton(string text){
            return Descend<Button>(openPanel).FirstOrDefault(b=>Shown(b)&&ReadName(b)==Loc.Text(text));
        }
        bool WalkTo(UIElement target,FocusNavigationDirection direction){
            if(target==null)return false;
            var seen=new HashSet<UIElement>();
            while(Keyboard.FocusedElement is UIElement current&&seen.Add(current)&&seen.Count<120){
                if(current==target)return true;
                if(Window.GetWindow(current)!=this||!current.MoveFocus(new TraversalRequest(direction)))break;
                Settle();
            }
            return false;
        }
        internal void RememberAccessMenu(ContextMenu menu){openedMenu=menu;}
        void CheckStops(string tag,int minimum=5){
            var targets=Descend<Button>(openPanel).Where(b=>b.IsVisible&&b.IsEnabled&&b.Focusable&&b.IsTabStop).ToArray();
            foreach(var dir in new[]{FocusNavigationDirection.Next,FocusNavigationDirection.Previous}){
                if(!panelTitle.Focus())throw new Exception("Panel title refused focus");
                var hits=new HashSet<UIElement>();var outside=new List<string>();
                while(Keyboard.FocusedElement is UIElement current&&hits.Add(current)&&hits.Count<=150){
                    if(current is Button b&&targets.Contains(b)&&!InViewport(b)){
                        var r=BoundsIn(b,panelScroll);
                        outside.Add(ReadName(b)+" y="+Math.Round(r.Top)+".."+Math.Round(r.Bottom)+"/"+Math.Round(panelScroll.ActualHeight));
                    }
                    if(Window.GetWindow(current)!=this||!current.MoveFocus(new TraversalRequest(dir)))break;
                    Settle();
                }
                var absent=targets.Where(t=>!hits.Contains(t)).Select(t=>ReadName(t)).ToArray();
                Check(targets.Length>=minimum&&absent.Length==0,tag+" "+dir+" reaches "+targets.Length+" enabled buttons "+String.Join(", ",absent));
                Check(outside.Count==0,tag+" "+dir+" focused controls in view "+String.Join(", ",outside));
            }
        }
        void CheckPages(string tag){
            panelScroll.ScrollToTop();Settle();
            for(int i=0;i<48&&panelScroll.VerticalOffset+1<panelScroll.ScrollableHeight;i++){
                double old=panelScroll.VerticalOffset;
                Press(Key.PageDown);
                if(panelScroll.VerticalOffset<=old+.01)break;
            }
            Check(panelScroll.VerticalOffset+1>=panelScroll.ScrollableHeight,tag+" Page Down reaches last paragraph "+
                Math.Round(panelScroll.VerticalOffset)+"/"+Math.Round(panelScroll.ScrollableHeight)+" focus="+Current());
            panelScroll.ScrollToBottom();Settle();
            for(int i=0;i<48&&panelScroll.VerticalOffset>1;i++)Press(Key.PageUp);
            Check(panelScroll.VerticalOffset<=1,tag+" Page Up returns to start");
            if(panelTitle.IsKeyboardFocused){
                Press(Key.End);bool end=panelScroll.VerticalOffset+1>=panelScroll.ScrollableHeight;
                Press(Key.Home);
                Check(end&&panelTitle.IsKeyboardFocused&&panelScroll.VerticalOffset<=1,tag+" End and Home preserve title focus");
            }
        }
        void CheckPicker(string tag,Button button){
            int before=S.Channel;
            openedMenu=null;
            Press(Key.Enter);
            var menu=openedMenu;
            bool visible=menu!=null&&menu.IsOpen&&menu.IsVisible&&menu.PlacementTarget==button;
            Check(visible,tag+" Return opens Voice input choices");
            if(!visible)return;
            try{
                // A popup on a non-input desktop may refuse native capture even
                // when opened correctly. Exercise the actual row's Return handler
                // directly. Do not claim arrow navigation was tested.
                Log(tag+" native menu focus="+menu.IsKeyboardFocusWithin+" · targeting menu row directly");
                string item=Loc.Text(Channels[1]);
                var choice=menu.Items.OfType<MenuItem>().SingleOrDefault(row=>row.Header as string==item);
                bool selected=choice!=null&&choice.IsVisible&&choice.IsEnabled&&choice.Focusable&&
                    PresentationSource.FromVisual(choice) is PresentationSource source&&RaiseKey(choice,source,Key.Enter);
                Check(selected&&!menu.IsOpen&&ReadName(button).Contains(item)&&before==S.Channel,
                    tag+" targeted Return edits only the draft · "+ReadName(button));
                Check(button.IsKeyboardFocused&&InViewport(button),tag+" picker regains focus");
            }finally{if(menu.IsOpen){menu.IsOpen=false;Settle();}}
        }
        internal void AccessKeyboard(string tag){
            Settle();
            if(!IsActive||!app.Disconnected()||!find.Focus())throw new Exception("No focus on hidden window");
            Check(S.QuietMotion&&hits.Count==8,tag+" reduced motion and generated library");
            var card=cells[0];
            try{
                app.PaintPosition(card.Pad,650);UpdateTiles();
                Check(card.Position.Width==0&&card.Name.Text.Contains("▶"),tag+" reduced motion keeps playing label and suppresses progress");
            }finally{app.PaintPosition(card.Pad,-1);UpdateTiles();}
            Press(Key.F1);
            Check(panelTitle?.IsKeyboardFocused==true&&Current()==Loc.Text("Quick guide"),tag+" F1 focuses guide title");
            if(openPanel==null)throw new Exception("F1 did not open guide");
            CheckPages(tag+" guide title");
            CheckStops(tag+" guide");
            panelTitle.Focus();
            bool handbook=WalkTo(AccessButton("Search handbook"),FocusNavigationDirection.Next);
            Check(handbook,tag+" Tab reaches handbook");
            if(handbook){
                CheckPages(tag+" handbook button");
                Press(Key.Enter);
                Check(openPanel!=null&&openPanel.IsKeyboardFocusWithin&&Keyboard.FocusedElement is TextBox&&
                    Current()==Loc.Text("Search handbook"),tag+" Return lands in handbook search · "+Keyboard.FocusedElement?.GetType().Name+" "+Current()+" inputs="+Descend<TextBox>(openPanel).Count());
            }
            Press(Key.Escape);
            Check(openPanel==null&&find.IsKeyboardFocused,tag+" Escape returns from help to search");
            foreach(bool windows in new[]{false,true}){
                S.Standalone=windows;
                string route=tag+(windows?" Windows":" Potato");
                find.Focus();Press(Key.F1);
                bool tab=WalkTo(AccessButton("Audio setup"),FocusNavigationDirection.Next);
                Check(tab,route+" reaches setup from F1 with Tab");
                if(!tab){Press(Key.Escape);continue;}
                Press(Key.Return);
                Check(panelTitle?.IsKeyboardFocused==true&&Current()==Loc.Text("Audio setup"),route+" Return focuses setup title");
                if(openPanel==null)throw new Exception("No setup panel");
                CheckPages(route+" title");
                CheckStops(route);
                panelTitle.Focus();
                var picker=Descend<Button>(openPanel).FirstOrDefault(x=>ReadName(x).StartsWith(Loc.Text("Voice input")));
                bool reachable=WalkTo(picker,FocusNavigationDirection.Next);
                Check(reachable&&InViewport(picker),route+" Voice input receives visible focus");
                if(reachable){
                    CheckPicker(route,picker);
                    if(picker.IsKeyboardFocused)CheckPages(route+" input");
                }
                Press(Key.Escape);
                Check(find.IsKeyboardFocused&&openPanel==null,route+" Escape restores original focus");
                find.Focus();Press(Key.F1);
                bool sound=WalkTo(AccessButton("Soundcheck"),FocusNavigationDirection.Next);
                Check(sound,route+" reaches Soundcheck from F1 with Tab");
                if(!sound){Press(Key.Escape);continue;}
                Press(Key.Return);
                Check(panelTitle?.IsKeyboardFocused==true&&Current()==Loc.Text("Soundcheck"),route+" Return focuses Soundcheck title");
                CheckPages(route+" Soundcheck title");
                CheckStops(route+" Soundcheck",3);
                panelTitle.Focus();
                if(WalkTo(AccessButton("Audio setup"),FocusNavigationDirection.Next))Press(Key.Return);
                Check(panelTitle?.IsKeyboardFocused==true&&Current()==Loc.Text("Audio setup"),route+" Soundcheck returns to setup");
                Press(Key.Escape);
                Check(find.IsKeyboardFocused&&openPanel==null,route+" Escape returns from nested panel to search");
            }
            S.Standalone=false;
            Check(app.Disconnected()&&S.QuietMotion,tag+" keyboard checks remain offline");
        }
        internal void CheckSmallWindow(string tag){
            // The window size includes Windows chrome. Use the actual client
            // viewport for assertions and send no commands to an audio device.
            Width=640;Height=390;Settle();
            var card=cells[0];
            bool focused=card.Body.Focus();Settle();
            var pad=BoundsIn(card.Root,viewport);
            Check(ActualHeight<420&&focused&&card.Body.IsKeyboardFocused&&pad.Top>=-1&&pad.Bottom<=viewport.ActualHeight+1,
                tag+" small window shows the whole focused first pad");
            SelectionMode(true);OpenRoutes();Settle();
            Check(panelScroll.ViewportHeight>=40,tag+" selection leaves room for route controls");
            ClosePanel();Settle();
            Check(selectionBar.IsVisible,tag+" selection returns on closing setup");
            SelectionMode(false);
            OpenPad(hits[0]);Settle();
            var save=AccessButton("Save");
            bool active=save!=null&&save.Focus();Settle();
            Check(active&&InViewport(save)&&panelScroll.ViewportHeight>=40,tag+" small editor exposes Save and its form");
            Height=780;Settle();
            Check(save?.IsKeyboardFocused==true&&InViewport(save)&&!panelScroll.IsAncestorOf(save),tag+" Save keeps focus when docked");
            Height=390;Settle();
            Check(save?.IsKeyboardFocused==true&&InViewport(save)&&panelScroll.IsAncestorOf(save),tag+" Save follows focus into the form");
            ClosePanel();Settle();
            Check(find.IsVisible&&stop.IsVisible&&mute.IsVisible&&app.Disconnected(),tag+" search and emergency controls remain visible");
        }
        void CheckActionLabel(string tag,FrameworkElement region,string key){
            var action=Descend<Button>(region).FirstOrDefault(b=>Shown(b)&&ReadName(b)==Loc.Text(key));
            var text=action==null?null:Descend<TextBlock>(action).FirstOrDefault(t=>Shown(t)&&t.Text==Loc.Text(key));
            if(text==null){Check(false,tag+" missing "+key);return;}
            var r=BoundsIn(text,action);
            var line=new FormattedText(text.Text,CultureInfo.CurrentUICulture,text.FlowDirection,
                new Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch),text.FontSize,text.Foreground,
                VisualTreeHelper.GetDpi(text).PixelsPerDip);
            Check(r.Left>=-1&&r.Right<=action.ActualWidth+1&&line.Width<=text.ActualWidth+2,tag+" readable "+text.Text);
        }
        void AccessLayout(Size size){
            for(int i=0;i<4;i++){
                chrome.Measure(size);chrome.Arrange(new Rect(size));chrome.UpdateLayout();
                Layout();UpdateStatus(false);panelTick?.Invoke();Pump();
            }
        }
        void AccessPanel(string tag,Size size){
            // The panel is new. Propagate DPI through its entire detached tree
            // before measuring. No monitor, system or account settings change.
            VisualTreeHelper.SetRootDpi(chrome,new DpiScale(1,1));
            VisualTreeHelper.SetRootDpi(chrome,new DpiScale(2,2));
            AccessLayout(size);
            Check(Math.Abs(VisualTreeHelper.GetDpi(panelTitle).PixelsPerInchX-192)<.1&&
                Math.Abs(VisualTreeHelper.GetDpi(find).PixelsPerInchY-192)<.1,tag+" 200% reaches header and panel "+VisualTreeHelper.GetDpi(find).PixelsPerInchY+"/"+VisualTreeHelper.GetDpi(panelTitle).PixelsPerInchX);
            var buttons=Descend<Button>(openPanel).Where(Shown).ToArray();
            var failed=new List<string>();
            if(panelTitle.Text==Loc.Text("Audio setup")&&Live.Attached){
                Check(AccessButton("Disconnect")?.IsEnabled==true&&AccessButton("Apply route")?.IsEnabled==true,
                    tag+" attached snapshot exposes Disconnect and Apply route");
            }
            foreach(var button in buttons){
                var label=ReadName(button);
                if(label.Length==0||Peer(button)?.GetPattern(PatternInterface.Invoke)==null)
                    failed.Add("no name or Invoke "+label);
                if(button.ActualWidth<32||button.ActualHeight<32)failed.Add("undersized "+label);
                if(!panelScroll.IsAncestorOf(button)&&!InViewport(button))failed.Add("fixed action "+label);
                foreach(var text in Descend<TextBlock>(button).Where(Shown)){
                    var r=BoundsIn(text,button);
                    if(r.Left<-.75||r.Right>button.ActualWidth+.75||r.Bottom>button.ActualHeight+.75||r.Top<-.75)
                        failed.Add(label+" text x="+Math.Round(r.Left)+".."+Math.Round(r.Right)+" in "+Math.Round(button.ActualWidth));
                    if(text.TextWrapping==TextWrapping.NoWrap&&text.Text.Length>0){
                        var line=new FormattedText(text.Text,CultureInfo.CurrentUICulture,text.FlowDirection,
                            new Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch),text.FontSize,text.Foreground,
                            VisualTreeHelper.GetDpi(text).PixelsPerDip);
                        if(line.Width>text.ActualWidth+2)failed.Add(label+" trimmed "+Math.Round(line.Width)+">"+Math.Round(text.ActualWidth));
                    }
                }
            }
            Check(buttons.Length>=5&&failed.Count==0,tag+" "+buttons.Length+" button names, sizes and labels "+String.Join(" | ",failed));
            Check(panelScroll.ViewportHeight>=40,tag+" scroll viewport "+Math.Round(panelScroll.ViewportHeight)+" DIP");
#if RELAY_ACCESS_FRAMES
            var bitmap=new RenderTargetBitmap((int)size.Width*2,(int)size.Height*2,192,192,PixelFormats.Pbgra32);
            bitmap.Render(chrome);
            string path=Path.Combine(Stage,tag+".png");
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var f=File.Create(path))png.Save(f);
            using(var f=File.OpenRead(path)){
                var image=BitmapFrame.Create(f,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                Check(image.PixelWidth==size.Width*2&&image.PixelHeight==size.Height*2&&Math.Abs(image.DpiX-192)<.1,
                    tag+" reopened 192 DPI screenshot");
            }
#endif
            ClosePanel();
        }
        internal void AccessScale(string code,Size size){
            Content=null;
            VisualTreeHelper.SetRootDpi(chrome,new DpiScale(2,2));
            string tag=code+"-"+size.Width+"-";
            Layout();UpdateStatus(true);RefreshBoard(true);AccessLayout(size);
            if(size.Width==1150){
                CheckActionLabel(tag,sidebar,"Setlists");
                OpenStudio();AccessLayout(size);
                CheckActionLabel(tag,openPanel,"Pin favorite voices");ClosePanel();
                OpenSettings();AccessLayout(size);
                CheckActionLabel(tag,openPanel,"Setlists");ClosePanel();
            }
            OpenGuide();AccessPanel(tag+"guide",size);
            var initial=Live;
            try{
                foreach(bool windows in new[]{false,true}){
                    S.Standalone=windows;
                    string route=tag+(windows?"windows":"potato");
                    // Render an attached status snapshot only. No engine exists.
                    app.State=new State{Simulated=true,Phase="attached",Attached=true,Rate=48000,Frames=256,Note="Simulation"};
                    UpdateStatus(true);
                    OpenRoutes();AccessPanel(route,size);
                    OpenSoundcheck();AccessPanel(route+"-check",size);
                }
            }finally{app.State=initial;S.Standalone=false;}
        }
    }
}
