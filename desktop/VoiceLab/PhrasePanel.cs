using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        void OpenPhrase(){
            var panel=PanelView("Try my voice");
            bool closed=false;
            int voice=1;
            var voices=Controller.Voices.Skip(1).ToList();
            var pick=Pick("Voice",voices,voices[0],name=>{
                voice=voices.IndexOf(name)+1;
                app.ChangePhraseVoice(voice);
            });
            var setupNotes=Col();
            if(app.Fake)Add(setupNotes,Note("Simulation · example results",Gold),0);
            Add(setupNotes,Note("Record three seconds of your selected mic in memory. Compare voices through headphones. Nothing plays automatically.",Ink),0);
            Add(setupNotes,Note("Potato can still send your dry mic to B1. Leave calls first and make sure your headphone monitor is private.",Gold));
            Add(panel,setupNotes,0);
            bool mixMode=false;
            var compare=Btn("Voice",null,"wave");
            var sceneTab=Btn("Scene mix",null,"board");
            var tabs=Pair(compare,sceneTab,6);
            Add(panel,tabs,0);
            var voiceControls=Col(Labeled("Voice",pick),Space(Note("Uses the current studio controls. Change the voice to reuse your phrase. Both versions are level matched.",Muted,12),0,8));
            Add(panel,voiceControls,4);
            var activity=Note("",Mint);
            var warning=Note("",Gold);
            var message=Note("",Gold);
            var record=Btn("Record 3 seconds",null,"record",RedDim,Red);
            var dry=Btn("Hear Clean",null,"phones",MintDim,Mint);
            var changed=Btn("Hear voice",null,"phones",LilacDim,Lilac);
            var stop=Btn("Stop preview",null,"stop");
            var discard=Btn("Discard take",app.DiscardPhrase,"close");
            var playback=Pair(dry,changed);
            var controls=Pair(stop,discard);
            var disarm=Btn("Disarm output",()=>app.Arm(false),"mic");
            var setup=Btn("Audio setup",OpenRoutes,"link");
            LiveRegion(activity);LiveRegion(message);
            var saved=S.Scenes.ToArray();
            int release=2200;
            bool useVoice=false;
            var scene=saved.FirstOrDefault();
            var choose=Btn("",null,"board",Tile,Ink,"Saved scene");
            var hearScene=Btn("Hear scene",null,"phones",MintDim,Mint);
            var held=Col();
            var mixControls=Col();
            if(saved.Length>0){
                var cueMap=new Canvas{Height=42,ClipToBounds=true};
                var legend=Split(T("0 s",11,Muted),T("3 s",11,Muted));
                var strip=Box(Col(cueMap,Space(legend,0,3)),Bg,10,7,Line);
                Scene resolved=null;
                var names=new System.Collections.Generic.Dictionary<int,string>();
                Func<int,string> cueName=id=>{
                    if(!names.TryGetValue(id,out string name))
                        names[id]=name=app.Pads.FirstOrDefault(x=>x.Id==id)?.Name??("#"+id);
                    return name;
                };
                Action draw=()=>{
                    cueMap.Children.Clear();
                    double width=cueMap.ActualWidth;
                    if(width<14||resolved==null)return;
                    for(int i=0;i<31;i++){
                        var tick=new Border{Width=1,Height=i%10==0?42:5,Background=B(Line)};
                        Canvas.SetLeft(tick,(width-1)*i/30);
                        Canvas.SetTop(tick,42-tick.Height);cueMap.Children.Add(tick);
                    }
                    int end=scene.Hold?Math.Min(release,scene.Duration):scene.Duration;
                    var info=new System.Collections.Generic.List<string>();
                    Action<int,int,string,string> mark=(at,lane,color,label)=>{
                        var text=Ms(at)+" · "+label;
                        var bar=new Border{Background=B(color),Height=lane==2?38:14,Width=lane==2?2:6,
                            CornerRadius=new CornerRadius(1),ToolTip=text};
                        Canvas.SetTop(bar,lane==1?19:2);
                        Canvas.SetLeft(bar,Math.Max(0,Math.Min(width-bar.Width,width*at/3000)));
                        cueMap.Children.Add(bar);info.Add(text);
                    };
                    foreach(var cue in resolved.Cues.Where(c=>c.At<end&&c.At<3000)){
                        if(cue.Kind=="Voice")mark(cue.At,0,Lilac,Loc.Text(Controller.Voices[cue.Id]));
                        if(cue.Kind=="Restore")mark(cue.At,0,Lilac,Loc.Text("Restore voice"));
                        if(cue.Kind=="Play"||cue.Kind=="Stop")mark(cue.At,1,cue.Kind=="Play"?Mint:Gold,
                            Loc.Text(cue.Kind=="Play"?"Play sound":"Stop sound")+" · "+cueName(cue.Id));
                        if(cue.Kind=="Ramp")mark(cue.At,1,Mint,SceneRampLabel(cue)+" · "+cueName(cue.Id));
                    }
                    if(end<3000)mark(end,2,Ink,scene.Hold&&scene.ReleasePadId>0&&end<scene.Duration?
                        Loc.Text("Release sound")+" · "+cueName(scene.ReleasePadId):Loc.Text("Stop"));
                    Ui.Name(cueMap,string.Join(" / ",info));
                };
                cueMap.SizeChanged+=(s,e)=>draw();
                choose.Padding=new Thickness(10,0,10,0);
                choose.HorizontalContentAlignment=System.Windows.HorizontalAlignment.Stretch;
                Action<Scene> select=value=>{
                    scene=value;
                    var title=Loc.Raw(scene.Name,14,Ink);
                    title.ToolTip=scene.Name;
                    choose.Content=Split(title,Icon("down",Muted,15));
                    Ui.Name(choose,Loc.Text("Saved scene")+" · "+scene.Name);
                    try{resolved=app.SceneForAudition(scene);}
                    catch(InvalidOperationException){resolved=null;}
                    held.Children.Clear();
                    if(scene.Hold&&scene.Duration>100){
                        int limit=Math.Min(2900,scene.Duration-1);
                        release=Math.Min(2200,limit);
                        if(limit>100)Add(held,Tune("Release at",100,limit,release,10,Ms,v=>{release=(int)v;draw();}),2);
                        else Add(held,Note(Loc.Text("Release at")+" · "+Ms(release)),2);
                    }
                    draw();
                };
                select(scene);
                choose.Click+=(s,e)=>Pop(choose,saved.Select(v=>Item(v.Name+"  ·  "+Ms(v.Duration),()=>select(v))).ToList());
                Add(mixControls,choose,0);
                Add(mixControls,strip,8);
                var startVoice=Switch("Start with selected voice",false,v=>useVoice=v);
                Add(mixControls,held,0);
                Add(mixControls,startVoice,7);
                Add(mixControls,Note("Hear the first three seconds in mono with voices, loops and overlapping sounds. Your live output stays off.",Muted,12),8);
                Add(panel,mixControls,8);
            }else{
                Add(panel,Note("Save a scene to hear it with your phrase.",Muted,12));
            }
            Add(panel,warning,6);
            var privacy=Note("No pad or audio file is saved. Closing or hiding this panel, muting or waiting 90 seconds discards the phrase.",Muted,12);
            Add(panel,privacy);
            var back=Btn("Voice studio",OpenStudio);
            var activeActions=Col(Space(activity,0,0,0,5),playback,hearScene,Space(controls,0,6));
            var idleActions=Col(disarm,setup,record,Space(back,0,6));
            Footer(Col(Space(message,0,0,0,6),activeActions,idleActions));
            Action update=()=>{
                if(closed)return;
                bool active=app.InPhrase,ready=app.PhraseReady,playing=app.PhrasePlaying;
                string problem=active?"":app.PhraseRequirement();
                bool showMix=active&&mixMode;
                Ui.Show(setupNotes,!active);Ui.Show(privacy,!showMix);
                Ui.Show(message,!String.IsNullOrEmpty(message.Text));
                Ui.Show(tabs,active&&saved.Length>0);tabs.IsEnabled=ready&&!playing;
                Ui.Show(voiceControls,!showMix);Ui.Show(mixControls,showMix);
                Ui.Show(playback,!showMix);Ui.Show(hearScene,showMix);
                warning.Text=problem;
                Ui.Show(warning,problem!="");
                bool configure=!Live.Attached||S.Channel==0;
                Ui.Show(activeActions,active);Ui.Show(idleActions,!active);
                Ui.Show(disarm,Live.Armed);
                Ui.Show(setup,!Live.Armed&&configure);
                Ui.Show(record,!Live.Armed&&!configure);record.IsEnabled=!active&&problem=="";
                Ui.Show(activity,active);
                pick.IsEnabled=!active||ready&&!playing;
                dry.IsEnabled=changed.IsEnabled=ready&&!playing;
                bool preparing=app.PreparingSceneMix;
                stop.IsEnabled=playing||preparing;
                mixControls.IsEnabled=!active||ready&&!playing;
                hearScene.IsEnabled=ready&&!playing;
                activity.Foreground=B(app.PhraseCapturing?Red:Mint);
                activity.Text=app.PhraseCapturing?Loc.Text("Recording phrase")+"   "+Math.Min(3,app.CheckSeconds).ToString("0.0",Inv)+" / 3 s":
                    preparing?"Mixing scene…":!ready?"Preparing your take…":playing?"Playing in headphones":showMix?
                        Loc.Text("Temporary phrase")+"   ·   "+app.PhraseSecondsLeft+" s":"Choose a version to hear.";
            };
            Action<bool> selectTab=mix=>{
                mixMode=mix;
                Look(compare,"Voice","wave",mix?Tile:Ink,mix?Muted:Bg);
                Look(sceneTab,"Scene mix","board",mix?Ink:Tile,mix?Bg:Muted);
                panelScroll?.ScrollToTop();update();
            };
            compare.Click+=(s,e)=>selectTab(false);
            sceneTab.Click+=(s,e)=>selectTab(true);
            record.Click+=async (s,e)=>{
                selectTab(false);
                message.Text="";
                var session=app.RecordPhrase(voice);
                update();
                var result=await session;
                if(!closed){message.Text=result;update();}
            };
            hearScene.Click+=async (s,e)=>{
                if(closed||scene==null)return;
                message.Text="";
                var task=app.HearScene(scene.Id,release,useVoice);
                update();
                var result=await task;
                if(!closed){message.Text=result;update();}
            };
            dry.Click+=async (s,e)=>{await app.PlayPhrase(false);update();};
            changed.Click+=async (s,e)=>{await app.PlayPhrase(true);update();};
            stop.Click+=async (s,e)=>{await app.StopPhrase();update();};
            panelCleanup=()=>{closed=true;app.DiscardPhrase();};
            panelTick=update;selectTab(false);
        }
    }
}
