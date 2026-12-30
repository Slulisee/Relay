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
        static Scene ChainSounds(IList<Pad> selected)
        {
            var plan=new Scene{Name=selected.Count>0?selected[0].Name.Substring(0,Math.Min(45,selected[0].Name.Length))+" sequence":"New sequence"};
            int at=0;
            foreach(var pad in selected.Take(64))
            {
                if(at>=180000)break;
                plan.Cues.Add(new SceneCue{Id=pad.Id,At=at});
                at+=Math.Max(100,(int)Math.Ceiling(Math.Min(180,Media.Seconds(pad))*1000));
            }
            plan.Duration=Math.Min(180000,Math.Max(1000,at+200));
            return plan;
        }

        void OpenScenes()
        {
            var panel=PanelView("Scenes");
            var stripWarning=Note(Controller.MutedStripNotice,Gold);Add(panel,stripWarning,0);
            Add(panel,Note("Layer up to four held scenes. Ordinary scenes replace the current performance. Stop restores the underlying voice."),0);
            Add(panel,Pair(Btn("New scene",()=>OpenSequence(new Scene{Name="New scene"}),"plus",Mint,MintInk),
                Btn("Controllers",()=>OpenControls(),"tune")));
            if(S.Scenes.Count>0)Add(panel,CheckSceneSounds());
            var selected=hits.Where(x=>marked.Contains(x.Id)).ToList();
            if(selected.Count>0&&selected.Count<=64)
                Add(panel,Btn("Sequence "+selected.Count+" selected pads",()=>OpenSequence(ChainSounds(selected)),"board",LilacDim,Lilac));
            if(S.Scenes.Count==0)
            {
                Section(panel,"Try a starting point");
                Add(panel,Note("Create a draft from board sounds. Edit the timing and try a private rehearsal before you save."));
                Add(panel,Btn("Radio dispatch",()=>{
                    var draft=new Scene{Name="Radio dispatch",Duration=4800,Hold=true};
                    var pad=hits.FirstOrDefault(x=>!x.Missing);
                    if(pad!=null)draft.Cues.Add(new SceneCue{Kind="Play",Id=pad.Id,At=0});
                    draft.Cues.Add(new SceneCue{Kind="Voice",Id=1,At=250});
                    draft.Cues.Add(new SceneCue{Kind="Restore",At=4450});
                    OpenSequence(draft);
                },"wave"));
                if(hits.Count>0)Add(panel,Btn("Chain the first four pads",()=>OpenSequence(ChainSounds(hits.Take(4).ToList())),"board"));
                Add(panel,Note("You can also select pads with Ctrl+click, then use Edit batch to build a scene in board order."));
            }
            var line=Note("",Gold);Add(panel,line,10);
            var markers=new List<Action>();
            foreach(var saved in S.Scenes)
            {
                var scene=saved;
                var name=Loc.Raw(scene.Name,15,Ink,true);name.ToolTip=scene.Name;
                string meta=scene.Cues.Count+" cues  ·  "+Ms(scene.Duration)+"  ·  "+(String.IsNullOrEmpty(scene.Key)?"No shortcut":(scene.Hold?"Hold ":"")+scene.Key);
                if(scene.AudioClock)meta=Loc.Text("Audio clock")+"  ·  "+meta;
                var edit=Btn("",()=>OpenSequence(scene.Copy()),"edit",Tile,Muted,"Edit "+scene.Name);
                var run=Btn("Live",()=>{if(app.HasScene(scene.Id)&&!app.PrivateScene)app.CancelScene(scene.Id);else if(CanSend())app.LaunchScene(scene.Id);},null,MintDim,Mint,"Start or stop "+scene.Name);
                var hear=Btn("",()=>app.LaunchScene(scene.Id,true),"phones",LilacDim,Lilac,"Rehearse sounds of "+scene.Name);
                var actions=Row(hear,Space(run,6),Space(edit,6));
                Add(panel,Box(Split(Col(name,Space(T(meta,12,Muted),0,3)),Space(actions,6)),Bg,10,10));
                int last=-1;
                markers.Add(()=>{
                    int mode=app.HasScene(scene.Id)?(app.PrivateScene?1:2):0;
                    run.IsEnabled=app.CanUseMic||mode==2;
                    hear.IsEnabled=app.CanUseMic||mode==1;
                    if(last==mode)return;last=mode;
                    Look(run,mode==2?"Stop":"Live",null,mode==2?RedDim:MintDim,mode==2?Red:Mint);
                    Look(hear,"",mode==1?"stop":"phones",LilacDim,Lilac);
                });
            }
            Add(panel,Note("Rehearse plays one sound at a time on "+Monitor+". Voice changes and loops only run live. Live scenes need an enabled output. Global keys follow your shortcut settings.",Muted,12),14);
            panelTick=()=>{
                Ui.Show(stripWarning,!app.CanUseMic);
                foreach(var mark in markers)mark();
                var scene=app.RunningScene;
                string title=scene==null?"":(app.PrivateScene?"Rehearsing":"Live")+" · "+scene.Name+"   "+(app.ScenePosition/1000d).ToString("0.0",Inv)+" / "+(scene.Duration/1000d).ToString("0.0",Inv)+" s";
                if(line.Text!=title)line.Text=title;
                Ui.Show(line,scene!=null);
            };
            panelTick();
        }

        void OpenSequence(Scene draft)
        {
            var previous=S.Scenes.FirstOrDefault(x=>x.Id==draft.Id);
            var panel=PanelView("Scene editor");
            var stripWarning=Note(Controller.MutedStripNotice,Gold);Add(panel,stripWarning,0);
            var name=Entry(draft.Name,"Scene name");name.MaxLength=64;
            var duration=Entry(draft.Duration.ToString(),"Length in milliseconds");duration.MaxLength=6;
            Add(panel,Pair(Labeled("Scene name",Field(name)),Labeled("Length · ms",Field(duration))),0);
            var ending=Col();
            var findEnding=Entry("","Find a pad by name or tag");
            var pickEnding=Btn("",null,"down",Bg,Ink,"Release sound");
            pickEnding.Padding=new Thickness(10,0,10,0);
            pickEnding.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            int endingPreview=0;
            var hearEnding=Btn("",null,"phones",LilacDim,Lilac,"Preview release sound");
            var clearEnding=Btn("",null,"close",Tile,Muted,"Clear release sound");
            Action updateEnding=()=>{
                app.StopDraft(endingPreview);endingPreview=0;
                Ui.Show(ending,draft.Hold);
                var match=app.Pads.FirstOrDefault(p=>p.Id==draft.ReleasePadId);
                string text=match!=null?match.Name+"  ·  "+match.Board:
                    draft.ReleasePadId==0?Loc.Text("No release sound"):Loc.Text("Missing pad #"+draft.ReleasePadId);
                pickEnding.Content=Split(Loc.Raw(text,13,Ink),Icon("down",Muted,15));
                Ui.Name(pickEnding,Loc.Text("Release sound")+" · "+text);
                hearEnding.IsEnabled=match!=null&&!match.Missing;
                clearEnding.IsEnabled=draft.ReleasePadId!=0;
            };
            pickEnding.Click+=(s,e)=>{
                var options=app.Search(findEnding.Text.Trim()).Where(p=>!p.Missing).Take(80)
                    .Select(p=>Item(p.Name+"  ·  "+p.Board+"  #"+p.Id,()=>{draft.ReleasePadId=p.Id;updateEnding();})).ToList();
                if(options.Count==0){Message("No matching pads. Search by name or tag.");return;}
                Pop(pickEnding,options);
            };
            clearEnding.Click+=(s,e)=>{draft.ReleasePadId=0;updateEnding();};
            hearEnding.Click+=(s,e)=>{
                if(app.StudioPlaying(endingPreview)){app.StopDraft(endingPreview);return;}
                var pad=app.Pads.FirstOrDefault(p=>p.Id==draft.ReleasePadId&&!p.Missing);
                if(pad!=null)endingPreview=app.PreviewDraft(pad,false);
            };
            Add(panel,Pair(Labeled("Shortcut",BindingButton(draft.Key,"Scene shortcut",x=>draft.Key=x)),
                Labeled("Key behavior",Switch("Hold to run",draft.Hold,x=>{
                    draft.Hold=x;if(!x)draft.ReleasePadId=0;updateEnding();
                }))));
            Add(ending,Labeled("Find sound · blank uses board",Field(findEnding)),0);
            Add(ending,Labeled("Release sound",Split(pickEnding,Row(Space(hearEnding,4),Space(clearEnding,4)))),5);
            Add(ending,Note("Let go of a shortcut or controller button to play this sound once. Stop and timeouts stay silent.",Muted,12),5);
            Add(panel,ending);updateEnding();
            var clockHelp=Note("Short sounds, fades and stops follow the audio engine. Use the regular clock for voice changes or long files.",Muted,12);
            Add(panel,Switch("Audio clock",draft.AudioClock,x=>{draft.AudioClock=x;Ui.Show(clockHelp,x);}),10);
            Add(panel,clockHelp,4);Ui.Show(clockHelp,draft.AudioClock);
            var strip=new Canvas{Height=68,ClipToBounds=true,Background=B(Bg)};
            var cursor=new Border{Background=B(Ink),Width=2,Height=68,IsHitTestVisible=false};
            var timeline=Box(strip,Bg,5,8,Line);Add(panel,timeline,15);
            const string legend="Click a marker to edit. Click empty space to set a time.";
            var position=Note(legend,Muted,12);
            Add(panel,position,5);
            var at=Entry("0","Cue start in milliseconds");at.MaxLength=6;
            var kindNames=new Dictionary<string,string>{{"Play sound","Play"},{"Fade level","Ramp"},{"Pick one","Pick"},{"Show prompt","Prompt"},
                {"Stop sound","Stop"},{"Hold voice","Voice"},{"Restore voice","Restore"}};
            string kind="Play";
            int target=0;
            var choices=new List<int>();
            var prompt=Entry("","Prompt text");prompt.MaxLength=64;
            var showMs=Entry("2000","Display time · ms");showMs.MaxLength=5;
            var promptFields=Col();
            Add(promptFields,Labeled("Prompt text",Field(prompt)),0);
            Add(promptFields,Labeled("Display time · ms",Field(showMs)),6);
            Add(promptFields,Note("Use the same start time as a sound to show a reminder in Relay.",Muted,12),6);
            var rampFields=Col();
            var level=Ui.Range("Target level",0,2000,0,10);
            var fadeTime=Entry("300","Fade time · ms");fadeTime.MaxLength=6;
            Add(rampFields,RangeLabel(level,"Target level",x=>(x/10).ToString("0.#",Inv)+"%"),0);
            var levels=Columns(-1,-1,-1);
            Put(levels,Btn("0%",()=>level.Value=0),0);
            Put(levels,Space(Btn("50%",()=>level.Value=500),5,0,5,0),1);
            Put(levels,Btn("100%",()=>level.Value=1000),2);
            Add(rampFields,levels,3);
            Add(rampFields,Labeled("Fade time · ms",Field(fadeTime)),6);
            Add(rampFields,Note("Play the sound first. Only this scene’s copies change. 100% restores the original level. 0% keeps playing silently.",Muted,12),6);
            Action resetRamp=()=>{level.Value=0;fadeTime.Text="300";};
            var targetBox=Col();
            var editBox=Col();Add(panel,editBox,8);
            var rows=Col();
            SceneCue editing=null;
            SceneSpeech speech=null;
            var editButtons=new Dictionary<SceneCue,Button>();
            Action drawStrip=()=>{
                if(!Int32.TryParse(duration.Text,out int ms)||ms<100||ms>180000)ms=Math.Max(100,draft.Duration);
                CueRuler(strip,draft,ms,cursor,kindNames,cue=>{
                    if(editing!=null||speech!=null){at.Text=cue.At.ToString();return;}
                    if(editButtons.TryGetValue(cue,out var button))
                        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                });
            };
            strip.SizeChanged+=(s,e)=>drawStrip();duration.TextChanged+=(s,e)=>drawStrip();
            strip.MouseLeftButtonDown+=(s,e)=>{
                if(Int32.TryParse(duration.Text,out int ms)&&ms>0&&ms<=180000)
                    at.Text=RulerTime(strip.ActualWidth,e.GetPosition(strip).X,ms).ToString();
            };
            at.PreviewKeyDown+=(s,e)=>{
                if(e.Key!=System.Windows.Input.Key.Up&&e.Key!=System.Windows.Input.Key.Down)return;
                if(!Int32.TryParse(duration.Text,out int ms)||ms<100||ms>180000||!Int32.TryParse(at.Text,out int value))return;
                var keys=System.Windows.Input.Keyboard.Modifiers;
                if(keys!=System.Windows.Input.ModifierKeys.None&&keys!=System.Windows.Input.ModifierKeys.Shift)return;
                at.Text=NudgeTime(value,ms,e.Key==System.Windows.Input.Key.Up,keys==System.Windows.Input.ModifierKeys.Shift).ToString();
                at.SelectAll();e.Handled=true;
            };
            var commit=Btn("Add cue",null,"plus",MintDim,Mint);
            Action targetPicker=null;
            targetPicker=()=>{
                speech?.Dispose();speech=null;
                targetBox.Children.Clear();
                Look(commit,editing!=null?"Update cue":"Add cue",editing!=null?"check":"plus",MintDim,Mint);
                if(kind=="Voice")
                {
                    if(target<0||target>=Controller.Voices.Length)target=1;
                    Add(targetBox,Pick("Voice",Controller.Voices.ToList(),VoiceName(target),x=>target=Array.IndexOf(Controller.Voices,x)),0);
                }
                else if(kind=="Pick")BuildPickList(targetBox,choices);
                else if(kind=="Prompt")Add(targetBox,promptFields,0);
                else if(kind=="Play"||kind=="Stop"||kind=="Ramp")
                {
                    var filter=Entry("","Find a pad by name or tag");
                    var sound=Btn("",null,"down",Bg,Ink,"Choose sound");
                    sound.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    Action update=()=>{
                        var match=app.Pads.FirstOrDefault(p=>p.Id==target);
                        string display=match==null?"Choose a sound":match.Name+"  ·  "+match.Board;
                        sound.Content=Split(Loc.Raw(display,13,Ink),Icon("down",Muted,15));
                        Ui.Name(sound,"Choose sound · "+display);
                    };
                    if(target==0)target=hits.FirstOrDefault()?.Id??0;
                    update();
                    sound.Click+=(s,e)=>{
                        string search=filter.Text.Trim();
                        var options=app.Search(search).Take(80).Select(p=>Item(p.Name+"  ·  "+p.Board+"  #"+p.Id,()=>{target=p.Id;update();})).ToList();
                        if(options.Count==0){Message("No matching pads. Search by name or tag.");return;}
                        Pop(sound,options);
                    };
                    Add(targetBox,Labeled("Find sound · blank uses board",Field(filter)),0);
                    Add(targetBox,sound,5);
                    if(kind=="Ramp")Add(targetBox,rampFields,8);
                    if(kind=="Play")Add(targetBox,Btn("Use speech template",()=>{
                        targetBox.Children.Clear();
                        speech=new SceneSpeech(this,targetBox,targetPicker);
                        Look(commit,editing==null?"Add spoken cue":"Replace with speech","speech",MintDim,Mint);
                    },"speech"),5);
                }
                else Add(targetBox,Note("Releases this scene’s voice and returns to the previous voice."),0);
            };
            var cancel=Btn("Cancel edit",null);
            // Rebuilding a cue editor only replaces its two column labels so the
            // WPF controls shared with the draft have exactly one visual parent.
            var pickSlot=Col();
            Add(editBox,Pair(Labeled("At · ms",Field(at)),Labeled("Action",pickSlot)),0);
            Add(editBox,targetBox);Add(editBox,Pair(commit,cancel));
            Action editor=()=>{
                pickSlot.Children.Clear();
                string label=kindNames.FirstOrDefault(k=>k.Value==kind).Key;
                pickSlot.Children.Add(Pick("Cue action",kindNames.Keys.ToList(),label,k=>{
                    if(kind==kindNames[k])return;
                    choices.Clear();prompt.Text="";showMs.Text="2000";resetRamp();
                    kind=kindNames[k];target=kind=="Voice"?1:0;
                    if(kind=="Ramp"&&Int32.TryParse(at.Text,out int start))
                        target=draft.Cues.Where(c=>c!=editing&&c.Kind=="Play"&&c.At<=start).OrderBy(c=>c.At).LastOrDefault()?.Id??0;
                    targetPicker();
                }));
                targetPicker();
                Ui.Show(cancel,editing!=null);
            };
            Section(panel,"Cue list");Add(panel,rows,4);
            Action redraw=null;
            redraw=()=>{
                rows.Children.Clear();editButtons.Clear();drawStrip();
                if(draft.Cues.Count==0)Add(rows,Note("Add a sound or voice cue above. Click the timeline to set its start."),4);
                foreach(var item in draft.Cues.OrderBy(c=>c.At))
                {
                    var cue=item;
                    string padName=(cue.Kind=="Play"||cue.Kind=="Stop"||cue.Kind=="Ramp")?app.Pads.FirstOrDefault(p=>p.Id==cue.Id)?.Name??"Missing pad #"+cue.Id:"";
                    string label=cue.Kind=="Voice"?Loc.Text("Voice")+" · "+Loc.Text(VoiceName(cue.Id)):
                        cue.Kind=="Restore"?Loc.Text("Restore voice"):
                        cue.Kind=="Pick"?Loc.Text("Pick one")+" · "+(cue.Choices?.Length??0):
                        cue.Kind=="Prompt"?Loc.Text("Show prompt")+" · "+cue.Prompt:
                        cue.Kind=="Ramp"?SceneRampLabel(cue)+" · "+padName:
                        Loc.Text(cue.Kind)+" · "+padName;
                    var edit=Btn("",()=>{
                        choices.Clear();
                        if(cue.Kind=="Pick"&&cue.Choices!=null)choices.AddRange(cue.Choices.Take(12));
                        prompt.Text=cue.Kind=="Prompt"?cue.Prompt??"":"";
                        showMs.Text=cue.Kind=="Prompt"?cue.ShowMs.ToString():"2000";
                        if(cue.Kind=="Ramp"){level.Value=cue.LevelPermille;fadeTime.Text=cue.RampMs.ToString();}
                        else resetRamp();
                        editing=cue;at.Text=cue.At.ToString();kind=cue.Kind;target=cue.Id;editor();
                        panelScroll.ScrollToVerticalOffset(Math.Max(0,editBox.TranslatePoint(new Point(),panel).Y-8));
                    },"edit",Clear,Muted,Loc.Text("Edit cue")+" · "+label);
                    editButtons[cue]=edit;
                    var remove=Btn("",()=>{
                        if(editing==cue){editing=null;choices.Clear();prompt.Text="";showMs.Text="2000";resetRamp();editor();}
                        draft.Cues.Remove(cue);redraw();
                    },"close",Clear,Muted,Loc.Text("Remove cue")+" · "+label);
                    var row=Columns(76,-1,0);Put(row,T(Ms(cue.At),12,Muted,true));
                    var summary=Loc.Raw(label,13,Ink);
                    summary.ToolTip=label;
                    Put(row,summary,1);Put(row,Row(edit,remove),2);
                    Add(rows,row,2);
                }
            };
            var cancelSpeech=Btn("Cancel speech",()=>speech?.Cancel(),"stop",RedDim,Red);
            Ui.Show(cancelSpeech,false);
            var sceneActions=Col();
            commit.Click+=async(s,e)=>{
                int ms,total;
                if(!Int32.TryParse(duration.Text,out total)||total<100||total>180000){Message("Length must be 100 to 180,000 ms.");return;}
                if(!Int32.TryParse(at.Text,out ms)||ms<0||ms>=total){Message("Choose a start inside this scene.");return;}
                if(editing==null&&draft.Cues.Count>=64){Message("Each scene holds up to 64 cues.");return;}
                if(editing==null&&draft.ReleasePadId!=0&&draft.Cues.Count==63){
                    Message("Keep one of the 64 cues free for the release sound.");return;
                }
                if(kind=="Play"&&speech!=null){
                    var render=speech;
                    if(render.Busy)return;
                    // Profile pause can park synthesis indefinitely. Keep a
                    // keyboard-reachable way to cancel outside the frozen draft.
                    bool restoreFocus=commit.IsKeyboardFocusWithin;
                    panel.IsEnabled=false;Ui.Show(sceneActions,false);
                    cancelSpeech.IsEnabled=true;Ui.Show(cancelSpeech,true);
                    if(restoreFocus)cancelSpeech.Focus();
                    Pad saved;
                    try{saved=await render.Render(true,()=>cancelSpeech.IsEnabled=false);}
                    finally{
                        panel.IsEnabled=true;Ui.Show(cancelSpeech,false);Ui.Show(sceneActions,true);
                        if(restoreFocus&&speech==render)commit.Focus();
                    }
                    if(saved==null||speech!=render)return;
                    target=saved.Id;
                }
                if((kind=="Play"||kind=="Stop"||kind=="Ramp")&&target<=0){Message("Choose a sound first.");return;}
                if(kind=="Pick"&&(choices.Count<2||choices.Count>12||choices.Distinct().Count()!=choices.Count)){
                    Message("Choose 2 to 12 different sounds.");return;
                }
                int display=0;
                if(kind=="Prompt"){
                    Int32.TryParse(showMs.Text,out display);
                    var issue=Controller.PromptIssue(new SceneCue{Prompt=prompt.Text,ShowMs=display});
                    if(issue!=null){Message(issue);return;}
                }
                int permille=0,rampMs=0;
                if(kind=="Ramp"){
                    Int32.TryParse(fadeTime.Text,out rampMs);
                    permille=(int)Math.Round(level.Value);
                    var issue=app.SceneRampIssue(new SceneCue{Id=target,RampMs=rampMs,LevelPermille=permille});
                    if(issue!=null){Message(issue);return;}
                }
                var cue=editing??new SceneCue();
                cue.At=ms;cue.Kind=kind;cue.Id=kind=="Pick"||kind=="Prompt"?0:target;
                cue.Choices=kind=="Pick"?choices.ToArray():null;
                cue.Prompt=kind=="Prompt"?prompt.Text.Trim():null;cue.ShowMs=display;
                cue.LevelPermille=permille;cue.RampMs=rampMs;
                if(editing==null)draft.Cues.Add(cue);
                choices.Clear();prompt.Text="";showMs.Text="2000";resetRamp();
                editing=null;at.Text=Math.Min(total-1,ms+500).ToString();editor();redraw();
            };
            cancel.Click+=(s,e)=>{editing=null;choices.Clear();prompt.Text="";showMs.Text="2000";resetRamp();editor();};
            editor();redraw();
            Add(panel,Note("Cue times start at zero. At the end, sounds stop and temporary voices return to normal. Rehearsal plays single sounds privately and skips voices.",Muted,12));
            if(previous!=null)
                Add(panel,Btn("Delete scene",()=>{if(Confirm("Delete scene “"+previous.Name+"”?")){app.DeleteScene(previous.Id);OpenScenes();}},null,RedDim,Red));
            Add(panel,Btn("Back to scenes",OpenScenes));
            Func<bool> collect=()=>{
                if(speech!=null){Message("Add the spoken cue or choose a pad first.");return false;}
                if(editing!=null){Message("Update or cancel the cue edit first.");return false;}
                draft.Name=name.Text.Trim();
                if(!Int32.TryParse(duration.Text,out draft.Duration)){Message("Enter a length in milliseconds.");return false;}
                string error=app.SceneIssue(draft);
                if(error!=null){Message(error);return false;}
                return true;
            };
            var rehearse=Btn("Rehearse",()=>{
                if(app.PrivateScene){app.CancelScene();return;}
                if(collect())app.StartScene(draft,true);
            },"phones",LilacDim,Lilac);
            var save=Btn("Save scene",()=>{
                if(!collect())return;
                string conflict=KeyConflict(draft.Key,-1,previous);
                if(conflict!=null){Message("Shortcut already used by "+conflict+".");return;}
                if(app.SaveScene(draft))OpenScenes();
            },"check",Mint,MintInk);
            sceneActions.Children.Add(Pair(rehearse,save));
            Footer(Col(sceneActions,cancelSpeech));
            bool active=false,hearing=false;
            panelTick=()=>{
                speech?.Tick();
                bool audible=app.StudioPlaying(endingPreview);
                if(hearing!=audible){
                    hearing=audible;
                    Look(hearEnding,"",audible?"stop":"phones",LilacDim,Lilac);
                    Ui.Name(hearEnding,audible?"Stop preview":"Preview release sound");
                    Loc.Tip(hearEnding,audible?"Stop preview":"Preview release sound");
                }
                bool playing=app.PrivateScene&&app.RunningScene?.Id==draft.Id;
                rehearse.IsEnabled=app.CanUseMic||playing;
                Ui.Show(stripWarning,!app.CanUseMic);
                if(active!=playing)
                {
                    active=playing;
                    Look(rehearse,active?"Stop":"Rehearse",active?"stop":"phones",LilacDim,Lilac);
                    if(!active)position.Text=Loc.Text(legend);
                }
                Ui.Show(cursor,active);
                if(active)
                {
                    Canvas.SetLeft(cursor,RulerPad-1+Math.Max(0,strip.ActualWidth-2*RulerPad)*Math.Min(1,app.ScenePosition/(double)app.RunningScene.Duration));
                    position.Text="Rehearsal on "+Monitor+"  ·  "+Ms(app.ScenePosition);
                }
            };
            panelCleanup=()=>{
                speech?.Dispose();speech=null;
                app.StopDraft(endingPreview);
                if(app.PrivateScene&&app.RunningScene?.Id==draft.Id)app.CancelScene();
            };
            panelTick();
        }
    }
}
