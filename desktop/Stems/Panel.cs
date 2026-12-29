using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        void OpenStems(Pad source)
        {
            var pane=new StemPane(this,source);
            _=pane.Load();
        }

        internal sealed class StemPane
        {
            readonly MainWindow host;
            readonly Controller app;
            readonly Pad source;
            readonly StackPanel area=Col(),configuration=Col(),review=Col();
            readonly TextBlock message=Note("",Muted,12),percent=T("",13,Muted,true);
            readonly DispatcherTimer progress=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
            readonly DispatcherTimer blend=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(280)};
            readonly Button pause,stop;
            readonly string[] methods={"Sustain and percussion","Learn room noise","Speech · DTLN","Vocals · Kim Vocal 2"};
            readonly string[] descriptions={
                "Split steady tones from short attacks using time and frequency patterns. No model needed.",
                "Select a short section of room noise alone. Relay learns its spectrum and separates matching noise from the foreground.",
                "Choose model_1.onnx with model_2.onnx beside it. DTLN estimates a mono speech track at 16 kHz.",
                "Choose Kim_Vocal_2.onnx to estimate stereo vocals. The remaining audio becomes the accompaniment."
            };
            readonly string[] paths=new string[4];
            StemSource input;
            StemRunner runner;
            Waveform reference,range;
            Button generate,selector;
            StackPanel controls;
            CancellationTokenSource active;
            bool closed;
            int mode,token,playing=-1,saveKind=1;
            double levelA,levelB=-12;
            long blendEpoch;
            internal bool Working=>active!=null;
            internal StemResult Result{get;private set;}
            internal StemPane(MainWindow window,Pad pad)
            {
                host=window;app=host.app;source=pad.Clone();
                var panel=host.PanelView("Stem separation");
                host.Add(panel,Loc.Raw(source.Name,17,Ink,true),0);
                host.Add(panel,area,4);
                pause=Btn("Pause",()=>{
                    if(runner==null)return;
                    runner.Manual=!runner.Manual;
                    Look(pause,runner.Manual?"Resume":"Pause",null,Tile,Ink);
                    Update();
                });
                stop=Btn("Stop",Cancel,"stop",RedDim,Red);
                host.Footer(Col(Split(message,Space(percent,7)),Space(Pair(pause,stop),0,8)));
                host.panelCleanup=Close;
                progress.Tick+=(s,e)=>Update();
                blend.Tick+=async(s,e)=>{
                    blend.Stop();
                    if(!closed&&!Working&&app.OwnStem(token)&&playing==3&&blendEpoch==app.StemEpoch)
                        await Listen(3,true);
                };
            }
            internal async Task Load()
            {
                await Run("Analyzing the edited recording…",async ct=>input=await app.LoadStems(source,ct));
                if(closed)return;
                if(input==null){host.Add(area,Btn("Edit sound",()=>host.OpenPad(source),"edit"));return;}
                host.Add(area,Split(T("Offline separation",15,Ink,true),T(StudioTime.Label(input.Frames),13,Muted)),4);
                selector=Btn("",null,null,Bg,Ink,"Method");
                selector.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                selector.Click+=(s,e)=>Pop(selector,methods.Select((label,id)=>Item(label,()=>Select(id))).ToList());
                host.Add(area,selector);
                host.Add(area,configuration,0);
                host.Add(area,review,0);
                Select(0);
            }
            void Report(string value,string color=Muted)
            {
                if(closed)return;
                message.Text=value;message.Foreground=B(color);
            }
            void Release()
            {
                blend.Stop();app.StopDraft(token);token=0;playing=-1;
            }
            internal void Cancel()
            {
                active?.Cancel();Release();Report("Stopped");
            }
            internal void Close()
            {
                closed=true;Cancel();progress.Stop();Result=null;
            }
            void Update()
            {
                if(runner==null||closed)return;
                runner.Game=app.Settings.PauseDuringGames&&app.ProfileActive;
                percent.Text=runner.Progress+"%";
                Report(runner.Game?"Paused for an app profile.":runner.Manual?"Paused at the next block.":"Separating offline…",Lilac);
            }
            async Task Run(string label,Func<CancellationToken,Task> job)
            {
                if(closed||Working)return;
                var cts=active=new CancellationTokenSource();
                area.IsEnabled=false;Report(label,Lilac);
                pause.IsEnabled=runner!=null;
                try{await job(cts.Token);}
                catch(OperationCanceledException){Report("Cancelled.");}
                catch(Exception e){Report(e.GetBaseException().Message,Gold);}
                finally{
                    cts.Dispose();active=null;
                    if(!closed){area.IsEnabled=true;pause.IsEnabled=false;percent.Text="";}
                }
            }
            internal void Select(int selected,string file=null)
            {
                if(closed||Working||input==null)return;
                Release();Result=null;mode=selected;
                selector.Content=Split(T(methods[mode],14,Ink),Icon("down",Muted,15));
                Ui.Name(selector,methods[mode]);
                if(file!=null)paths[mode]=file;
                configuration.Children.Clear();review.Children.Clear();reference=null;
                host.Add(configuration,Note(descriptions[mode]),9);
                if(mode==1){
                    var view=input.View.Clone();view.End=Math.Min(.35,view.Duration);
                    reference=new Waveform(view,true){Height=75};
                    var label=T("",12,Mint,true);
                    Action draw=()=>label.Text=StudioTime.Label((int)Math.Round((reference.High-reference.Low)*48000))+"  ·  "+Loc.Text("Noise sample");
                    reference.SelectionChanged+=(a,b)=>{
                        draw();
                        if(Result!=null){
                            Release();Result=null;review.Children.Clear();
                            Report("Run separation again for the new sample.");
                        }
                    };draw();
                    host.Add(configuration,reference);host.Add(configuration,label,3);
                    host.Add(configuration,Note("Drag the edges to select 43 ms to 10 seconds. Ctrl + drag moves the selection.",Muted,12),3);
                    host.Add(configuration,Btn("Hear sample",()=>{_=Listen(-1);},"phones",LilacDim,Lilac));
                }
                else if(mode>=2){
                    host.Add(configuration,Btn("Choose ONNX file",()=>{
                        var picker=new OpenFileDialog{Title=Loc.Text("Choose ONNX file"),FileName=mode==2?"model_1.onnx":"Kim_Vocal_2.onnx",
                            Filter="ONNX|*.onnx",CheckFileExists=true,Multiselect=false};
                        if(picker.ShowDialog(host)==true)Select(mode,picker.FileName);
                    },"link"));
                    if(paths[mode]!=null)host.Add(configuration,Loc.Raw(Path.GetFileName(paths[mode]),14,Mint,true),5);
                    host.Add(configuration,Note("Windows ML · CPU only. Only verified weights run. Find file links and model credits in Stems.md.",Muted,12),6);
                }
                generate=Btn("Separate",()=>{_=Separate();},"wave",Mint,MintInk);
                generate.IsEnabled=mode<2||paths[mode]!=null;
                host.Add(configuration,generate);
                Report("Nothing plays until you choose a preview.");
            }
            internal async Task Separate()
            {
                if(closed||Working||input==null)return;
                Release();Result=null;review.Children.Clear();
                runner=new StemRunner();
                Look(pause,"Pause",null,Tile,Ink);
                Update();progress.Start();
                int a=reference==null?0:(int)Math.Round(reference.Low*48000);
                int b=reference==null?0:(int)Math.Round(reference.High*48000);
                await Run("Separating offline…",async ct=>{
                    var result=await app.SplitStems(runner,input,mode,paths[mode],a,b,ct);
                    ct.ThrowIfCancellationRequested();
                    Result=result;
                    Review();
                    Report("Ready. Listen before saving. Some sound can leak between stems.",Mint);
                });
                progress.Stop();runner=null;
                if(!closed&&Result!=null)
                {
                    _=host.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,(Action)(()=>{
                        if(closed||host.panelScroll==null||Result==null)return;
                        var scroll=host.panelScroll;
                        if(review.IsDescendantOf(scroll)){
                            var y=review.TransformToAncestor(scroll).Transform(new Point(0,0)).Y;
                            scroll.ScrollToVerticalOffset(Math.Max(0,scroll.VerticalOffset+y));
                        }
                    }));
                }
            }
            void Review()
            {
                review.Children.Clear();
                string first=StemResult.Focus[mode],second=StemResult.Other[mode];
                host.Section(review,"Private review");
                var selected=input.View.Clone();selected.End=Math.Min(selected.Duration,12);
                range=new Waveform(selected,true){Height=60};
                var duration=T("",12,Muted);
                Action update=()=>duration.Text=StudioTime.Label((int)Math.Round(range.Low*48000))+"  →  "+StudioTime.Label((int)Math.Round(range.High*48000));
                range.SelectionChanged+=(a,b)=>update();update();
                host.Add(review,range,6);
                host.Add(review,Split(duration,Btn("Entire clip",()=>range.Set(0,selected.Duration,true))),5);
                host.Add(review,Note("Drag to audition a range. Saves and exports always use the full edit.",Muted,12),4);
                Func<string,int,Button> hear=(label,id)=>Btn(label,()=>{_=Listen(id);},"phones",LilacDim,Lilac);
                host.Add(review,Pair(hear(first,1),hear(second,2),8));
                host.Add(review,Pair(hear("Original",0),hear("Stem mix",3),8),6);
                host.Add(review,Note(Loc.Text(first)+"  "+Result.Primary.Loudness.ToString("0.#",Inv)+" LUFS   ·   "+Loc.Text(second)+"  "+Result.Residual.Loudness.ToString("0.#",Inv)+" LUFS",Muted,12),7);
                if(Result.Primary.PeakDb< -70||Result.Residual.PeakDb< -70)
                    host.Add(review,Note("One stem is almost silent. Check the method and source.",Gold,12),4);
                if(Result.PairGain<1)
                    host.Add(review,Note("Both stems receive the same peak reduction when saved.",Gold,12),4);
                controls=Col();host.Add(review,controls,1);
                levelA=0;levelB=-12;
                Func<double,string> gain=x=>x<=-60?Loc.Text("Off"):Db(x);
                host.Add(controls,host.Tune(first,-60,12,levelA,1,gain,x=>{levelA=x;Changed();}));
                host.Add(controls,host.Tune(second,-60,12,levelB,1,gain,x=>{levelB=x;Changed();},Lilac));
                host.Add(controls,Note("Faders affect Stem mix only. Adjusting a playing mix restarts its preview.",Muted,12),4);
                host.Section(review,"Keep the result");
                saveKind=1;
                var options=new List<string>{first,second,"Stem mix"};
                host.Add(review,host.Pick("Result",options,first,v=>saveKind=options.IndexOf(v)+1));
                host.Add(review,Pair(Btn("Save new pad",()=>{_=Save(saveKind);}),Btn("Export WAV",Export)));
                host.Add(review,Btn("Save both stems",()=>{_=Save(4);},"plus",Mint,MintInk));
            }
            void Changed()
            {
                blend.Stop();
                if(playing==3&&app.OwnStem(token)){blendEpoch=app.StemEpoch;blend.Start();}
            }
            internal Task Listen(int kind,bool automatic=false)
            {
                return Run("Preparing private preview…",async ct=>{
                    if(!app.State.Attached)throw new InvalidOperationException("Connect a headphone monitor to preview.");
                    long epoch=app.StemEpoch;
                    var waveform=kind==-1?reference:range;
                    int start=(int)Math.Round(waveform.Low*48000),end=(int)Math.Round(waveform.High*48000);
                    var result=Result;
                    var cue=await Task.Run(()=>{
                        if(kind!=-1)return result.Mix(kind,levelA,levelB,ct,start,end);
                        if(end-start<2048||end-start>480000)throw new InvalidDataException("Select 43 ms to 10 seconds of room noise.");
                        var data=new float[(end-start)*2];
                        Array.Copy(input.Pcm,start*2,data,0,data.Length);
                        for(int i=0;i<144;i++)for(int ch=0;ch<2;ch++){
                            data[i*2+ch]*=i/144f;data[data.Length-2-i*2+ch]*=i/144f;
                        }
                        return new CallerResult{Samples=data,Variant=input.Variant("Noise sample",data)};
                    },ct);
                    ct.ThrowIfCancellationRequested();
                    if(epoch!=app.StemEpoch||automatic&&!app.OwnStem(token))throw new OperationCanceledException();
                    Release();
                    if(cue.Variant.PeakDb< -80){Report("This stem is nearly silent.",Gold);return;}
                    playing=kind;
                    await app.PlayStem(cue,app.StemEpoch,ct,out token);
                    ct.ThrowIfCancellationRequested();
                    if(app.OwnStem(token))Report("Private preview · monitor only",Mint);
                });
            }
            internal Task Save(int kind)
            {
                return Run("Saving new pads…",async ct=>{
                    var pads=await app.StoreStems(Result,kind,levelA,levelB,ct);
                    if(!closed)Report(Loc.Text("Saved pads")+" · "+pads.Count+" / "+pads[0].Board,Mint);
                });
            }
            void Export()
            {
                int kind=saveKind;
                var dialog=new SaveFileDialog{FileName="Relay-"+(kind==1?"stem":kind==2?"remainder":"mix")+".wav",
                    Filter="WAV|*.wav",DefaultExt=".wav",OverwritePrompt=true,AddExtension=true};
                if(dialog.ShowDialog(host)!=true)return;
                string file=dialog.FileName;
                var result=Result;
                _=Run("Exporting stem…",async ct=>{
                    await Task.Run(()=>StemResult.Export(result.Mix(kind,levelA,levelB,ct),file,ct),ct);
                    Report("WAV exported.",Mint);
                });
            }
        }
    }
}
