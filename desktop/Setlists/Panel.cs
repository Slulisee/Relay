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
        readonly TapClock setlistTaps=new TapClock();
        int setTempo;
        string SetPadName(int id)
        {
            if(id==0)return "—";
            var p=app.Pads.FirstOrDefault(x=>x.Id==id);
            return p==null?Loc.Text("Missing pad")+" #"+id:p.Name;
        }
        void OpenSetlists()
        {
            var lists=S.Setlists??(S.Setlists=new List<Setlist>());
            lists.RemoveAll(x=>x==null||x.Tracks==null||x.Tracks.Any(t=>t==null||t.Alternates==null));
            var selected=lists.FirstOrDefault(x=>x.Name==(app.ActiveSetlist?.Name??S.SelectedSetlist))??lists.FirstOrDefault();
            SetlistView(selected);
        }
        void SetlistView(Setlist selected)
        {
            var panel=PanelView("Setlists");
            Action create=()=>EditSetlist(new Setlist{Name=Loc.Text("New setlist")},null);
            Func<List<Pad>> candidates=()=>hits.Where(x=>!x.Missing&&(!selecting||marked.Count==0||marked.Contains(x.Id))).Take(64).ToList();
            Action fromSelection=()=>{
                var pads=candidates();
                if(pads.Count==0){Message("Choose a playable pad.");return;}
                var draft=new Setlist{Name=app.Board.Substring(0,Math.Min(45,app.Board.Length))+" · "+Loc.Text("Setlist")};
                draft.Tracks.AddRange(pads.Select(x=>new SetTrack{Pad=x.Id}));
                EditSetlist(draft,null);
            };
            var shortcuts=Pair(Btn("New setlist",create,"plus"),Btn(selecting&&marked.Count!=0?"From selection":"From board",fromSelection,"board"));
            if(selected==null)
            {
                Add(panel,Note("Build a running order, shuffle alternate takes or play an intro over a looping bed."),0);
                Add(panel,shortcuts);
                Add(panel,Note("From board uses the first 64 playable results. Select pads with Ctrl+click to narrow it down.",Muted,12));
                Section(panel,"Try a starting point");
                var example=candidates();
                if(example.Count>=3)
                    Add(panel,Btn("Intro, loop and outro",()=>{
                        var list=new Setlist{Name=Loc.Text("Intro, loop and outro")};
                        list.Tracks.Add(new SetTrack{Pad=example[0].Id,Role="Intro"});
                        list.Tracks.Add(new SetTrack{Pad=example[1].Id,Loops=3});
                        list.Tracks.Add(new SetTrack{Pad=example[2].Id,Role="Outro"});
                        EditSetlist(list,null);
                    },"loop",MintDim,Mint));
                if(example.Count>=2)
                    Add(panel,Btn("Stinger over a bed",()=>{
                        var list=new Setlist{Name=Loc.Text("Stinger over a bed")};
                        list.Tracks.Add(new SetTrack{Pad=example[1].Id,Role="Bed"});
                        list.Tracks.Add(new SetTrack{Pad=example[0].Id,Role="Intro"});
                        EditSetlist(list,null);
                    },"wave"));
                Add(panel,Note("Rehearse on your monitor first. The separate bed only plays live. Stop sounds cancels every pending start."));
                return;
            }

            var choose=Btn("",null,null,Bg,Ink,"Choose setlist");
            choose.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            choose.Content=Split(Space(Loc.Raw(selected.Name,14,Ink,true),12),Space(Icon("down",Muted,16),8,0,9));
            choose.Click+=(s,e)=>Pop(choose,S.Setlists.Select(x=>Item("▸  "+x.Name,()=>{S.SelectedSetlist=x.Name;app.ApplySettings();SetlistView(x);})).ToList());
            var edit=Btn("Edit",()=>EditSetlist(selected.Copy(),selected.Name),"edit");
            Add(panel,Split(choose,Space(edit,8)),0);
            var view=selected.Copy();
            var stage=T("Ready",17,Mint,true);var now=Loc.Raw("",14,Ink,true);var next=Loc.Raw("",13,Muted);
            var mode=T("",12,Muted);var queueCount=T("",12,Muted);
            Add(panel,Box(Col(Split(stage,queueCount),Space(now,0,4),Space(next,0,4),Space(mode,0,5)),Bg,12,9));
            var skip=Btn("Skip",()=>app.AdvanceSetlist(false));
            var finish=Btn("Finish",()=>app.AdvanceSetlist(true));
            var stopSet=Btn("Stop",()=>app.CancelSetlist(),"stop",RedDim,Red);
            var transport=Columns(-1,6,-1,6,-1);
            Put(transport,skip);Put(transport,finish,2);Put(transport,stopSet,4);Add(panel,transport);
            var tempo=Btn("",null,"wave");
            Action tempoLook=()=>Look(tempo,Loc.Text("Tap")+" · "+view.Bpm+" BPM","wave",Tile,Ink);
            tempo.Click+=(s,e)=>{
                int bpm=setlistTaps.Tap(app.SetlistClock);
                if(bpm>0){setTempo=view.Bpm=bpm;tempoLook();}else Message("Tap at least twice.");
            };
            tempoLook();
            var gridLabels=new List<string>{"Free timing","Every beat","Every 2 beats","Every 4 beats"};
            var grid=Pick("Beat grid",gridLabels,gridLabels[Math.Max(0,Array.IndexOf(SetPlanner.Grids,view.GridBeats))],v=>view.GridBeats=SetPlanner.Grids[gridLabels.IndexOf(v)]);
            Add(panel,Pair(tempo,grid));
            Add(panel,Note("Tap before starting. The talk delay lets you hold your own push-to-talk key.",Muted,12),6);
            var checkSounds=Btn("Check sounds",()=>OpenSoundCheck(new SoundPlan(selected),()=>SetlistView(selected)),"check");
            Add(panel,checkSounds);
            Section(panel,"Queue next");
            AddSetPicker(panel,id=>app.QueueNext(id),"Queue next",true);
            var clearQueue=Btn("Clear queue",app.ClearNext);Add(panel,clearQueue);
            Section(panel,"Running order");
            foreach(var row in selected.Tracks.OrderBy(x=>x.Role=="Intro"?0:x.Role=="Bed"?1:x.Role=="Outro"?3:2))
            {
                string detail=TrackLabel(row,selected);
                var queue=Btn("",()=>app.QueueNext(row.Pad),"plus",Clear,Muted,"Queue next");
                Ui.Show(queue,row.Role!="Bed");
                Add(panel,Split(Col(Loc.Raw(SetPadName(row.Pad),14,Ink,true),Loc.Raw(detail,12,Muted)),queue),8);
            }
            Add(panel,shortcuts,16);
            Add(panel,Note("Rehearsal skips the bed and live voices. Finish jumps to the outro. Closing this panel keeps playback running.",Muted,12));
            long anchor(){return setTempo==view.Bpm&&app.SetlistClock-setlistTaps.Last<30000?setlistTaps.Last:-1;}
            var rehearse=Btn("Rehearse",()=>app.StartSetlist(view,true,anchor()),"phones",LilacDim,Lilac);
            var live=Btn("Live",()=>{if(CanSend())app.StartSetlist(view,false,anchor());},"mic",Mint,MintInk);
            Footer(Pair(rehearse,live));
            int last=-1,after=-1;
            panelTick=()=>{
                bool playing=app.ActiveSetlist!=null;
                var active=app.ActiveSetlist??view;
                choose.IsEnabled=edit.IsEnabled=tempo.IsEnabled=grid.IsEnabled=shortcuts.IsEnabled=!playing;
                checkSounds.IsEnabled=rehearse.IsEnabled=live.IsEnabled=!playing;
                skip.IsEnabled=playing&&app.CurrentTrack>0;
                finish.IsEnabled=stopSet.IsEnabled=playing;
                clearQueue.IsEnabled=app.QueueSize>0;
                stage.Text=playing?app.PerformanceTitle:"Ready";
                queueCount.Text=app.QueueSize>0?app.QueueSize+" queued":"";
                string seed=playing?app.CurrentSeed.ToString():active.FixedSeed?active.Seed.ToString():Loc.Text("Random");
                mode.Text=Loc.Text(active.Order)+"   ·   "+active.Bpm+" BPM   ·   "+Loc.Text("Seed")+" "+seed;
                if(app.CurrentTrack!=last){last=app.CurrentTrack;now.Text=last==0?active.Name:Loc.Text(app.CurrentRole)+" · "+SetPadName(last);}
                if(app.NextTrack!=after){after=app.NextTrack;next.Text=after==0?"":Loc.Text("Next")+" · "+SetPadName(after);}
                Ui.Show(next,after>0);
            };
            panelTick();
        }

        string TrackLabel(SetTrack row,Setlist list)
        {
            var parts=new List<string>{Loc.Text(row.Role)};
            if(row.Role!="Bed"&&row.Loops>1)parts.Add("×"+row.Loops);
            if(row.Role=="Track"&&list.Order=="Weighted shuffle")parts.Add(Loc.Text("Weight")+" "+row.Weight);
            if(row.Alternates.Count>0)parts.Add(Loc.Text("Takes")+" "+(row.Alternates.Count+1));
            return String.Join("   ·   ",parts);
        }

        // Search all boards lazily. Keeping the chooser small matters when a
        // library contains tens of thousands of pads.
        void AddSetPicker(StackPanel panel,Action<int> add,string title,bool live=false)
        {
            var search=Entry("","Find a pad by name or tag");
            var picker=Btn("",null,"down",Tile,Ink,"Choose sound");
            int selected=hits.FirstOrDefault(p=>!p.Missing)?.Id??0;
            Action draw=()=>{
                var name=selected>0?SetPadName(selected):Loc.Text("Choose a sound");
                picker.Content=Split(Space(Loc.Raw(name,13,Ink,true),11),Space(Icon("down",Muted,14),7,0,10));
                picker.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                Ui.Name(picker,"Choose sound · "+name);
            };
            search.TextChanged+=(s,e)=>{
                var first=app.Search(search.Text.Trim()).FirstOrDefault(p=>!p.Missing);
                selected=first?.Id??0;draw();
            };
            picker.Click+=(s,e)=>{
                var options=app.Search(search.Text.Trim()).Where(p=>!p.Missing).Take(64).Select(p=>
                    Item("▸  "+p.Name+"  ·  "+p.Board+"  #"+p.Id,()=>{selected=p.Id;draw();})).ToList();
                if(options.Count==0)Message("No matching pads. Search by name or tag.");else Pop(picker,options);
            };
            draw();
            var apply=Btn(title,()=>{
                if(selected<=0){Message("Choose a sound first.");return;}
                add(selected);
            },"plus",live?Tile:MintDim,live?Ink:Mint);
            Add(panel,Labeled("Find sound · blank uses board",Field(search)),4);
            Add(panel,Split(picker,Space(apply,6)),6);
        }

        void EditSetlist(Setlist draft,string previous)
        {
            var panel=PanelView("Edit setlist");
            var name=Entry(draft.Name,"Setlist name");name.MaxLength=64;
            Add(panel,Labeled("Setlist name",Field(name)),0);
            var rows=Col();Action draw=null;
            Action<SetTrack> clear=item=>{draft.Tracks.Remove(item);draw();};
            Action<SetTrack,int> move=(item,delta)=>{
                int at=draft.Tracks.IndexOf(item);
                if(at<0||at+delta<0||at+delta>=draft.Tracks.Count)return;
                draft.Tracks.RemoveAt(at);draft.Tracks.Insert(at+delta,item);draw();
            };
            Action<SetTrack,StackPanel> detail=(track,options)=>{
                options.Children.Clear();
                var role=Pick("Role",SetPlanner.Roles.ToList(),track.Role,k=>{
                    track.Role=k;
                    if(k=="Bed"){track.Alternates.Clear();track.Loops=1;}
                    draw();
                });
                options.Children.Add(Labeled("Role",role));
                if(track.Role!="Bed")
                {
                    Add(options,Tune("Loop count",1,16,track.Loops,1,x=>x.ToString("0"),v=>track.Loops=(int)v));
                    if(track.Role=="Track")
                    {
                        Add(options,Tune("Weight",1,8,track.Weight,1,x=>x.ToString("0"),v=>track.Weight=(int)v));
                        Add(options,Note("Weight gives this track extra tickets in weighted shuffle. Alternates rotate on each draw.",Muted,12));
                        foreach(var take in track.Alternates)
                        {
                            int id=take;
                            Add(options,Split(Loc.Raw(SetPadName(take),13),Btn("",()=>{track.Alternates.Remove(id);draw();},"close",Clear,Muted,"Remove cue")),3);
                        }
                        if(track.Alternates.Count<SetPlanner.MaxAlternates)
                            AddSetPicker(options,id=>{
                                if(id==track.Pad||track.Alternates.Contains(id)){Message("Use up to seven distinct alternate takes.");return;}
                                track.Alternates.Add(id);draw();
                            },"Add take");
                    }
                }
                else Add(options,Note("The bed loops under the intro and tracks, then stops before the outro.",Muted,12));
                Add(options,Pair(Btn("Move earlier",()=>move(track,-1)),Btn("Move later",()=>move(track,1))));
                Add(options,Btn("Remove track",()=>clear(track),null,RedDim,Red));
            };
            SetTrack expanded=null;
            draw=()=>{
                rows.Children.Clear();
                if(draft.Tracks.Count==0)Add(rows,Note("Choose a sound below to begin."),4);
                int number=0;
                foreach(var entry in draft.Tracks)
                {
                    var track=entry;
                    var row=Btn("",()=>{expanded=expanded==track?null:track;draw();},"down",expanded==track?MintDim:Tile,Ink,"Edit track");
                    row.Height=52;row.Padding=new Thickness(10,4,10,4);row.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    var head=Col(Loc.Raw((++number).ToString("00")+"    "+SetPadName(track.Pad),14,Ink,true),
                                  Loc.Raw(TrackLabel(track,draft),12,Muted));
                    row.Content=Split(head,Space(Icon("down",Muted,16),7));
                    Ui.Name(row,Loc.Text("Edit track")+" · "+SetPadName(track.Pad));
                    Add(rows,row,5);
                    if(expanded==track){var details=Col();detail(track,details);Add(rows,details,4);}
                }
            };
            var order=Pick("Play order",SetPlanner.Orders.ToList(),draft.Order,s=>{draft.Order=s;draw();});
            var counts=Enumerable.Range(1,16).Select(n=>n.ToString()).ToList();
            var cycles=Pick("Main passes",counts,draft.Cycles.ToString(),s=>draft.Cycles=Int32.Parse(s));
            Add(panel,Pair(Labeled("Play order",order),Labeled("Main passes",cycles)));
            Add(panel,Note("Tap a row to change its role, loop count or alternate takes. Intros run first and outros run last.",Muted,12));
            Add(panel,rows,4);draw();
            AddSetPicker(panel,id=>{
                if(draft.Tracks.Count>=SetPlanner.MaxTracks){Message("Add between 1 and 64 tracks.");return;}
                draft.Tracks.Add(new SetTrack{Pad=id});draw();
            },"Add track");
            Section(panel,"Shuffle");
            var seed=Entry(draft.Seed.ToString(),"Seed");seed.MaxLength=10;
            var fixedSeed=Switch("Fixed seed",draft.FixedSeed,x=>{draft.FixedSeed=x;seed.IsEnabled=x;});
            seed.IsEnabled=draft.FixedSeed;
            Add(panel,Pair(fixedSeed,Field(seed)));
            Add(panel,Tune("Avoid last",0,16,draft.Avoid,1,x=>x.ToString("0"),v=>draft.Avoid=(int)v));
            Add(panel,Note("A fixed seed repeats the same order. Shuffle avoids recent tracks while alternatives remain.",Muted,12));
            Section(panel,"Timing");
            var bpm=Entry(draft.Bpm.ToString(),"Tempo in BPM");bpm.MaxLength=3;
            var tap=Btn("Tap tempo",()=>{
                int next=setlistTaps.Tap(app.SetlistClock);
                if(next==0){Message("Tap at least twice.");return;}
                bpm.Text=next.ToString();setTempo=next;
            },"wave");
            Add(panel,Pair(Labeled("Tempo in BPM",Field(bpm)),Labeled("Tap to set",tap)));
            var grids=new List<string>{"Free timing","Every beat","Every 2 beats","Every 4 beats"};
            Add(panel,Labeled("Beat grid",Pick("Beat grid",grids,grids[Math.Max(0,Array.IndexOf(SetPlanner.Grids,draft.GridBeats))],g=>draft.GridBeats=SetPlanner.Grids[grids.IndexOf(g)])));
            Add(panel,Tune("Count in",0,8,draft.CountIn,1,x=>x.ToString("0")+" "+Loc.Text("beats"),v=>draft.CountIn=(int)v));
            Add(panel,Tune("Talk delay",0,3000,draft.DelayMs,25,Ms,v=>draft.DelayMs=(int)v));
            Add(panel,Note("Relay waits for your talk delay, then counts in and aligns starts to the next grid line. It never presses a talk key.",Muted,12));
            if(previous!=null)Add(panel,Btn("Delete setlist",()=>{
                if(Confirm("Remove "+previous+"?")){app.RemoveSetlist(previous);OpenSetlists();}
            },null,RedDim,Red));
            var save=Btn("Save setlist",()=>{
                draft.Name=name.Text.Trim();
                if(!Int32.TryParse(bpm.Text,out draft.Bpm)||draft.Bpm<40||draft.Bpm>240){Message("Enter a tempo from 40 to 240 BPM.");return;}
                if(draft.FixedSeed&&!Int32.TryParse(seed.Text,out draft.Seed)){Message("Enter a whole number for the seed.");return;}
                if(app.SaveSetlist(draft,previous))OpenSetlists();
            },"check",Mint,MintInk);
            Footer(Pair(Btn("Cancel",OpenSetlists),save));
        }
    }
}
