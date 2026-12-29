using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using static Relay.Ui;

namespace Relay
{
    internal static class BlindCsv
    {
        internal static string Rows(IEnumerable<BlindPick> votes){
            var lines=new List<string>{"listener,run,phrase,model,pitch,amount,tone,room,formant,studio,span_lu,a,b,x,guess,preference,clarity_a,naturalness_a,fit_a,fatigue_a,clarity_b,naturalness_b,fit_b,fatigue_b,tag_a,tag_b"};
            foreach(var item in votes){
                if(!item.Valid())throw new InvalidDataException("Invalid listening results.");
                var controls=new double[]{item.Listener,item.Run,item.Phrase,item.Model,item.Pitch,item.Amount,item.Tone,item.Room,
                    item.Formant,item.Studio?1:0,item.Span,item.A,item.B,item.Answer,item.Guess,item.Favorite};
                lines.Add(String.Join(",",controls.Select(Wire.F).Concat(item.Scores.Select(x=>Wire.F(x))).Concat(item.Tags.Select(x=>Wire.F(x)))));
            }
            return String.Join("\r\n",lines)+"\r\n";
        }
        internal static void Save(string path,IEnumerable<BlindPick> votes){
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(tmp,Rows(votes));
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }

    public sealed partial class MainWindow
    {
        static string ListeningNumber(double value){return value.ToString("0.##",Inv);}
        void ListeningResults(StackPanel body,BlindBook book,int run,ListeningRender render,LabControls controls,Action refresh,Action<Action> attempt){
            if(book.Picks.Count==0){Add(body,Note("No votes saved yet.",Muted),0);return;}
            int current=run>0&&book.Picks.Any(x=>x.Run==run)?run:book.LastRun;
            var groups=new List<string>{"Last test","This listener","All votes"};
            var modelNames=new List<string>{"All models"};modelNames.AddRange(Controller.Voices.Skip(21).Take(4));
            int group=0,model=0,page=0;
            var report=Col();Action draw=null;
            Add(body,Pair(Pick("Results",groups,groups[0],x=>{group=groups.IndexOf(x);page=0;draw();}),
                Pick("Local voice",modelNames,modelNames[0],x=>{model=modelNames.IndexOf(x);page=0;draw();}),7),0);
            Add(body,report);
            draw=()=>{
                report.Children.Clear();
                var picks=book.Picks.Where(p=>(group==2||(group==1?p.Listener==book.Listener:p.Run==current))&&
                    (model==0||p.Model==20+model)).ToList();
                if(picks.Count==0){Add(report,Note("No votes saved yet.",Muted),0);return;}
                int hits=picks.Count(x=>x.Answer==x.Guess);
                Add(report,T(hits+" / "+picks.Count+"   ·   "+Loc.Text("Correct X"),20,Mint,true),0);
                Add(report,Note(Loc.Text("Listener slots")+"  "+picks.Select(x=>x.Listener).Distinct().Count()+"   ·   "+
                    Loc.Text("Phrases")+"  "+picks.Select(x=>new{x.Run,x.Phrase}).Distinct().Count()+"   ·   "+Loc.Text("Tie")+"  "+picks.Count(x=>x.Favorite==2),Muted,12),2);
                Add(report,Note("Random guesses average 50%. Repeated votes can come from the same person.",Muted,12),4);
                var columns=Columns(-1.6,4,-1,4,-1,4,-1);
                for(int i=0;i<3;i++)Put(columns,T(BlindBook.Labels[i],12,Ink,true),i*2+2);
                Add(report,columns);
                for(int row=-1;row<4;row++){
                    var values=Columns(-1.6,4,-1,4,-1,4,-1);
                    Put(values,T(row<0?"Preferred":BlindBook.Questions[row],12,Ink));
                    for(int i=0;i<3;i++){
                        string value;
                        if(row<0)value=picks.Count(p=>p.Preferred()==i)+" / "+picks.Count(p=>p.A==i||p.B==i);
                        else value=BlindBook.Mean(picks,i,row)?.ToString("0.0",Inv)??"–";
                        Put(values,T(value,12,row<0?Mint:Ink,true),i*2+2);
                    }
                    Add(report,values,5);
                }
                Add(report,Note("Preferred counts picks per appearance. Scores use 1–5. Lower fatigue is better.",Muted,12));
                if(group==0&&render!=null&&current==run){
                    Section(report,"Last phrase");
                    Add(report,Note(Loc.Text("Level span")+"   "+ListeningNumber(render.Span)+" LU",Mint,12),3);
                    for(int i=0;i<3;i++){
                        var stats=render.Analysis[i];
                        string label=i==2?VoiceName(controls.Id):BlindBook.Labels[i];
                        string pitch=stats.Median>0?ListeningNumber(stats.Median)+" Hz":"–";
                        double? error=stats.ErrorCents(render.Analysis[0],i==0?0:controls.Pitch);
                        Add(report,T(Loc.Text(label)+"   "+pitch,14,Ink,true),7);
                        Add(report,Note(Loc.Text("Pitch error")+"  "+(error.HasValue?ListeningNumber(error.Value)+" ct":"–")+
                            "   ·   "+Loc.Text("Crest factor")+"  "+ListeningNumber(stats.Crest)+" dB",Muted,12),2);
                    }
                }
                Section(report,"Blind votes");
                var reverse=picks.AsEnumerable().Reverse().Skip(page*8).Take(8);
                foreach(var pick in reverse){
                    var verdict=pick.Guess==pick.Answer?"✓":"×";
                    var meta=Loc.Text("Listener")+" "+pick.Listener+"   ·   "+Loc.Text("Trial set")+" "+pick.Run+
                        "   ·   "+Loc.Text("Phrase")+" "+pick.Phrase+"   ·   "+Semitones(pick.Pitch);
                    Add(report,Note(meta,Muted,12),10);
                    var reveal="A  "+Loc.Text(pick.A==2?VoiceName(pick.Model):BlindBook.Labels[pick.A])+
                        "    B  "+Loc.Text(pick.B==2?VoiceName(pick.Model):BlindBook.Labels[pick.B]);
                    Add(report,T(reveal,14,Ink,true),3);
                    Add(report,Note("X = "+"AB"[pick.Answer]+"   "+verdict+"   ·   "+Loc.Text("Preferred")+"   "+(pick.Favorite==2?Loc.Text("Tie"):"AB"[pick.Favorite].ToString()),Mint,12),2);
                    for(int side=0;side<2;side++){
                        var scores=pick.Scores.Skip(4*side).Take(4).ToList();
                        if(scores.All(x=>x==0)&&pick.Tags[side]==0)continue;
                        Add(report,Note("AB"[side]+"   "+String.Join("  /  ",scores.Select(x=>x==0?"–":x.ToString()))+"   ·   "+Loc.Text(BlindBook.Comments[pick.Tags[side]]),Muted,12),3);
                    }
                }
                if(picks.Count>8){
                    var prev=Btn("Previous",()=>{page--;draw();});prev.IsEnabled=page>0;
                    var next=Btn("Next",()=>{page++;draw();});next.IsEnabled=(page+1)*8<picks.Count;
                    Add(report,Pair(prev,next));
                }
                var export=Btn("Save CSV",()=>attempt(()=>{
                    var dialog=new SaveFileDialog{FileName="Relay-ABX.csv",Filter="CSV|*.csv",DefaultExt=".csv",OverwritePrompt=true};
                    if(dialog.ShowDialog(this)==true){BlindCsv.Save(dialog.FileName,picks);Message("Saved");}
                }));
                var clear=Btn("Clear results",()=>attempt(()=>{
                    if(!Confirm("Remove all listening votes on this PC? Your pitch reference stays saved."))return;
                    var original=book.Picks;int oldListener=book.Listener,oldRun=book.LastRun;
                    book.Picks=new List<BlindPick>();book.Listener=1;book.LastRun=0;
                    try{app.SaveListening(book);}catch{book.Picks=original;book.Listener=oldListener;book.LastRun=oldRun;throw;}
                    refresh();
                }));
                Add(report,Pair(export,clear,7));
            };
            draw();
        }

        void ListeningTiming(StackPanel body,LabControls controls,Func<Func<CancellationToken,Task>,Task> runTask,
            Action<string,string> report,Func<bool> closed){
            Add(body,T("Live estimate",16,Ink,true),0);
            var numbers=Note("",Mint,13);Add(body,numbers,4);
            Action refresh=()=>{
                if(closed())return;
                double reserve=VoiceCompare.Delay(Live.Rate,Live.Frames);
                if(!Live.Attached||reserve<=0){numbers.Text="Connect to read the host period and worker reserve.";return;}
                numbers.Text=Live.Rate+" Hz   ·   "+Live.Frames+"   ·   "+Loc.Text("Host period")+"  "+ListeningNumber(1000d*Live.Frames/Live.Rate)+
                    " ms\n"+Loc.Text("Worker reserve")+"  "+ListeningNumber(reserve)+" ms";
            };
            refresh();Add(body,Btn("Refresh timing",refresh));
            Add(body,Note("The period is a deadline. The reserve is added to pitch processing in live timbre mode. Neither measures B1.",Muted,12),4);
            Section(body,"Offline timing");
            string settings=Loc.Text(VoiceName(controls.Id))+"   ·   "+Semitones(controls.Pitch);
            Add(body,T(settings,14,Ink,true),5);
            Add(body,Note("100 synthetic attacks at 48 kHz. Nothing plays. Modulation can soften the attack and move the detected onset.",Muted,12),4);
            var output=Col();
            Action<StackPanel,string,DelaySeries> display=(container,title,series)=>{
                Add(container,T(title,14,Ink,true),9);
                Add(container,Note("p50   "+ListeningNumber(series.P50)+" ms   ·   p95   "+ListeningNumber(series.P95)+
                    " ms\np99   "+ListeningNumber(series.P99)+" ms   ·   max   "+ListeningNumber(series.Worst)+" ms",Muted,12),2);
            };
            var run=Btn("Measure offline",null,"wave",MintDim,Mint);
            run.Click+=async(s,e)=>await runTask(async ct=>{
                if(Live.Armed)throw new InvalidOperationException("Disarm before running the timing test.");
                output.Children.Clear();report("Testing synthetic speech…",Lilac);
                var options=controls.Clone();var series=await Task.Run(()=>DelayProbe.Run(options,ct),ct);ct.ThrowIfCancellationRequested();
                string[] titles={"Clean","Dispatch","Broadcast","Automaton","Pitch",VoiceName(options.Id)};
                for(int i=0;i<series.Length;i++)display(output,titles[i],series[i]);
                double reserve=VoiceCompare.Delay(Live.Rate,Live.Frames);
                if(Live.Attached&&reserve>0){
                    double estimate=reserve+series.Last().P95;
                    bool delayed=estimate>VoiceCompare.LiveBudgetMs;
                    Add(output,T("Estimated live onset",15,Ink,true));
                    Add(output,Note((delayed?Loc.Text("Delayed")+" · ":"")+ListeningNumber(estimate)+
                        " ms   ·   "+Loc.Text("Offline p95 plus worker reserve"),delayed?Gold:Mint,13),4);
                }
                report("Offline only. Device and mixer delay excluded.",Mint);
            });
            Add(body,run);Add(body,output,0);
            Section(body,"Measure a return");
            Add(body,Note("Use two synchronized stereo captures of the same 100 markers. Left is the reference. Right is the return. Compare a detached baseline with the processed path.",Muted,12),4);
            var generate=Btn("Make timing pad",null);
            generate.Click+=async(s,e)=>{
                if(!Confirm("Save 28 seconds of test pulses to the current board? Nothing will play."))return;
                generate.IsEnabled=false;
                try{
                    var p=await app.MakeTimingPad();
                    if(p!=null)report("Saved",Mint);
                }catch(Exception ex){report(ex.GetBaseException().Message,Red);}
                finally{generate.IsEnabled=true;}
            };
            Add(body,generate);
            var captures=app.Pads.Where(DelayProbe.Eligible).OrderByDescending(p=>p.Id).Take(150).ToList();
            if(captures.Count<2){Add(body,Note("Import both stereo captures first. Keep speed and pitch unchanged.",Muted,12));return;}
            var names=captures.Select(p=>"#"+p.Id+"   "+p.Name).ToList();
            int a=1,b=0;var data=Col();
            Add(body,Labeled("Detached baseline",Pick("Detached baseline",names,names[a],x=>{a=names.IndexOf(x);data.Children.Clear();})));
            Add(body,Labeled("Processed path",Pick("Processed path",names,names[b],x=>{b=names.IndexOf(x);data.Children.Clear();})));
            var measure=Btn("Compare captures",null);
            measure.Click+=async(s,e)=>await runTask(async ct=>{
                if(a==b)throw new InvalidDataException("Choose two captures.");
                data.Children.Clear();report("Processing on this PC…",Lilac);
                var baseline=await app.MeasureReturn(captures[a],ct);var path=await app.MeasureReturn(captures[b],ct);
                ct.ThrowIfCancellationRequested();
                display(data,"Detached baseline",baseline);display(data,"Processed path",path);
                Add(data,Note(Loc.Text("Drift")+"   "+ListeningNumber(baseline.Drift)+" / "+ListeningNumber(path.Drift)+" ms",Muted,12));
                display(data,"Added delay",DelaySeries.Subtract(baseline,path));
                report("100 paired events",Mint);
            });
            Add(body,measure);Add(body,data,0);
        }
    }
}
