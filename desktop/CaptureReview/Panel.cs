using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        bool wasReviewPending;
        static int CaptureFrame(string input){
            double seconds;
            if(!double.TryParse((input??"").Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,Inv,out seconds)||
                !(seconds>=0&&seconds<=30))return -1;
            return (int)Math.Round(seconds*48000);
        }
        void OpenCaptureReview(CaptureTake take){
            if(take==null||app.CaptureReview!=take)return;
            var panel=PanelView("Review recording");
            bool closed=false,saving=false,valid=true;
            var message=Note("",Gold,12);
            LiveRegion(message);
            Action<string> report=text=>{
                if(closed)return;
                var previous=message.Text;
                message.Text=text;Ui.Show(message,text!="");
                if(previous!=message.Text)Announce(message);
            };
            var title=Entry(take.Name,"Pad name");title.MaxLength=128;
            title.TextChanged+=(s,e)=>take.Name=title.Text;
            var board=Loc.Raw(take.Info.Board,13,Ink,true);
            var heading=Columns(0,12,-1);Put(heading,Label("Board"));Put(heading,board,2);
            Add(panel,Pair(Labeled("Pad name",Field(title)),Col(Label(""),Space(heading,0,7))),0);
            var wave=new Waveform(take.Info,true){Height=70};
            wave.Set(take.Start/48000d,take.End/48000d);
            Add(panel,wave);
            var start=Entry("","Start in seconds");var end=Entry("","End in seconds");
            var reset=Btn("Reset",()=>wave.Set(0,take.Info.Duration,true));
            reset.Padding=new Thickness(4,0,4,0);
            var row=Columns(-1,8,-1,8,105);
            Put(row,Labeled("Start · sec",Field(start)));
            Put(row,Labeled("End · sec",Field(end)),2);
            Put(row,Col(Label(""),reset),4);Add(panel,row,4);
            var selected=T("",13,Mint,true);
            Add(panel,selected,5);
            var disarm=Btn("Disarm output",()=>app.Arm(false),"mic",Ink,Bg);
            var preview=Btn("Private preview",null,"phones",LilacDim,Lilac);
            var stop=Btn("Stop preview",app.StopCapturePreview,"stop");
            var advice=Note("",Muted,12);
            Add(panel,advice);
            Add(panel,Note("Only the selected audio is saved. Mute, reconnect, lock or exit discards this take.",Muted,12));
            var save=Btn("Save selection",null,null,Mint,MintInk);
            var discard=Btn("Discard take",()=>{
                if(app.CaptureReview==take)app.DiscardCaptureReview();
                if(!closed)OpenCapture();
            });
            foreach(var button in new[]{preview,stop,save,discard})button.Padding=new Thickness(4,0,4,0);
            var playback=Pair(preview,stop);
            Footer(Col(message,disarm,playback,Space(Pair(save,discard),0,6)));
            Action update=()=>{
                if(closed)return;
                if(app.CaptureReview!=take){if(!saving)OpenCapture();return;}
                bool idle=!saving&&!app.CaptureReviewBusy;
                panel.IsEnabled=idle;
                save.IsEnabled=valid&&idle;
                discard.IsEnabled=idle;
                preview.IsEnabled=valid&&idle&&app.CanHearCapture;
                Ui.Show(disarm,Live.Armed);
                Ui.Show(playback,!Live.Armed&&Live.Attached);
                advice.Text=Live.Armed?"Disarm output before listening.":
                    !Live.Attached?"Save or discard this take before connecting.":"Playback goes to headphones only.";
            };
            Action redraw=()=>{
                start.Text=(take.Start/48000d).ToString("0.#####",Inv);
                end.Text=(take.End/48000d).ToString("0.#####",Inv);
                selected.Text=((take.End-take.Start)/48000d).ToString("0.###",Inv)+" s selected";
                valid=true;report("");update();
            };
            wave.SelectionChanged+=(low,high)=>{
                app.StopCapturePreview();
                take.Start=Math.Min(take.Frames-1,(int)Math.Round(low*48000));
                take.End=Math.Min(take.Frames,(int)Math.Round(high*48000));
                redraw();
            };
            Action sync=()=>{
                if(closed||saving||take!=app.CaptureReview)return;
                int first=CaptureFrame(start.Text),last=CaptureFrame(end.Text);
                if(first<0||last>take.Frames||last-first<Math.Min(480,take.Frames)){
                    app.StopCapturePreview();
                    valid=false;report("Check the start and end times.");update();return;
                }
                if(first!=take.Start||last!=take.End)wave.Set(first/48000d,last/48000d,true);
                else redraw();
            };
            foreach(var input in new[]{start,end}){
                input.TextChanged+=(s,e)=>{
                    int from=CaptureFrame(start.Text),to=CaptureFrame(end.Text);
                    valid=from>=0&&to<=take.Frames&&to-from>=Math.Min(480,take.Frames);
                    if(valid&&message.Text!="")report("");
                    update();
                };
                input.LostKeyboardFocus+=(s,e)=>sync();
                input.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){sync();e.Handled=true;}};
            }
            preview.Click+=async(s,e)=>{
                sync();
                if(!valid||!app.CanHearCapture||closed)return;
                try{await app.HearCapture(take);}
                catch(OperationCanceledException){}
                catch(Exception ex){report(ex.Message);}
            };
            save.Click+=async(s,e)=>{
                if(closed||saving||app.CaptureReview!=take)return;
                sync();if(!valid)return;
                saving=true;update();
                try{
                    if(await app.SaveCaptureReview(take)){if(!closed)ClosePanel();}
                    else if(app.CaptureReview==take)report("Save failed. Try again or discard the take.");
                }catch(Exception ex){report(ex.Message);}
                finally{saving=false;update();}
            };
            panelCleanup=()=>{closed=true;if(app.CaptureReview==take)app.StopCapturePreview();};
            panelTick=update;redraw();
        }
    }
}
