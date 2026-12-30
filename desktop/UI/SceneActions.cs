using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    public partial class Controller
    {
        // Only a live cue reaching its scheduled position advances the draw.
        // Rehearsals, offline renders and future cues in a cancelled run do not.
        sealed class DrawHistory
        {
            public readonly int[] BySlot=new int[64];
            public int Last,NextSeed;
        }
        readonly Dictionary<int,DrawHistory> sceneDraws=new Dictionary<int,DrawHistory>();
        void RememberDraw(int id,int slot,int pad,int nextSeed){
            if(id<=0||!Settings.Scenes.Any(s=>s.Id==id))return;
            DrawHistory history;
            if(!sceneDraws.TryGetValue(id,out history))sceneDraws[id]=history=new DrawHistory();
            history.BySlot[slot]=history.Last=pad;
            history.NextSeed=nextSeed;
        }
        Scene ResolveScene(Scene plan,out int[] nextSeeds){
            var copy=plan.Copy();nextSeeds=null;
            DrawHistory history;sceneDraws.TryGetValue(plan.Id,out history);
            int last=history?.Last??0;
            int seed=history?.NextSeed??plan.PickSeed;
            for(int i=0;i<copy.Cues.Count;i++){
                var cue=copy.Cues[i];
                if(cue.Kind!="Pick")continue;
                if(nextSeeds==null)nextSeeds=new int[copy.Cues.Count];
                var random=new Random(seed);
                var available=cue.Choices.Where(k=>k!=last).ToList();
                if(available.Count>1&&history!=null)available.Remove(history.BySlot[i]);
                last=available[random.Next(available.Count)];
                cue.Id=last;cue.Kind="Play";cue.Choices=null;
                // Consecutively numbered seeds bias the first .NET Framework
                // draw. Carry a sampled seed forward for each live position.
                seed=nextSeeds[i]=random.Next(1,Int32.MaxValue);
            }
            return copy;
        }
        internal Scene SceneForAudition(Scene plan){
            var issue=SceneIssue(plan);
            if(issue!=null)throw new InvalidOperationException(Loc.Text(issue));
            int[] nextSeeds;
            return ResolveScene(plan,out nextSeeds);
        }
        internal static string PromptIssue(SceneCue cue){
            var text=cue.Prompt;
            const string invalid="Enter one line of text, up to 64 characters.";
            if(cue.Id!=0||String.IsNullOrWhiteSpace(text)||text.Length>64||String.IsNullOrWhiteSpace(text.Replace("\u200d","")))return invalid;
            for(int i=0;i<text.Length;i++){
                var kind=CharUnicodeInfo.GetUnicodeCategory(text,i);
                if(kind==UnicodeCategory.Control||kind==UnicodeCategory.LineSeparator||
                    kind==UnicodeCategory.ParagraphSeparator||kind==UnicodeCategory.Surrogate||
                    kind==UnicodeCategory.Format&&text[i]!='\u200d')return invalid;
                if(Char.IsSurrogatePair(text,i))i++;
            }
            return cue.ShowMs>=250&&cue.ShowMs<=15000?null:"Use a display time from 250 to 15,000 ms.";
        }
        internal string ScenePrompt {get;private set;}
        internal event Action ScenePromptChanged;
        void PublishScenePrompt(){
            var now=time.ElapsedMilliseconds;
            string text=null;
            if(!closing&&CanUseMic&&State.Attached&&!State.Muted){
                for(int i=activeScenes.Count-1;i>=0;i--){
                    var run=activeScenes[i];
                    if(run.Prompt!=null&&run.PromptUntil>now&&(run.Private||State.Armed)){
                        text=run.Prompt;break;
                    }
                }
            }
            if(text==ScenePrompt)return;
            ScenePrompt=text;ScenePromptChanged?.Invoke();
        }
    }

    public sealed partial class MainWindow
    {
        void BuildPickList(StackPanel box,List<int> choices){
            var filter=Entry("","Find a pad by name or tag");
            var rows=Col();
            Add(box,Labeled("Find sound · blank uses board",Field(filter)),0);
            var addChoice=Btn("Add a choice",null,"plus",MintDim,Mint);
            Add(box,addChoice,6);Add(box,rows,4);
            Add(box,Note("Rehearsal repeats the next draw. Live playback advances it.",Muted,12),6);
            Action refresh=null;
            refresh=()=>{
                rows.Children.Clear();addChoice.IsEnabled=choices.Count<12;
                if(choices.Count<2)Add(rows,Note("Choose 2 to 12 different sounds.",Muted,12),4);
                foreach(int value in choices){
                    int id=value;
                    var pad=app.Pads.FirstOrDefault(p=>p.Id==id&&!p.Missing);
                    var label=pad==null?Loc.Text("Missing pad #"+id):pad.Name+"  ·  "+pad.Board;
                    var remove=Btn("",()=>{choices.Remove(id);refresh();},"close",Clear,Muted,"Remove choice");
                    System.Windows.Automation.AutomationProperties.SetName(remove,Loc.Text("Remove choice")+" · "+label);
                    var name=Loc.Raw(label,13,pad==null?Red:Ink);name.ToolTip=label;
                    Add(rows,Split(name,remove),3);
                }
            };
            addChoice.Click+=(s,e)=>{
                var options=app.Search(filter.Text.Trim()).Where(p=>!p.Missing&&!choices.Contains(p.Id)).Take(80)
                    .Select(p=>Item(p.Name+"  ·  "+p.Board+"  #"+p.Id,()=>{
                        if(choices.Count<12&&!choices.Contains(p.Id)){choices.Add(p.Id);refresh();}
                    })).ToList();
                if(options.Count==0){Message("No matching pads. Search by name or tag.");return;}
                Pop(addChoice,options);
            };
            refresh();
        }
        void InstallScenePrompts(){
            // Dock above the status area. No shortcut, window, focus change,
            // desktop notification, motion or overlay on top of a button.
            var text=Loc.Raw("",16,Bg,true);
            text.TextWrapping=TextWrapping.Wrap;
            text.TextAlignment=TextAlignment.Center;
            var banner=Box(text,Ink,10,7);
            banner.Margin=new Thickness(10,3,10,3);
            banner.IsHitTestVisible=false;
            DockPanel.SetDock(banner,System.Windows.Controls.Dock.Bottom);
            Ui.LiveRegion(banner);
            chrome.Children.Insert(chrome.Children.IndexOf(body),banner);
            Action update=()=>{
                text.Text=app.ScenePrompt??"";
                Ui.Show(banner,text.Text.Length>0);
                System.Windows.Automation.AutomationProperties.SetName(banner,text.Text);
                if(text.Text.Length>0&&IsVisible)Ui.Announce(banner);
            };
            app.ScenePromptChanged+=update;
            Closed+=(s,e)=>app.ScenePromptChanged-=update;
            update();
        }
    }
}
