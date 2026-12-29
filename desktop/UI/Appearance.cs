using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using static Relay.Ui;

namespace Relay
{
    static partial class Ui
    {
        static readonly Dictionary<string,SolidColorBrush> semantic=new Dictionary<string,SolidColorBrush>();
        public static bool Light {get;private set;}
        public static readonly string[] Themes={"Paper","Graphite","Blueprint","Plum","Frost","System"};
        public static readonly string[] Accents={"Signal","Cobalt","Jade","Iris","Rose"};
        public const string Brand="#FFFF5A2D", Rail="#FF242527", Bright="#FFFFFFFF", RailSoft="#FFCCCDCA", RailMid="#FF363737";
        static void Set(string key,string hex)
        {
            var c=(Color)ColorConverter.ConvertFromString("#"+hex);
            if(!semantic.ContainsKey(key))semantic.Add(key,new SolidColorBrush(c));
            else semantic[key].Color=c;
        }
        public static int Caption(){var c=B(Bg).Color;return c.R|(c.G<<8)|(c.B<<16);}
        public static void ApplyTheme(Settings settings,Window window)
        {
            string mode=settings.Theme;
            if(mode=="System"){
                object value=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1);
                mode=Equals(value,0)?"Graphite":"Paper";
            }
            string row;
            switch(mode)
            {
                case "Graphite":row="1D1D1B 232422 30312F 424340 4E504D FAF9F4 C3C4C1 A8ABA6 141513 B8B8B3 343533";break;
                case "Blueprint":row="101928 182438 23344A 36445D 405571 F7FAFF C1D2E5 A9BBD3 0A101C ACC4E7 20314D";break;
                case "Plum":row="221B24 312535 3D3042 514056 5F4F63 FEF8FF E2CDE1 C7AEC6 181319 E0C4DF 392B3F";break;
                case "Frost":row="F0F4FA FFFFFF E2E9F1 D9E0E9 BAC7D3 141E2D 3C5066 4D6073 172337 C6D5E9 2D405F";break;
                default:row="F5F4EF FFFEF9 E9E8E2 DEDDD5 C9C9C1 1D1E1A 50514D 60625D 222320 C9CAC4 373934";break;
            }
            string[] keys={Bg,Sheet,Tile,Mid,Line,Ink,Muted,Soft,Rail,RailSoft,RailMid};
            string[] colors=row.Split(' ');
            for(int i=0;i<keys.Length;i++)Set(keys[i],colors[i]);
            Light=colors[0].StartsWith("F");
            int j=Math.Max(0,Array.IndexOf(Accents,settings.Accent));
            string[] stamps={"FF602B","708CFF","5BD2A7","BB92FF","FF81A2"};
            string[] dark={"B02F08","204AB1","02634B","6529A6","A01F4D"};
            string[] light={"FF996F","A8B9FF","73E6B7","D2B9FF","FFB1C6"};
            string[] tint={"FFDFCF","DEE6FF","CDEDDD","EADFFF","FFDDE6"};
            string[] shade={"542F24","223860","123F35","412953","4B2035"};
            Set(Brand,stamps[j]);Set(Mint,Light?dark[j]:light[j]);Set(MintInk,Light?"FFFFFF":"161717");
            Set(MintDim,Light?tint[j]:shade[j]);Set(Red,Light?"A62B2B":"FFA19D");Set(RedDim,Light?"F6DEDA":"502535");
            Set(Lilac,Light?"274D99":"A6C9FF");Set(LilacDim,Light?"DEE7F7":"20365B");
            Set(Gold,Light?"82500F":"FFCC73");Set(GoldDim,Light?"FCE4BC":"523A24");
            if(window!=null&&window.IsSourceInitialized()&&!SystemParameters.HighContrast)
            {
                int flag=Light?0:1, title=Caption();
                IntPtr h=new WindowInteropHelper(window).Handle;
                DwmSetWindowAttribute(h,20,ref flag,4);DwmSetWindowAttribute(h,35,ref title,4);
            }
        }
        static bool IsSourceInitialized(this Window w){return new WindowInteropHelper(w).Handle!=IntPtr.Zero;}
    }
    public sealed partial class MainWindow
    {
        void RedrawPreferences()
        {
            ApplyTheme(S,this);
            app.ApplySettings();
            Layout();UpdateStatus(true);RefreshBoard(true);
        }
        void OpenAppearance()
        {
            var view=PanelView("Appearance & language");
            string[] labels={"System language","English","Deutsch","Français","Español"};
            string[] codes={"auto","en","de","fr","es"};
            Add(view,Labeled("Language",Pick("Language",labels.ToList(),labels[Math.Max(0,Array.IndexOf(codes,S.Language))],
                v=>{S.Language=codes[Array.IndexOf(labels,v)];Loc.Select(this,S.Language);RedrawPreferences();OpenAppearance();})),0);
            Add(view,Pair(Labeled("Theme",Pick("Theme",Themes.ToList(),S.Theme,v=>{S.Theme=v;RedrawPreferences();})),
                Labeled("Accent",Pick("Accent",Accents.ToList(),S.Accent,v=>{S.Accent=v;RedrawPreferences();}))));
            Section(view,"Soundboard");
            string[] designs={"Print","Waveforms","Plain"};
            string[] sizes={"Small","Medium","Large"};
            Add(view,Pair(Labeled("Pad style",Pick("Pad style",designs.ToList(),S.PadDesign,v=>{S.PadDesign=v;RedrawPreferences();})),
                Labeled("Pad size",Pick("Pad size",sizes.ToList(),sizes[Math.Max(0,Math.Min(2,S.PadDensity))],v=>{S.PadDensity=Array.IndexOf(sizes,v);RedrawPreferences();}))));
            Add(view,Switch("Show sidebar",S.Sidebar,b=>{S.Sidebar=b;RedrawPreferences();}));
            Add(view,Switch("Voice shortcuts",S.QuickVoices,b=>{S.QuickVoices=b;RedrawPreferences();}));
            Add(view,Btn("Pin favorite voices",EditPins,"wave"),5);
            Add(view,Switch("Sound durations",S.ShowTiming,b=>{S.ShowTiming=b;RedrawPreferences();}));
            Add(view,Switch("Level meters",S.ShowMeters,b=>{S.ShowMeters=b;RedrawPreferences();}));
            Add(view,Switch("Reduce motion",S.QuietMotion,b=>{S.QuietMotion=b;RedrawPreferences();}));
            Add(view,Switch("GPU drawing after restart",S.GpuDrawing,b=>{S.GpuDrawing=b;RedrawPreferences();}));
            Add(view,Switch("Reopen last board",S.RememberBoard,b=>{S.RememberBoard=b;RedrawPreferences();}));
            Add(view,Btn("Reset appearance",()=>{
                S.Theme="Paper";S.Accent="Signal";S.PadDensity=1;S.PadDesign="Print";
                S.Pins=new Settings().Pins;RefreshPins();
                S.ShowMeters=S.ShowTiming=S.Sidebar=S.QuickVoices=true;S.QuietMotion=S.GpuDrawing=false;
                RedrawPreferences();OpenAppearance();
            },"undo"));
        }
    }
}
