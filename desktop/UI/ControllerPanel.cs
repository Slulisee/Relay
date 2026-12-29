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
        ControlInputs controls;
        void StartControlSupport()
        {
            controls=new ControlInputs(app);
            SourceInitialized+=(s,e)=>controls.Open(this);
            Closed+=(s,e)=>controls.Dispose();
        }
        void OpenControls(Pad selectedPad=null)
        {
            var panel=PanelView("MIDI & gamepad");
            var input=ControlInputs.MidiDevices(false);
            var lights=ControlInputs.MidiDevices(true);
            var slots=new[]{"Off","Controller 1","Controller 2","Controller 3","Controller 4"};
            string device=S.MidiInput,feedback=S.MidiLights;
            int slot=Math.Min(3,Math.Max(-1,S.GamepadSlot));
            var statusText=Note("",Mint);
            Add(panel,statusText,0);
            var ins=new[]{"Off"}.Concat(input.Keys).ToList();
            var outs=new[]{"Off"}.Concat(lights.Keys).ToList();
            Add(panel,Labeled("MIDI input",Pick("MIDI input",ins,string.IsNullOrEmpty(device)?"Off":device,s=>device=s=="Off"?"":s)));
            Add(panel,Pair(Labeled("MIDI lights",Pick("MIDI lights",outs,String.IsNullOrEmpty(feedback)?"Off":feedback,s=>feedback=s=="Off"?"":s)),
                Labeled("XInput gamepad",Pick("Controller",slots.ToList(),slots[slot+1],s=>slot=Array.IndexOf(slots,s)-1))));
            Add(panel,Note("Enable lights only on a controller that accepts note feedback. A synthesizer may play the feedback notes. Gamepad buttons still reach your game.",Muted,12));
            var connect=Btn("Apply devices",()=>{
                S.MidiInput=device;S.MidiLights=String.IsNullOrEmpty(device)?"":feedback;S.GamepadSlot=slot;
                app.ApplySettings();controls.Configure();Message(controls.MidiState+"   ·   "+controls.GameState);
            },"link",Mint,MintInk);
            Add(panel,Pair(connect,Btn("Refresh list",()=>OpenControls(selectedPad),"undo")));
            Section(panel,"Learn a control");
            var names=new Dictionary<string,string>{
                {"Stop sounds","stop"},{"Mute only","mute"},{"Clean voice","clean"},{"Random pad","random"},
                {"CC · sound level","level/sounds"},{"CC · monitor level","level/monitor"},{"CC · voice amount","level/amount"},
                {"CC · voice pitch","level/pitch"},{"CC · tone","level/tone"},{"CC · room","level/room"},{"CC · ducking","level/duck"}
            };
            for(int i=1;i<Controller.Voices.Length;i++)names["Hold · "+VoiceName(i)]="voice/"+i;
            foreach(var scene in S.Scenes)names["Scene · "+scene.Name]="scene/"+scene.Id;
            var choices=hits.Take(24).ToList();
            if(selectedPad!=null&&!choices.Any(p=>p.Id==selectedPad.Id))choices.Insert(0,selectedPad);
            foreach(var p in choices)
            {
                names["Play · "+p.Name+"  #"+p.Id]="pad/"+p.Id;
                names["Preview · "+p.Name+"  #"+p.Id]="preview/"+p.Id;
            }
            string target=selectedPad==null?"Stop sounds":"Play · "+selectedPad.Name+"  #"+selectedPad.Id;
            var targetButton=Pick("Action",names.Keys.ToList(),target,t=>target=t);
            Add(panel,targetButton);
            var learned=T("Choose Learn, then press or move a control.",13,Muted);
            string key=null;
            var assign=Btn("Assign",null,"check",MintDim,Mint);assign.IsEnabled=false;
            var learn=Btn("Learn",()=>{
                controls.LearnNext(k=>{key=k;learned.Text=k;learned.Foreground=B(Mint);assign.IsEnabled=true;});
                learned.Text="Waiting for one note, CC or gamepad button…";learned.Foreground=B(Gold);assign.IsEnabled=false;
            },"record");
            Add(panel,Pair(learn,assign));Add(panel,learned);
            Add(panel,Note("Right-click any pad to assign it directly. Hold actions end on release. No control can enable or unmute live output.",Muted,12));
            Section(panel,"Assignments");
            var list=Col();
            Action map=null;
            map=()=>{
                list.Children.Clear();
                if(S.ControlMap.Count==0){list.Children.Add(Note("No assignments yet."));return;}
                foreach(var binding in S.ControlMap.OrderBy(x=>x.Key))
                {
                    string k=binding.Key,v=binding.Value??"";
                    var display=names.FirstOrDefault(x=>x.Value==v).Key;
                    if(String.IsNullOrEmpty(display))
                    {
                        int id;var p=int.TryParse(v.Substring(v.IndexOf('/')+1),out id)?app.Pads.FirstOrDefault(x=>x.Id==id):null;
                        display=p==null?"Missing pad":(v.StartsWith("preview/")?"Preview · ":"Play · ")+p.Name;
                    }
                    var remove=Btn("",()=>{
                        controls.Release();S.ControlMap.Remove(k);app.ApplySettings();controls.Configure();map();
                    },"close",Tile,Muted,"Remove assignment for "+k);
                    list.Children.Add(Space(Split(Col(T(k,13,Ink,true),T(display,13,Muted)),remove),0,0,0,9));
                }
            };
            assign.Click+=(s,e)=>{
                if(String.IsNullOrEmpty(key))return;
                var code=names[target];
                if(code.StartsWith("level/")&&!key.Contains(" CC ")){Message("Move a MIDI continuous controller to assign this action.");return;}
                if(S.ControlMap.ContainsKey(key)&&!Confirm("Replace the current assignment for "+key+"?"))return;
                controls.Release();S.ControlMap[key]=code;app.ApplySettings();controls.Configure();map();
                learned.Text="Assigned "+key+"   ·   "+target;assign.IsEnabled=false;key=null;
            };
            Add(panel,list);map();
            panelTick=()=>{
                string info=controls.MidiState+"    ·    "+controls.GameState;
                if(statusText.Text!=info)statusText.Text=info;
            };
            panelTick();
            panelCleanup=()=>controls.Learn=null;
        }
    }
}
