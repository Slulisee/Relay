using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;
using Microsoft.Win32;

namespace Relay
{
    internal static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        internal static Drawing.Icon RecordingIcon(Drawing.Icon source){
            using(var image=new Drawing.Bitmap(32,32)){
                using(var draw=Drawing.Graphics.FromImage(image)){
                    draw.DrawIcon(source,new Drawing.Rectangle(0,0,32,32));
                    draw.SmoothingMode=Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    draw.FillEllipse(Drawing.Brushes.White,14,14,18,18);
                    draw.FillEllipse(Drawing.Brushes.Red,16,16,14,14);
                }
                IntPtr handle=image.GetHicon();
                try{using(var badge=Drawing.Icon.FromHandle(handle))return (Drawing.Icon)badge.Clone();}
                finally{DestroyIcon(handle);}
            }
        }
        internal sealed class ReplayMenu
        {
            readonly Controller app;
            internal readonly Forms.ToolStripMenuItem Review,Forget;
            public ReplayMenu(Forms.ContextMenuStrip menu,Controller app,Action review){
                this.app=app;
                Review=new Forms.ToolStripMenuItem("Stop & review",null,(s,e)=>{
                    if(app.AppReplayActive&&app.AppReplayReady)review();
                });
                Forget=new Forms.ToolStripMenuItem("Stop & forget",null,(s,e)=>{
                    if(app.AppReplayActive)app.ForgetAppReplay();
                });
                menu.Items.Add(Review);menu.Items.Add(Forget);
            }
            internal string Refresh(){
                bool active=app.AppReplayActive;
                Review.Available=Forget.Available=active;
                Review.Enabled=active&&app.AppReplayReady;
                if(active){
                    Review.Text=Loc.Text("Stop & review").Replace("&","&&");
                    Forget.Text=Loc.Text("Stop & forget").Replace("&","&&");
                    string state=app.State.Muted?"Muted":app.State.Armed?"Sending":"Connected";
                    string tip="Relay · ● "+Loc.Text("App replay")+" · "+Loc.Text(state)+" · "+app.AppReplayPid+" "+app.AppReplayName;
                    // Legacy NotifyIcon has a 63 UTF-16 code unit tooltip limit.
                    if(tip.Length>63)tip=tip.Substring(0,Char.IsHighSurrogate(tip[61])?61:62)+"…";
                    return tip;
                }
                if(app.State.StripMuted&&!app.State.Muted)return "Relay · "+Loc.Text(app.State.PadsOnly?"Pads only":"Mic strip muted");
                return Loc.Text("Relay"+(app.Fake?" · Simulation":"")+(app.State.Muted?" · Muted":app.State.Armed?" · Sending":app.State.Attached?" · Connected":" · Disconnected"));
            }
        }
        [STAThread] public static int Main(string[] args)
        {
            try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
            bool fake=args.Contains("--simulate"),first=false;
            var id=fake?"RelayBoardDemo":"RelayBoard";
            using(var mutex=new Mutex(true,@"Local\"+id,out first))
            using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\"+id+"Show")){
                if(!first){show.Set();return 0;}
                string root=Environment.GetEnvironmentVariable("RELAY_DATA");
                if(String.IsNullOrEmpty(root))root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Relay");
                if(fake)root=Path.Combine(root,"Simulation");
                Environment.SetEnvironmentVariable("RELAY_DATA",Path.GetFullPath(root));
                var wpf=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                var app=new Controller();
                bool releaseConfirmed=false;
                Forms.NotifyIcon tray=null;HotkeyService keys=null;
                Drawing.Icon normal=null,recording=null;
                RegisteredWaitHandle handler=null;
                try{
                    var main=MainWindow.Open(app,root,fake);
                    wpf.MainWindow=main;
                    wpf.DispatcherUnhandledException+=(s,e)=>{
                        e.Handled=true;
                        if(app.State.Armed)app.Arm(false);
                        app.Message("Operation failed · "+e.Exception.GetBaseException().Message);
                        try{File.AppendAllText(Path.Combine(root,"Errors.log"),DateTime.Now.ToString("s")+" "+e.Exception.GetType()+" "+e.Exception.StackTrace+Environment.NewLine);}catch{}
                    };
                    Action restore=()=>{main.Show();if(main.WindowState==WindowState.Minimized)main.WindowState=WindowState.Normal;main.Activate();};
                    handler=ThreadPool.RegisterWaitForSingleObject(show,(o,expired)=>wpf.Dispatcher.BeginInvoke(restore),null,-1,false);
                    main.SourceInitialized+=(s,e)=>{
                        keys=new HotkeyService(app,main);
                        var menu=new Forms.ContextMenuStrip();
                        menu.Items.Add("Show Relay",null,(a,b)=>restore());
                        var replay=new ReplayMenu(menu,app,()=>{restore();main.ReviewTrayReplay();});
                        menu.Items.Add("Stop sounds",null,(a,b)=>app.Stop());
                        menu.Items.Add("Clean voice",null,(a,b)=>app.Voice(0));
                        menu.Items.Add("Mute output",null,(a,b)=>app.Mute(true));
                        menu.Items.Add("Exit",null,(a,b)=>main.Close());
                        var captions=menu.Items.Cast<Forms.ToolStripItem>().Select(item=>item.Text).ToArray();
                        normal=Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath)??(Drawing.Icon)Drawing.SystemIcons.Application.Clone();
                        tray=new Forms.NotifyIcon{Icon=normal,Text=Loc.Text(fake?"Relay · Simulation":"Relay · Disarmed"),ContextMenuStrip=menu,Visible=true};
                        tray.DoubleClick+=(a,b)=>restore();
                        Action refreshTray=()=>{
                            if(tray==null)return;
                            if(app.AppReplayActive&&recording==null)recording=RecordingIcon(normal);
                            tray.Icon=app.AppReplayActive?recording:normal;
                            tray.Text=replay.Refresh();
                        };
                        Action translateTray=()=>{
                            for(int i=0;i<captions.Length;i++)menu.Items[i].Text=Loc.Text(captions[i]);
                            refreshTray();
                        };
                        translateTray();app.Changed+=refreshTray;Loc.Changed+=translateTray;
                        main.Closed+=(a,b)=>{app.Changed-=refreshTray;Loc.Changed-=translateTray;};
                    };
                    main.StateChanged+=(s,e)=>{if(main.WindowState==WindowState.Minimized){app.CancelCheck(true);if(app.Settings.MinimizeToTray)main.Hide();}};
                    main.IsVisibleChanged+=(s,e)=>{app.Hidden=!main.IsVisible;if(app.Hidden)app.CancelCheck(true);};
                    main.Closing+=(s,e)=>{
                        releaseConfirmed=false;
                        if(!(app.CheckMuteOnExit||app.State.Recording||app.CheckingMix))return;
                        if(MessageBox.Show(main,
                            Loc.Text("Exit Relay? Recording will stop and any app mute will end. Voicemeeter may resume your original microphone."),
                            Loc.Text("Exit Relay"),MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)e.Cancel=true;
                        else releaseConfirmed=true;
                    };
                    main.Loaded+=(s,e)=>app.Start();
                    main.Closed+=(s,e)=>{keys?.Dispose();keys=null;};
                    SystemEvents.SessionSwitch+=(s,e)=>{
                        if(e.Reason==SessionSwitchReason.SessionLock||e.Reason==SessionSwitchReason.RemoteDisconnect||e.Reason==SessionSwitchReason.ConsoleDisconnect)
                            wpf.Dispatcher.BeginInvoke(new Action(()=>{
                                app.CancelCheck(true);
                                if(app.AppReplayActive)app.ForgetAppReplay();
                                else if(app.State.Recording)app.CaptureCancel();
                                app.ClearCaptureSession();app.Stop();if(app.State.Armed)app.Arm(false);
                            }));
                    };
                    return wpf.Run(main);
                }catch(Exception e){
                    MessageBox.Show(Loc.Text("Relay could not start.")+"\n\n"+Loc.Text(e.GetBaseException().Message),"Relay",MessageBoxButton.OK,MessageBoxImage.Error);return 1;
                }finally{
                    handler?.Unregister(null);
                    if(tray!=null){tray.Visible=false;tray.Dispose();}
                    recording?.Dispose();normal?.Dispose();
                    app.Shutdown(releaseConfirmed);
                }
            }
        }
    }
}
