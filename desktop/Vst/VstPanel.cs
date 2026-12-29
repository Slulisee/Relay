using System;
using System.IO;
using System.Threading;
using System.Windows;
using Microsoft.Win32;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        void OpenVst(Pad source)
        {
            var pad=source.Clone();
            var panel=PanelView("VST3 effect");
            Add(panel,Loc.Raw(pad.Name,18,Ink,true),0);
            Add(panel,Note("Render a new stereo pad offline. Your live microphone and original sound stay unchanged.",Lilac),6);
            if(!File.Exists(VstWorker.Exe)||pad.Missing){
                Add(panel,Note(pad.Missing?"Relink this sound first.":"RelayVst.exe is missing. Install the offline effect worker next to Relay.",Gold));
                return;
            }
            VstEffect effect=null;
            CallerResult result=null;
            bool busy=false,closed=false,attached=Live.Attached;
            double wet=1,tail=0;
            var cancel=new CancellationTokenSource();
            var choose=Btn("Choose trusted VST3…",null,"plus");
            var state=Note("Choose an installed Windows x64 stereo effect. Relay uses a separate process with your Windows permissions. Only run effects you trust.",Muted,12);
            var active=Note("",Mint);
            var settings=Col();
            var controls=Col();
            var summary=Col();
            var render=Btn("Render",null,"wave",Mint,MintInk);
            var abort=Btn("Cancel",()=>cancel.Cancel());
            var original=Btn("Original",()=>app.PreviewEdit(pad),"phones");
            var audition=Btn("Effect",null,"phones",LilacDim,Lilac);
            var save=Btn("Save as new pad",null,"plus");
            Action update=()=>{
                choose.IsEnabled=!busy;render.IsEnabled=!busy&&effect!=null;
                settings.IsEnabled=controls.IsEnabled=!busy;
                original.IsEnabled=!busy&&Live.Attached;
                audition.IsEnabled=!busy&&Live.Attached&&result!=null;
                Ui.Show(abort,busy);Ui.Show(controls,effect!=null);
                save.IsEnabled=!busy&&result!=null;
            };
            Action invalidate=()=>{
                if(result!=null)app.StopPreview();
                result=null;summary.Children.Clear();
                state.Text="Render to update the comparison.";state.Foreground=B(Muted);update();
            };
            Action begin=()=>{
                app.StopPreview();
                cancel.Dispose();cancel=new CancellationTokenSource();
                busy=true;result=null;summary.Children.Clear();state.Foreground=B(Lilac);update();
            };
            Action finish=()=>{
                if(!closed){busy=false;update();}
            };
            Action<Exception> error=ex=>{
                if(closed)return;
                state.Text=ex is OperationCanceledException?"Cancelled. Your original pad is unchanged.":ex.GetBaseException().Message;
                state.Foreground=B(ex is OperationCanceledException?Muted:Red);
            };
            Add(panel,choose);
            Add(panel,state);
            Add(panel,abort);
            Add(settings,active,0);
            Add(settings,Tune("Effect mix",0,1,1,.01,Pct,x=>{wet=x;invalidate();}));
            Add(settings,Tune("Extra tail",0,10,0,.1,x=>x.ToString("0.#",Inv)+" s",x=>{tail=x;invalidate();}));
            Add(panel,settings);Add(panel,render);
            Add(panel,summary,4);
            Section(panel,"Compare on "+Monitor);
            Add(panel,Pair(original,audition));
            Add(panel,Btn("Stop preview",()=>app.StopPreview(),"stop"));
            Add(panel,controls);
            Add(panel,Note("If a .vst3 opens as a folder, choose the module inside Contents → x86_64-win. Rendered audio including the tail must fit 128 MiB, about 349 seconds.",Muted,12));
            Footer(Pair(Btn("Back to edit",()=>OpenPad(pad.Clone())),save));
            choose.Click+=async(s,e)=>{
                if(busy)return;
                var picker=new OpenFileDialog{Title=Loc.Text("Choose a trusted VST3 effect"),Filter="Windows VST3 effect|*.vst3",Multiselect=false};
                var standard=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),"VST3");
                if(Directory.Exists(standard))picker.InitialDirectory=standard;
                if(picker.ShowDialog(this)!=true||closed)return;
                if(!Confirm("Run this effect with your Windows permissions?\n\n"+picker.FileName))return;
                effect=null;active.Text="";controls.Children.Clear();begin();
                state.Text="Checking stereo support…";
                try{
                    var fx=await app.InspectVst(picker.FileName,cancel.Token);
                    if(closed)return;
                    effect=fx;
                    active.Text=fx.Name+"  ·  "+fx.Latency.ToString(Inv)+" samples compensated";
                    state.Text="Choose a mix and tail, then render. Playback starts only on request.";
                    state.Foreground=B(Muted);
                    if(fx.Controls.Count>0){
                        Section(controls,"Effect controls");
                        Add(controls,Note("Normalized values from the effect. Each render starts with fresh state.",Muted,12),2);
                        Action build=null;
                        build=()=>{
                            while(controls.Children.Count>3)controls.Children.RemoveAt(3);
                            Add(controls,Btn("Reset effect controls",()=>{
                                foreach(var c in fx.Controls)c.Value=c.Initial;
                                invalidate();build();
                            }));
                            foreach(var c in fx.Controls){
                                var knob=c;
                                double step=c.Steps>0?1d/c.Steps:.001;
                                Add(controls,Tune(knob.Name,0,1,knob.Value,step,x=>x.ToString("0.#%",Inv),
                                    x=>{knob.Value=x;invalidate();}));
                            }
                        };
                        build();
                    }
                }catch(Exception ex){error(ex);}
                finally{finish();}
            };
            render.Click+=async(s,e)=>{
                if(busy||effect==null)return;
                begin();state.Text="Rendering in the effect process…";
                try{
                    var clip=await app.RenderVst(pad,effect,wet,tail,cancel.Token);
                    if(closed)return;
                    result=clip;
                    state.Text="Ready · "+Time(clip.Variant.Duration)+" · "+clip.Variant.PeakDb.ToString("0.#",Inv)+" dBFS peak";
                    state.Foreground=B(Mint);
                    Add(summary,new Waveform(clip.Variant,false){Height=64},4);
                    if(clip.Variant.PeakDb>=-.01)Add(summary,Note("Output reached full scale. Reduce gain or effect mix if the result sounds distorted.",Gold,12));
                }catch(Exception ex){error(ex);}
                finally{finish();}
            };
            audition.Click+=async(s,e)=>{
                if(result==null||busy)return;
                try{await app.PreviewCaller(result);}catch(Exception ex){error(ex);}
            };
            save.Click+=async(s,e)=>{
                if(result==null||busy)return;
                busy=true;update();Ui.Show(abort,false);
                try{
                    var saved=await app.SaveCaller(result);
                    if(saved!=null&&!closed){Message("Saved "+saved.Name+" on "+saved.Board+".");ClosePanel();}
                }catch(Exception ex){error(ex);}
                finally{finish();}
            };
            panelTick=()=>{if(attached!=Live.Attached){attached=Live.Attached;update();}};
            panelCleanup=()=>{closed=true;cancel.Cancel();app.StopPreview();};
            update();
        }
    }
}
