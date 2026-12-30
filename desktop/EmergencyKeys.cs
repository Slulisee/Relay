using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Relay
{
    // System-wide Stop and Mute have their own message queue. No keyboard
    // hook, polling or unconfigured input. Never touch a WPF object here.
    internal sealed class EmergencyKeys : IDisposable
    {
        const int Hotkey=0x0312, Quit=0x0012;
        [StructLayout(LayoutKind.Sequential)] struct Message {
            internal IntPtr window;
            internal int type;
            internal IntPtr id,chord;
            internal int time,x,y;
            internal uint extra;
        }
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        [DllImport("user32.dll")] static extern bool PeekMessageW(out Message message,IntPtr hwnd,uint min,uint max,uint remove);
        [DllImport("user32.dll")] static extern int GetMessageW(out Message message,IntPtr hwnd,uint min,uint max);
        [DllImport("user32.dll")] static extern bool PostThreadMessageW(uint thread,int message,IntPtr id,IntPtr data);

        readonly Action<bool,int> pressed;
        readonly Thread worker;
        readonly int stopChord,muteChord;
        readonly ManualResetEventSlim ready=new ManualResetEventSlim();
        uint threadId;
        int stopId,muteId;
        volatile bool closed;
        internal bool HasStop=>stopId!=0;
        internal bool HasMute=>muteId!=0;
        internal bool Matches(int stop,int mute){
            return stop==stopChord&&mute==muteChord&&(stop==0||HasStop)&&(mute==0||HasMute)&&worker.IsAlive;
        }
        internal EmergencyKeys(int stop,int mute,Action<bool,int> action){
            stopChord=stop;muteChord=mute;pressed=action;
            worker=new Thread(Run){Name="Relay Stop and Mute",IsBackground=true};
            worker.Start();
            ready.Wait();
        }
        static int Register(int chord,int id){
            if(chord==0)return 0;
            uint mods=(uint)(chord&0xffff)|0x4000u; // MOD_NOREPEAT
            return RegisterHotKey(IntPtr.Zero,id,mods,(uint)chord>>16)?id:0;
        }
        void Run(){
            try{
                // Force creation of this thread's queue even on a collision.
                PeekMessageW(out var message,IntPtr.Zero,0,0,0);
                threadId=GetCurrentThreadId();
                stopId=Register(stopChord,1);
                muteId=Register(muteChord,2);
                ready.Set();
                while(!closed&&GetMessageW(out message,IntPtr.Zero,0,0)>0){
                    if(closed||message.type!=Hotkey||message.window!=IntPtr.Zero)continue;
                    int id=unchecked((int)message.id.ToInt64());
                    int chord=unchecked((int)message.chord.ToInt64())&~0x4000;
                    if(id<=0)continue;
                    if(id==stopId&&chord==stopChord)pressed(false,message.time);
                    else if(id==muteId&&chord==muteChord)pressed(true,message.time);
                }
            }finally{
                if(stopId!=0)UnregisterHotKey(IntPtr.Zero,stopId);
                if(muteId!=0)UnregisterHotKey(IntPtr.Zero,muteId);
            }
        }
        public void Dispose(){
            if(closed)return;
            closed=true;
            if(worker.IsAlive){
                PostThreadMessageW(threadId,Quit,IntPtr.Zero,IntPtr.Zero);
                worker.Join(1000);
            }
            if(!worker.IsAlive)ready.Dispose();
        }
    }
}
