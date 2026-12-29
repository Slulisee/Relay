using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        static readonly string[] Reserved={"F1","F2","F12","Ctrl+J","Ctrl+K","Ctrl+M","Ctrl+A","Ctrl+V","Ctrl+O","Ctrl+Z"};
        internal static bool ReservedChord(string key){
            return key.EndsWith("+F12",StringComparison.OrdinalIgnoreCase)||Reserved.Contains(key,StringComparer.OrdinalIgnoreCase);
        }
        void RefreshPins(){
            for(int i=1;i<favorites.Count;i++){
                var button=favorites[i];int voice=S.Pins[i-1];
                button.Tag=voice;
                Look(button,VoiceName(voice),null,Tile,Ink);
            }
            UpdateStatus(true);
        }
        void EditPins(){
            var panel=PanelView("Pin favorite voices");
            Add(panel,Note("Clean always comes first. Narrow windows show your first picks. Selecting a pinned voice swaps its position."),0);
            var pins=(int[])S.Pins.Clone();
            var slots=Col();Add(panel,slots);
            var choices=Controller.Voices.Skip(1).ToList();
            Action draw=null;
            draw=()=>{
                slots.Children.Clear();
                for(int i=0;i<pins.Length;i++){
                    int slot=i;
                    var row=Columns(42,-1);
                    Put(row,T("0"+(slot+1),14,Muted,true));
                    Put(row,Pick("Voice "+(slot+1),choices,VoiceName(pins[i]),s=>{
                        int id=choices.IndexOf(s)+1,other=Array.IndexOf(pins,id);
                        if(other>=0)pins[other]=pins[slot];
                        pins[slot]=id;draw();
                    }),1);Add(slots,row,7);
                }
            };
            draw();
            Add(panel,Btn("Reset order",()=>{pins=new Settings().Pins;draw();},"undo"));
            Footer(Btn("Save favorites",()=>{S.Pins=pins;S.QuickVoices=true;RefreshPins();RedrawPreferences();OpenAppearance();},"check",Mint,MintInk));
        }

        void AddGestures(StackPanel panel,List<Gesture> gestures,string[] controls,string[] voices,Action<int> gap)
        {
            Section(panel,"Gestures");
            var list=Col();Add(panel,list,0);
            Func<Gesture,string> name=g=>{
                if(g.Target=="Switch voice")return VoiceName(g.Id);
                if(g.Id==0)return g.Target;
                var pad=app.Pads.FirstOrDefault(x=>x.Id==g.Id);
                return g.Target+" · "+(pad==null?"Missing pad":pad.Name);
            };
            Action draw=null;
            draw=()=>{
                list.Children.Clear();
                foreach(var g in gestures){
                    var label=Col(T(g.Key+" · "+g.Mode,14,Ink,true),T(name(g),13,Muted));
                    Add(list,Split(label,Btn("",()=>{gestures.Remove(g);draw();},"close",Clear,Muted,"Remove "+g.Key)),5);
                }
            };
            draw();
            var draft=new Gesture();
            string keyboard="",source="Keyboard";
            var keys=new[]{"Keyboard","Mouse 4","Mouse 5"}.ToList();
            var chord=BindingButton("","Shortcut",s=>keyboard=s);
            Add(panel,Pair(Pick("Input",keys,source,s=>{source=s;chord.IsEnabled=s=="Keyboard";}),chord));
            var target=Col();
            var hint=Note("",Muted,12);
            Action describe=()=>{
                hint.Text=draft.Mode=="Double tap"?"The second tap fires. Single taps do nothing.":
                          draft.Mode=="While held"?"Release to stop or restore the previous voice.":
                          draft.Mode=="Toggle"?"Press again to stop or restore the previous voice.":
                          draft.Mode=="On release"?"Runs on key up. A lost release cancels the action.":
                          "Runs immediately. Choose a separate key for double taps.";
            };
            Action choose=()=>{
                target.Children.Clear();draft.Id=0;
                if(draft.Target=="Switch voice"){
                    var names=Controller.Voices.Skip(1).ToList();draft.Id=1;
                    Add(target,Pick("Voice",names,names[0],x=>draft.Id=names.IndexOf(x)+1),0);
                }else if(draft.Target=="Play pad"||draft.Target=="Preview pad"){
                    var pads=hits.Take(64).ToList();
                    if(pads.Count==0){Add(target,Note("No available choices."),0);return;}
                    var names=pads.Select(p=>p.Name+"  #"+p.Id).ToList();draft.Id=pads[0].Id;
                    Add(target,Pick("Sound",names,names[0],x=>draft.Id=pads[names.IndexOf(x)].Id),0);
                    if(hits.Count>64)Add(target,Note("Showing the first 64 results. Search your board before opening Hotkeys."),5);
                }
            };
            Add(panel,Pair(Pick("Gesture",Gesture.Modes.ToList(),draft.Mode,x=>{draft.Mode=x;describe();}),
                Pick("Action",Gesture.Targets.ToList(),draft.Target,x=>{draft.Target=x;choose();})),6);
            Add(panel,target,6);choose();Add(panel,hint,6);describe();
            Add(panel,Btn("Add gesture",()=>{
                draft.Key=source=="Keyboard"?keyboard:source;
                if(draft.Key==""){Message("Click to record a shortcut. Backspace clears, Escape cancels.");return;}
                if(!draft.Valid){Message("For hold and toggle, choose a pad or voice.");return;}
                if(gestures.Count>=128){Message("128 gestures");return;}
                var key=draft.Key;
                if(ReservedChord(key)||gestures.Any(g=>g.Key==key)||app.Pads.Any(p=>p.Key==key)||KeysFor(controls,voices).Any(k=>k.Value==key)){
                    Message("Shortcut already in use · "+key);return;
                }
                gestures.Add(new Gesture{Key=key,Mode=draft.Mode,Target=draft.Target,Id=draft.Id});draw();
            },"plus",MintDim,Mint));
            Add(panel,Tune("Double tap window",160,700,S.DoubleTapMs,10,n=>n+" ms",n=>gap((int)n)));
            Add(panel,Note("Mouse 4 and 5 still reach other apps. Global hotkeys apply to gestures too. Save shortcuts to confirm.",Muted,12));
        }
    }
}
