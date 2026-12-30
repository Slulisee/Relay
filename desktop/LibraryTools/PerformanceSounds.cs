using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    // Describe saved references only. Never resolve a random choice, run a
    // scene, open a file, consume a queue entry or change a voice during review.
    internal sealed class SoundPlan
    {
        internal readonly string Name;
        internal readonly int[] Ids,Stops;
        internal SoundPlan(Scene scene){
            Name=scene.Name;
            var ids=new List<int>();
            var stop=new List<int>();
            foreach(var cue in scene.Cues){
                if(cue.Kind=="Play")ids.Add(cue.Id);
                else if(cue.Kind=="Pick"&&cue.Choices!=null)ids.AddRange(cue.Choices);
                else if(cue.Kind=="Stop"||cue.Kind=="Ramp")stop.Add(cue.Id);
            }
            if(scene.ReleasePadId!=0)ids.Add(scene.ReleasePadId);
            Ids=ids.Distinct().ToArray();
            Stops=stop.Except(Ids).ToArray();
        }
        internal SoundPlan(Setlist list){
            Name=list.Name;
            Ids=list.Tracks.SelectMany(t=>new[]{t.Pad}.Concat(t.Alternates)).Distinct().ToArray();
            Stops=Array.Empty<int>();
        }
    }

    internal sealed class SoundReview
    {
        internal readonly List<Pad> Additions=new List<Pad>();
        internal readonly List<KeyValuePair<string,string>> Lines=new List<KeyValuePair<string,string>>();
        internal int Ready,Missing,Slots,Rate;
        internal long Projected;
        internal const int LimitBytes=64*1024*1024;
        internal bool CanAdd=>Missing==0&&Slots<=Controller.ReadyLimit&&Projected<=LimitBytes&&Additions.Count!=0;
        internal static long Estimate(Pad p,int rate){
            var total=(long)Math.Round(p.Duration*Media.Hz);
            long head=(long)Math.Round(p.Start*Media.Hz);
            if(Media.Baked(p)){
                if(p.End>0)total=Math.Min(total,(long)Math.Round(p.End*Media.Hz));
                total=(long)Math.Round((total-head)/Wire.Clamp(p.Speed,.25,4));head=0;
            }
            long frames=(total*rate+Media.Hz/2)/Media.Hz;
            long first=(head*rate+Media.Hz/2)/Media.Hz;
            return 8*Math.Max(0,frames>8*rate?Math.Min(rate/4,frames-first):frames);
        }
    }
    public partial class Controller
    {
        internal SoundReview CheckSounds(SoundPlan plan){
            var report=new SoundReview{Rate=State.Attached&&State.Rate>0?State.Rate:Media.Hz};
            var keep=new HashSet<int>(Settings.ReadyPads);
            var wanted=new HashSet<int>(plan.Ids);
            wanted.UnionWith(keep);wanted.UnionWith(plan.Stops);
            var match=new Dictionary<int,Pad>();
            foreach(var p in Pads){
                if(wanted.Remove(p.Id))match[p.Id]=p;
                if(wanted.Count==0)break;
            }
            foreach(int id in keep){
                if(!match.TryGetValue(id,out var p))continue;
                report.Slots++;
                int bytes=ReadyBytes(id);
                report.Projected+=bytes>0?bytes:SoundReview.Estimate(p,report.Rate);
            }
            foreach(int id in plan.Ids.Concat(plan.Stops)){
                match.TryGetValue(id,out var p);
                bool missing=p==null||p.Missing;
                string status;
                if(missing){report.Missing++;status=Loc.Text("Missing source");}
                else if(plan.Stops.Contains(id))continue;
                else {
                    int bytes=ReadyBytes(id);
                    if(!keep.Contains(id)){
                        report.Additions.Add(p);
                        report.Slots++;report.Projected+=SoundReview.Estimate(p,report.Rate);
                        status=Loc.Text("Not on list");
                    }else if(bytes>0){
                        report.Ready++;status=Loc.Text("Ready");
                    }else {
                        string error=ReadyError(id);
                        status=error.Length>0?Loc.Text(error):Loc.Text("On ready list");
                    }
                }
                report.Lines.Add(new KeyValuePair<string,string>(p==null?Loc.Text("Missing pad")+" #"+id:p.Name+"   ·   "+p.Board,status));
            }
            return report;
        }
        internal bool AddSounds(SoundPlan plan){
            var check=CheckSounds(plan);
            return check.CanAdd&&SetReady(check.Additions,true);
        }
    }

    public sealed partial class MainWindow
    {
        Button CheckSceneSounds(){
            var button=Btn("Check sounds",null,"check");
            button.Click+=(s,e)=>{
                var choices=S.Scenes.Where(x=>x!=null&&x.Cues!=null&&x.Cues.All(c=>c!=null)).ToList();
                if(choices.Count==1)OpenSoundCheck(new SoundPlan(choices[0]),OpenScenes);
                else if(choices.Count>1)Pop(button,choices.Select(scene=>Item("▸  "+scene.Name,()=>OpenSoundCheck(new SoundPlan(scene),OpenScenes))).ToList());
            };
            return button;
        }
        void OpenSoundCheck(SoundPlan plan,Action back){
            var panel=PanelView("Check sounds");
            var title=Loc.Raw(plan.Name,17,Ink,true);title.ToolTip=plan.Name;
            var count=Loc.Raw("",14,Mint,true);
            var budget=Loc.Raw("",13,Muted);
            var hint=Note("");Ui.LiveRegion(hint);
            var progress=Columns(-1,-1);
            Put(progress,Box(new Border{Height=5},Mint,0,2));
            Add(panel,title,0);Add(panel,Split(count,budget),12);
            Add(panel,Box(progress,Tile,0,2),6);
            Add(panel,hint,10);
            var keep=Btn("Keep ready",()=>app.AddSounds(plan),null,Mint,MintInk);
            var retry=Btn("Prepare again",app.PrepareReady,null,Mint,MintInk);
            var actions=Col(keep,retry);
            Add(panel,Pair(actions,Btn("Ready list",OpenReady)),12);
            Add(panel,Note("Includes alternate takes and endings. Memory estimates include your existing ready list. This checks sounds only.",Muted,12),8);
            int page=0,revision=-1,rate=-1;
            const int perPage=12;
            bool paused=false;
            var rows=Col();
            var pager=Col();
            Action redraw=null;
            var prev=Btn("Previous",()=>{page--;redraw();});
            var next=Btn("Next",()=>{page++;redraw();});
            var position=Loc.Raw("",13,Muted,true);
            Add(pager,Split(Pair(prev,next),Space(position,12)),0);
            Add(panel,pager);Add(panel,rows,0);
            Footer(Btn("Back",back));
            redraw=()=>{
                revision=app.ReadyRevision;paused=app.Offline.Paused;rate=Live.Rate;
                var check=app.CheckSounds(plan);
                int n=plan.Ids.Length;
                count.Text=Loc.Text("Ready")+"   "+check.Ready+" / "+n;
                budget.Text="≈ "+(check.Projected/1048576d).ToString("0.##")+" / 64 MiB  ·  "+(check.Rate/1000d).ToString("0.#")+" kHz";
                double fraction=n==0?0:(double)check.Ready/n;
                progress.ColumnDefinitions[0].Width=new GridLength(fraction,GridUnitType.Star);
                progress.ColumnDefinitions[1].Width=new GridLength(1-fraction,GridUnitType.Star);
                bool over=check.Slots>Controller.ReadyLimit||check.Projected>SoundReview.LimitBytes;
                hint.Foreground=B(check.Missing>0||over?Gold:Muted);
                string prior=hint.Text;
                hint.Text=check.Missing>0?Loc.Text("Missing source")+"  ·  "+check.Missing:
                    n==0?"No sounds to prepare.":check.Ready==n?"All sounds are ready.":
                    check.Slots>Controller.ReadyLimit?"This would exceed 64 sounds. Free slots in the ready list.":
                    check.Projected>SoundReview.LimitBytes?"This would exceed 64 MiB. Free space in the ready list.":
                    check.CanAdd?Loc.ActionLabel("New sounds to add · {0}. Existing choices stay on the list.",check.Additions.Count.ToString()):
                    !Live.Attached?"Connect to prepare these sounds. Output can stay off.":
                    paused?"Waiting for the game profile to end":app.PreparingReady?"Loading audio…":"Not ready";
                if(prior.Length>0&&hint.Text!=prior&&IsVisible)Ui.Announce(hint);
                Ui.Show(keep,check.Additions.Count>0||n==0);keep.IsEnabled=check.CanAdd;
                Ui.Show(retry,check.Additions.Count==0&&n>0);
                retry.IsEnabled=check.Missing==0&&Live.Attached&&!paused&&!app.PreparingReady&&check.Ready<n;
                page=Math.Max(0,Math.Min(page,(check.Lines.Count-1)/perPage));
                Ui.Show(pager,check.Lines.Count>perPage);
                position.Text=(page+1)+" / "+((check.Lines.Count+perPage-1)/perPage);
                prev.IsEnabled=page>0;next.IsEnabled=(page+1)*perPage<check.Lines.Count;
                rows.Children.Clear();
                foreach(var line in check.Lines.Skip(page*perPage).Take(perPage)){
                    var label=Loc.Raw(line.Key,14,Ink,true);label.ToolTip=line.Key;
                    var state=Loc.Raw(line.Value,13,line.Value==Loc.Text("Ready")?Mint:Muted);
                    state.MaxWidth=124;state.TextWrapping=TextWrapping.Wrap;state.ToolTip=line.Value;
                    Add(rows,new Border{Height=1,Background=B(Line)},10);
                    Add(rows,Split(label,Space(state,8)),9);
                }
            };
            panelTick=()=>{if(revision!=app.ReadyRevision||paused!=app.Offline.Paused||rate!=Live.Rate)redraw();};
            redraw();
        }
    }
}
