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
        void OpenCaller(Pad source)
        {
            Pad draft=source.Clone();
            var panel=PanelView("Listen as caller");
            Add(panel,Loc.Raw(draft.Name,18,Ink,true),0);
            Add(panel,Note("Compare the original with an offline voice-chat simulation. Playback goes to "+Monitor+" only. Nothing here enables "+Send+" or starts a scene.",Lilac),6);
            bool available=CallerRenderer.HasOpus;
            var modes=CallerRenderer.Modes.Take(available?7:3).ToList();
            int voice=0,mode=available?4:0;
            double threshold=-36;
            CallerResult result=null;
            bool busy=false,closed=false;
            var cancel=new CancellationTokenSource();
            var state=Note("Choose a test, then render. No audio plays automatically.");
            var summary=Col();
            var original=Btn("Original",()=>app.PreviewEdit(draft),"phones");
            var converted=Btn("Caller",null,"phones",LilacDim,Lilac);
            var save=Btn("Save as new pad",null,"plus");
            var render=Btn("Render",null,"wave",Mint,MintInk);
            var thresholdPanel=Col();
            Action buttons=()=>{
                render.IsEnabled=!busy&&!draft.Missing;
                original.IsEnabled=!draft.Missing&&Live.Attached;
                converted.IsEnabled=Live.Attached&&result!=null&&!busy;
                save.IsEnabled=result!=null&&!busy;
                Ui.Show(thresholdPanel,CallerRenderer.Gated(mode));
            };
            Action invalidate=()=>{
                if(result!=null)app.StopPreview();
                result=null;summary.Children.Clear();buttons();
                state.Text="Render to update the comparison.";state.Foreground=B(Muted);
            };
            var picks=Col();
            Add(picks,Labeled("Receiver simulation",Pick("Receiver simulation",modes,modes[mode],name=>{
                mode=modes.IndexOf(name);invalidate();
            })),0);
            if(!available)Add(picks,Note("Install FFmpeg with libopus on PATH to add real 16, 24 and 48 kb/s Opus tests.",Gold,12),6);
            var names=Controller.Voices.ToList();
            Add(picks,Labeled("Apply a voice to this recording",Pick("Offline voice",names,names[0],name=>{
                voice=names.IndexOf(name);invalidate();
            })));
            Add(picks,Note("Clean leaves voice effects off. Other voices use the current Voice studio controls. For a mic comparison, record a short phrase first.",Muted,12),5);
            Add(thresholdPanel,Tune("Gate threshold",-60,-12,threshold,1,Db,x=>{threshold=x;invalidate();}),0);
            Add(picks,thresholdPanel);
            Add(panel,picks);
            Add(panel,render);
            Add(panel,state);
            Add(panel,summary,4);
            Section(panel,"Compare on "+Monitor);
            Add(panel,Pair(original,converted));
            Add(panel,Btn("Stop preview",()=>app.StopPreview(),"stop"));
            Add(panel,Note("This models a mono receiver. Real chat apps can add suppression, echo control, packet loss and push-to-talk gates.",Muted,12));
            Footer(Pair(Btn("Back to edit",()=>OpenPad(draft.Clone())),save));
            render.Click+=async(s,e)=>{
                if(busy)return;
                busy=true;result=null;buttons();picks.IsEnabled=false;
                app.StopPreview();
                summary.Children.Clear();state.Text="Processing on this PC…";state.Foreground=B(Lilac);
                try{
                    var convertedClip=await app.RenderCaller(draft,mode,threshold,voice,cancel.Token);
                    if(closed)return;
                    result=convertedClip;
                    var r=result;
                    state.Text="Ready · "+Time(r.Variant.Duration)+" · "+r.Variant.PeakDb.ToString("0.#",Inv)+" dBFS peak";
                    state.Foreground=B(Mint);
                    Add(summary,new Waveform(r.Variant,false){Height=64},4);
                    Add(summary,Note("Mono level change "+Db(r.FoldLoss)+(r.UsedOpus?"   ·   "+(r.EncodedBytes/1024d).ToString("0.#",Inv)+(System.IO.File.Exists(CallerRenderer.Codec)?" KiB Opus":" KiB Ogg Opus"):""),Muted,12),5);
                    if(r.FoldLoss < -6)Add(summary,Note("The channels cancel when combined. A caller may hear a very quiet clip.",Gold,12),4);
                    if(CallerRenderer.Gated(mode))Add(summary,Note("Gate closed for "+Pct(r.GateClosed)+" of the recording.",r.GateClosed>.4?Gold:Muted,12),4);
                    if(r.Variant.PeakDb< -65)Add(summary,Note("Nearly silent. Try a lower gate threshold or check the source.",Gold,12),4);
                }catch(OperationCanceledException){}
                catch(Exception error){if(!closed){state.Text=error.GetBaseException().Message;state.Foreground=B(Red);}}
                finally{busy=false;picks.IsEnabled=true;buttons();}
            };
            converted.Click+=async(s,e)=>{
                if(result==null)return;
                try{await app.PreviewCaller(result);}
                catch(Exception ex){if(!closed)Message(ex.GetBaseException().Message);}
            };
            save.Click+=async(s,e)=>{
                if(result==null||busy)return;
                busy=true;buttons();picks.IsEnabled=false;
                try{
                    var pad=await app.SaveCaller(result);
                    if(pad!=null&&!closed){Message("Saved "+pad.Name+" on "+pad.Board+".");ClosePanel();}
                }catch(Exception ex){if(!closed)Message(ex.GetBaseException().Message);}
                finally{busy=false;if(!closed){picks.IsEnabled=true;buttons();}}
            };
            bool wasAttached=Live.Attached;
            panelTick=()=>{if(Live.Attached!=wasAttached){wasAttached=Live.Attached;buttons();}};
            panelCleanup=()=>{closed=true;cancel.Cancel();app.StopPreview();};
            buttons();
        }
    }
}
