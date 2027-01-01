using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        internal static string VoiceDelay(int rate,int frames,bool pitched=false)
        {
            double ms=VoiceCompare.Delay(rate,frames);
            string value=ms>0?ms.ToString("0.#",Inv)+" ms":"32–76 ms";
            string label=Loc.Text("Worker reserve")+" "+value;
            if(!pitched)return label;
            return label+" · "+Loc.Text(VoiceCompare.PitchMayExceedBudget(rate,frames,true)
                ?"Pitch may push delay over 80 ms":"Pitch adds delay");
        }
        void OpenVoiceLab(){ShowVoiceLab(LabControls.Current(S),null);}
        void ShowVoiceLab(LabControls lab,Pad initial)
        {
            var panel=PanelView("Voice lab");
            var body=Col();
            var footer=Note("No audio plays automatically.",Muted,12);
            var stop=Btn("Stop preview",app.StopPreview,"stop");
            var cancel=Btn("Cancel",null);
            var compare=Btn("Render",null,"wave",Mint,MintInk);
            var primary=new Grid();primary.Children.Add(compare);primary.Children.Add(cancel);
            Footer(Col(footer,Space(Pair(primary,stop),0,8)));
            Add(panel,body,0);
            bool closed=false,cuda=false,detailedPitch=false;
            var rack=new LabRack(S);
            var detailRow=Col();
            var renderMode=Note("",Muted,12);
            CancellationTokenSource running=null;
            CallerResult[] results=null;
            int[] order={0,1,2};
            bool hidden=false;
            var save=Btn("Save timbre pad",null,"plus");
            var blind=Btn("Blind test",null);
            var actions=Pair(blind,save);
            var output=Col();var buttons=new Button[3];
            var live=Btn("Apply live",null,"mic",MintDim,Mint);
            var header=Note("",Lilac,12);
            var worker=Note("",Muted,12);
            var speed=Note("",Muted,12);
            var names=Controller.Voices.Skip(21).Take(4).ToList();
            var options=app.Pads.Where(p=>!p.Missing&&Media.Seconds(p)>=.4&&Media.Seconds(p)<=60&&Media.Seconds(p)*p.Speed<=90)
                .OrderByDescending(p=>p.Id).ToArray();
            Pad source=options.FirstOrDefault(p=>initial!=null&&p.Id==initial.Id)??options.FirstOrDefault();
            Action<string,string> report=(message,color)=>{if(!closed){footer.Text=message;footer.Foreground=B(color);}};
            Action update=()=>{
                var idle=running==null;
                Ui.Show(compare,idle);Ui.Show(cancel,!idle);
                compare.IsEnabled=source!=null&&idle&&!rack.Invalid;
                cancel.IsEnabled=!idle;
                save.IsEnabled=blind.IsEnabled=results!=null&&idle;
                for(int i=0;i<3;i++)if(buttons[i]!=null)buttons[i].IsEnabled=results!=null&&Live.Attached&&idle;
                live.IsEnabled=idle&&Live.Attached&&Live.Armed&&!Live.Muted&&S.Channel!=0&&!rack.Invalid;
                bool pitched=Math.Abs(lab.Amount*lab.Pitch)>.015;
                Ui.Show(detailRow,pitched);
                bool offline=pitched&&detailedPitch;
                renderMode.Text=rack.Invalid?LabRack.Error:offline?
                    "Offline only. Detailed pitch preserves short endings and skips the rack.":
                    rack.Patch!="-"?"Timbre uses the live voice and rack. Clean and Pitch skip the rack.":
                    "Timbre uses the live voice settings. The rack is off.";
                renderMode.Foreground=B(rack.Invalid?Red:offline?Gold:Mint);
                header.Text="CPU live · "+VoiceDelay(Live.Rate,Live.Frames,pitched);
                header.Foreground=B(VoiceCompare.PitchMayExceedBudget(Live.Rate,Live.Frames,pitched)?Gold:Lilac);
                worker.Text=(Live.Neural==1?"Worker ready":Live.Neural==2?"Worker paused, reselect to retry":"Worker offline")+
                    " · "+(S.VoiceLock?"Silence on missed audio":"Radio on missed audio");
                worker.Foreground=B(Live.Neural==2?Gold:Muted);
            };
            Action invalidate=()=>{
                if(results!=null)app.StopPreview();
                results=null;hidden=false;order=new[]{0,1,2};output.Children.Clear();
                report("Render to compare the new settings.",Muted);update();
            };
            Func<bool> refreshRack=()=>{
                if(rack.Matches(S))return false;
                rack=new LabRack(S);
                invalidate();
                report("The rack changed. Render again to hear it.",Gold);
                return true;
            };
            Func<string,bool,Func<CancellationToken,Task>,Task> run=async(title,cancellable,job)=>{
                if(closed||running!=null)return;
                running=new CancellationTokenSource();body.IsEnabled=false;report(title,Lilac);update();
                cancel.IsEnabled=cancellable;
                try{await job(running.Token);}
                catch(OperationCanceledException){report("Cancelled.",Muted);}
                catch(Exception e){report(e.GetBaseException().Message,Red);}
                finally{running.Dispose();running=null;if(!closed){body.IsEnabled=true;update();}}
            };
            cancel.Click+=(s,e)=>running?.Cancel();
            panelCleanup=()=>{closed=true;running?.Cancel();app.StopPreview();};
            int oldRate=-1,oldFrames=-1,oldState=-1;
            panelTick=()=>{
                refreshRack();
                int state=(Live.Attached?1:0)+(Live.Armed?2:0)+(Live.Muted?4:0)+Live.Neural*8+(S.Channel>0?32:0)+(S.VoiceLock?64:0);
                if(state!=oldState||Live.Rate!=oldRate||Live.Frames!=oldFrames){
                    oldState=state;oldRate=Live.Rate;oldFrames=Live.Frames;update();
                }
            };
            Add(body,T("Compare one recording",17,Ink,true),0);
            Add(body,Note("Audition Clean, pitch alone and the converted voice at matched loudness. This panel only changes the live mic when you choose Apply live.",Muted,12),4);
            var list=Col();
            Action<string> populate=query=>{
                var found=options.Where(p=>String.IsNullOrWhiteSpace(query)||p.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||
                    p.Board.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).Take(100).ToList();
                if(source!=null&&String.IsNullOrWhiteSpace(query)&&!found.Contains(source))found.Insert(0,source);
                if(!found.Contains(source)){source=found.FirstOrDefault();invalidate();}
                list.Children.Clear();
                if(source==null){Add(list,Note("Choose a recording between 0.4 and 60 seconds.",Gold,12),0);return;}
                var labels=found.Select(p=>"#"+p.Id+"   "+p.Name+"   ·   "+Time(Media.Seconds(p))).ToList();
                Add(list,Pick("Recording",labels,labels[found.IndexOf(source)],x=>{source=found[labels.IndexOf(x)];invalidate();}),0);
            };
            if(options.Length>8){
                var search=Entry("","Find a recording");
                search.TextChanged+=(s,e)=>populate(search.Text.Trim());Add(body,Labeled("Find a recording",Field(search)));
            }
            Add(body,list);populate("");
            Add(body,Labeled("Local voice",Pick("Local voice",names,names[lab.Id-21],x=>{lab.Id=21+names.IndexOf(x);invalidate();})));
            Add(body,header,5);
            Add(body,Pair(Tune("Amount",0,1,lab.Amount,.01,Pct,x=>{lab.Amount=x;invalidate();}),
                Tune("Pitch",-12,12,lab.Pitch,.5,Semitones,x=>{lab.Pitch=x;invalidate();})));
            Add(body,Pair(Tune("Tone",0,1,lab.Tone,.01,Pct,x=>{lab.Tone=x;invalidate();}),
                Tune("Room",0,1,lab.Room,.01,Pct,x=>{lab.Room=x;invalidate();})));
            var formant=Tune("Formant shift",-6,6,lab.Formant,.25,Semitones,x=>{lab.Formant=x;invalidate();});
            Add(body,Switch("Pitch-guided studio",lab.Studio,x=>{lab.Studio=x;Ui.Show(formant,x);invalidate();}));
            Add(body,formant);Ui.Show(formant,lab.Studio);
            Add(body,Note("Studio estimates pitch to protect consonants and adjust vowel resonances. Zero aims to keep the original resonances after a pitch change.",Muted,12),4);
            Add(detailRow,Switch("Detailed pitch",detailedPitch,on=>{
                detailedPitch=on;invalidate();
            }),0);
            Add(body,detailRow,6);
            Add(body,renderMode,4);
            Add(body,output);
            Action redraw=null;
            redraw=()=>{
                output.Children.Clear();
                if(results==null)return;
                var labels=new[]{"Clean","Pitch","Timbre"};
                for(int i=0;i<3;i++){
                    int slot=i;var item=results[order[i]];
                    var play=Btn(hidden?((char)('A'+i)).ToString():labels[order[i]],null,"phones",LilacDim,Lilac);
                    buttons[i]=play;
                    play.Click+=async(s,e)=>{
                        if(refreshRack()||results==null)return;
                        try{
                            await app.PreviewCaller(results[order[slot]]);
                            report("Private preview · "+Monitor,Mint);
                        }catch(Exception ex){report(ex.GetBaseException().Message,Red);}
                    };
                    var row=Columns(126,9,-1);
                    Put(row,play);
                    if(hidden)Put(row,Note("Private preview",Muted,12),2);
                    else Put(row,Col(new Waveform(item.Variant,false){Height=22},Note(item.Variant.Loudness.ToString("0.0",Inv)+" LUFS",Muted,11)),2);
                    Add(output,row,6);
                }
                Look(blind,hidden?"Reveal voices":"Blind test",null,Tile,Ink);
                Add(output,actions);update();
            };
            compare.Click+=async(s,e)=>await run("Rendering on this PC…",true,async ct=>{
                refreshRack();
                var captured=rack;
                app.StopPreview();results=null;redraw();hidden=false;order=new[]{0,1,2};
                var rendered=await app.CompareVoices(source,lab,cuda,ct,detailedPitch);
                ct.ThrowIfCancellationRequested();
                if(refreshRack()||captured!=rack)return;
                results=rendered;
                bool same=Math.Abs(lab.Pitch*lab.Amount)<=.015;
                report(same?"Pitch matches Clean. Change Pitch to compare three variants.":"Ready · "+(cuda?"CUDA":"CPU"),Mint);
                redraw();
                _=Dispatcher.BeginInvoke(new Action(()=>{if(!closed&&results!=null){output.UpdateLayout();output.BringIntoView();}}));
            });
            blind.Click+=(s,e)=>{
                hidden=!hidden;
                if(hidden){
                    var random=new Random();
                    for(int i=2;i>=1;i--){int j=random.Next(i+1);int tmp=order[i];order[i]=order[j];order[j]=tmp;}
                }
                redraw();
            };
            save.Click+=async(s,e)=>await run("Saving new pad…",false,async ct=>{
                if(refreshRack()||results==null)return;
                var stored=await app.SaveCaller(results[2]);
                if(stored!=null)report("Saved "+stored.Name+" on "+stored.Board+".",Mint);
            });
            Section(body,"Model settings");
            Add(body,Switch("Voice lock",lab.Lock,x=>lab.Lock=x));
            Add(body,Note("When locked, missed speech becomes silence. Otherwise a delayed radio voice takes over. Three misses in two seconds pause conversion. A disconnected host can restore the dry mic.",Muted,12),4);
            var remember=Btn("Save setup",null);
            var restore=Btn("Load setup",null);
            Func<Task<string>> key=async()=>lab.Id!=24?"":await RunTrainer("--profile-id "+QuotePath(ActiveProfile));
            remember.Click+=async(s,e)=>await run("Checking profile…",false,async ct=>{
                string sha=await key();ct.ThrowIfCancellationRequested();
                app.RememberLab(lab,sha);report("Saved for this model.",Mint);
            });
            restore.Click+=async(s,e)=>await run("Checking profile…",false,async ct=>{
                string sha=await key();ct.ThrowIfCancellationRequested();
                var stored=app.RecallLab(lab.Id,sha);
                if(stored==null)report("No saved setup for this model.",Gold);
                else ShowVoiceLab(stored,source);
            });
            Add(body,Pair(remember,restore));
            Add(body,worker,5);Add(body,live);
            live.Click+=async(s,e)=>await run("Checking profile…",false,async ct=>{
                await key();ct.ThrowIfCancellationRequested();
                if(refreshRack()||rack.Invalid)return;
                string message="Change the active microphone voice and loss policy now?";
                if(detailedPitch&&Math.Abs(lab.Amount*lab.Pitch)>.015)
                    message="Live uses fast pitch and your current rack settings.\n\n"+message;
                var captured=rack;
                if(!Confirm(message)||refreshRack()||captured!=rack)return;
                if(app.ApplyLab(lab))report("Live voice requested · "+VoiceName(lab.Id),Mint);
                else report("Confirm the mic channel and enable live output first.",Gold);
            });
            Section(body,"Offline acceleration");
            Add(body,Note("CPU is always used live. CUDA only runs the neural layers of offline conversions. Compare full processing time before enabling it.",Muted,12),3);
            var cpu=Btn("Test CPU",null);var gpu=Btn("Test CUDA",null);
            Add(body,Pair(cpu,gpu));Add(body,speed,5);
            var timings=new Dictionary<string,string>();
            Func<string,Task> benchmark=async device=>await run("Testing synthetic speech…",false,async ct=>{
                await app.Offline.Ready(ct);
                string json=await RunTrainer("--benchmark "+device+" "+lab.Id);
                ct.ThrowIfCancellationRequested();
                var r=Wire.Read<LabTiming>(json);
                timings[device]=r.device+" · "+Controller.Voices[lab.Id]+"\n"+
                    "p50 "+r.p50Us.ToString("0.#",Inv)+" μs · p99 "+r.p99Us.ToString("0.#",Inv)+" μs · "+
                    Loc.Text("Warm-up")+" "+r.warmMs.ToString("0.#",Inv)+" ms";
                speed.Text=String.Join("\n",timings.Values);
                report("Studio processing per 256 samples at 48 kHz. Device and mixer delay excluded.",Mint);
            });
            cpu.Click+=async(s,e)=>await benchmark("cpu");
            gpu.Click+=async(s,e)=>await benchmark("cuda");
            Add(body,Switch("Use CUDA offline",false,x=>{cuda=x;invalidate();}));
            Section(body,"My timbre packages");
            Add(body,Note("A .relayvoice file carries one personal model and its controls. No recordings or executable code are included.",Muted,12),2);
            var load=Btn("Import package",null);var pack=Btn("Export package",null);
            Add(body,Pair(load,pack));
            Add(body,Btn("My timbres",OpenTraining,"wave"));
            Add(body,Btn("Voice studio",OpenStudio));
            const string filter="Relay voice package|*.relayvoice";
            pack.Click+=(s,e)=>{
                if(lab.Id!=24||!File.Exists(ActiveProfile)){report("Select My timbre and train or import a profile first.",Gold);return;}
                Action<string> export=async origin=>{
                    var dialog=new SaveFileDialog{Title=Loc.Text("Export package"),Filter=filter,FileName="My timbre",DefaultExt=".relayvoice",AddExtension=true,OverwritePrompt=true};
                    if(dialog.ShowDialog(this)!=true)return;
                    await run("Preparing package…",false,async ct=>{
                        await app.Offline.Ready(ct);
                        string result=await RunTrainer("--pack "+QuotePath(ActiveProfile)+" "+QuotePath(dialog.FileName)+" "+origin+" "+lab.PackageParameters());
                        Wire.Read<VoicePackage>(result).Controls();
                        report("Saved a personal voice package.",Mint);
                    });
                };
                Pop(pack,new List<Tuple<string,Action>>{Item("I own both recordings",()=>export("own")),Item("I have permission for the reference",()=>export("licensed"))});
            };
            load.Click+=async(s,e)=>{
                if(Live.Armed){report(TimbreDisarm,Gold);return;}
                var dialog=new OpenFileDialog{Title=Loc.Text("Import package"),Filter=filter};
                if(dialog.ShowDialog(this)!=true)return;
                await run("Verifying package…",false,async ct=>{
                    string path=QuotePath(dialog.FileName);
                    string json=await RunTrainer("--inspect-pack "+path);
                    ct.ThrowIfCancellationRequested();
                    var manifest=Wire.Read<VoicePackage>(json);
                    var settings=manifest.Controls();
                    string review=Loc.Text("Personal use only. The exporter declared the source permissions.")+"\n"+
                        Loc.Text(manifest.origin=="own recordings"?"Own recordings":"Licensed reference")+"\n"+
                        "SHA-256 · "+manifest.profileSha.Substring(0,16)+"…\n"+
                        Loc.Text("Replace My timbre? Export your current profile first to keep it.");
                    string approved=(await app.ListTimbresAsync()).ActiveId;
                    ct.ThrowIfCancellationRequested();
                    if(!Confirm(review))return;
                    await InstallTimbrePackage(dialog.FileName,manifest.digest,ct,approved);
                    ct.ThrowIfCancellationRequested();
                    ShowVoiceLab(settings,source);
                    Message("Package activated. Reselect My timbre to use it live.");
                });
            };
            update();
        }
    }
}
