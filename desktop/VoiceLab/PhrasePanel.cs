using System;
using System.Linq;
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
            if(app.Fake)Add(panel,Note("Simulation · example results",Gold),0);
            Add(panel,Note("Record three seconds of your selected mic in memory. Compare voices through headphones. Nothing plays automatically.",Ink),0);
            Add(panel,Note("Potato can still send your dry mic to B1. Leave calls first and make sure your headphone monitor is private.",Gold));
            Add(panel,Labeled("Voice",pick));
            Add(panel,Note("Uses the current studio controls. Change the voice to reuse your phrase. Both versions are level matched.",Muted,12));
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
            Add(panel,activity,14);Add(panel,warning,6);Add(panel,message,6);
            LiveRegion(activity);LiveRegion(message);
            Add(panel,Note("No pad or audio file is saved. Closing or hiding this panel, muting or waiting 90 seconds discards the phrase.",Muted,12));
            var back=Btn("Voice studio",OpenStudio);
            var activeActions=Col(playback,Space(controls,0,6));
            var idleActions=Col(disarm,setup,record,Space(back,0,6));
            Footer(Col(activeActions,idleActions));
            Action update=()=>{
                if(closed)return;
                bool active=app.InPhrase,ready=app.PhraseReady,playing=app.PhrasePlaying;
                string problem=active?"":app.PhraseRequirement();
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
                stop.IsEnabled=playing;
                activity.Foreground=B(app.PhraseCapturing?Red:Mint);
                activity.Text=app.PhraseCapturing?Loc.Text("Recording phrase")+"   "+Math.Min(3,app.CheckSeconds).ToString("0.0",Inv)+" / 3 s":
                    !ready?"Preparing your take…":playing?"Playing in headphones":"Choose a version to hear.";
            };
            record.Click+=async (s,e)=>{
                message.Text="";
                var session=app.RecordPhrase(voice);
                update();
                var result=await session;
                if(!closed){message.Text=result;update();}
            };
            dry.Click+=async (s,e)=>{await app.PlayPhrase(false);update();};
            changed.Click+=async (s,e)=>{await app.PlayPhrase(true);update();};
            stop.Click+=async (s,e)=>{await app.StopPhrase();update();};
            panelCleanup=()=>{closed=true;app.DiscardPhrase();};
            panelTick=update;update();
        }
    }
}
