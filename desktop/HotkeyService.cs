using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Threading;

namespace Relay
{
    internal sealed class HotkeyService : IDisposable
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        [DllImport("user32.dll")] static extern int GetMessageTime();
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out uint pid);
        [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(Rid[] items,uint count,uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr raw,uint command,out Raw data,ref uint size,uint header);
        [StructLayout(LayoutKind.Sequential)] struct Rid {public ushort page,usage;public uint flags;public IntPtr target;}
        [StructLayout(LayoutKind.Sequential)] struct Raw {
            public uint type, size;public IntPtr device,wparam;public ushort make,flags,reserved,key;
            public uint message,extra,mouseY,mouseExtra;
        }
        sealed class Binding {
            public int Vk;
            public uint Mods;
            public string Name;
            public Action Down,Up,Lost;
            public GestureLatch Latch;
            public bool VoiceGesture;
        }
        internal sealed class SceneKey {
            readonly Controller app;
            readonly int id;
            Action<bool> release;
            internal SceneKey(Controller controller,int scene){app=controller;id=scene;}
            internal void Press(){if(release==null)release=app.PressScene(id);}
            void Finish(bool deliberate){var owned=release;release=null;owned?.Invoke(deliberate);}
            internal void Up(){Finish(true);}
            internal void Lost(){Finish(false);}
        }
        readonly Dictionary<int,Binding> registered=new Dictionary<int,Binding>();
        readonly List<Binding> bindings=new List<Binding>();
        readonly Dictionary<int,Binding> held=new Dictionary<int,Binding>();
        readonly Controller app;
        readonly MainWindow window;
        readonly HwndSource source;
        readonly IntPtr handle;
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
        static int OwnId(){using(var p=Process.GetCurrentProcess())return p.Id;}
        static readonly int ProcessId=OwnId();
        IntPtr previous;
        int previousCount;
        Dictionary<string,string> previousMap;
        bool raw,mouse;
        EmergencyKeys emergencyKeys;
        volatile bool editing,disposed;
        long lastCut;
        void ObserveFocus(){editing=Editing();}
        void ActiveChanged(object sender,EventArgs e){ObserveFocus();}
        void EnabledChanged(object sender,DependencyPropertyChangedEventArgs e){ObserveFocus();}
        void FocusChanged(object sender,KeyboardFocusChangedEventArgs e){ObserveFocus();}
        static int Chord(Binding b){
            return b==null||b.Vk==5||b.Vk==6||b.Vk==123?0:(b.Vk<<16)|(int)b.Mods;
        }
        void ConfigureEmergency(Binding stop,Binding mute){
            int a=Chord(stop),b=Chord(mute);
            if(emergencyKeys!=null&&emergencyKeys.Matches(a,b))return;
            emergencyKeys?.Dispose();emergencyKeys=null;
            if((a|b)==0)return;
            ObserveFocus();
            EmergencyKeys owner=null;
            owner=new EmergencyKeys(a,b,(silence,stamp)=>{
                if(disposed||editing)return;
                Interlocked.Exchange(ref lastCut,(long)(uint)stamp+1);
                app.EmergencyPress(silence,stamp,()=>!disposed&&owner==emergencyKeys&&!Editing());
            });
            emergencyKeys=owner;
            if(a!=0&&!owner.HasStop)app.Message("Shortcut already in use · "+stop.Name);
            if(b!=0&&!owner.HasMute)app.Message("Shortcut already in use · "+mute.Name);
        }
        bool BeforeCut(){
            long value=Interlocked.Read(ref lastCut);
            if(value==0)return false;
            int stamp=unchecked((int)(value-1));
            return unchecked((uint)(Environment.TickCount-stamp))<60000&&unchecked(GetMessageTime()-stamp)<=0;
        }
        readonly Stopwatch clock=Stopwatch.StartNew();
        string config="";
        public HotkeyService(Controller c,MainWindow view){
            window=view;app=c;handle=new WindowInteropHelper(window).EnsureHandle();
            source=HwndSource.FromHwnd(handle);source.AddHook(Hook);
            window.PreviewKeyDown+=Down;
            window.PreviewKeyUp+=Up;
            window.Deactivated+=Blur;
            window.Activated+=ActiveChanged;window.Deactivated+=ActiveChanged;
            window.IsEnabledChanged+=EnabledChanged;
            window.ShortcutFocusChanged+=ObserveFocus;
            window.AddHandler(Keyboard.GotKeyboardFocusEvent,new KeyboardFocusChangedEventHandler(FocusChanged),true);
            window.AddHandler(Keyboard.LostKeyboardFocusEvent,new KeyboardFocusChangedEventHandler(FocusChanged),true);
            app.HotkeysChanged+=Rebind;
            app.CancelGestures+=Cancel;
            app.CancelVoiceGestures+=CancelVoices;
            Microsoft.Win32.SystemEvents.SessionSwitch+=SessionChanged;
            window.PreviewMouseDown+=SideDown;window.PreviewMouseUp+=SideUp;
            timer.Tick+=Tick;timer.Start();
            Rebind();
        }
        void SessionChanged(object sender,Microsoft.Win32.SessionSwitchEventArgs e){
            if(!window.Dispatcher.HasShutdownStarted)window.Dispatcher.BeginInvoke(new Action(Cancel));
        }
        void CancelVoices(){
            // Cancel pending key-up, double tap and toggle state. Keep physical
            // key ownership until release, including unrelated held sounds.
            foreach(var b in bindings)if(b.VoiceGesture)b.Latch.Cancel();
        }
        void Cancel(){
            foreach(var b in bindings)b.Latch?.Cancel();
            foreach(var key in held.Keys.ToArray())Release(key,true);
            app.DropSceneInput("Keyboard");
        }
        void Clear(){
            Cancel();
            foreach(var id in registered.Keys)UnregisterHotKey(handle,id);
            registered.Clear();bindings.Clear();
            if(raw){RawInput(6,false);raw=false;}
            if(mouse){RawInput(2,false);mouse=false;}
        }
        bool RawInput(ushort usage,bool on){
            var rid=new Rid{page=1,usage=usage,flags=on?0x2100u:1u,target=on?handle:IntPtr.Zero};
            return RegisterRawInputDevices(new[]{rid},1,(uint)Marshal.SizeOf(typeof(Rid)));
        }
        void Rebind(){
            var opts=app.Settings;
            string now=opts.GlobalKeys+";"+opts.StopKey+";"+opts.CleanKey+";"+opts.MuteKey+";"+opts.RandomKey+";"+String.Join(",",opts.VoiceKeys)+";"+String.Join(",",app.Pads.Where(p=>p.Key!="").Select(p=>p.Id+"/"+p.Key+"/"+p.Mode));
            now+=";"+String.Join(",",opts.Scenes.Where(s=>!String.IsNullOrEmpty(s.Key)).Select(s=>s.Id+"/"+s.Key+"/"+s.Hold));
            now+=";"+opts.DoubleTapMs+";"+String.Join(",",opts.Gestures.Select(g=>g.Signature));
            if(config==now)return;config=now;Clear();
            var stop=Add(opts.StopKey,app.Stop);
            var mute=Add(opts.MuteKey,()=>app.Mute(!app.State.Muted));
            ConfigureEmergency(opts.GlobalKeys?stop:null,opts.GlobalKeys?mute:null);
            Add(opts.CleanKey,()=>app.Voice(0));Add(opts.RandomKey,()=>app.RandomPad());
            for(int i=1;i<opts.VoiceKeys.Length;i++){
                int id=i;
                Add(opts.VoiceKeys[i],()=>app.HoldVoice("key/"+id,id,true),()=>app.HoldVoice("key/"+id,id,false));
            }
            foreach(var p in app.Pads.Where(x=>!String.IsNullOrEmpty(x.Key))){
                int id=p.Id;
                Func<Pad> find=()=>app.Pads.FirstOrDefault(x=>x.Id==id);
                Action release=null;
                if(p.Mode=="Hold"||p.Mode=="Hold loop"){
                    Add(p.Key,()=>{var current=find();release=current==null?null:app.PressPad(current);},
                        ()=>{var owned=release;release=null;owned?.Invoke();});
                }else Add(p.Key,()=>{var current=find();if(current!=null)app.Play(current);});
            }
            foreach(var scene in opts.Scenes.Where(x=>!String.IsNullOrWhiteSpace(x.Key))){
                int id=scene.Id;
                if(!scene.Hold){Add(scene.Key,()=>app.LaunchScene(id));continue;}
                var button=new SceneKey(app,id);
                Add(scene.Key,button.Press,button.Up,lost:button.Lost);
            }
            foreach(var g in opts.Gestures){
                var latch=app.BindGesture(g);
                Add(g.Key,()=>{if(g.Permitted(app.State))latch.Press(clock.ElapsedMilliseconds);else latch.Cancel();},latch.Up,latch,g.Target=="Switch voice");
            }
            if(opts.GlobalKeys){
                int code=0x2910;
                foreach(var b in bindings){
                    if(b.Vk==5||b.Vk==6)continue;
                    if(b.Vk==123){app.Message("F12 is reserved by Windows. Choose another shortcut.");continue;}
                    if(b==stop||b==mute)continue;
                    if(RegisterHotKey(handle,++code,b.Mods|0x4000,(uint)b.Vk))registered[code]=b;
                    else app.Message("Shortcut already in use · "+b.Name);
                }
                if(registered.Values.Any(b=>b.Up!=null)){
                    raw=RawInput(6,true);
                    if(!raw)app.Message("Key release detection unavailable");
                }
                if(bindings.Any(b=>b.Vk==5||b.Vk==6)){
                    mouse=RawInput(2,true);
                    if(!mouse)app.Message("Side buttons unavailable");
                }
            }
        }
        Binding Add(string name,Action down,Action up=null,GestureLatch latch=null,bool voiceGesture=false,Action lost=null){
            if(String.IsNullOrWhiteSpace(name))return null;
            uint mods=0;Key key=Key.None;
            int side=name=="Mouse 4"?5:name=="Mouse 5"?6:0;
            if(side==0)foreach(string tok in name.Split('+')){
                var t=tok.Trim().ToLowerInvariant();
                if(t=="ctrl"||t=="control")mods|=2;
                else if(t=="alt")mods|=1;
                else if(t=="shift")mods|=4;
                else if(!Enum.TryParse<Key>(t.Length==1&&char.IsDigit(t[0])?"D"+t:t,true,out key))return null;
            }
            int vk=side==0?KeyInterop.VirtualKeyFromKey(key):side;
            if(vk<=0||bindings.Exists(x=>x.Vk==vk&&x.Mods==mods)){app.Message("Duplicate or unknown shortcut · "+name);return null;}
            var binding=new Binding{Vk=vk,Mods=mods,Down=down,Up=up,Lost=lost,Name=name,Latch=latch,VoiceGesture=voiceGesture};
            bindings.Add(binding);return binding;
        }
        bool Editing(){return window.StudioHasFocus||!window.IsEnabled||window.IsActive&&(window.IsCapturingKey||Keyboard.FocusedElement is TextBoxBase||Keyboard.FocusedElement is System.Windows.Controls.PasswordBox);}
        void Press(Binding b){
            if(Editing()||held.ContainsKey(b.Vk))return;
            if(b.Up!=null)held[b.Vk]=b;
            b.Down();
        }
        void Release(int vk,bool lost=false){
            Binding b;
            if(!held.TryGetValue(vk,out b))return;
            held.Remove(vk);
            if((b.Lost!=null||b.Latch!=null)&&(lost||Editing())){
                if(b.Lost!=null)b.Lost();else b.Latch.Cancel();
            }else b.Up();
        }
        void Down(object sender,KeyEventArgs e){
            if(app.Settings.GlobalKeys||Editing()||e.IsRepeat||e.Handled)return;
            int vk=KeyInterop.VirtualKeyFromKey(e.Key==Key.System?e.SystemKey:e.Key);
            var b=bindings.FirstOrDefault(x=>x.Vk==vk&&x.Mods==(uint)Keyboard.Modifiers);
            if(b!=null){Press(b);e.Handled=true;}
        }
        void Up(object sender,KeyEventArgs e){Release(KeyInterop.VirtualKeyFromKey(e.Key==Key.System?e.SystemKey:e.Key));}
        void SideDown(object sender,MouseButtonEventArgs e){
            if(app.Settings.GlobalKeys||e.Handled)return;
            if(e.ChangedButton==MouseButton.XButton1)Side(5,true);
            if(e.ChangedButton==MouseButton.XButton2)Side(6,true);
        }
        void SideUp(object sender,MouseButtonEventArgs e){
            if(app.Settings.GlobalKeys)return;
            if(e.ChangedButton==MouseButton.XButton1)Release(5);
            if(e.ChangedButton==MouseButton.XButton2)Release(6);
        }
        void Side(int vk,bool down){
            if(!down){Release(vk);return;}
            var b=bindings.FirstOrDefault(x=>x.Vk==vk);
            if(b!=null)Press(b);
        }
        internal static void MouseFlags(ushort flags,Action<int,bool> send){
            if((flags&0x40)!=0)send(5,true);
            if((flags&0x80)!=0)send(5,false);
            if((flags&0x100)!=0)send(6,true);
            if((flags&0x200)!=0)send(6,false);
        }
        void Blur(object sender,EventArgs e){
            app.DropSceneInput();
            if(!app.Settings.GlobalKeys)Cancel();
        }
        IntPtr Hook(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled){
            if(message==0x312){
                Binding b;if(registered.TryGetValue(wp.ToInt32(),out b)){if(!BeforeCut())Press(b);handled=true;}
            }else if(message==0xfe&&wp.ToInt32()==2)Cancel();
            else if(message==0xff&&(mouse||held.Count>0)){
                Raw r;uint size=(uint)Marshal.SizeOf(typeof(Raw));
                if(GetRawInputData(lp,0x10000003,out r,ref size,(uint)(8+2*IntPtr.Size))!=uint.MaxValue){
                    if(r.type==1&&(r.flags&1)!=0)Release(r.key);
                    // RAWMOUSE.usButtonFlags shares offset 4 with RAWKEYBOARD.Reserved.
                    if(mouse&&r.type==0&&(r.reserved&0x3c0)!=0)MouseFlags(r.reserved,Side);
                }
            }
            return IntPtr.Zero;
        }
        void Tick(object sender,EventArgs e){
            if(held.Count>0)foreach(var vk in held.Keys.ToArray())if((GetAsyncKeyState(vk)&0x8000)==0)Release(vk,true);
            var map=app.Settings.AppBoards;
            if(map.Count==0){
                if(app.ProfileActive)app.ProfileActive=false;
                previous=IntPtr.Zero;previousMap=null;return;
            }
            var hwnd=GetForegroundWindow();
            if(hwnd==IntPtr.Zero)return; // Windows briefly reports no owner when switching apps.
            if(hwnd==previous&&previousMap==map&&previousCount==map.Count)return;
            uint pid;GetWindowThreadProcessId(hwnd,out pid);
            previous=hwnd;previousMap=map;previousCount=map.Count;
            string exe=null;
            try{
                using(var p=Process.GetProcessById((int)pid))
                    if(p.Id!=ProcessId)exe=p.ProcessName+".exe";
            }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            // Make one transition. Moving directly between mapped games must
            // never briefly release the background workers.
            app.FollowProfile(exe,Cancel);
        }
        public void Dispose(){
            disposed=true;
            emergencyKeys?.Dispose();emergencyKeys=null;
            window.Activated-=ActiveChanged;window.Deactivated-=ActiveChanged;
            window.IsEnabledChanged-=EnabledChanged;
            window.ShortcutFocusChanged-=ObserveFocus;
            window.RemoveHandler(Keyboard.GotKeyboardFocusEvent,new KeyboardFocusChangedEventHandler(FocusChanged));
            window.RemoveHandler(Keyboard.LostKeyboardFocusEvent,new KeyboardFocusChangedEventHandler(FocusChanged));
            timer.Stop();Clear();
            Microsoft.Win32.SystemEvents.SessionSwitch-=SessionChanged;
            app.CancelGestures-=Cancel;
            app.CancelVoiceGestures-=CancelVoices;
            window.PreviewMouseDown-=SideDown;window.PreviewMouseUp-=SideUp;
            source.RemoveHook(Hook);app.HotkeysChanged-=Rebind;
            window.PreviewKeyDown-=Down;window.PreviewKeyUp-=Up;window.Deactivated-=Blur;
        }
    }
}
