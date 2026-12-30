using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        static readonly string[] ControlLabels={"Stop sounds","Mute output","Clean voice","Random pad"};
        IEnumerable<KeyValuePair<string,string>> KeysFor(string[] controls,string[] voices)
        {
            for(int i=0;i<controls.Length;i++)yield return new KeyValuePair<string,string>(ControlLabels[i],controls[i]);
            for(int i=1;i<voices.Length;i++)yield return new KeyValuePair<string,string>("Voice · "+VoiceName(i),voices[i]);
            foreach(var scene in S.Scenes)yield return new KeyValuePair<string,string>("Scene · "+scene.Name,scene.Key);
        }
        string[] Controls(){return new[]{S.StopKey,S.MuteKey,S.CleanKey,S.RandomKey};}
        string KeyConflict(string key,int id,Scene ownScene=null)
        {
            if(String.IsNullOrWhiteSpace(key))return null;
            if(ReservedChord(key))return "Relay";
            if(S.Gestures.Any(g=>String.Equals(g.Key,key,StringComparison.OrdinalIgnoreCase)))return "Gestures";
            foreach(var pair in KeysFor(Controls(),S.VoiceKeys))
                if(String.Equals(pair.Value,key,StringComparison.OrdinalIgnoreCase)&&(ownScene==null||pair.Key!="Scene · "+ownScene.Name))return pair.Key;
            var pad=app.Pads.FirstOrDefault(p=>p.Id!=id&&String.Equals(p.Key,key,StringComparison.OrdinalIgnoreCase));
            return pad==null?null:pad.Name+" on "+pad.Board;
        }
        Button BindingButton(string initial,string label,Action<string> apply)
        {
            string key=initial??"";
            var b=Btn("",null,null,Bg,Ink,"Click to record a shortcut. Backspace clears, Escape cancels.");
            b.BorderBrush=B(Line);b.Padding=new Thickness(9,0,9,0);
            bool active=false;
            Action draw=()=>{
                b.Background=B(active?MintDim:Bg);
                b.Content=T(active?"Press keys…":key==""?"Unassigned":key,13,active?Mint:key==""?Muted:Ink,true);
                Ui.Name(b,label+" · "+(active?"Waiting for shortcut":key==""?"Unassigned":key));
            };
            Action end=()=>{if(!active)return;active=false;keyGrab=false;draw();};
            b.Click+=(s,e)=>{b.Focus();active=true;keyGrab=true;draw();};
            b.LostKeyboardFocus+=(s,e)=>end();
            b.PreviewKeyDown+=(s,e)=>{
                if(!active)return;
                e.Handled=true;
                var k=e.Key==Key.System?e.SystemKey:e.Key;
                if(k==Key.Escape){end();return;}
                if(k==Key.Back||k==Key.Delete){key="";apply(key);end();return;}
                if(k==Key.LeftAlt||k==Key.RightAlt||k==Key.LeftCtrl||k==Key.RightCtrl||k==Key.LeftShift||k==Key.RightShift||k==Key.LWin||k==Key.RWin||k==Key.None)return;
                var mods=Keyboard.Modifiers;
                if(mods.HasFlag(ModifierKeys.Windows)){Message("Use Ctrl, Alt or Shift instead of the Windows key.");return;}
                if(k==Key.Tab||k==Key.Return||k==Key.Space||k==Key.F4&&mods.HasFlag(ModifierKeys.Alt))
                {Message("Choose another shortcut. This key is used for navigation.");return;}
                if((mods&~ModifierKeys.Shift)==0&&((k>=Key.A&&k<=Key.Z)||(k>=Key.D0&&k<=Key.D9)))
                {Message("Include Ctrl or Alt with a letter or number to avoid capturing typed text.");return;}
                string next=(mods.HasFlag(ModifierKeys.Control)?"Ctrl+":"")+
                    (mods.HasFlag(ModifierKeys.Alt)?"Alt+":"")+
                    (mods.HasFlag(ModifierKeys.Shift)?"Shift+":"")+
                    (k>=Key.D0&&k<=Key.D9?((int)k-(int)Key.D0).ToString():k.ToString());
                if(ReservedChord(next)){Message("Choose another shortcut. This key is used for navigation.");return;}
                key=next;apply(key);end();
            };
            draw();return b;
        }
        void OpenHotkeys()
        {
            var panel=PanelView("Shortcuts & profiles");
            bool global=S.GlobalKeys;
            string[] controls=Controls();
            var voices=(string[])S.VoiceKeys.Clone();
            var profiles=new Dictionary<string,string>(S.AppBoards??new Dictionary<string,string>(),StringComparer.OrdinalIgnoreCase);
            Add(panel,Switch("Global hotkeys",global,v=>global=v),0);
            Add(panel,Note("Global keys work outside Relay. Click a field and press your shortcut. Backspace clears it. Esc cancels. Set pad shortcuts in Edit sound."));
            Func<string,string,Action<string>,Grid> binding=(name,key,set)=>{
                var g=Columns(-1,180);
                Put(g,T(name,14,Ink));Put(g,BindingButton(key,name,set),1);return g;
            };
            for(int i=0;i<controls.Length;i++){int j=i;Add(panel,binding(ControlLabels[i],controls[i],text=>controls[j]=text),6);}
            Add(panel,Note("Wait for Mute to be confirmed before pressing again. Unmuting leaves pads disarmed.",Muted,12),6);
            var gestures=S.Gestures.ToList();
            int gap=S.DoubleTapMs;
            AddGestures(panel,gestures,controls,voices,x=>gap=x);
            Section(panel,"App profiles");
            Add(panel,Note("Switch boards when an executable takes focus. Enter its file name, for example Game.exe. A focus change never sends audio."));
            var list=Col();
            Action refresh=null;
            refresh=()=>{
                list.Children.Clear();
                foreach(var key in profiles.Keys.OrderBy(x=>x))
                {
                    string exe=key;
                    var row=Split(T(exe+"   →   "+profiles[exe],13,Muted),Btn("",()=>{profiles.Remove(exe);refresh();},"close",Clear,Muted,"Remove "+exe));
                    list.Children.Add(row);
                }
            };
            refresh();Add(panel,list,0);
            var appName=Entry("","Executable file name");string board=app.Boards.FirstOrDefault()??"Favorites";
            Add(panel,Labeled("Executable",Field(appName)),4);
            var selector=Pick("Profile board",app.BoardViews().ToList(),board,text=>board=text);
            var addProfile=Btn("Assign",()=>{
                string exe=appName.Text.Trim();
                if(exe.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0||!exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||exe.Length<=4)
                {Message("Enter an executable file name ending in .exe.");return;}
                profiles[exe]=board;appName.Clear();refresh();
            },"plus");
            Add(panel,Split(selector,Space(addProfile,8)));
            bool pause=S.PauseDuringGames;
            Add(panel,Switch("Pause for app profiles",pause,v=>pause=v));
            Add(panel,Note("Pause library scans, WAV exports and speech generation while a linked app is in front."),4);
            Section(panel,"Voice shortcuts");
            for(int i=1;i<voices.Length;i++){int j=i;Add(panel,binding("Hold · "+VoiceName(i),voices[i],text=>voices[j]=text),5);}
            var save=Btn("Save shortcuts",()=>{
                if(global&&controls.Concat(voices).Concat(S.Scenes.Select(x=>x.Key)).Concat(app.Pads.Select(x=>x.Key)).Any(x=>x!=null&&(x=="F12"||x.EndsWith("+F12")))){Message("F12 is reserved by Windows. Choose another shortcut.");return;}
                var keys=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                foreach(var p in app.Pads)if(!String.IsNullOrWhiteSpace(p.Key))keys[p.Key]=p.Name+" on "+p.Board;
                foreach(var item in KeysFor(controls,voices).Concat(gestures.Select(g=>new KeyValuePair<string,string>(g.Target,g.Key))))
                {
                    if(String.IsNullOrWhiteSpace(item.Value))continue;
                    if(keys.ContainsKey(item.Value)){Message(item.Value+" is assigned to "+keys[item.Value]+" and "+item.Key+".");return;}
                    keys[item.Value]=item.Key;
                }
                S.StopKey=controls[0];S.MuteKey=controls[1];S.CleanKey=controls[2];S.RandomKey=controls[3];
                S.Gestures=gestures;S.DoubleTapMs=gap;S.VoiceKeys=voices;S.GlobalKeys=global;S.AppBoards=profiles;S.PauseDuringGames=pause;
                app.ApplySettings();ClosePanel();UpdateStatus(true);
            },"check",Mint,MintInk);
            Footer(save);
        }
    }
}
