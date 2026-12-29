using System;
using System.Collections.Generic;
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
        void OpenMixReview(){
            var panel=PanelView("Mix check");
            var idle=Col();var results=Col();
            var tap=ReviewTap.Mix;int seconds=5;
            bool closed=false,busy=false;
            ReviewTake take=null;
            CancellationTokenSource audition=null;
            string[] targets={"Relay mix","B1 receiver","Both signals"};
            var note=Note("",Muted);
            var prompt=Note("",Gold);
            var progress=T("",23,Red,true);
            var activeLabel=T("",14,Ink,true);
            var activity=Col();var fill=new System.Windows.Media.ScaleTransform(0,1);
            var track=new Grid{Height=5,Background=B(Line)};
            track.Children.Add(new Border{Background=B(Red),RenderTransform=fill});
            var advice=Note("",Gold);var action=Note("",Ink);
            Add(activity,activeLabel,0);Add(activity,progress,9);Add(activity,track,10);
            Add(activity,action,16);Add(activity,advice);
            Add(activity,Note("Closing this panel discards the recording.",Muted,12));
            var message=Note("",Gold);
            var launch=Btn("Record mix",null,"record",RedDim,Red);
            var discard=Btn("Discard",null,"close");
            var disarm=Btn("Disarm output",()=>app.Arm(false),"mic",Ink,Bg);
            var listen=Col();
            var transport=Col();
            var footer=Col(launch,discard);
            var stop=Btn("Stop preview",()=>{audition?.Cancel();app.EndReviewPreview();},"stop");
            var startAgain=Btn("Discard take",null,"close");
            Add(transport,Pair(stop,startAgain),0);Add(footer,transport,0);
            if(app.Fake)Add(panel,Note("Simulation · example results",Gold),0);
            Add(panel,idle,0);Add(panel,activity,0);Add(panel,message,4);Add(panel,results,0);Footer(footer);

            Action clear=()=>{
                audition?.Cancel();app.EndReviewPreview();take?.Clear();take=null;
                results.Children.Clear();listen.Children.Clear();
            };
            Action update=()=>{
                if(closed)return;
                bool done=take!=null;
                Ui.Show(idle,!done&&!busy);Ui.Show(launch,!done&&!busy);
                Ui.Show(discard,busy);Ui.Show(activity,busy);
                Ui.Show(results,done);Ui.Show(transport,done);
                Ui.Show(message,!String.IsNullOrEmpty(message.Text));
                if(done){
                    Ui.Show(disarm,Live.Armed);
                    bool can=Live.Attached&&!Live.Armed&&!Live.Muted;
                    listen.IsEnabled=can;
                    prompt.Text=can?"Playback goes to headphones only.":"Disarm output before listening.";
                    prompt.Foreground=B(can?Muted:Gold);
                    return;
                }
                if(busy){
                    double elapsed=Math.Min(seconds,app.CheckSeconds);
                    string display="●   "+Time(elapsed)+"   /   "+seconds+" s";
                    if(progress.Text!=display)progress.Text=display;
                    fill.ScaleX=(S.QuietMotion?Math.Floor(elapsed):elapsed)/seconds;
                    activeLabel.Text=targets[(int)tap];
                    advice.Text=Live.Armed?"Your output is live. Others may hear it.":"Your usual mic can still reach B1.";
                    action.Text=elapsed<=0?"Waiting for audio…":elapsed>=seconds?"Preparing your take…":
                        Live.Armed?"Speak, then try a pad. Recording stops at the end of the timer.":"Speak at a normal level. Recording stops at the end of the timer.";
                    return;
                }
                string why=app.CheckRequirement(tap);
                prompt.Text=why!=""?why:Live.Armed?"Your output is live. Others may hear it.":"Your usual mic can still reach B1.";
                prompt.Foreground=B(why!=""||Live.Armed?Gold:Muted);
                launch.IsEnabled=why=="";
            };
            Action source=()=>{
                note.Text=tap==ReviewTap.Mix?"Capture your processed voice and live pads before the output fader. Private previews stay out.":
                          tap==ReviewTap.Receiver?"Record the Windows B1 input after the Potato master. Other apps must release B1 first.":
                          "Record the Relay mix and Windows B1 input together. Other apps must release B1 first.";
                Look(launch,tap==ReviewTap.Mix?"Record mix":tap==ReviewTap.Receiver?"Record B1":"Record both","record",RedDim,Red);
                message.Text="";update();
            };
            var selector=S.Standalone?new List<string>{targets[0]}:targets.ToList();
            var pick=Pick("Source",selector,selector[0],name=>{tap=(ReviewTap)Array.IndexOf(targets,name);source();});
            Add(idle,Labeled("Source",pick),0);
            Add(idle,note,7);
            var spans=new List<string>{"1 s","3 s","5 s","10 s"};
            Add(idle,Labeled("Duration",Pick("Duration",spans,"5 s",name=>seconds=new[]{1,3,5,10}[spans.IndexOf(name)])));
            Add(idle,Note("Nothing plays automatically. Closing or minimizing discards this check. No pad is created.",Muted,12));
            Add(idle,prompt);
            Action show=()=>{
                idle.Children.Remove(prompt);
                Add(results,prompt,0);Add(results,disarm,5);
                int mode=0;
                var modes=new List<string>{"Recorded stereo"};
                modes.AddRange(CallerRenderer.Modes.Take(CallerRenderer.FindFfmpeg()==null?3:7));
                Add(results,listen,4);
                Add(listen,Labeled("Listen through",Pick("Listen through",modes,modes[0],v=>{
                    audition?.Cancel();app.EndReviewPreview();mode=modes.IndexOf(v);
                })),0);
                foreach(var clip in new[]{take.Mix,take.Receiver}){
                    if(clip==null)continue;
                    var item=clip;
                    var pad=item.Variant;
                    var play=Btn(pad.Name,null,"phones",MintDim,Mint);
                    play.Click+=async(s,e)=>{
                        if(closed||take==null||Live.Armed||Live.Muted)return;
                        message.Text="";audition?.Cancel();app.EndReviewPreview();
                        var request=audition=new CancellationTokenSource();
                        try{await app.HearCheck(item,mode,request.Token);}
                        catch(OperationCanceledException){}
                        catch(Exception ex){if(!closed&&!request.IsCancellationRequested)message.Text=ex.GetBaseException().Message;}
                        finally{if(audition==request)audition=null;request.Dispose();update();}
                    };
                    string warning=pad.PeakDb>=-.1?"Near full scale. Check B1 gain and EQ for clipping.":
                        pad.PeakDb< -65?"Very quiet signal. Check your input and mute controls.":
                        item.FoldLoss< -6?"Check mono compatibility.":"";
                    Add(listen,play,10);
                    Add(listen,new Waveform(pad,false){Height=45},5);
                    Add(listen,Note(pad.PeakDb.ToString("0.00",Inv)+" dBFS     "+pad.Loudness.ToString("0.0",Inv)+" LUFS     "+Time(pad.Duration),Muted,12),2);
                    if(warning!="")Add(listen,Note(warning,Gold,12),4);
                }
                if(take.Mix!=null&&take.Receiver!=null){
                    Add(results,Note("These recordings start on separate clocks. Use them for level checks only.",Muted,12));
                }
                panelScroll?.ScrollToTop();update();
            };
            Action forget=()=>{
                if(closed)return;
                clear();
                if(!idle.Children.Contains(prompt))Add(idle,prompt);
                message.Text="";update();
            };
            launch.Click+=async(s,e)=>{
                if(closed||busy||take!=null||app.CheckRequirement(tap)!="")return;
                message.Text="";busy=true;update();
                try{
                    var result=await app.CheckMix(tap,seconds);
                    if(closed){result.Clear();return;}
                    take=result;show();
                }catch(OperationCanceledException){if(!closed)message.Text="Check cancelled. Nothing saved.";}
                catch(Exception ex){if(!closed)message.Text=ex.GetBaseException().Message;}
                finally{busy=false;update();}
            };
            discard.Click+=(s,e)=>app.CancelCheck();
            startAgain.Click+=(s,e)=>forget();
            app.ForgetCheck+=forget;
            panelCleanup=()=>{closed=true;app.ForgetCheck-=forget;app.CancelCheck();clear();};
            panelTick=update;source();
        }
    }
}
