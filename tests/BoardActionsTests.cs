using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Relay.KeyboardTrial;

namespace Relay
{
    // Share the private desktop launcher with KeyboardTests. Never call Start,
    // start a driver or simulate keyboard/mouse input on the user's desktop.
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
                        window=new MainWindow(app){
                            ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,
                            Left=0,Top=0,Width=1150,Height=810,Topmost=false
                        };
                        window.Show();window.VerifyBoardActions(code);
                        Check(!s.GlobalKeys&&app.Disconnected(),code+" no audio, global keys or queued playback");
                    }finally{window?.Close();app.Shutdown();}
                }
            }finally{application.Shutdown();}
        }
    }

    public partial class Controller
    {
        // Supply exactly the same six-field records read from the playback host.
        // Set the fallback timestamp to the opposite value so stale flags fail.
        internal void BoardCopy(Pad pad,int token,bool paused,bool preview=false,bool polled=true)
        {
            entries[token]=new Instance{Token=token,Pad=pad,Preview=preview,Started=true,PauseAt=(paused!=polled)?1:0};
            if(!polled)return;
            var poll=new string[28];
            poll[27]=token+":40:100:"+((paused?1:0)+(preview?4:0))+":1000:0";
            ReadTransport(poll);
        }
        internal void EndBoardCopies(){entries.Clear();}
    }

    public sealed partial class MainWindow
    {
        internal void VerifyBoardActions(string code)
        {
            // Expected actions for each of the eight modes, followed by Resume,
            // Toggle, and the host's three non-idle accessibility states.
            string[] words=(code=="de"?"Warten|Neustart|Stopp|Pause|Dazu|Halten|Halten|Stopp|Weiter|Umschalten|Wiedergabe|Pausiert|Teilweise pausiert":
                code=="fr"?"Attendre|Rejouer|Arrêter|Pause|Ajouter|Maintenir|Maintenir|Arrêter|Reprendre|Inverser|En lecture|En pause|Certaines lectures en pause":
                code=="es"?"Espera|Reiniciar|Parar|Pausar|Añadir|Mantén|Mantén|Parar|Seguir|Alternar|En reproducción|En pausa|Algunas copias en pausa":
                "Wait|Restart|Stop|Pause|Layer|Hold|Hold|Stop|Resume|Toggle|Playing|Paused|Some copies paused").Split('|');
            Settle();
            var card=cells[0];
            var pad=card.Pad;
            string originalName=pad.Name;
            pad.Name="Save · Preview";
            try{
                for(int i=0;i<Controller.Modes.Length;i++){
                    string mode=pad.Mode=Controller.Modes[i];
                    BindCard(card,pad,0);UpdateTiles();
                    string idle=card.Duration.Text,initial=ReadName(card.Body);
                    Check(initial.Contains(pad.Name)&&initial.Contains(Loc.Text(mode))&&
                        initial.StartsWith(i==5||i==6?words[i]:Loc.ActionLabel("Play {0}",pad.Name))&&
                        Peer(card.Body).GetItemStatus()=="",code+" "+mode+" idle action and original user text");
                    app.BoardCopy(pad,3,false,true);UpdateTiles();
                    Check(ReadName(card.Body)==initial&&card.Duration.Text==idle&&
                        ReadName(card.Cue).Contains(Loc.Text("Stop preview"))&&card.Name.Text.StartsWith("◉"),
                        code+" "+mode+" private cue alone leaves primary action unchanged");
                    app.BoardCopy(pad,1,false);UpdateTiles();
                    AssertBoardState(card,words[i],words[10],"▶",code+" "+mode+" running");
                    app.BoardCopy(pad,1,true);UpdateTiles();
                    AssertBoardState(card,words[i==3?8:i],words[11],"Ⅱ",code+" "+mode+" paused by mixer");
                    app.BoardCopy(pad,2,false);UpdateTiles();
                    AssertBoardState(card,words[i==3?9:i],words[12],"▶",code+" "+mode+" partially paused");
                    app.EndBoardCopies();UpdateTiles();
                    Check(card.Duration.Text==idle&&ReadName(card.Body)==initial&&Peer(card.Body).GetItemStatus()==""&&
                        ReadName(card.Cue).Contains(Loc.Text("Private preview"))&&card.Name.Text==pad.Name,
                        code+" "+mode+" full reset after stop");
                }
                pad.Mode="Pause / resume";BindCard(card,pad,0);
                app.BoardCopy(pad,1,true,false,false);UpdateTiles();
                AssertBoardState(card,words[8],words[11],"Ⅱ",code+" local pause before host poll");
                SelectionMode(true);Settle();card=cells[0];
                Check(ReadName(card.Body).StartsWith(Loc.ActionLabel("Select {0}",pad.Name))&&
                    Peer(card.Body).GetItemStatus()==Loc.Text("Not selected")&&card.Duration.Text!=words[8],
                    code+" selection takes precedence over pause");
                SelectionMode(false);Settle();
                AssertBoardState(cells[0],words[8],words[11],"Ⅱ",code+" selection exit restores paused state");
                app.EndBoardCopies();UpdateTiles();pad.Name=originalName;
                S.ShowTiming=false;
                foreach(var layout in new[]{"normal","small","compact"}){
                    if(layout=="small"){Width=612;Height=482;S.PadDensity=0;}
                    if(layout=="compact"){ToggleCompact();Width=396;Height=288;}
                    RefreshBoard(true);Settle();
                    int count=Math.Min(8,cells.Count);
                    for(int i=0;i<count;i++){
                        var c=cells[i];
                        c.Pad.Mode=Controller.Modes[i];BindCard(c,c.Pad,i);
                        app.BoardCopy(c.Pad,i+1,i==3);
                    }
                    LayoutBoard();Settle();LayoutBoard();Settle();
                    if(compact){
                        Check(count==4&&viewport.ScrollableHeight<1&&cells.Values.All(c=>{
                            var name=c.Name.TranslatePoint(new Point(),viewport);
                            var detail=c.Duration.TranslatePoint(new Point(),viewport);
                            return name.Y>=0&&name.Y+c.Name.ActualHeight<=viewport.ActualHeight&&
                                detail.Y>=0&&detail.Y+c.Duration.ActualHeight<=viewport.ActualHeight;
                        }),code+" all four compact names and actions fit without scrolling");
                        Check(cells.Values.All(c=>c.Phones.TranslatePoint(new Point(),c.Surface).Y+c.Phones.ActualHeight<=0&&
                            c.Cue.ActualHeight>=40&&c.Cue.ActualWidth>=40),
                            code+" compact preview glyph clears artwork and keeps 40 DIP hit target");
                    }
                    for(int i=0;i<count;i++){
                        var c=cells[i];
                        var label=c.Duration;
                        Check(label.IsVisible&&label.Text==words[i==3?8:i]&&label.ActualWidth>20&&
                            c.Name.ActualWidth>20&&c.Position.Width==0,
                            code+" "+layout+" "+c.Pad.Mode+" action with timing off and reduced motion");
                    }
#if RELAY_ACCESS_FRAMES
                    var frame=new RenderTargetBitmap((int)chrome.ActualWidth,(int)chrome.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                    frame.Render(chrome);
                    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(frame));
                    using(var file=File.Create(Path.Combine(Stage,code+"-"+layout+".png")))encoder.Save(file);
#endif
                    app.EndBoardCopies();UpdateTiles();
                    Check(cells.Values.All(c=>c.Duration==null||c.Duration.Visibility==Visibility.Collapsed),
                        code+" "+layout+" returns to hidden duration");
                }
            }finally{app.EndBoardCopies();}
        }
        static void AssertBoardState(Card c,string action,string state,string mark,string test)
        {
            string tooltip=c.Body.ToolTip as string;
            Check(c.Duration.Visibility==Visibility.Visible&&c.Duration.Text==action&&
                c.Name.Text.StartsWith(mark)&&ReadName(c.Body).StartsWith(action+" · "+c.Pad.Name)&&
                Peer(c.Body).GetItemStatus()==state&&tooltip.Contains(c.Pad.Name)&&tooltip.Contains(state)&&
                tooltip.Contains("\n")&&Peer(c.Body).GetHelpText()==tooltip,test);
        }
    }
}
