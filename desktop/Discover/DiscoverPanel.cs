using System;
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
        void OpenDiscover(Pad source)
        {
            var pad=source.Clone();
            var panel=PanelView("Discover");
            bool closed=false;
            CancellationTokenSource active=null;
            string language=null;
            Add(panel,Loc.Raw(pad.Name,18,Ink,true),0);
            Add(panel,Note("Search by sound or turn a recorded phrase into searchable text. Analysis stays on this PC and runs only when you choose it.",Lilac),5);
            var original=Btn("Preview source",()=>app.PreviewEdit(pad),"phones",LilacDim,Lilac);
            Add(panel,Pair(original,Btn("Stop preview",app.StopPreview,"stop")));
            var draft=Entry(pad.Transcript??"","Transcript draft");
            bool draftChanged(){return draft.Text.Trim()!=(pad.Transcript??"");}
            var assist=Btn("Slice, isolate & tag",()=>{
                if(draftChanged()&&!Confirm("Discard the unsaved transcript and open assisted editing?"))return;
                OpenAssist(pad);
            },"wave",MintDim,Mint);
            Add(panel,assist);
            Section(panel,"Similar sounds");
            Add(panel,Note("Compare the trimmed source with all boards by tone, timing and loudness changes. Playback effects and names are ignored.",Muted,12),2);
            var find=Btn("Find similar sounds",null,"wave");
            var hitsPanel=Col();
            var found=Note("No analysis yet.",Muted,12);
            Add(panel,find);Add(panel,found,6);Add(panel,hitsPanel,0);
            Section(panel,"Offline transcript");
            var languages=Col();
            Add(languages,Note("Checking installed Windows dictation languages…",Muted,12),0);
            Add(panel,languages,2);
            var transcribe=Btn("Transcribe",null,"mic");
            Add(panel,transcribe);
            var progress=Note("Use up to 90 seconds of clear speech. Review the draft before saving.",Muted,12);
            Add(panel,progress,5);
            draft.MaxLength=65536;draft.Height=100;draft.AcceptsReturn=true;draft.TextWrapping=TextWrapping.Wrap;
            draft.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            Add(panel,Labeled("Transcript draft",Field(draft)));
            Add(panel,Note("Saved text appears in search and goes with this pad in exported packs. Save replaces its current transcript.",Muted,12),6);
            var cancel=Btn("Cancel",()=>active?.Cancel());
            var save=Btn("Save transcript",null,"check",Mint,MintInk);
            Footer(Pair(cancel,save));
            Action refresh=()=>{
                cancel.IsEnabled=active!=null;
                save.IsEnabled=active==null&&draftChanged();
                assist.IsEnabled=active==null&&!pad.Missing;
                original.IsEnabled=!pad.Missing&&Live.Attached;
                draft.IsReadOnly=active!=null;
                languages.IsEnabled=active==null;
                find.IsEnabled=active==null&&!pad.Missing;
                transcribe.IsEnabled=active==null&&language!=null&&!pad.Missing;
            };
            draft.TextChanged+=(s,e)=>refresh();
            async void Languages(){
                try{
                    var recognizers=await Task.Run(()=>OfflineSpeech.Installed());
                    if(closed)return;
                    languages.Children.Clear();
                    if(recognizers.Length==0){
                        Add(languages,Note("No desktop speech recognizer is installed. You can enter a transcript manually.",Gold,12),0);
                    }else{
                        var options=recognizers.Select((r,i)=>(i+1)+" · "+r.Culture.Name+" · "+r.Description).ToList();
                        language=recognizers[0].Id;
                        Add(languages,Labeled("Windows desktop recognizer",Pick("Recognizer",options,options[0],x=>{
                            language=recognizers[options.IndexOf(x)].Id;
                        })),0);
                    }
                }catch(Exception ex){
                    if(closed)return;
                    languages.Children.Clear();Add(languages,Note("Dictation unavailable. "+ex.GetBaseException().Message,Gold,12),0);
                }
                refresh();
            }
            Func<TextBlock,Func<CancellationToken,Task>,Task> run=async(status,job)=>{
                if(active!=null||closed)return;
                active=new CancellationTokenSource();refresh();
                status.Foreground=B(Lilac);
                try{await job(active.Token);}
                catch(OperationCanceledException){if(!closed){status.Text="Cancelled.";status.Foreground=B(Muted);}}
                catch(Exception ex){if(!closed){status.Text=ex.GetBaseException().Message;status.Foreground=B(Red);}}
                finally{active.Dispose();active=null;if(!closed)refresh();}
            };
            find.Click+=async(s,e)=>await run(found,async token=>{
                hitsPanel.Children.Clear();found.Text="Comparing audio…";
                var count=new Progress<int>(n=>{if(active!=null&&token==active.Token&&!closed)found.Text="Compared "+n+" sounds…";});
                var matches=await app.FindSimilar(pad,count,token);
                if(closed)return;
                found.Text=matches.Matches.Length==0?"No other audible sounds to compare.":
                    "Closest "+matches.Matches.Length+" of "+(matches.Scanned-matches.Skipped)+" sounds · "+matches.Skipped+" skipped";
                found.Foreground=B(Mint);
                foreach(var match in matches.Matches){
                    var hit=match.Pad;
                    var preview=Btn("",()=>{
                        var current=app.Pads.FirstOrDefault(x=>x.Id==hit.Id&&x.Hash==hit.Hash);
                        if(current==null){Message("This pad changed. Run the search again.");return;}
                        app.Play(current,true);
                    },"phones",LilacDim,Lilac,"Preview "+hit.Name+" on "+Monitor);
                    var edit=Btn("",()=>{
                        var current=app.Pads.FirstOrDefault(x=>x.Id==hit.Id&&x.Hash==hit.Hash);
                        if(current==null){Message("This pad changed. Run the search again.");return;}
                        if(save.IsEnabled&&!Confirm("Discard the unsaved transcript and edit "+current.Name+"?"))return;
                        OpenPad(current);
                    },"more",Tile,Muted,"Edit "+hit.Name);
                    var row=Columns(-1,5,39,5,39);
                    var name=Loc.Raw(hit.Name,13,Ink,true);name.ToolTip=hit.Name;
                    Put(row,Col(name,Note(Pct(match.Similarity)+" match · "+hit.Board+" · "+Time(Media.Seconds(hit)),Muted,12)));
                    Put(row,preview,2);Put(row,edit,4);Add(hitsPanel,row,10);
                }
            });
            transcribe.Click+=async(s,e)=>{
                if(!String.IsNullOrWhiteSpace(draft.Text)&&!Confirm("Replace the draft with recognized text? Saved text remains unchanged until you choose Save transcript."))return;
                await run(progress,async token=>{
                    progress.Text="Recognizing the recording locally…";
                    var result=await app.Transcribe(pad,language,token);
                    if(closed)return;
                    draft.Text=result.Text;
                    progress.Text=result.Segments+" recognized segments · "+Pct(result.Confidence)+" mean confidence. Review before saving.";
                    progress.Foreground=B(Mint);
                });
            };
            save.Click+=(s,e)=>{
                if(!app.SaveTranscript(pad,draft.Text)){Message("The pad changed or could not be saved. Reopen Discover to check it.");return;}
                Message("Transcript updated. Search for any word to find this sound.");ClosePanel();
            };
            bool monitor=Live.Attached;
            panelTick=()=>{if(monitor!=Live.Attached){monitor=Live.Attached;refresh();}};
            panelCleanup=()=>{closed=true;active?.Cancel();app.StopPreview();};
            refresh();Languages();
        }
    }
}
