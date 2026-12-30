using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace Relay
{
    public sealed class Pad
    {
        public int Id;
        public string Name="", Board="Favorites", Tags="", Source="", Key="", Group="", Mode="Restart", Color="#8CE9C5";
        // Cold rows share their packed media ID with the waveform handle.
        // Drafts, relinks and legacy JSON still use the full text identifier.
        object asset="";
        public string Hash {
            get{return asset is Storage.DeferredShape shape?shape.Hash:(string)asset;}
            set{asset=value;}
        }
        // Stored pads share a media root. An explicit path (draft, render or
        // relink) always replaces the binding, including on a cloned pad.
        object file="";
        public string File {
            get{return file is Media media?media.Content(Hash):(string)file;}
            set{file=value;}
        }
        // Only called while binding untouched database rows. Keep the decoded
        // hash through the directory lookup, then release the redundant text.
        internal void BindMedia(Media media){
            file=media;
            if(peaks is Storage.DeferredShape shape)asset=shape;
        }
        public double Duration, GainDb, PeakDb, Loudness;
        public bool Favorite, Reverse, Normalize, Missing;
        public bool DuckUnderSpeech=true, VolumeLocked, ProtectPlayback;
        public int Uses, Artwork=-1;
        // An untouched sound has no per-pad editor allocation. The defaults
        // also cover legacy boards without sends, crossfade or scene settings.
        sealed class Edits
        {
            public double Start, End, Pan, FadeInMs=4, FadeOutMs=8, Speed=1, Pitch, CooldownMs;
            public double LiveSend=1, MonitorSend=1, LoopCrossfadeMs;
            public int Priority=1, OtherPads, MaxCopies=2, SceneVoice=-1;
            public Edits Clone(){return (Edits)MemberwiseClone();}
        }
        static readonly Edits defaults=new Edits();
        Edits edits;
        Edits Values=>edits??defaults;
        Edits Edit=>edits??(edits=new Edits());
        public double Start {get=>Values.Start;set{if(value!=Values.Start)Edit.Start=value;}}
        public double End {get=>Values.End;set{if(value!=Values.End)Edit.End=value;}}
        public double Pan {get=>Values.Pan;set{if(value!=Values.Pan)Edit.Pan=value;}}
        public double FadeInMs {get=>Values.FadeInMs;set{if(value!=Values.FadeInMs)Edit.FadeInMs=value;}}
        public double FadeOutMs {get=>Values.FadeOutMs;set{if(value!=Values.FadeOutMs)Edit.FadeOutMs=value;}}
        public double Speed {get=>Values.Speed;set{if(value!=Values.Speed)Edit.Speed=value;}}
        public double Pitch {get=>Values.Pitch;set{if(value!=Values.Pitch)Edit.Pitch=value;}}
        public double CooldownMs {get=>Values.CooldownMs;set{if(value!=Values.CooldownMs)Edit.CooldownMs=value;}}
        public double LiveSend {get=>Values.LiveSend;set{if(value!=Values.LiveSend)Edit.LiveSend=value;}}
        public double MonitorSend {get=>Values.MonitorSend;set{if(value!=Values.MonitorSend)Edit.MonitorSend=value;}}
        public double LoopCrossfadeMs {get=>Values.LoopCrossfadeMs;set{if(value!=Values.LoopCrossfadeMs)Edit.LoopCrossfadeMs=value;}}
        public int Priority {get=>Values.Priority;set{if(value!=Values.Priority)Edit.Priority=value;}}
        public int OtherPads {get=>Values.OtherPads;set{if(value!=Values.OtherPads)Edit.OtherPads=value;}}
        public int MaxCopies {get=>Values.MaxCopies;set{if(value!=Values.MaxCopies)Edit.MaxCopies=value;}}
        public int SceneVoice {get=>Values.SceneVoice;set{if(value!=Values.SceneVoice)Edit.SceneVoice=value;}}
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
        public string Transcript="";
        public Pad Clone(){
            var copy=(Pad)MemberwiseClone();
            copy.edits=edits?.Clone();
            return copy;
        }
        // Start, End, Duration in seconds, End=0 means end of source. Pan -1 to 1.
    }
    public sealed partial class Settings
    {
        public int Channel, Voice, Replay;
        public string Theme="Paper", PadDesign="Print", Accent="Signal";
        public bool Sidebar=true, ShowTiming=true, ShowMeters=true, QuietMotion, GpuDrawing, QuickVoices=true, RememberBoard=true;
        public int PadDensity=1;
        public bool Standalone, PadsWhileMuted;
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
        public bool StripMuted, PadsOnly, VoiceWaiting;
        public bool VoicePaused=>Armed&&!Muted&&!StripMuted&&Neural==2&&Voice>=21&&Voice<=24;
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
