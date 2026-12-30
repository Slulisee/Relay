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
                var wpf=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                var app=new Controller();
                Forms.NotifyIcon tray=null;HotkeyService keys=null;
                RegisteredWaitHandle handler=null;
                try{
                    app.Initialize(root,fake);
                    // Software drawing avoids retaining a graphics device
                    // while the board is in the tray. This setting applies
                    // only to Relay's WPF process and never to its audio.
                    if(!app.Settings.GpuDrawing)
                        System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
                    var main=new MainWindow(app);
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
                        menu.Items.Add("Stop sounds",null,(a,b)=>app.Stop());
                        menu.Items.Add("Clean voice",null,(a,b)=>app.Voice(0));
                        menu.Items.Add("Mute output",null,(a,b)=>app.Mute(true));
                        menu.Items.Add("Exit",null,(a,b)=>main.Close());
                        var captions=menu.Items.Cast<Forms.ToolStripItem>().Select(item=>item.Text).ToArray();
                        tray=new Forms.NotifyIcon{Icon=Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath),Text=Loc.Text(fake?"Relay · Simulation":"Relay · Disarmed"),ContextMenuStrip=menu,Visible=true};
                        tray.DoubleClick+=(a,b)=>restore();
                        Action refreshTray=()=>{
                            if(tray!=null)tray.Text=Loc.Text("Relay"+(fake?" · Simulation":"")+(app.State.Muted?" · Muted":app.State.Armed?" · Sending":app.State.Attached?" · Connected":" · Disconnected"));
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
                        if((app.CheckMuteOnExit||app.State.Recording||app.CheckingMix)&&MessageBox.Show(main,
                            Loc.Text("Exit Relay? Recording will stop and any app mute will end. Voicemeeter may resume your original microphone."),
                            Loc.Text("Exit Relay"),MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)e.Cancel=true;
                    };
                    main.Loaded+=(s,e)=>app.Start();
                    main.Closed+=(s,e)=>{keys?.Dispose();keys=null;};
                    SystemEvents.SessionSwitch+=(s,e)=>{
                        if(e.Reason==SessionSwitchReason.SessionLock||e.Reason==SessionSwitchReason.RemoteDisconnect||e.Reason==SessionSwitchReason.ConsoleDisconnect)
                            wpf.Dispatcher.BeginInvoke(new Action(()=>{app.CancelCheck(true);if(app.State.Recording)app.CaptureCancel();app.ClearCaptureSession();app.Stop();if(app.State.Armed)app.Arm(false);}));
                    };
                    return wpf.Run(main);
                }catch(Exception e){
                    MessageBox.Show(Loc.Text("Relay could not start.")+"\n\n"+Loc.Text(e.GetBaseException().Message),"Relay",MessageBoxButton.OK,MessageBoxImage.Error);return 1;
                }finally{
                    handler?.Unregister(null);
                    if(tray!=null){tray.Visible=false;tray.Dispose();}
                    app.Shutdown();
                }
            }
        }
    }
}
