using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        static string LevelNumber(double db){return Double.IsInfinity(db)||Double.IsNaN(db)?"—":db.ToString("0.0",Inv);}
        void MatchLevels(IList<Pad> selected)
        {
            if(selected.Count==0){Message("Select pads");return;}
            var panel=PanelView("Match levels");
            var list=selected.Select(p=>p.Clone()).ToList();
            var cancel=new CancellationTokenSource();
            var mode=MatchMode.Target;double target=-23;
            List<MatchRow> measured=null;LevelPlan plan=null;
            int page=0,playing=0;bool closed=false,running=false,expanded=true;
            const int perPage=6;
            string[] choices={"Loudness target","Match first sound","Speech · −3 dB","Impact · −6 dB","Ambience · −12 dB"};
            var options=Col();var rows=Col();var details=Note("",Muted,12);
            var prompt=Note("",Muted);
            var start=Btn("Scan sounds",null,"wave",Ink,Bg);
            var apply=Btn("Apply gains",null,"check",Mint,MintInk);
            var exit=Btn("Cancel",ClosePanel);
            var stop=Btn("",()=>{app.StopDraft(playing);playing=0;},"stop",Tile,Ink,"Stop preview");
            var footer=Col();var summary=T("",13,Muted,true);
            var editing=Btn("",null,"tune",Tile,Ink,"Match to");
            var targetTitle=T("",14,Ink,true);
            var targetRow=Split(targetTitle,editing);
            var controls=Split(apply,Space(stop,8));
            var modeText=Note("",Muted,12);
            Add(panel,targetRow,0);Add(panel,prompt,0);
            Add(panel,options,4);
            Add(panel,modeText,6);
            Add(panel,rows,0);Add(panel,details,8);
            Add(footer,summary,0);Add(footer,start,6);Add(footer,controls,6);
            Add(footer,exit,6);Footer(footer);

            Action refresh=null,draw=null;
            Func<bool> canHear=()=>Live.Attached&&!Live.Armed&&!Live.Muted&&!Live.Recording&&!Live.Loopback&&!app.CheckingMix;
            Action<LevelChange,bool> hear=(change,after)=>{
                if(!canHear()){Message("Connect headphones and disarm the output to compare.");return;}
                app.StopDraft(playing);
                var p=change.Row.Source.Clone();
                if(after)p.GainDb=change.Gain;
                playing=app.PreviewDraft(p,MatchRow.Loops(p));
            };
            editing.Click+=(s,e)=>{expanded=!expanded;draw();};
            var selector=Pick("Match to",choices.ToList(),choices[0],x=>{
                mode=(MatchMode)Array.IndexOf(choices,x);draw();
            });
            var slider=Tune("Target",-36,-14,target,.5,v=>LevelNumber(v)+" LUFS",v=>{target=v;draw();});
            Add(options,Labeled("Match to",selector),0);Add(options,slider,9);

            int count=0;
            refresh=()=>{
                if(closed)return;
                if(running&&Live.Armed&&!cancel.IsCancellationRequested)cancel.Cancel();
                bool done=plan!=null;
                Ui.Show(start,!done&&!running);
                Ui.Show(controls,done);Ui.Show(exit,running);Ui.Show(options,!running&&expanded);
                Ui.Show(modeText,!running&&expanded);
                Ui.Show(targetRow,done);
                Ui.Show(prompt,!done||Live.Armed||!canHear());
                start.IsEnabled=!Live.Armed;
                apply.IsEnabled=done&&count>0&&!Live.Armed;
                stop.IsEnabled=playing!=0&&Live.Preview;
                if(!running){
                    string info=Live.Armed?"Disarm before matching levels.":done?
                        (canHear()?"Compare in headphones":"Connect headphones and disarm the output to compare."):
                        "Scan the selected edits. Sources stay unchanged.";
                    if(prompt.Tag as string!=info){prompt.Tag=info;prompt.Text=info;}
                }
            };
            Action updateCount=()=>{
                count=plan==null?0:plan.Rows.Count(x=>x.Selected);
                summary.Text=plan==null?list.Count+" selected":"Gain changes · "+count+" / "+list.Count+"   ·   Ctrl+Z";
                refresh();
            };
            draw=()=>{
                if(closed)return;
                rows.Children.Clear();
                Ui.Show(slider,mode==MatchMode.Target);
                details.Text="";
                modeText.Text=mode==MatchMode.Target?"Aim for at most −3 dBTP per sound.":mode==MatchMode.Anchor?
                    "The first sound sets the reference and stays unchanged.":"Uses your saved speech peak for this input.";
                if(measured==null){updateCount();return;}
                plan=new LevelPlan(measured,S,mode,target);
                if(!plan.Available)modeText.Text=plan.UsesSpeech?"Measure a reference for this mic channel first.":"Choose an audible first sound.";
                else if(mode!=MatchMode.Target)modeText.Text=modeText.Text+"  "+LevelNumber(plan.Target)+(plan.UsesSpeech?" dBTP":" LUFS");
                targetTitle.Text=choices[(int)mode]+(plan.Available?"  ·  "+LevelNumber(plan.Target)+(plan.UsesSpeech?" dBTP":" LUFS"):"  ·  "+Loc.Text("No reference"));
                Ui.Name(editing,expanded?"Hide settings":"Match to");
                editing.Content=Icon(expanded?"check":"tune",Ink,16);
                int first=page*perPage;
                var heading=T("A · Original   →   B · Matched",12,Muted,true);
                if(plan.Rows.Count>perPage){
                    var back=Btn("‹",()=>{page--;draw();},null,Tile,Ink,"Previous page");
                    var next=Btn("›",()=>{page++;draw();},null,Tile,Ink,"Next page");
                    Ui.Name(back,"Previous page");Ui.Name(next,"Next page");
                    back.IsEnabled=page>0;next.IsEnabled=first+perPage<plan.Rows.Count;
                    back.Height=next.Height=28;
                    Add(rows,Split(heading,Row(back,Space(T((page+1)+" / "+((plan.Rows.Count+perPage-1)/perPage),12),6,0,6),next)),12);
                }else Add(rows,heading,15);
                foreach(var change in plan.Rows.Skip(first).Take(perPage)){
                    var row=change.Row;var p=row.Source;
                    var title=Loc.Raw(p.Name,14,Ink,true);title.ToolTip=p.Name;
                    var body=Col(title);
                    var item=Columns(-1,0,0,0);
                    Put(item,body);
                    if(change.Reason!=""){
                        Add(body,T(change.Reason,12,Muted),3);
                    }else{
                        string unit=plan.UsesSpeech?" dBTP":" LUFS";
                        string values=LevelNumber(change.Now)+"  →  "+LevelNumber(change.After)+unit;
                        Add(body,T(values,12,change.Limit?Gold:Muted,true),3);
                        var delta=change.Gain-p.GainDb;
                        var badge=T(delta==0?"0 dB":(delta>0?"+":"")+LevelNumber(delta)+" dB",12,Ink,true);
                        badge.ToolTip=Loc.Text("New gain")+"  "+LevelNumber(change.Gain)+" dB";
                        Put(item,Space(badge,4,0,8),1);
                        var buttons=Row();
                        foreach(bool after in new[]{false,true}){
                            var button=Btn(after?"B":"A",()=>hear(change,after),null,after?Ink:Tile,after?Bg:Ink,after?"Preview matched":"Preview original");
                            button.Padding=new Thickness(0);button.MinWidth=32;button.Width=32;button.Height=32;
                            Ui.Name(button,(after?Loc.Text("Preview matched"):Loc.Text("Preview original"))+" · "+p.Name);
                            buttons.Children.Add(Space(button,2));
                        }
                        Put(item,buttons,2);
                        var include=Btn("",null,"check",Tile,Muted,"Include sound");
                        include.Width=include.MinWidth=32;include.Height=32;
                        Action paint=()=>{
                            bool use=row.Included&&delta!=0;
                            include.IsEnabled=delta!=0;
                            include.Content=use?(object)Icon("check",MintInk,15):T("–",14,Muted,true);
                            include.Background=B(use?Mint:Tile);
                            Ui.Name(include,Loc.Text("Include sound")+" · "+p.Name+" · "+Loc.Text(use?"On":"Off"));
                            title.Opacity=use||delta==0?1:.6;
                        };
                        include.Click+=(s,e)=>{row.Included=!row.Included;paint();updateCount();};
                        paint();Put(item,Space(include,6),3);
                    }
                    if(row.Audio!=null){
                        string label="I   "+LevelNumber(row.Audio.Integrated)+"    M   "+LevelNumber(row.Audio.Momentary)+"    S   "+LevelNumber(row.Audio.ShortTerm)+"   LUFS";
                        string peak="TP   "+LevelNumber(row.Audio.TruePeak)+" dBTP";
                        body.ToolTip=Loc.Text("Edited source")+"\n"+label+"\n"+peak;
                        Ui.Name(body,p.Name+" · "+label+" · "+peak);
                        if(change.Reason==""){
                            var measurement=Note(Loc.Text("Edited source")+"\n"+label+"\n"+peak+"\n"+Loc.Text("Live level")+"   "+LevelNumber(change.Peak)+" dBTP",Muted,12);
                            Add(body,measurement,5);Ui.Show(measurement,false);
                            var toggle=Btn("",()=>Ui.Show(measurement,measurement.Visibility!=Visibility.Visible),null,Clear,Ink,"Edited source");
                            toggle.Height=Double.NaN;toggle.MinHeight=32;toggle.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                            item.Children.Remove(body);toggle.Content=body;
                            Ui.Name(toggle,p.Name+" · "+label+" · "+peak);Put(item,toggle);
                        }
                    }
                    Add(rows,new Border{Background=B(Line),Height=1},8);
                    Add(rows,item,7);
                }
                details.Text="Select a name for measurements. A and B play privately.";
                if(plan.Rows.Any(x=>MatchRow.Loops(x.Row.Source)))details.Text+="\n"+Loc.Text("Loop previews repeat. Use Stop preview.");
                if(plan.Rows.Any(x=>x.Limit))details.Text+="\n"+Loc.Text("Amber values stay below target to protect headroom or limit boost.");
                if(!plan.UsesSpeech&&plan.Rows.Any(x=>x.Row.Audio!=null&&x.Row.Audio.Frames<19200))details.Text+="\n"+Loc.Text("Short hits use a 400 ms window.");
                updateCount();
            };
            start.Click+=async(s,e)=>{
                if(running||closed||Live.Armed)return;
                running=true;prompt.Text="Scanning…";prompt.Tag=null;
                details.Text="";refresh();
                var progress=new Progress<int>(n=>{if(!closed&&running)summary.Text=n+" / "+list.Count;});
                try{measured=await app.MeasureLevels(list,progress,cancel.Token);expanded=false;}
                catch(OperationCanceledException){if(!closed)ClosePanel();return;}
                catch(Exception error){if(!closed)Message(error.Message);}
                finally{running=false;if(closed)cancel.Dispose();}
                if(!closed)draw();
            };
            apply.Click+=(s,e)=>{
                if(plan==null||closed||Live.Armed)return;
                if(app.CommitLevels(plan)){
                    ClosePanel();if(selecting)SelectionMode(false);
                    RefreshBoard(false);Message("Levels saved · Ctrl+Z");
                }
            };
            panelCleanup=()=>{
                closed=true;
                if(running)cancel.Cancel();else cancel.Dispose();
                if(playing!=0)app.StopDraft(playing);
            };
            panelTick=refresh;draw();
        }
    }
}
