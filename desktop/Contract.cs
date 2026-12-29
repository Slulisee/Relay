using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace Relay
{
    public sealed class Pad
    {
        public int Id;
        public string Name="", Board="Favorites", Tags="", Source="", Hash="", Key="", Group="", Mode="Restart", Color="#8CE9C5";
        // Stored pads share a media root. An explicit path (draft, render or
        // relink) always replaces the binding, including on a cloned pad.
        object file="";
        public string File {
            get{return file is Media media?media.Content(Hash):(string)file;}
            set{file=value;}
        }
        internal void BindMedia(Media media){file=media;}
        public double Duration, Start, End, GainDb, Pan, FadeInMs=4, FadeOutMs=8, Speed=1, Pitch, CooldownMs;
        public double PeakDb, Loudness;
        public bool Favorite, Reverse, Normalize, Missing;
        // Field initializers preserve both sends and normal ducking for older libraries and packs.
        public double LiveSend=1, MonitorSend=1, LoopCrossfadeMs;
        public bool DuckUnderSpeech=true, VolumeLocked;
        public int Priority=1; // 0 low, 1 normal, 2 high
        public bool ProtectPlayback;
        public int OtherPads; // 0 mix, 1 mute during playback, 2 stop when triggered
        public int MaxCopies=2, Uses;
        public long LastUsed;
        // A published waveform is shared by clones and identical library rows.
        // Analysis always assigns a new buffer before it writes a single peak.
        object peaks=Array.Empty<float>();
        public float[] Peaks {
            get{return peaks is Storage.DeferredShape shape?shape.Resolve():(float[])peaks;}
            set{peaks=value;}
        }
        internal void DeferShape(Storage.DeferredShape shape){peaks=shape;}
        internal bool Deferred=>peaks is Storage.DeferredShape shape&&!shape.Loaded;
        public int SceneVoice=-1, Artwork=-1;
        public string Transcript="";
        public Pad Clone(){return (Pad)MemberwiseClone();}
        // Start, End, Duration in seconds, End=0 means end of source. Pan -1 to 1.
    }
    public sealed partial class Settings
    {
        public int Channel, Voice, Replay;
        public string Theme="Paper", PadDesign="Print", Accent="Signal";
        public bool Sidebar=true, ShowTiming=true, ShowMeters=true, QuietMotion, GpuDrawing, QuickVoices=true, RememberBoard=true;
        public int PadDensity=1;
        public bool Standalone;
        public string MicDevice="",MonitorDevice="",OutputDevice="";
        public bool Monitor=true, Listen, Center, GlobalKeys, Topmost, MinimizeToTray=true, VoiceLock=true;
        public double LiveDb=0, LocalDb=-12, DuckDb=6, Amount=1, Tone=.5, Room=.5, Pitch;
        public string StopKey="Ctrl+Shift+F10", MuteKey="Ctrl+Shift+F11", CleanKey="Ctrl+Shift+F9", RandomKey="";
        public string[] VoiceKeys=new string[26];
        public Dictionary<string, string> AppBoards=new Dictionary<string, string>();
        public Dictionary<string,double[]> Presets=new Dictionary<string,double[]>();
        public string SelectedBoard="Favorites";
        public string MidiInput="", MidiLights="";
        public int GamepadSlot=-1;
        public Dictionary<string,string> ControlMap=new Dictionary<string,string>();
        public int NextSceneId=1;
        public string Language="auto";
        public Dictionary<string,SpeechTemplate> SpeechTemplates=new Dictionary<string,SpeechTemplate>();
        public Dictionary<string,string> Pronunciations=new Dictionary<string,string>();
        public List<Scene> Scenes=new List<Scene>();
    }
    public sealed class State
    {
        public string Phase="offline", Note="Starting audio engine", Activity="";
        public int Rate, Frames, Playing, Voice, Misses, Neural;
        public double Left, Right, B1, A1, CallbackUs;
        public double InputCorrelation=double.NaN;
        public bool Armed, Muted, Preview, Recording, Loopback, Busy, Attached, Simulated;
    }
    public partial class Controller
    {
        public static readonly string[] Voices={"Clean","Dispatch","Intercom","Broadcast","Automaton","Broken link","Underwater","Giant","Tiny","Choir","Phantom","Velvet","Arcade","Clone","Helix","Cathedral","Submarine","Tremolo","Tunnel","Pixel","Echo","Ember","Glass","Hollow","My timbre","Rack only"};
        public static readonly string[] Modes={"One shot","Restart","Play / stop","Pause / resume","Overlap","Hold","Hold loop","Loop"};
        public event Action Changed, Meters;
        public event Action<string> Notify;
        public List<Pad> Pads=new List<Pad>();
        public Dictionary<string,string> Inputs=new Dictionary<string,string>(),Outputs=new Dictionary<string,string>();
        public List<string> Boards=new List<string>{"Favorites"};
        public List<string> SpeechVoices=new List<string>();
        public string Board="Favorites";
        public Settings Settings=new Settings();
        public State State=new State();
    }
}
