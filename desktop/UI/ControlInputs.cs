using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Relay
{
    // Windows multimedia input stays on the UI message pump. No device handle is
    // requested until the user chooses a device. CC state is coalesced at 25 Hz.
    internal sealed class ControlInputs : IDisposable
    {
        const string Lib="winmm.dll";
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct MidiInputCaps
        {
            public ushort Manufacturer, Product;
            public uint Version;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
            public uint Support;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct MidiOutputCaps
        {
            public ushort Manufacturer, Product;
            public uint Version;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
            public ushort Technology,Voices,Notes,Channels;
            public uint Support;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct XState
        {
            public uint Packet;
            public ushort Buttons;
            public byte Lt,Rt;
            public short Lx,Ly,Rx,Ry;
        }
        [DllImport(Lib)] static extern uint midiInGetNumDevs();
        [DllImport(Lib)] static extern uint midiOutGetNumDevs();
        [DllImport(Lib,ExactSpelling=true)] static extern uint midiInGetDevCapsW(UIntPtr id,out MidiInputCaps caps,uint size);
        [DllImport(Lib,ExactSpelling=true)] static extern uint midiOutGetDevCapsW(UIntPtr id,out MidiOutputCaps caps,uint size);
        [DllImport(Lib)] static extern uint midiInOpen(out IntPtr device,uint index,IntPtr window,UIntPtr user,uint flags);
        [DllImport(Lib)] static extern uint midiInStart(IntPtr device);
        [DllImport(Lib)] static extern uint midiInStop(IntPtr device);
        [DllImport(Lib)] static extern uint midiInReset(IntPtr device);
        [DllImport(Lib)] static extern uint midiInClose(IntPtr device);
        [DllImport(Lib)] static extern uint midiOutOpen(out IntPtr device,uint index,UIntPtr callback,UIntPtr user,uint flags);
        [DllImport(Lib)] static extern uint midiOutShortMsg(IntPtr device,uint message);
        [DllImport(Lib)] static extern uint midiOutClose(IntPtr device);
        [DllImport("Xinput1_4.dll")] static extern uint XInputGetState(uint index,out XState state);

        public static Dictionary<string,uint> MidiDevices(bool output)
        {
            var list=new Dictionary<string,uint>();
            uint n=output?midiOutGetNumDevs():midiInGetNumDevs();
            for(uint i=0;i<n;i++)
            {
                string name;
                if(output)
                {
                    MidiOutputCaps c;
                    if(midiOutGetDevCapsW(new UIntPtr(i),out c,(uint)Marshal.SizeOf(typeof(MidiOutputCaps)))!=0)continue;
                    name=c.Name+" · "+c.Manufacturer+"."+c.Product;
                }
                else
                {
                    MidiInputCaps c;
                    if(midiInGetDevCapsW(new UIntPtr(i),out c,(uint)Marshal.SizeOf(typeof(MidiInputCaps)))!=0)continue;
                    name=c.Name+" · "+c.Manufacturer+"."+c.Product;
                }
                string title=name;int k=1;
                while(list.ContainsKey(title))title=name+" #"+(++k).ToString();
                list.Add(title,i);
            }
            return list;
        }
        readonly Controller app;
        readonly DispatcherTimer pollGame=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
        readonly DispatcherTimer pollMidi=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        readonly DispatcherTimer lights=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(90)};
        readonly DispatcherTimer apply=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
        readonly Dictionary<string,Action<bool>> releases=new Dictionary<string,Action<bool>>();
        readonly Dictionary<string,int> feedback=new Dictionary<string,int>();
        readonly HashSet<string> down=new HashSet<string>();
        static readonly string[] Buttons={"D-pad up","D-pad down","D-pad left","D-pad right","Start","Back","Left stick","Right stick","LB","RB","","","A","B","X","Y","LT","RT"};
        IntPtr input,output;
        uint inputId,lightId;
        HwndSource source;
        bool gameSeen;
        int previous;
        public Action<string> Learn;
        public string MidiState="MIDI off",GameState="Gamepad off";
        public ControlInputs(Controller controller)
        {
            app=controller;
            if(app.Settings.ControlMap==null)app.Settings.ControlMap=new Dictionary<string,string>();
            pollMidi.Tick+=(s,e)=>VerifyDevice();
            pollGame.Tick+=(s,e)=>Game();
            lights.Tick+=(s,e)=>RefreshLights();
            apply.Tick+=(s,e)=>{apply.Stop();app.ApplySettings();};
        }
        public void Open(Window w)
        {
            source=PresentationSource.FromVisual(w) as HwndSource;
            if(source==null)return;
            source.AddHook(Receive);Configure();
        }
        public void Configure()
        {
            CloseMidi();Release("Gamepad ");pollGame.Stop();gameSeen=false;
            GameState="Gamepad off";MidiState="MIDI off";
            var settings=app.Settings;
            if(settings.GamepadSlot>=0&&settings.GamepadSlot<4)
            {
                GameState="Gamepad waiting";Game();pollGame.Start();
            }
            if(String.IsNullOrEmpty(settings.MidiInput)||source==null)return;
            if(!MidiDevices(false).TryGetValue(settings.MidiInput,out inputId)){MidiState="Input missing · reconnect";return;}
            uint code=midiInOpen(out input,inputId,source.Handle,UIntPtr.Zero,0x10000);
            if(code==0)code=midiInStart(input);
            if(code!=0){CloseMidi();MidiState="MIDI input unavailable · "+code;return;}
            MidiState="MIDI connected";pollMidi.Start();
            if(String.IsNullOrEmpty(settings.MidiLights))return;
            if(!MidiDevices(true).TryGetValue(settings.MidiLights,out lightId)){MidiState+=" · lights missing";return;}
            if(midiOutOpen(out output,lightId,UIntPtr.Zero,UIntPtr.Zero,0)!=0){MidiState+=" · lights busy";return;}
            MidiState+=" · lights on";lights.Start();
        }
        void VerifyDevice()
        {
            uint id;
            if(!MidiDevices(false).TryGetValue(app.Settings.MidiInput,out id)||id!=inputId||
                output!=IntPtr.Zero&&(!MidiDevices(true).TryGetValue(app.Settings.MidiLights,out id)||id!=lightId))
            {
                CloseMidi();MidiState="MIDI changed · reconnect";
                app.Message(MidiState);
            }
        }
        IntPtr Receive(IntPtr hwnd,int message,IntPtr wparam,IntPtr lparam,ref bool handled)
        {
            if(input==IntPtr.Zero||wparam!=input)return IntPtr.Zero;
            if(message==0x3c3||message==0x3cc){Midi(unchecked((uint)lparam.ToInt64()));handled=true;}
            else if(message==0x3c2||message==0x3c5||message==0x3c6)
            {
                Release("MIDI ");
                if(message==0x3c2){input=IntPtr.Zero;CloseMidi();MidiState="MIDI disconnected";}
            }
            return IntPtr.Zero;
        }
        internal void Midi(uint data)
        {
            uint status=data&0xf0;
            if(status!=0x90&&status!=0x80&&status!=0xb0)return;
            int k=(int)((data>>8)&0x7f),value=(int)((data>>16)&0x7f);
            string key="MIDI "+((data&15)+1)+(status==0xb0?" CC ":" note ")+k;
            Event(key,status==0x80?0:value,status==0xb0);
        }
        void Game()
        {
            XState state;
            bool available=XInputGetState((uint)app.Settings.GamepadSlot,out state)==0;
            if(!available)
            {
                if(gameSeen)Release("Gamepad ");gameSeen=false;GameState="Gamepad disconnected";
                pollGame.Interval=TimeSpan.FromMilliseconds(750);return;
            }
            GameState="Gamepad "+(app.Settings.GamepadSlot+1)+" connected";
            int bits=state.Buttons|(state.Lt>90?65536:0)|(state.Rt>90?131072:0);
            GameBits(bits);
        }
        internal void GameBits(int bits)
        {
            if(!gameSeen){gameSeen=true;previous=bits;pollGame.Interval=TimeSpan.FromMilliseconds(16);return;}
            int changed=bits^previous;previous=bits;
            for(int i=0;i<Buttons.Length;i++)if((changed&(1<<i))!=0&&Buttons[i]!="")Event("Gamepad "+Buttons[i],(bits&(1<<i))!=0?127:0,false);
        }
        internal void Event(string key,int value,bool continuous)
        {
            bool pressed=value>=(continuous?64:1);
            if(Learn!=null)
            {
                if(pressed||continuous){var learn=Learn;Learn=null;learn(key);}
                return;
            }
            string command;
            var settings=app.Settings;
            if(!app.Settings.ControlMap.TryGetValue(key,out command)||command==null){
                if(!pressed)Up(key,false);
                return;
            }
            if(continuous&&command.StartsWith("level/"))
            {
                if(down.Contains(key))Up(key,false);
                double amount=value/127d;
                switch(command){
                    case "level/sounds":settings.LiveDb=Math.Round((-48+48*amount)*2)/2;break;
                    case "level/monitor":settings.LocalDb=Math.Round((-60+60*amount)*2)/2;break;
                    case "level/amount":settings.Amount=amount;break;
                    case "level/pitch":settings.Pitch=Math.Round((amount*24-12)*2)/2;break;
                    case "level/tone":settings.Tone=amount;break;
                    case "level/room":settings.Room=amount;break;
                    case "level/duck":settings.DuckDb=Math.Round(amount*24);break;
                    default:return;
                }
                if(!apply.IsEnabled)apply.Start();return;
            }
            if(!pressed){Up(key);return;}
            if(!down.Add(key))return;
            if(command=="stop"){app.Stop();return;}
            if(command=="mute"){if(app.State.Attached&&!app.State.Muted)app.Mute(true);return;}
            if(command=="clean"){if(app.CanUseMic)app.Voice(0);return;}
            if(command=="random"){if(app.State.Armed&&!app.State.Muted)app.RandomPad();return;}
            int i=command.IndexOf('/'),id;
            if(i<1||!int.TryParse(command.Substring(i+1),out id))return;
            switch(command.Substring(0,i))
            {
                case "scene":
                    if(!app.CanUseMic||!app.State.Armed||app.State.Muted)return;
                    var owner=app.PressScene(id,key);
                    if(owner!=null)releases[key]=deliberate=>{
                        string current;
                        owner(deliberate&&settings.ControlMap.TryGetValue(key,out current)&&current==command);
                    };
                    return;
                case "voice":
                    if(id<=0||id>=Controller.Voices.Length||!app.CanUseMic||!app.State.Armed||app.State.Muted)return;
                    app.HoldVoice(key,id,true);releases[key]=deliberate=>app.HoldVoice(key,id,false);return;
                case "pad":case "preview":
                    bool local=command.StartsWith("preview/");
                    if(!app.State.Attached||!local&&(!app.State.Armed||app.State.Muted))return;
                    Pad p=app.Pads.FirstOrDefault(x=>x.Id==id);if(p==null)return;
                    if(local){app.Play(p,true);return;}
                    var releasePad=app.PressPad(p);
                    if(releasePad!=null)releases[key]=deliberate=>releasePad();
                    return;
            }
        }
        void Up(string key,bool deliberate=true)
        {
            down.Remove(key);Action<bool> a;
            if(releases.TryGetValue(key,out a)){releases.Remove(key);a(deliberate);}
        }
        public void Release(string prefix="")
        {
            foreach(var key in down.Where(k=>k.StartsWith(prefix,StringComparison.Ordinal)).ToArray())Up(key,false);
            if(prefix==""){app.DropSceneInput("MIDI ");app.DropSceneInput("Gamepad ");}
            else app.DropSceneInput(prefix);
        }
        public void LearnNext(Action<string> handler)
        {
            Release();Learn=handler;
        }
        bool Active(string value)
        {
            int id;
            if(value=="mute")return app.State.Muted;
            if(value=="clean")return app.CanUseMic&&app.State.Voice==0&&app.State.Armed;
            if(value==null||!int.TryParse(value.Substring(value.IndexOf('/')+1),out id))return false;
            if(value.StartsWith("voice/"))return app.CanUseMic&&app.State.Armed&&app.State.Voice==id;
            if(value.StartsWith("scene/"))return !app.PrivateScene&&app.HasScene(id);
            if(value.StartsWith("pad/")||value.StartsWith("preview/"))
            {
                var p=app.Pads.FirstOrDefault(x=>x.Id==id);
                return p!=null&&(value.StartsWith("pad/")?app.IsPlaying(p):app.IsPreview(p));
            }
            return false;
        }
        internal static uint LightMessage(string key,int velocity)
        {
            string[] parts=key.Split(' ');int ch,k;
            if(parts.Length!=4||parts[0]!="MIDI"||parts[2]!="note"||!int.TryParse(parts[1],out ch)||!int.TryParse(parts[3],out k)||ch<1||ch>16||k<0||k>127)return 0;
            return (uint)(0x90|(ch-1)|(k<<8)|((velocity&127)<<16));
        }
        void RefreshLights()
        {
            if(output==IntPtr.Zero)return;
            foreach(var pair in app.Settings.ControlMap)
            {
                if(!pair.Key.StartsWith("MIDI ")||!pair.Key.Contains(" note "))continue;
                int v=Active(pair.Value)?127:0,old;
                if(feedback.TryGetValue(pair.Key,out old)&&old==v)continue;
                var m=LightMessage(pair.Key,v);
                if(m!=0&&midiOutShortMsg(output,m)!=0){CloseLights();MidiState="MIDI active · lights unavailable";return;}
                feedback[pair.Key]=v;
            }
        }
        void CloseLights()
        {
            lights.Stop();
            if(output==IntPtr.Zero)return;
            foreach(var pair in feedback)if(pair.Value!=0)midiOutShortMsg(output,LightMessage(pair.Key,0));
            midiOutClose(output);output=IntPtr.Zero;feedback.Clear();
        }
        void CloseMidi()
        {
            pollMidi.Stop();Release("MIDI ");
            var handle=input;input=IntPtr.Zero;
            if(handle!=IntPtr.Zero){midiInStop(handle);midiInReset(handle);midiInClose(handle);}
            CloseLights();
        }
        public void Dispose()
        {
            pollGame.Stop();apply.Stop();CloseMidi();Release();
            if(source!=null&&!source.IsDisposed)source.RemoveHook(Receive);
            source=null;Learn=null;
        }
    }
}
