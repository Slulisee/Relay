using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        void OpenListening(){
            BlindBook book;
            try{book=app.ListeningBook();}
            catch(Exception e){Message(e.Message);return;}
            var panel=PanelView("Listening test");
            var body=Col();
            var tabs=Columns(-1,5,-1,5,-1);
            var status=Note("",Muted,12);
            var footer=Col();
            Add(panel,tabs,0);Add(panel,body,8);Footer(Col(status,footer));
            var tabNames=new[]{"ABX","Latency","Results"};
            var nav=new Button[3];
            var controls=LabControls.Current(S);
            controls.Amount=1;
            if(Math.Abs(controls.Pitch)<.02)controls.Pitch=3;
            var clips=app.Pads.Where(SpeechProbe.Eligible).OrderByDescending(x=>x.Id).ToList();
            var queue=new List<Pad>();
            Pad selected=clips.FirstOrDefault();
            int mode=0,repeats=1,run=0,step=0,loaded=-1;
            Pad[] phrases=null;
            List<BlindTrial> plan=null;
            ListeningRender render=null;
            bool closed=false,playing=false,trialActive=false;
            int page=0;
            CancellationTokenSource pending=null;
            var cancel=Btn("Cancel",null);
            var rng=new Random();
            Action setup=null,trial=null,results=null,next=null,update=null;
            Action<string,string> report=(message,color)=>{if(!closed){status.Text=Loc.Text(message);status.Foreground=B(color);}};
            Action<Action> attempt=action=>{try{action();}catch(Exception e){report(e.Message,Red);}};
            Action<FrameworkElement> bottom=control=>{
                footer.Children.Clear();
                if(control!=null)Add(footer,control,6);
            };
            Func<Func<CancellationToken,Task>,Task> runTask=async operation=>{
                if(closed||pending!=null)return;
                pending=new CancellationTokenSource();
                body.IsEnabled=tabs.IsEnabled=false;
                cancel.IsEnabled=true;
                footer.Children.Add(cancel);
                foreach(UIElement e in footer.Children)if(e!=cancel)e.Visibility=Visibility.Collapsed;
                try{await operation(pending.Token);}
                catch(OperationCanceledException){report("Cancelled.",Muted);}
                catch(Exception e){report(e.GetBaseException().Message,Red);}
                finally{
                    pending.Dispose();pending=null;body.IsEnabled=tabs.IsEnabled=true;
                    footer.Children.Remove(cancel);
                    foreach(UIElement e in footer.Children)e.Visibility=Visibility.Visible;
                    update?.Invoke();
                }
            };
            cancel.Click+=(s,e)=>{pending?.Cancel();cancel.IsEnabled=false;app.StopListening();};
            panelCleanup=()=>{closed=true;pending?.Cancel();app.StopListening();render=null;};
            Action<int> begin=tab=>{
                page=tab;trialActive=tab<0;Ui.Show(tabs,!trialActive);update=null;
                body.Children.Clear();bottom(null);report("",Muted);
                app.StopListening();
                for(int j=0;j<3;j++)Look(nav[j],tabNames[j],null,j==page?MintDim:Tile,j==page?Mint:Ink);
                panelScroll.ScrollToTop();
            };
            panelTick=()=>{
                if(closed)return;
                if(trialActive&&!app.ListeningReady)app.StopListening();
                update?.Invoke();
            };
            Action back=()=>{plan=null;render=null;loaded=-1;setup();};
            results=()=>{
                begin(2);
                ListeningResults(body,book,run,render,controls,()=>{run=0;render=null;results();},attempt);
                bottom(Btn("New test",back));
            };
            next=async ()=>{
                if(closed||pending!=null)return;
                if(step>=plan.Count){results();return;}
                int phrase=plan[step].Phrase;
                if(phrase!=loaded){
                    begin(-1);report("Rendering on this PC…",Lilac);
                    render=null;loaded=-1;
                    bottom(Pair(Btn("Back",back),Btn("Retry",()=>next())));
                    await runTask(async ct=>{
                        var item=await app.ListenRender(phrases[phrase],controls,ct);
                        ct.ThrowIfCancellationRequested();
                        render=item;loaded=phrase;
                    });
                    if(closed||loaded!=phrase)return;
                }
                trial();
            };
            trial=()=>{
                begin(-1);
                var test=plan[step];
                int guess=-1,favorite=-1;var ratings=new int[8];var tags=new int[2];
                var submit=Btn("Save vote",null,null,Mint,MintInk);
                var stop=Btn("Stop preview",app.StopListening);
                var play=new Button[3];
                var instructions=Note("",Mint,12);
                var number=Loc.Text("Trial")+" "+(step+1)+" / "+plan.Count;
                Add(body,Split(T(number,17,Ink,true),T(Loc.Text("Listener")+" "+book.Listener,12,Muted)),0);
                Add(body,Note("Listen to all three. X repeats either A or B.",Muted,12),3);
                var buttons=Columns(-1,7,-1,7,-1);Add(body,buttons);
                for(int k=0;k<3;k++){
                    int slot=k;
                    var btn=play[k]=Btn("ABX"[k].ToString(),null,"phones",LilacDim,Lilac);
                    Ui.Name(btn,"ABX "+"ABX"[k]);Put(buttons,btn,k*2);
                    btn.Click+=async(s,e)=>{
                        if(playing||closed||pending!=null||!app.ListeningReady)return;
                        playing=true;update();
                        try{
                            bool started=await app.HearTest(render.BlindSample(test.Index(slot),slot),CancellationToken.None);
                            if(closed||!trialActive||plan[step]!=test)return;
                            if(started){
                                test.Heard|=1<<slot;
                                Look(btn,"✓  "+"ABX"[slot], "phones",MintDim,Mint);Ui.Name(btn,"ABX "+"ABX"[slot]);
                                report("Private preview",Mint);
                            }else report("Playback interrupted. Try again.",Gold);
                        }catch(Exception ex){report(ex.GetBaseException().Message,Red);}
                        finally{playing=false;if(!closed)update?.Invoke();}
                    };
                }
                Add(body,instructions,6);
                Add(body,T("Which sample is X?",14,Ink,true));
                Add(body,ListeningChoice(new[]{"X = A","X = B"},n=>{guess=n;update();}),5);
                Add(body,T("Which do you prefer?",14,Ink,true));
                Add(body,ListeningChoice(new[]{"A","B","Tie"},n=>{favorite=n;update();}),5);
                var optional=Col();
                Add(body,Switch("Rate both samples",false,on=>{
                    Ui.Show(optional,on);
                    if(!on){Array.Clear(ratings,0,8);Array.Clear(tags,0,2);}
                    optional.Children.Clear();
                    if(on)ListeningRatings(optional,ratings,tags);
                }));
                Add(body,optional,0);
                Add(body,Btn("End test",()=>{if(!playing){app.StopListening();back();}}));
                bottom(Pair(stop,submit,7));
                update=()=>{
                    bool ready=app.ListeningReady;
                    for(int i=0;i<3;i++)play[i].IsEnabled=ready&&!playing;
                    submit.IsEnabled=ready&&!playing&&test.Heard==7&&guess>=0&&favorite>=0;
                    string message=!ready?"Connect headphones and disarm to listen.":test.Heard==7?"All three played. Choose your answers.":"Each played sample gets a check mark.";
                    if(instructions.Text!=Loc.Text(message))instructions.Text=message;
                };
                submit.Click+=(s,e)=>attempt(()=>{
                    if(!submit.IsEnabled||!app.ListeningReady||playing||plan[step]!=test)return;
                    var pick=test.Pick(book.Listener,run,guess,favorite,controls,ratings,tags,render.Span);
                    app.RecordListening(book,pick);submit.IsEnabled=false;app.StopListening();step++;next();
                });
                update();
            };
            setup=()=>{
                begin(0);
                var start=Btn("Start blind test",null,"phones",Mint,MintInk);
                var count=Note("",Muted,12);
                bottom(start);
                if(clips.Count==0){
                    Add(body,Note("Select a speech clip from 0.75 to 20 seconds.",Gold),0);start.IsEnabled=false;return;
                }
                var listener=T(Loc.Text("Listener")+" "+book.Listener,14,Ink,true);
                var fresh=Btn("New listener",()=>attempt(()=>{
                    if(book.Picks.Any(p=>p.Listener==book.Listener)){
                        book.Listener++;
                        try{app.SaveListening(book);}catch{book.Listener--;throw;}
                    }
                    listener.Text=Loc.Text("Listener")+" "+book.Listener;
                }));
                Add(body,Split(listener,fresh),0);
                Add(body,Note("Answers stay on this PC. No names, recordings or transcripts are saved with them.",Muted,12),4);
                var list=Col();var collection=Col();var calibration=Col();
                Action queueView=()=>{
                    collection.Children.Clear();
                    foreach(var item in queue.ToArray()){
                        var remove=Btn("",()=>{queue.Remove(item);setup();},"close",Tile,Muted,"Remove phrase");
                        Add(collection,Split(Loc.Raw(item.Name,13),remove),3);
                    }
                };
                Action<string> populate=query=>{
                    var choices=clips.Where(p=>String.IsNullOrWhiteSpace(query)||p.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||
                        p.Board.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).Take(100).ToList();
                    if(selected!=null&&String.IsNullOrWhiteSpace(query)&&!choices.Contains(selected))choices.Insert(0,selected);
                    if(!choices.Contains(selected))selected=choices.FirstOrDefault();
                    list.Children.Clear();
                    if(selected==null){Add(list,Note("No matches",Gold),4);return;}
                    var labels=choices.Select(p=>"#"+p.Id+"   "+p.Name+"   ·   "+Time(Media.Seconds(p))).ToList();
                    Add(list,Pick("Recording",labels,labels[choices.IndexOf(selected)],label=>{selected=choices[labels.IndexOf(label)];update();}),3);
                };
                if(clips.Count>8){
                    var search=Entry("","Find a recording");
                    search.TextChanged+=(s,e)=>{populate(search.Text.Trim());update();};Add(body,Labeled("Find a recording",Field(search)));
                }
                Add(body,list,4);populate("");
                var append=Btn("Queue phrase",()=>{queue.Add(selected);queueView();update();},"plus");
                var calibrate=Btn("Analyze voice",null);
                Add(body,Pair(append,calibrate,8),7);Add(body,collection,2);queueView();
                Add(body,calibration,2);
                var modelNames=Controller.Voices.Skip(21).Take(4).ToList();
                var pairs=new List<string>{"All three pairs","Clean vs pitch","Clean vs timbre","Pitch vs timbre"};
                Add(body,Pair(Labeled("Local voice",Pick("Local voice",modelNames,modelNames[controls.Id-21],x=>controls.Id=21+modelNames.IndexOf(x))),
                    Labeled("Comparison",Pick("Comparison",pairs,pairs[mode],x=>{mode=pairs.IndexOf(x);update();})),8));
                var pitch=Col();Add(body,pitch,7);
                Action drawPitch=()=>{
                    pitch.Children.Clear();
                    Add(pitch,Pair(Tune("Pitch",-12,12,controls.Pitch,.25,Semitones,x=>{controls.Pitch=x;update();}),
                        Tune("Repeats",1,10,repeats,1,x=>x.ToString("0",Inv),x=>{repeats=(int)Math.Round(x);update();}),9),0);
                };
                drawPitch();
                Action<SpeakerReference> showReference=null;
                showReference=reference=>{
                    calibration.Children.Clear();
                    if(reference==null)return;
                    double target=Wire.Clamp(Math.Round(reference.Median*Math.Pow(2,controls.Pitch/12)),65,500);
                    Add(calibration,T(Loc.Text("Typical pitch")+"   "+reference.Median.ToString("0.#",Inv)+" Hz",15,Mint,true),5);
                    Add(calibration,Note("P10–P90   "+reference.Low.ToString("0.#",Inv)+"–"+reference.High.ToString("0.#",Inv)+" Hz   ·   "+reference.Level.ToString("0.#",Inv)+" dBFS",Muted,12),2);
                    Add(calibration,Tune("Target pitch",65,500,target,1,v=>v.ToString("0",Inv)+" Hz",v=>target=v),6);
                    var use=Btn("Set pitch",()=>{controls.Pitch=SpeechProbe.ShiftTo(reference.Median,target);drawPitch();update();});
                    bool saved=book.Reference==reference;
                    var remember=Btn(saved?"Clear reference":"Save reference",()=>attempt(()=>{
                        var old=book.Reference;book.Reference=saved?null:reference;
                        try{app.SaveListening(book);}catch{book.Reference=old;throw;}
                        showReference(book.Reference);
                    }));
                    Add(calibration,Pair(use,remember,8),4);
                };
                showReference(book.Reference);
                calibrate.Click+=async(s,e)=>await runTask(async ct=>{
                    report("Analyzing speech…",Lilac);
                    var scan=await app.ScanSpeaker(selected,ct);ct.ThrowIfCancellationRequested();
                    showReference(SpeakerReference.From(scan));
                    report(scan.StrongerSide?"Opposite polarity. Using the stronger side.":"Pitch estimate ready",Mint);
                });
                Add(body,count,5);
                Add(body,Switch("Pitch-guided studio",controls.Studio,on=>controls.Studio=on));
                Add(body,Tune("Formant shift",-6,6,controls.Formant,.25,Semitones,x=>controls.Formant=x));
                Add(body,Pair(Tune("Tone",0,1,controls.Tone,.01,Pct,x=>controls.Tone=x),Tune("Room",0,1,controls.Room,.01,Pct,x=>controls.Room=x)));
                Add(body,Note("Full strength. Independent of the live rack. With an empty queue, only the selected phrase is used.",Muted,12));
                string hint=null;
                update=()=>{
                    int n=queue.Count>0?queue.Count:selected!=null?1:0;
                    int total=n*repeats*(mode==0?3:1);
                    string line=Loc.Text("Phrases")+"  "+n+" / 10   ·   "+Loc.Text("Trials")+"  "+total;
                    if(count.Text!=line)count.Text=line;
                    append.IsEnabled=selected!=null&&!queue.Contains(selected)&&queue.Count<10;
                    calibrate.IsEnabled=selected!=null;
                    bool duplicate=Math.Abs(controls.Pitch)<.015&&mode<=1;
                    string message=duplicate?"Choose a nonzero pitch for this pair.":book.Picks.Count+total>BlindBook.Limit?"Results full. Clear results to continue.":
                        !app.ListeningReady?"Connect headphones and disarm to listen.":"";
                    start.IsEnabled=app.ListeningReady&&pending==null&&n>0&&!duplicate&&book.Picks.Count+total<=BlindBook.Limit;
                    if(pending==null&&message!=hint){hint=message;report(message,Muted);}
                };
                start.Click+=(s,e)=>{
                    phrases=(queue.Count==0?new[]{selected}:queue.ToArray()).Select(p=>p.Clone()).ToArray();
                    plan=BlindTrial.Plan(phrases.Length,mode,repeats,rng);step=0;loaded=-1;run=book.LastRun+1;next();
                };
                update();
            };
            for(int i=0;i<3;i++){
                int index=i;
                var button=nav[i]=Btn(tabNames[i],()=>{
                    if(index==0)back();
                    else if(index==1){begin(1);ListeningTiming(body,controls,runTask,report,()=>closed);}
                    else results();
                });
                Put(tabs,button,i*2);
            }
            setup();
        }

        Grid ListeningChoice(string[] names,Action<int> picked){
            var grid=Columns(names.Length==2?new double[]{-1,7,-1}:new double[]{-1,7,-1,7,-1});
            var buttons=new Button[names.Length];
            for(int j=0;j<names.Length;j++){
                int i=j;buttons[i]=Btn(names[i],()=>{
                    for(int k=0;k<names.Length;k++)Look(buttons[k],names[k],null,k==i?MintDim:Tile,k==i?Mint:Ink);
                    picked(i);
                });
                Put(grid,buttons[i],i*2);
            }
            return grid;
        }
        void ListeningRatings(StackPanel body,int[] ratings,int[] tags){
            Add(body,Note("1 low, 5 high. Lower fatigue is better. Leave blank to skip.",Muted,12),4);
            var header=Columns(-1,6,79,6,79);
            Put(header,T("A",13,Mint,true),2);Put(header,T("B",13,Mint,true),4);Add(body,header,5);
            var grades=new List<string>{"–","1","2","3","4","5"};
            for(int question=0;question<4;question++){
                int q=question;string title=BlindBook.Questions[q];
                var row=Columns(-1,6,79,6,79);Put(row,T(title,13,Ink,true));
                for(int side=0;side<2;side++){
                    int idx=side*4+q;
                    var button=Pick("AB"[side]+" · "+title,grades,"–",value=>ratings[idx]=grades.IndexOf(value));
                    Put(row,button,side==0?2:4);
                }
                Add(body,row,5);
            }
            var comments=BlindBook.Comments.ToList();
            Add(body,Pair(Labeled("A",Pick("A",comments,comments[0],x=>tags[0]=comments.IndexOf(x))),
                Labeled("B",Pick("B",comments,comments[0],x=>tags[1]=comments.IndexOf(x))),7),5);
        }
    }
}
