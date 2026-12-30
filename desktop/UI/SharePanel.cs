using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using Microsoft.Win32;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        const string OriginalWarning="Includes full recordings, even audio outside the cuts, plus original names, transcripts and tags.";
        const string RenderNotice="One play of each edit. No audio outside the cuts, transcripts, tags or linked actions.";
        Button cancelPack;
        bool packReviewOpen;
        Grid PackActivity(Button noticeButton){
            cancelPack=Btn("Cancel export",()=>{if(app.CancelExport())cancelPack.IsEnabled=false;},"stop",RedDim,Red);
            cancelPack.Height=30;
            Ui.Show(cancelPack,false);
            return Split(noticeButton,cancelPack);
        }
        void UpdatePackActivity(){
            if(packReviewOpen)panelTick?.Invoke();
            if(!app.ExportPending)cancelPack.IsEnabled=true;
            Ui.Show(cancelPack,app.ExportPending&&!packReviewOpen);
        }
        static string PackClock(long frames){
            if(frames<48&&frames>0)return frames+" frames";
            long ms=(frames+24)/48;
            string point=CultureInfo.GetCultureInfo(Loc.Current).NumberFormat.NumberDecimalSeparator;
            return (ms/60000).ToString(Inv)+":"+((ms/1000)%60).ToString("00",Inv)+point+(ms%1000).ToString("000",Inv);
        }
        string PackDestination(bool editable){
            var picker=new SaveFileDialog{
                Title=Loc.Text(editable?"Save originals…":"Save copy…"),
                FileName=editable?"Relay sounds.relaypack":"Shared sounds.relaypack",
                Filter="Relay pack|*.relaypack",AddExtension=true,OverwritePrompt=true,DefaultExt=".relaypack"
            };
            return picker.ShowDialog(this)==true?picker.FileName:null;
        }
        void OpenPackReview(IEnumerable<Pad> selected,Func<bool,string> choose=null){
            PackPlan plan;
            try{plan=app.ReviewExport(selected);}
            catch(InvalidDataException ex){Message(ex.Message);return;}
            var panel=PanelView("Export pack");
            bool editable=false,keep=false,closed=false,cancelling=false;
            int page=0,token=0,playing=-1;
            const int perPage=24;
            int count=plan.Pads.Count;
            var share=Btn("Share copy",null);
            var original=Btn("Editable pack",null);
            share.Padding=original.Padding=new Thickness(4,0,4,0);
            Add(panel,Pair(share,original,5),0);
            var note=Note(RenderNotice,Muted,13);
            Add(panel,note,7);
            Action repaint=null;
            var names=Switch("Keep pad names",false,value=>{keep=value;repaint?.Invoke();});
            Add(panel,names,8);
            var board=Loc.Raw("",14,Ink,true);
            var duration=T(PackClock(plan.Frames),13,Ink,true);
            var summary=Split(board,Space(duration,8));
            var culture=CultureInfo.GetCultureInfo(Loc.Current);
            var totals=T((count==1?"1 pad":count.ToString("N0",culture)+" pads")+" · "+plan.Frames.ToString("N0",culture)+" frames",12,Muted);
            Add(panel,summary,15);Add(panel,totals,2);
            var list=Col();
            Add(panel,list,8);
            var warning=Note(OriginalWarning,Gold);
            LiveRegion(warning);
            var save=Btn("Save copy…",null,"arrow",Mint,MintInk);
            var stopPreview=Btn("",null,"stop",LilacDim,Lilac,"Stop preview");
            var help=Note("",Muted,12);
            LiveRegion(help);
            Footer(Col(warning,help,Space(Split(save,Space(stopPreview,7)),0,6)));

            var buttons=new List<Tuple<int,Button>>();
            bool pendingBefore=false,connectedBefore=false;
            int playedBefore=-1;
            void StopOwned(){
                if(token!=0)app.StopDraft(token);
                token=0;playing=-1;
            }
            void Refresh(bool force=false){
                if(closed)return;
                if(token!=0&&!app.StudioPlaying(token)){token=0;playing=-1;}
                bool pending=app.ExportPending;
                bool connected=Live.Attached&&!app.InPhrase&&!app.CheckingMix;
                if(!force&&pending==pendingBefore&&connected==connectedBefore&&playedBefore==playing)return;
                pendingBefore=pending;connectedBefore=connected;playedBefore=playing;
                if(!pending)cancelling=false;
                share.IsEnabled=original.IsEnabled=names.IsEnabled=!pending;
                Ui.Show(warning,editable&&!pending);
                Ui.Show(help,pending||!editable&&!connected);
                help.Text=pending?(cancelling?"Cancelling export…":"Preparing pack…"):"Connect a monitor to hear the private preview.";
                Look(save,pending?"Cancel export":editable?"Save originals…":"Save copy…",
                    pending?"stop":"arrow",pending?RedDim:Mint,pending?Red:MintInk);
                save.IsEnabled=!cancelling;
                Ui.Show(stopPreview,playing>=0);
                foreach(var pair in buttons){
                    int id=pair.Item1;var button=pair.Item2;
                    bool active=id==playing;
                    button.IsEnabled=active||connected&&!pending;
                    Look(button,"",active?"stop":"phones",active?Lilac:LilacDim,active?Bg:Lilac);
                    var label=Loc.ActionLabel(active?"Stop preview of {0}":"Preview {0} in headphones",plan.Label(id,keep));
                    Loc.RawAction(button,label,label);
                }
            }
            void Hear(int id){
                bool same=playing==id;
                StopOwned();
                if(!same&&!closed&&!editable&&!app.ExportPending&&Live.Attached){
                    token=app.PreviewShare(plan,id);
                    if(token!=0)playing=id;
                }
                Refresh(true);
            }
            void RowAt(int id){
                var p=plan.Pads[id];
                string text=plan.Label(id,editable||keep);
                var title=Loc.Raw(text,14,Ink,true);title.ToolTip=text;
                long start=(long)Math.Round(p.Start*Media.Hz),end=(long)Math.Round((p.End>0?p.End:p.Duration)*Media.Hz);
                var span=end-start<48||start>0&&start<48?start+" – "+end+" frames":PackClock(start)+" – "+PackClock(end);
                var cut=T("Source cut · "+span,12,Muted);
                Loc.Tip(cut,"Source cut · "+start+" – "+end+" frames");
                var length=T(PackClock(plan.FramesAt(id)),12,Muted,true);
                Loc.Tip(length,plan.FramesAt(id)+" frames");
                var content=Col(Split(title,Space(length,6)));
                if(!editable&&!keep){
                    var source=Loc.Raw(Loc.ActionLabel("From {0}",p.Name),12,Muted);
                    source.ToolTip=source.Text;
                    Add(content,source,2);
                }
                Add(content,cut,2);
                var line=Columns(editable?0:48,-1);
                if(!editable){
                    var play=Btn("",()=>Hear(id),"phones",LilacDim,Lilac);
                    play.Width=40;play.HorizontalAlignment=HorizontalAlignment.Left;
                    buttons.Add(Tuple.Create(id,play));Put(line,play);
                }
                Put(line,content,1);
                Add(list,new Border{Height=1,Background=B(Line)},0);
                Add(list,Space(line,0,0,0,7),7);
            }
            void Navigate(int delta){
                StopOwned();page+=delta;
                Draw();panelScroll.ScrollToTop();
                panelTitle.Focus();
            }
            Grid Pages(){
                int start=page*perPage;
                var prev=Btn("‹",()=>Navigate(-1),null,Tile,Ink,"Previous page");
                var next=Btn("›",()=>Navigate(1),null,Tile,Ink,"Next page");
                Ui.Name(prev,"Previous page");Ui.Name(next,"Next page");
                prev.Height=next.Height=30;
                prev.IsEnabled=page>0;next.IsEnabled=start+perPage<count;
                return Split(T((start+1)+" – "+Math.Min(count,start+perPage)+" / "+count,12,Muted,true),Row(prev,Space(next,5)));
            }
            void Draw(){
                Look(share,"Share copy",editable?null:"check",editable?Tile:Ink,editable?Muted:Bg);
                Look(original,"Editable pack",editable?"check":null,editable?Ink:Tile,editable?Bg:Muted);
                AutomationProperties.SetItemStatus(share,Loc.Text(editable?"Off":"On"));
                AutomationProperties.SetItemStatus(original,Loc.Text(editable?"On":"Off"));
                Ui.Show(names,!editable);
                note.Text=editable?"The recipient can change the cuts and playback settings.":RenderNotice;
                board.Text=editable?plan.Board:PackPlan.SharedBoard;board.ToolTip=board.Text;
                list.Children.Clear();buttons.Clear();
                if(count>perPage)Add(list,Pages(),0);
                int start=page*perPage;
                for(int id=start;id<Math.Min(start+perPage,count);id++)RowAt(id);
                if(count>perPage)Add(list,Pages(),0);
                Refresh(true);
            }
            void Mode(bool full){
                if(full==editable||app.ExportPending)return;
                StopOwned();editable=full;Draw();
                if(editable)Ui.Announce(warning);
            }
            share.Click+=(s,e)=>Mode(false);
            original.Click+=(s,e)=>Mode(true);
            stopPreview.Click+=(s,e)=>{StopOwned();Refresh(true);};
            save.Click+=(s,e)=>{
                if(pendingBefore!=app.ExportPending){Refresh(true);return;}
                if(app.ExportPending){
                    cancelling=app.CancelExport();Refresh(true);return;
                }
                StopOwned();Refresh(true);
                string path=choose==null?PackDestination(editable):choose(editable);
                if(closed||String.IsNullOrEmpty(path))return;
                app.ExportReviewed(path,plan,editable,keep);
                Refresh(true);
            };
            packReviewOpen=true;
            Ui.Show(cancelPack,false);
            panelTick=()=>Refresh();
            panelCleanup=()=>{closed=true;StopOwned();packReviewOpen=false;UpdatePackActivity();};
            repaint=Draw;Draw();
        }
    }
}
