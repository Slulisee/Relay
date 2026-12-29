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

namespace Relay
{
    internal sealed class HotkeyService : IDisposable
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out uint pid);
        [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(Rid[] items,uint count,uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr raw,uint command,out Raw data,ref uint size,uint header);
        [StructLayout(LayoutKind.Sequential)] struct Rid {public ushort page,usage;public uint flags;public IntPtr target;}
        [StructLayout(LayoutKind.Sequential)] struct Raw {
            public uint type, size;public IntPtr device,wparam;public ushort make,flags,reserved,key;
            public uint message,extra;
        }
        sealed class Binding {
            public int Vk;
            public uint Mods;
            public string Name;
            public Action Down,Up;
        }
        readonly Dictionary<int,Binding> registered=new Dictionary<int,Binding>();
        readonly List<Binding> bindings=new List<Binding>();
        readonly Dictionary<int,Binding> held=new Dictionary<int,Binding>();
        readonly Controller app;
        readonly MainWindow window;
        readonly HwndSource source;
        readonly IntPtr handle;
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
        IntPtr previous;
        bool raw;
        string config="";
        public HotkeyService(Controller c,MainWindow view){
            window=view;app=c;handle=new WindowInteropHelper(window).EnsureHandle();
            source=HwndSource.FromHwnd(handle);source.AddHook(Hook);
            window.PreviewKeyDown+=Down;
            window.PreviewKeyUp+=Up;
            window.Deactivated+=Blur;
            app.HotkeysChanged+=Rebind;
            timer.Tick+=Tick;timer.Start();
            Rebind();
        }
        void Clear(){
            foreach(var key in held.Keys.ToArray())Release(key);
            foreach(var id in registered.Keys)UnregisterHotKey(handle,id);
            registered.Clear();bindings.Clear();
            if(raw){RawInput(false);raw=false;}
        }
        bool RawInput(bool on){
            var rid=new Rid{page=1,usage=6,flags=on?0x100u:1u,target=on?handle:IntPtr.Zero};
            return RegisterRawInputDevices(new[]{rid},1,(uint)Marshal.SizeOf(typeof(Rid)));
        }
        void Rebind(){
            var opts=app.Settings;
            string now=opts.GlobalKeys+";"+opts.StopKey+";"+opts.CleanKey+";"+opts.MuteKey+";"+opts.RandomKey+";"+String.Join(",",opts.VoiceKeys)+";"+String.Join(",",app.Pads.Where(p=>p.Key!="").Select(p=>p.Id+"/"+p.Key+"/"+p.Mode));
            now+=";"+String.Join(",",opts.Scenes.Where(s=>!String.IsNullOrEmpty(s.Key)).Select(s=>s.Id+"/"+s.Key+"/"+s.Hold));
            if(config==now)return;config=now;Clear();
            Add(opts.StopKey,app.Stop);Add(opts.MuteKey,()=>app.Mute(!app.State.Muted));Add(opts.CleanKey,()=>app.Voice(0));Add(opts.RandomKey,()=>app.RandomPad());
            for(int i=1;i<opts.VoiceKeys.Length;i++){
                int id=i;
                Add(opts.VoiceKeys[i],()=>app.HoldVoice("key/"+id,id,true),()=>app.HoldVoice("key/"+id,id,false));
            }
            foreach(var p in app.Pads.Where(x=>!String.IsNullOrEmpty(x.Key))){
                int id=p.Id;
                Func<Pad> find=()=>app.Pads.FirstOrDefault(x=>x.Id==id);
                Add(p.Key,()=>{var current=find();if(current!=null)app.Play(current);},
                    p.Mode=="Hold"||p.Mode=="Hold loop"?new Action(()=>{var current=find();if(current!=null)app.Release(current);}):null);
            }
            foreach(var scene in opts.Scenes.Where(x=>!String.IsNullOrWhiteSpace(x.Key))){
                int id=scene.Id;
                Add(scene.Key,()=>app.LaunchScene(id),scene.Hold?new Action(()=>app.ReleaseSceneKey(id)):null);
            }
            if(opts.GlobalKeys){
                int code=0x2910;
                foreach(var b in bindings){
                    if(RegisterHotKey(handle,++code,b.Mods|0x4000,(uint)b.Vk))registered[code]=b;
                    else app.Message("Shortcut already in use · "+b.Name);
                }
                if(bindings.Any(b=>b.Up!=null))raw=RawInput(true);
            }
        }
        void Add(string name,Action down,Action up=null){
            if(String.IsNullOrWhiteSpace(name))return;
            uint mods=0;Key key=Key.None;
            foreach(string tok in name.Split('+')){
                var t=tok.Trim().ToLowerInvariant();
                if(t=="ctrl"||t=="control")mods|=2;
                else if(t=="alt")mods|=1;
                else if(t=="shift")mods|=4;
                else if(!Enum.TryParse<Key>(t.Length==1&&char.IsDigit(t[0])?"D"+t:t,true,out key))return;
            }
            int vk=KeyInterop.VirtualKeyFromKey(key);
            if(vk<=0||bindings.Exists(x=>x.Vk==vk&&x.Mods==mods)){app.Message("Duplicate or unknown shortcut · "+name);return;}
            bindings.Add(new Binding{Vk=vk,Mods=mods,Down=down,Up=up,Name=name});
        }
        bool Editing(){return window.IsActive&&(window.IsCapturingKey||Keyboard.FocusedElement is TextBoxBase||Keyboard.FocusedElement is System.Windows.Controls.PasswordBox);}
        void Press(Binding b){
            if(Editing()||held.ContainsKey(b.Vk))return;
            if(b.Up!=null)held[b.Vk]=b;
            b.Down();
        }
        void Release(int vk){
            Binding b;if(held.TryGetValue(vk,out b)){held.Remove(vk);b.Up();}
        }
        void Down(object sender,KeyEventArgs e){
            if(app.Settings.GlobalKeys||Editing()||e.IsRepeat||e.Handled)return;
            int vk=KeyInterop.VirtualKeyFromKey(e.Key==Key.System?e.SystemKey:e.Key);
            var b=bindings.FirstOrDefault(x=>x.Vk==vk&&x.Mods==(uint)Keyboard.Modifiers);
            if(b!=null){Press(b);e.Handled=true;}
        }
        void Up(object sender,KeyEventArgs e){Release(KeyInterop.VirtualKeyFromKey(e.Key==Key.System?e.SystemKey:e.Key));}
        void Blur(object sender,EventArgs e){if(!app.Settings.GlobalKeys)foreach(var key in held.Keys.ToArray())Release(key);}
        IntPtr Hook(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled){
            if(message==0x312){
                Binding b;if(registered.TryGetValue(wp.ToInt32(),out b)){Press(b);handled=true;}
            }else if(message==0xff&&held.Count>0){
                Raw r;uint size=(uint)Marshal.SizeOf(typeof(Raw));
                if(GetRawInputData(lp,0x10000003,out r,ref size,(uint)(8+2*IntPtr.Size))!=uint.MaxValue&&r.type==1&&(r.flags&1)!=0)Release(r.key);
            }
            return IntPtr.Zero;
        }
        void Tick(object sender,EventArgs e){
            if(held.Count>0)foreach(var vk in held.Keys.ToArray())if((GetAsyncKeyState(vk)&0x8000)==0)Release(vk);
            if(app.Settings.AppBoards.Count==0){app.ProfileActive=false;previous=IntPtr.Zero;return;}
            var hwnd=GetForegroundWindow();if(hwnd==previous||hwnd==IntPtr.Zero)return;previous=hwnd;
            uint pid;GetWindowThreadProcessId(hwnd,out pid);
            app.ProfileActive=false;
            try{
                using(var p=Process.GetProcessById((int)pid)){
                    var pair=app.Settings.AppBoards.FirstOrDefault(k=>k.Key.Equals(p.ProcessName+".exe",StringComparison.OrdinalIgnoreCase));
                    app.ProfileActive=pair.Value!=null;
                    if(pair.Value!=null&&pair.Value!=app.Board){
                        foreach(var vk in held.Keys.ToArray())Release(vk);
                        app.SetBoard(pair.Value);
                    }
                }
            }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        }
        public void Dispose(){
            timer.Stop();Clear();
            source.RemoveHook(Hook);app.HotkeysChanged-=Rebind;
            window.PreviewKeyDown-=Down;window.PreviewKeyUp-=Up;window.Deactivated-=Blur;
        }
    }
}
