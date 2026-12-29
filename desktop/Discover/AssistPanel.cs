using System;
using System.Collections.Generic;
using System.Globalization;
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
        void OpenAssist(Pad source)
        {
            var pad=source.Clone();
            var panel=PanelView("Slice, isolate & tag");
            var tools=Col();
            var status=Note("Analyzing the edited recording…",Lilac,12);
            Add(panel,Loc.Raw(pad.Name,18,Ink,true),0);
            Add(panel,tools,4);
            var cancel=Btn("Cancel",null);
            var stop=Btn("Stop preview",app.StopPreview,"stop");
            Footer(Col(status,Space(Pair(cancel,stop),0,8)));
            ClipAnalysis audio=null;
            int mode=0,width=100,detector=0,gap=200;
            double threshold=-45,rise=8;
            bool closed=false,level=false;
            CancellationTokenSource active=null;
            cancel.Click+=(s,e)=>active?.Cancel();
            panelCleanup=()=>{closed=true;active?.Cancel();app.StopPreview();};
            Action<string,string> report=(message,color)=>{if(!closed){status.Text=message;status.Foreground=B(color);}};
            Func<string,Func<CancellationToken,Task>,Task> run=async(title,job)=>{
                if(active!=null||closed)return;
                active=new CancellationTokenSource();
                tools.IsEnabled=false;cancel.IsEnabled=true;report(title,Lilac);
                try{await job(active.Token);}
                catch(OperationCanceledException){report("Cancelled.",Muted);}
                catch(Exception ex){report(ex.GetBaseException().Message,Red);}
                finally{active.Dispose();active=null;if(!closed){tools.IsEnabled=true;cancel.IsEnabled=false;}}
            };
            Func<ClipRegion,Task> preview=async cut=>await run("Preparing private preview…",async ct=>{
                if(!Live.Attached)throw new InvalidOperationException("Connect a headphone monitor to preview.");
                var result=await Task.Run(()=>audio.Render(cut,mode,width,level,ct),ct);
                ct.ThrowIfCancellationRequested();
                if(result.Variant.PeakDb< -80){report("This output is nearly silent. Check the channel setting.",Gold);return;}
                await app.PreviewCaller(result);
                report("Private preview · "+Db(result.Variant.PeakDb)+"FS peak",Mint);
            });
            Func<ClipRegion[],Task> save=async regions=>await run("Saving new pads…",async ct=>{
                var pads=await app.SaveEdits(audio,regions,mode,width,level,ct);
                if(!closed)report("Saved "+pads.Count+" on "+pads[0].Board+". Undo removes this batch.",Mint);
            });
            async void Build(){
                await run("Analyzing the edited recording…",async ct=>audio=await app.AnalyseEdits(pad,ct));
                if(closed||audio==null)return;
                report("Changes are applied only when you save.",Muted);
                Add(tools,new Waveform(audio.View,false){Height=64},0);
                Add(tools,Note("Left "+Db(audio.LeftDb)+"FS   ·   Right "+Db(audio.RightDb)+"FS",Muted,12),2);
                bool oneSided=Math.Min(audio.LeftDb,audio.RightDb)< -90;
                Add(tools,Note("Correlation "+(oneSided?"unavailable":audio.Correlation.ToString("0.00",Inv))+"   ·   Mono change "+Db(audio.MonoDb),audio.MonoDb< -6?Gold:Mint,12),2);
                if(audio.MonoDb< -6)Add(tools,Note("The channels cancel in mono. Compare a single channel or invert the right side before saving.",Gold,12),4);
                Section(tools,"Channel mix");
                var widthSlider=Tune("Stereo width",0,200,width,5,x=>x.ToString("0",Inv)+"%",x=>width=(int)x);
                Add(tools,Pick("Channel mix",ClipAnalysis.Renders.ToList(),ClipAnalysis.Renders[mode],name=>{
                    mode=Array.IndexOf(ClipAnalysis.Renders,name);Ui.Show(widthSlider,mode==0);
                }));
                Add(tools,widthSlider);
                Add(tools,Note("Center keeps shared audio. Sides keeps the difference. These mixes cannot separate every voice or instrument.",Muted,12),4);
                Add(tools,Switch("Level each result",false,x=>level=x));
                Add(tools,Note("Leveling aims at −23 LUFS with up to 6 dB of boost. The mix applies to both the full selection and each cut.",Muted,12),5);
                var play=Btn("Preview",null,"phones",LilacDim,Lilac);
                play.Click+=async(s,e)=>await preview(audio.Whole(mode,width));
                var create=Btn("Save new pad",null);
                create.Click+=async(s,e)=>await save(new[]{audio.Whole(mode,width)});
                Add(tools,Pair(play,create));
                Section(tools,"Suggested tags");
                var proposed=String.Join(" ",(pad.Tags+" "+String.Join(" ",audio.Suggestions))
                    .Split(new[]{' ','\t','\n','\r'},StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase));
                var tags=Entry(proposed,"Reviewed tags");tags.MaxLength=1024;
                Add(tools,Field(tags));
                Add(tools,Note("Review or edit these signal descriptions. Only Save tags updates the original pad.",Muted,12),4);
                Add(tools,Btn("Save tags",()=>{
                    if(!app.AcceptSuggestedTags(pad,tags.Text)){report("The source changed or the tags are too long. Reopen this panel.",Red);return;}
                    pad.Tags=tags.Text.Trim();report("Tags saved on the original pad.",Mint);
                }));
                Section(tools,"Split into pads");
                var rows=Col();var info=Note("Choose a detector and suggest cuts.",Muted,12);
                var selected=new List<ClipRegion>();
                var validators=new List<Func<bool>>();
                var split=Btn("Save selected",null,"plus",Mint,MintInk);
                split.IsEnabled=false;
                Action invalidate=()=>{
                    info.Text="Choose Suggest cuts to update the list.";
                    selected.Clear();validators.Clear();rows.Children.Clear();split.IsEnabled=false;
                };
                var transient=Tune("Minimum rise",3,24,rise,1,Db,x=>{rise=x;invalidate();});
                Ui.Show(transient,false);
                Add(tools,Pick("Detector",ClipAnalysis.Detectors.ToList(),ClipAnalysis.Detectors[0],name=>{
                    detector=Array.IndexOf(ClipAnalysis.Detectors,name);Ui.Show(transient,detector==1);invalidate();
                }));
                Add(tools,Tune("Signal floor",-72,-12,threshold,1,Db,x=>{threshold=x;invalidate();}));
                Add(tools,Tune("Minimum gap",40,1000,gap,10,Ms,x=>{gap=(int)x;invalidate();}));
                Add(tools,transient);
                var suggest=Btn("Suggest cuts",null);
                Add(tools,Pair(suggest,split));Add(tools,info,5);Add(tools,rows,0);
                Action update=()=>split.IsEnabled=selected.Any(x=>x.Selected);
                suggest.Click+=async(s,e)=>await run("Finding cuts…",async ct=>{
                    invalidate();
                    var all=await Task.Run(()=>audio.Regions(detector,threshold,gap,rise),ct);
                    ct.ThrowIfCancellationRequested();
                    selected.AddRange(all.Take(ClipAnalysis.Limit));update();
                    info.Text=all.Count==0?"No audible cuts. Check the floor.":all.Count>ClipAnalysis.Limit?
                        "Showing the first 64 of "+all.Count+" cuts. Trim or raise the gap for fewer cuts.":
                        all.Count+" suggestions · adjust start and end in seconds, then choose which cuts to keep.";
                    foreach(var region in selected){
                        var pick=Switch(region.Name,true,x=>{region.Selected=x;update();});
                        var start=Entry((region.Start/48000d).ToString("0.######",Inv),region.Name+" start in seconds");
                        var end=Entry((region.End/48000d).ToString("0.######",Inv),region.Name+" end in seconds");
                        Func<bool> valid=()=>{
                            double a,b;
                            if(!double.TryParse(start.Text.Replace(',','.'),NumberStyles.AllowDecimalPoint,Inv,out a)||
                               !double.TryParse(end.Text.Replace(',','.'),NumberStyles.AllowDecimalPoint,Inv,out b)||
                               !(a>=0&&b>a&&b*48000<audio.Frames+.5&&Math.Round(a*48000)<Math.Round(b*48000))){
                                report("Check the range for "+region.Name+".",Gold);return false;
                            }
                            region.Start=(int)Math.Round(a*48000);region.End=(int)Math.Round(b*48000);
                            return true;
                        };
                        validators.Add(()=>!region.Selected||valid());
                        var hear=Btn("",null,"phones",LilacDim,Lilac,"Preview "+region.Name);
                        hear.Click+=async(o,args)=>{if(valid())await preview(region);};
                        var row=Columns(-1,5,40);Put(row,pick);Put(row,hear,2);
                        Add(rows,row,12);Add(rows,Pair(Labeled("Start · sec",Field(start)),Labeled("End · sec",Field(end))),3);
                    }
                    report("Review each cut before saving.",Muted);
                });
                split.Click+=async(s,e)=>{
                    if(validators.Any(validate=>!validate()))return;
                    await save(selected.Where(r=>r.Selected).ToArray());
                };
                Add(tools,Btn("Back to Discover",()=>OpenDiscover(pad)),18);
            }
            Build();
        }
    }
}
