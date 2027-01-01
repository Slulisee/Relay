using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        Border openPanel;
        UIElement panelOpener;
        int openerPad,openerPart,panelGeneration;
        internal event Action ShortcutFocusChanged;
        bool grabbing;
        bool keyGrab {
            get{return grabbing;}
            set{if(grabbing==value)return;grabbing=value;ShortcutFocusChanged?.Invoke();}
        }
        Action panelTick,panelCleanup;
        TextBlock panelTitle;
        DockPanel panelFrame;
        ScrollViewer panelScroll;
        const string AudioFilter="Audio and video|*.wav;*.aif;*.aiff;*.mp3;*.mp4;*.m4a;*.m4v;*.aac;*.flac;*.opus;*.ogg;*.wma;*.mov;*.webm;*.mkv|All files|*.*";
        const string PackFilter="Relay pack|*.relaypack;*.zip|All files|*.*";
        static readonly string[] Channels={"Original stereo · no voice processing","Left mic","Right mic","Both channels · mono sum"};
        static string Pct(double x){return x.ToString("0%",Inv);}
        static string Db(double x){return x.ToString("+0.#;-0.#;0",Inv)+" dB";}
        static string Semitones(double x){return x.ToString("+0.#;-0.#;0",Inv)+" st";}
        static string Ms(double x){return x.ToString("0.#",Inv)+" ms";}
        bool Confirm(string message)
        {
            return MessageBox.Show(this,Loc.Text(message),"Relay",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK;
        }
        void Prompt(string title,string name,string text,Action<string> receive)
        {
            var w=new Window{Title=Loc.Text(title),Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                ResizeMode=ResizeMode.NoResize,Width=394,SizeToContent=SizeToContent.Height,ShowInTaskbar=false};
            Chrome(w);
            var input=Entry(text,name);input.MaxLength=80;
            var save=Btn("Save",()=>{if(!String.IsNullOrWhiteSpace(input.Text))w.DialogResult=true;},null,Mint,MintInk);
            save.IsDefault=true;
            var cancel=Btn("Cancel",()=>w.DialogResult=false);cancel.IsCancel=true;
            w.Content=Space(Col(Label(name),Field(input),Space(Pair(cancel,save),0,20)),20,12,20,20);
            w.Loaded+=(s,e)=>{input.Focus();input.SelectAll();};
            if(w.ShowDialog()==true)receive(input.Text.Trim());
        }
        void ImportFiles()
        {
            var picker=new OpenFileDialog{Title=Loc.Text("Add sounds"),Filter=AudioFilter,Multiselect=true};
            if(picker.ShowDialog(this)==true)app.Import(picker.FileNames);
        }
        void ImportFolder()
        {
            using(var f=new System.Windows.Forms.FolderBrowserDialog{Description=Loc.Text("Choose a folder of sounds"),ShowNewFolderButton=false})
                if(f.ShowDialog()==System.Windows.Forms.DialogResult.OK)app.Import(new[]{f.SelectedPath});
        }
        void PasteFiles()
        {
            try
            {
                if(Clipboard.ContainsFileDropList())app.Import(Clipboard.GetFileDropList().Cast<string>().ToArray());
                else Message("Copy files in Explorer, then use Ctrl+V here.");
            }
            catch(Exception e){Message("Cannot read the clipboard. "+e.Message);}
        }
        void ExportPack(){OpenPackReview(app.Search(""));}
        void ImportPack()
        {
            var f=new OpenFileDialog{Filter=PackFilter,Multiselect=false};
            if(f.ShowDialog(this)==true)app.ImportPack(f.FileName);
        }
        void ExportClip(Pad p)
        {
            var invalid=System.IO.Path.GetInvalidFileNameChars();
            var f=new SaveFileDialog{FileName=new string(p.Name.Select(ch=>invalid.Contains(ch)?'_':ch).ToArray()),Filter="Wave audio|*.wav",DefaultExt=".wav",OverwritePrompt=true};
            if(f.ShowDialog(this)==true)app.ExportClip(p,f.FileName);
        }
        void Relink(Pad p)
        {
            var f=new OpenFileDialog{Title=Loc.Text("Relink")+" “"+p.Name+"”",Filter=AudioFilter};
            if(f.ShowDialog(this)==true){ClosePanel();app.Relink(p,f.FileName);}
        }
        void LayoutPanel()
        {
            if(viewport==null)return;
            if(selectionBar!=null)Ui.Show(selectionBar,selecting&&(openPanel==null||chrome.ActualHeight>=530));
            bool small=WindowWidth()<1000;
            Ui.Show(viewport,openPanel==null||!small);
            if(openPanel==null){body.ColumnDefinitions[1].Width=new GridLength(0);return;}
            var width=body.ActualWidth>0?body.ActualWidth:ActualWidth;
            body.ColumnDefinitions[1].Width=small?new GridLength(1,GridUnitType.Star):new GridLength(Math.Min(506,Math.Max(415,width*.398)));
            body.ColumnDefinitions[0].Width=small?new GridLength(0):new GridLength(1,GridUnitType.Star);
        }
        void CleanupPanel()
        {
            keyGrab=false;panelTick=null;
            var cleanup=panelCleanup;panelCleanup=null;cleanup?.Invoke();
        }
        void RememberPanelOpener()
        {
            // A replacement panel (for example Edit -> Listen as caller)
            // returns to the original board action, never to a detached child.
            if(openPanel!=null&&openPanel.IsKeyboardFocusWithin)return;
            var origin=Keyboard.FocusedElement as UIElement;
            if(origin==null||origin==this||Window.GetWindow(origin)!=this)return;
            panelOpener=origin;openerPad=openerPart=0;
            foreach(var c in cells.Values){
                if(c.Pad==null||!c.Root.IsKeyboardFocusWithin)continue;
                openerPad=c.Pad.Id;
                openerPart=c.Edit.IsKeyboardFocusWithin?2:c.Cue.IsKeyboardFocusWithin?1:0;
                break;
            }
        }
        void ReturnPanelFocus(int version)
        {
            if(version!=panelGeneration||openPanel!=null)return;
            var target=panelOpener;
            panelOpener=null;
            // Saving, sorting or resizing may have recycled the old control.
            // Resolve by pad identity to avoid focusing another sound.
            if(openerPad!=0){
                var c=cells.Values.FirstOrDefault(x=>x.Pad?.Id==openerPad);
                target=openerPart==2?c?.Edit:openerPart==1?c?.Cue:c?.Body;
                openerPad=openerPart=0;
            }
            if(!IsActive||!IsVisible||compact)return;
            var current=Keyboard.FocusedElement as UIElement;
            if(current!=null&&current!=this&&current.IsVisible)return;
            if(target==null||!target.IsVisible||!target.IsEnabled||!target.Focus())find.Focus();
        }
        void ClosePanel(){RemovePanel(true);}
        void RemovePanel(bool restore)
        {
            bool returnFocus=restore&&openPanel!=null&&openPanel.IsKeyboardFocusWithin;
            int version=++panelGeneration;
            CleanupPanel();
            if(openPanel!=null)body.Children.Remove(openPanel);
            openPanel=null;panelFrame=null;panelScroll=null;
            body.ColumnDefinitions[0].Width=new GridLength(1,GridUnitType.Star);
            LayoutPanel();
            if(returnFocus)Dispatcher.BeginInvoke(DispatcherPriority.Loaded,(Action)(()=>ReturnPanelFocus(version)));
            else if(restore){panelOpener=null;openerPad=openerPart=0;}
        }
        StackPanel PanelView(string title)
        {
            RememberPanelOpener();
            if(compact)ToggleCompact();
            RemovePanel(false);
            int version=panelGeneration;
            panelFrame=new DockPanel();
            panelTitle=T(title,20,Ink,true);
            // Give the new panel a named, non-actionable keyboard landing
            // point. Return and Space must not activate a pad behind the editor.
            panelTitle.Focusable=true;
            KeyboardNavigation.SetIsTabStop(panelTitle,false);
            Ui.Name(panelTitle,title);
            var close=Btn("",ClosePanel,"close",Clear,Muted,"Close panel  ·  Escape");
            Ui.Dock(panelFrame,Space(Split(panelTitle,close),16,6,6,6));
            var content=Space(Col(),16,0,16,14);
            panelScroll=new ScrollViewer{Content=Col(content),Focusable=false,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            // The initial focus is on a fixed heading outside the scroll viewer.
            // Let readers page through help without first tabbing to an action.
            panelTitle.KeyDown+=(sender,e)=>{
                if(sender!=panelTitle||panelScroll==null||Keyboard.Modifiers!=ModifierKeys.None)return;
                switch(e.Key){
                    case Key.PageDown:panelScroll.PageDown();break;
                    case Key.PageUp:panelScroll.PageUp();break;
                    case Key.Home:panelScroll.ScrollToTop();break;
                    case Key.End:panelScroll.ScrollToBottom();break;
                    default:return;
                }
                e.Handled=true;
            };
            panelFrame.Children.Add(panelScroll);
            openPanel=Box(panelFrame,Sheet,0,14,Line);openPanel.Margin=new Thickness(3,0,23,4);
            Put(body,openPanel,1);LayoutPanel();
            if(IsActive&&IsVisible)panelTitle.Focus();
            Dispatcher.BeginInvoke((Action)(()=>{
                if(version!=panelGeneration||openPanel==null)return;
                panelScroll.ScrollToTop();
                if(IsActive&&IsVisible&&!openPanel.IsKeyboardFocusWithin&&
                    (Keyboard.FocusedElement==null||Keyboard.FocusedElement==this||Keyboard.FocusedElement==panelOpener))
                    panelTitle.Focus();
            }));
            return content;
        }
        void Footer(UIElement controls)
        {
            var box=Box(controls,Sheet,0,13);box.Padding=new Thickness(15,9,15,12);
            DockPanel.SetDock(box,System.Windows.Controls.Dock.Bottom);
            // Keep short action rows fixed. If the editor, voice lab or other
            // multi-line actions crowd out the form, scroll them with it.
            // Their host stays separate from content that a panel may rebuild.
            var frame=panelFrame;
            var flow=(StackPanel)panelScroll.Content;
            var heading=(FrameworkElement)frame.Children[0];
            bool scrolling=false;
            SizeChangedEventHandler fit=(sender,e)=>{
                if(frame!=panelFrame||frame.ActualHeight<=0||box.ActualHeight<=0)return;
                double available=frame.ActualHeight-heading.DesiredSize.Height-box.ActualHeight;
                if(scrolling?available<56:available>=46)return;
                var focused=box.IsKeyboardFocusWithin?Keyboard.FocusedElement as UIElement:null;
                if(scrolling){flow.Children.Remove(box);frame.Children.Insert(1,box);}
                else{frame.Children.Remove(box);flow.Children.Add(box);}
                scrolling=!scrolling;
                if(focused!=null&&IsActive)focused.Focus();
            };
            frame.SizeChanged+=fit;box.SizeChanged+=fit;
            frame.Children.Insert(1,box);
        }
        void Add(StackPanel panel,FrameworkElement child,double before=10)
        {
            child.Margin=new Thickness(child.Margin.Left,before,child.Margin.Right,child.Margin.Bottom);
            panel.Children.Add(child);
        }
        void Section(StackPanel panel,string title)
        {
            Add(panel,new Border{Height=1,Background=B(Line)},17);
            Add(panel,T(title,15,Ink,true),13);
        }
        StackPanel Labeled(string title,UIElement child){return Col(Label(title),child);}
        Button Pick(string label,List<string> options,string initial,Action<string> setter)
        {
            var b=Btn("",null,null,Bg,Ink,label);
            b.BorderBrush=B(Line);b.Padding=new Thickness(11,0,11,0);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            var text=T(initial??"",14,Ink);
            b.Content=Split(text,Space(Icon("down",Muted,15),7));
            Action refreshChoice=()=>{Ui.Name(b,label+" · "+text.Text);b.ToolTip=text.Text;};
            refreshChoice();
            b.Click+=(s,e)=>{
                var menu=options.Select(x=>Item(x,()=>{text.Text=x;refreshChoice();setter(x);})).ToList();
                if(menu.Count==0){Message("No available choices.");return;}
                Pop(b,menu);
            };
            return b;
        }
        Button Switch(string label,bool initial,Action<bool> apply,Func<bool,bool> allow=null)
        {
            var b=Btn("",null,null,Tile,Ink,label);b.Padding=new Thickness(12,0,12,0);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            bool on=initial;
            Action draw=()=>{
                b.Content=Split(T(label,13,Ink,true),Space(T(on?"On":"Off",13,on?Mint:Muted,true),6));
                b.Background=B(on?MintDim:Tile);
                Ui.Name(b,label+" · "+(on?"On":"Off"));
            };
            draw();b.Click+=(s,e)=>{
                if(allow!=null&&!allow(!on))return;
                on=!on;draw();apply?.Invoke(on);
            };return b;
        }
        StackPanel Tune(string name,double min,double max,double value,double step,Func<double,string> format,Action<double> set,string color=Mint)
        {
            return RangeLabel(Ui.Range(name,min,max,value,step,set,color),name,format);
        }
        void OpenActivity()
        {
            var panel=PanelView("Activity");
            var copy=Btn("Copy anonymous report",()=>{
                try {Clipboard.SetText(app.SupportReport());Message("Copied the local activity report.");}
                catch(Exception e){Message(e.Message);}
            });
            Add(panel,Note("Messages are kept locally for this session. Check them before sharing."),0);
            AddImportLink(panel);
            Add(panel,Note(Live.Note,Mint));
            Add(panel,Pair(copy,Btn("Signal check",OpenSignal,"wave")));
            if(messages.Count==0)Add(panel,Note("No recent messages."));
            foreach(string message in messages.ToList()){
                // The timestamp is metadata. Translate the message by itself
                // so opening history also follows a runtime language switch.
                int split=message.IndexOf("   ",StringComparison.Ordinal);
                var text=Loc.Raw(split<0?Loc.Text(message):message.Substring(0,split+3)+Loc.Text(message.Substring(split+3)),13,Muted);
                text.TextWrapping=TextWrapping.Wrap;text.LineHeight=13*1.45;Add(panel,text);
            }
        }
    }
}
