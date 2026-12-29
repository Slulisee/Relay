using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Relay
{
    internal static class VoiceHoldTests
    {
        static int result=1;
        [STAThread] static int Main(){
            var dispatcher=Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            dispatcher.BeginInvoke(new Action(async ()=>{
                var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
                Environment.SetEnvironmentVariable("RELAY_DATA",root);
                var app=new Controller();
                try{
                    app.Initialize(root,true);app.Settings.Language="en";
                    await new MainWindow(app).CheckVoiceButtons();
                    app.Shutdown();
                    app=new Controller();app.Initialize(root,true);
                    Check(app.Settings.HoldVoiceButtons&&app.Settings.Voice==0,"restart retains hold mode only");
                    result=0;
                }catch(Exception e){Console.Error.WriteLine(e);}
                finally{app.Shutdown();dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);}
            }));
            Dispatcher.Run();return result;
        }
        internal static void Check(bool success,string label){
            if(!success)throw new Exception("FAIL "+label);
            Console.WriteLine("PASS "+label);
        }
    }

    public sealed partial class MainWindow
    {
        // Offscreen routed events only. No window handle, real mouse capture,
        // injected input, global shortcuts, personal library or physical device.
        sealed class KeySource:PresentationSource
        {
            public override Visual RootVisual{get;set;}
            public override bool IsDisposed=>false;
            protected override CompositionTarget GetCompositionTargetCore(){return null;}
        }
        [DllImport("user32.dll")] static extern bool GetKeyboardState([Out] byte[] bytes);
        [DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] bytes);
        void VoiceKey(Button button,Key key,bool down){
            var prior=new byte[256];
            if(!GetKeyboardState(prior))throw new InvalidOperationException();
            try{
                if(!SetKeyboardState(new byte[256]))throw new InvalidOperationException();
                var e=new KeyEventArgs(Keyboard.PrimaryDevice,new KeySource(),0,key){
                    RoutedEvent=down?Keyboard.PreviewKeyDownEvent:Keyboard.PreviewKeyUpEvent
                };
                button.RaiseEvent(e);
            }finally{if(!SetKeyboardState(prior))throw new InvalidOperationException();}
        }
        static IEnumerable<Button> VoiceControls(DependencyObject root){
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
                var child=VisualTreeHelper.GetChild(root,i);
                if(child is Button b)yield return b;
                foreach(var sub in VoiceControls(child))yield return sub;
            }
        }
        async Task AwaitVoiceButton(Func<bool> correct,string label){
            var watch=Stopwatch.StartNew();
            while(!correct()&&watch.ElapsedMilliseconds<6500)await Task.Delay(14);
            VoiceHoldTests.Check(correct(),label+" (voice "+Live.Voice+")");
        }
        Button VoiceModeButton(bool enabled){
            string label=Loc.Text("Hold voice buttons · "+(enabled?"On":"Off"));
            return VoiceControls(openPanel).Single(b=>AutomationProperties.GetName(b)==label);
        }
        void VoiceHoldRender(string language){
            Width=1050;Height=740;S.Language=language;Loc.Select(this,language);
            Layout();RefreshBoard(true);UpdateStatus(true);OpenStudio();
            for(int i=0;i<3;i++){
                chrome.Measure(new Size(Width,Height));chrome.Arrange(new Rect(0,0,Width,Height));
                chrome.UpdateLayout();Layout();panelTick?.Invoke();
            }
            var button=VoiceModeButton(false);
            VoiceHoldTests.Check(button.ActualWidth>200&&(language=="en"||Loc.Text("Hold voice buttons")!="Hold voice buttons")&&
                AutomationProperties.GetHelpText(favorites[1]).Contains(Loc.Text(HoldVoiceHelp)),"discoverable switch in "+language);
            var bitmap=new RenderTargetBitmap(1050,740,96,96,PixelFormats.Pbgra32);
            bitmap.Render(chrome);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var output=File.Create(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"studio-"+language+".png")))png.Save(output);
        }
        internal async Task CheckVoiceButtons(){
            Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Action<bool,string> check=VoiceHoldTests.Check;
            check(!S.HoldVoiceButtons&&app.Fake,"isolated simulator and click default");
            foreach(var language in new[]{"de","fr","es","en"})VoiceHoldRender(language);
            var quick=favorites[1];int id=(int)quick.Tag;
            var bank=VoiceControls(openPanel).Single(b=>AutomationProperties.GetName(b)==VoiceName(4)+" · "+PresetTime(4));
            click(VoiceModeButton(false));
            check(S.HoldVoiceButtons&&VoiceModeButton(true)!=null&&
                AutomationProperties.GetHelpText(quick).Contains(HoldVoiceTip),"enable mode and advertise mouse and keys");
            VoiceKey(quick,Key.Space,true);
            check(heldVoiceButton==null&&!Live.Armed&&S.Voice==0,"disconnected key does not queue");
            var down=new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=PreviewMouseLeftButtonDownEvent};
            quick.RaiseEvent(down);
            check(down.Handled&&heldVoiceButton==null&&!quick.IsMouseCaptured,"disconnected press does not capture");
            app.Start();await AwaitVoiceButton(()=>Live.Phase=="ready","fake host started");
            check(await app.ConnectAsync(),"fake route connected");S.Channel=1;
            VoiceKey(bank,Key.Enter,true);
            check(heldVoiceButton==null&&!Live.Armed&&S.Voice==0,"disarmed studio does not queue");
            check(await app.ArmAsync(true),"enable synthetic output");
            await AwaitVoiceButton(()=>Live.Armed&&Live.Voice==0,"armed clean");
            click(VoiceModeButton(true));click(quick);
            await AwaitVoiceButton(()=>Live.Voice==id&&S.Voice==id,"normal favorite click persists");
            click(bank);
            await AwaitVoiceButton(()=>Live.Voice==4&&S.Voice==4,"normal studio click persists");
            click(VoiceModeButton(false));VoiceKey(quick,Key.Space,true);
            await AwaitVoiceButton(()=>Live.Voice==id&&S.Voice==4,"Space overrides without changing base");
            string first=heldVoiceSource;
            VoiceKey(quick,Key.Space,true);VoiceKey(quick,Key.Enter,false);
            check(heldVoiceSource==first&&app.OwnsVoiceButton(first),"repeat and wrong release ignored");
            VoiceKey(quick,Key.Space,false);
            await AwaitVoiceButton(()=>Live.Voice==4&&!app.OwnsVoiceButton(first),"Space release restores base");
            VoiceKey(quick,Key.Enter,true);
            await AwaitVoiceButton(()=>Live.Voice==id,"hold before mic channel change");
            app.ConfirmInputChannel(2,false,true);UpdateStatus(true);
            await AwaitVoiceButton(()=>Live.Voice==4&&heldVoiceButton==null,"mic channel change releases");
            app.ConfirmInputChannel(1,false,true);
            VoiceKey(quick,Key.Enter,true);app.Voice(3);VoiceKey(quick,Key.Enter,false);
            await AwaitVoiceButton(()=>Live.Voice==3&&heldVoiceButton==null,"explicit selection survives stale key up");
            VoiceKey(quick,Key.Space,true);click(VoiceModeButton(true));
            check(!S.HoldVoiceButtons&&heldVoiceButton==null,"switching back to clicks releases a held voice");
            click(VoiceModeButton(false));
            app.HoldVoice("prior",6,true);
            await AwaitVoiceButton(()=>Live.Voice==6,"prior hold");
            VoiceKey(bank,Key.Enter,true);
            await AwaitVoiceButton(()=>Live.Voice==4,"Enter in voice studio");
            app.HoldVoice("later",8,true);
            await AwaitVoiceButton(()=>Live.Voice==8,"newer external hold wins");
            VoiceKey(bank,Key.Enter,false);
            app.HoldVoice("later",8,false);
            await AwaitVoiceButton(()=>Live.Voice==6,"surviving older hold restored");
            // Offscreen WPF has no HWND to capture. Enter the same path directly
            // after capture would succeed, then exercise the actual release events.
            BeginVoiceButton(quick,id,Key.None);
            await AwaitVoiceButton(()=>Live.Voice==id,"pointer hold after simulated capture");
            quick.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=PreviewMouseLeftButtonUpEvent});
            await AwaitVoiceButton(()=>Live.Voice==6&&heldVoiceButton==null,"pointer up");
            BeginVoiceButton(quick,id,Key.None);
            await AwaitVoiceButton(()=>Live.Voice==id,"second pointer hold");
            quick.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.LostMouseCaptureEvent});
            await AwaitVoiceButton(()=>Live.Voice==6&&heldVoiceButton==null,"lost capture");
            VoiceKey(quick,Key.Space,true);OnDeactivated(EventArgs.Empty);
            await AwaitVoiceButton(()=>Live.Voice==6&&heldVoiceButton==null,"deactivation clears owner");
            VoiceKey(quick,Key.Space,true);
            quick.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice,0,quick,bank){RoutedEvent=Keyboard.LostKeyboardFocusEvent});
            check(heldVoiceButton==null,"keyboard focus loss");
            VoiceKey(bank,Key.Enter,true);ClosePanel();
            check(heldVoiceButton==null,"closing studio releases its owner");
            VoiceKey(quick,Key.Enter,true);
            await AwaitVoiceButton(()=>Live.Voice==id,"held before Clean");
            click(favorites[0]);
            await AwaitVoiceButton(()=>Live.Voice==0&&heldVoiceButton==null,"Clean clears all owners immediately");
            VoiceKey(quick,Key.Enter,false);app.HoldVoice("prior",6,false);click(quick);
            await Task.Delay(110);
            check(Live.Voice==0&&S.Voice==0,"late releases and bare automation click do not latch");
            VoiceKey(quick,Key.Space,true);VoiceKey(quick,Key.Escape,true);
            check(heldVoiceButton==null,"Escape cancels");
            VoiceKey(quick,Key.Enter,true);app.Mute(true);
            await AwaitVoiceButton(()=>Live.Muted&&!Live.Armed&&heldVoiceButton==null,"mute cancels");
            app.Mute(false);await AwaitVoiceButton(()=>!Live.Muted,"unmute remains clean");
            check(await app.ArmAsync(true),"rearm fake route");
            await AwaitVoiceButton(()=>Live.Armed&&Live.Voice==0,"no restored effect");
            VoiceKey(quick,Key.Space,true);await AwaitVoiceButton(()=>Live.Voice==id,"holding before disconnect");
            app.Disconnect();
            await AwaitVoiceButton(()=>!Live.Attached&&heldVoiceButton==null,"route loss releases");
            check(await app.ConnectAsync(),"reconnect synthetic route");
            VoiceKey(quick,Key.Space,false);
            await Task.Delay(100);
            check(Live.Attached&&!Live.Armed&&Live.Voice==0&&S.Voice==0&&!Live.Preview&&Live.Playing==0,"no stale trigger or pad");
        }
    }
}
