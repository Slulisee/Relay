using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        StudioWindow clipWindow;
        internal bool StudioHasFocus=>clipWindow?.IsActive==true;
        void OpenClipStudio(Pad source)
        {
            if(clipWindow!=null)
            {
                if(clipWindow.SourceId==source.Id){clipWindow.WindowState=WindowState.Normal;clipWindow.Activate();return;}
                clipWindow.Close();
            }
            try{int first;StudioAudio.Selection(source,out first);}
            catch(Exception e)
            {
                var panel=PanelView("Clip Studio");
                Add(panel,Loc.Raw(source.Name,17,Ink,true),0);
                Add(panel,Note(e.Message,Gold));
                Add(panel,Btn("Edit sound",()=>OpenPad(source),"edit",Mint,MintInk));
                return;
            }
            var window=clipWindow=new StudioWindow(this,source);
            window.Activated+=(s,e)=>ShortcutFocusChanged?.Invoke();
            window.Deactivated+=(s,e)=>ShortcutFocusChanged?.Invoke();
            window.Closed+=(s,e)=>{if(clipWindow==window)clipWindow=null;ShortcutFocusChanged?.Invoke();};
            window.Show();
        }

        // Separate from the performance surface. No player action is issued by loading,
        // selecting a region, moving a marker, saving a draft or rendering a variant.
        internal sealed partial class StudioWindow:Window
        {
            readonly MainWindow main;
            readonly Controller app;
            readonly Pad source;
            readonly DispatcherTimer persist=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
            readonly DispatcherTimer monitor=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(55)};
            Action commitField;
            int monitoredMode,monitoredRegion;
            readonly TextBlock status=Note("",Muted,12),draft=T("",12,Muted,true);
            readonly TextBlock timing=Loc.Raw("",14,Ink,true),summary=Loc.Raw("",13,Muted);
            readonly TextBlock phase=Note("",Muted,12),zoom=Loc.Raw("1×",13,Muted,true);
            readonly DockPanel root=new DockPanel();
            readonly StackPanel rows=Col(),details=Col();
            readonly List<TextBlock> names=new List<TextBlock>(),times=new List<TextBlock>();
            readonly List<Button> choices=new List<Button>();
            readonly StudioTimeline timeline=new StudioTimeline();
            readonly List<Button> tabs=new List<Button>();
            readonly string[] pages={"Region","Markers","Mix"};
            Button undo,redo,reset,keep,stop,up,down,remove,clone,save,splitSave;
            FrameworkElement center,preview;
            ScrollViewer inspect,arrangement;
            TextBox cursor;
            int tab,selected,cueToken;
            bool pending,closed,started;
            StudioMatch comparison;
            StudioAudio audio;
            StudioHistory history;
            CancellationTokenSource active;
            internal StudioWave Wave;
            internal int SourceId=>source.Id;
            internal bool Working=>active!=null;
            internal StudioProject Project=>history?.Plan;
            internal DockPanel Surface=>root;
            StudioCut Cut=>Project.Cuts[selected];
            internal StudioWindow(MainWindow window,Pad pad)
            {
                main=window;app=main.app;source=pad.Clone();
                if(window.IsLoaded)Owner=window;
                Title=Loc.Text("Clip Studio")+"  ·  "+source.Name;
                var area=SystemParameters.WorkArea;
                Width=Math.Min(area.Width,1090);Height=Math.Min(area.Height,795);
                MinWidth=Math.Min(area.Width,845);MinHeight=Math.Min(area.Height,555);
                WindowStartupLocation=WindowStartupLocation.CenterOwner;
                ShowInTaskbar=false;
                Chrome(this);Ui.Scrollbars(root);
                root.Background=B(Bg);Content=root;
                root.Children.Add(Space(T("Loading waveform…",16,Muted,true),22));
                persist.Tick+=(s,e)=>Flush();
                monitor.Tick+=(s,e)=>TrackPreview();
                PreviewKeyDown+=Keys;
                Loaded+=async(s,e)=>await Begin();
                Closing+=(s,e)=>Finish();
                Closed+=(s,e)=>Finish();
            }
            internal async Task Begin()
            {
                if(started||closed)return;
                started=true;
                var cts=active=new CancellationTokenSource();
                try
                {
                    audio=await app.StudioLoad(source,cts.Token);
                    if(closed)return;
                    StudioProject stored=null;
                    bool failed=false;
                    try{stored=app.StudioRestore(audio);}catch(Exception){failed=true;}
                    history=new StudioHistory(stored??audio.Original.Copy(),audio.Frames);
                    root.Children.Clear();Build();Refresh(true,true);Wave.Seek((Cut.Start+Cut.End)/2);
                    draft.Text=stored==null?"Original":"Draft restored";
                    Report(failed?"The draft could not be loaded. A new edit starts from the pad.":"Private previews use your monitor. The original pad stays unchanged.",failed?Gold:Muted);
                }
                catch(OperationCanceledException){}
                catch(Exception e)
                {
                    if(closed)return;
                    root.Children.Clear();
                    root.Children.Add(Space(Col(Note(e.Message,Red),Space(Btn("Edit sound",()=>{Close();main.OpenPad(source);}),0,10)),24));
                }
                finally{cts.Dispose();active=null;}
            }
            internal void Finish()
            {
                if(closed)return;
                commitField?.Invoke();persist.Stop();Flush();
                closed=true;active?.Cancel();StopOwn();comparison=null;
            }
            void StopOwn()
            {
                monitor.Stop();
                app.StopDraft(cueToken);cueToken=0;
                timeline.Position(-1);Wave?.Position(-1);
            }
            void TrackPreview()
            {
                int frame=app.StudioPosition(cueToken);
                if(frame<0){StopOwn();Report("Stopped");return;}
                var sequence=monitoredMode==0?audio.Original:Project;
                int start=0;
                if(monitoredMode==3)
                    for(int i=0;i<monitoredRegion;i++)start+=sequence.Cuts[i].WithGap;
                frame+=start;
                timeline.Position(monitoredMode==0?-1:frame);
                int needle=-1;
                foreach(var c in sequence.Cuts)
                {
                    if(frame>=c.WithGap){frame-=c.WithGap;continue;}
                    int local=frame-c.GapMs*48;
                    if(local<0)break;
                    int step=(int)((long)local*(c.End-c.Start)/c.Frames);
                    needle=c.Reverse?c.End-1-step:c.Start+step;
                    break;
                }
                Wave.Position(needle);
            }
            void Report(string text,string color=Muted){if(!closed){status.Text=text;status.Foreground=B(color);}}
            void Flush(bool force=false)
            {
                persist.Stop();
                if(closed||Project==null||!pending&&!force)return;
                try{app.StudioPersist(audio,Project);pending=false;draft.Text="Draft saved";draft.Foreground=B(Muted);}
                catch(OperationCanceledException){}
                catch(Exception e){draft.Text="Unsaved draft";draft.Foreground=B(Red);Report(e.Message,Red);}
            }
            void ChangedEdit()
            {
                comparison=null;StopOwn();
                pending=true;draft.Text="Saving…";
                persist.Stop();persist.Start();
            }
            bool Change(Action<StudioProject> edit,int? next=null,bool rebuild=false,string field=null)
            {
                if(Working||closed)return false;
                try
                {
                    history.Change(edit,field);ChangedEdit();
                    if(next.HasValue)selected=next.Value;
                    Refresh(rebuild,rebuild||next.HasValue);
                    Report("Private previews use your monitor. The original pad stays unchanged.");
                    return true;
                }
                catch(Exception e)
                {
                    Report(e.Message,Gold);Wave.Bind(Project,selected);
                    Dispatcher.BeginInvoke((Action)(()=>{if(!closed&&!Working)Inspector();}));
                    return false;
                }
            }
            void History(bool forward)
            {
                if(Working||closed||history==null||!(forward?history.CanRedo:history.CanUndo))return;
                history.Undo(forward);ChangedEdit();Refresh(true,true);
                Report(forward?"Redo":"Undo");
            }
            void Reset()
            {
                if(Working||closed)return;
                history.Reset(audio.Original.Copy());selected=tab=0;
                ChangedEdit();Refresh(true,true);Wave.Magnify(1);Wave.Seek(audio.Frames/2);
            }
            void Busy(bool busy)
            {
                center.IsEnabled=preview.IsEnabled=keep.IsEnabled=reset.IsEnabled=save.IsEnabled=splitSave.IsEnabled=!busy;
                undo.IsEnabled=!busy&&history.CanUndo;redo.IsEnabled=!busy&&history.CanRedo;
                stop.IsEnabled=true;
            }
            async Task Work(string progress,Func<CancellationToken,Task> job)
            {
                if(closed||Working||history==null)return;
                var cts=active=new CancellationTokenSource();
                Busy(true);Report(progress,Lilac);
                try{await job(cts.Token);}
                catch(OperationCanceledException){Report("Cancelled.");}
                catch(Exception e){Report(e.GetBaseException().Message,Gold);}
                finally{active=null;cts.Dispose();if(!closed)Busy(false);}
            }
            internal Task Hear(int mode)
            {
                return Work("Preparing private preview…",async ct=>{
                    if(!app.State.Attached)throw new InvalidOperationException("Connect a headphone monitor to preview.");
                    StopOwn();
                    long epoch=app.StudioEpoch;
                    var plan=Project;
                    CallerResult result;
                    bool matched=false;
                    if(mode==3)result=await Task.Run(()=>audio.Render(plan,ct,selected),ct);
                    else
                    {
                        if(comparison==null)comparison=await Task.Run(()=>audio.Compare(plan,ct),ct);
                        ct.ThrowIfCancellationRequested();
                        result=mode==0?comparison.Original:comparison.Edit;
                        matched=comparison.Matched;
                        if(mode==2)result=await Task.Run(()=>StudioAudio.Mono(result,ct),ct);
                    }
                    ct.ThrowIfCancellationRequested();
                    if(result.Variant.PeakDb< -80){Report("This output is nearly silent. Check the channel setting.",Gold);return;}
                    await app.StudioPlay(audio,result,epoch,ct,out cueToken);
                    ct.ThrowIfCancellationRequested();
                    if(app.StudioPlaying(cueToken)){
                        monitoredMode=mode;monitoredRegion=selected;
                        monitor.Start();
                        Report(mode==3?"Private region preview":mode==2?"Mono check · monitor only":
                        matched?"Level-matched preview · monitor only":"Too quiet to match levels. Playing at rendered gain.",Mint);
                    }
                });
            }
            internal Task Commit(bool slices)
            {
                return Work("Saving new pads…",async ct=>{
                    Flush(true);
                    var pads=await app.StudioSave(audio,Project,slices,ct);
                    if(!closed)Report(Loc.Text("Saved pads")+" · "+pads.Count+"  /  "+pads[0].Board+"  ·  "+Loc.Text("Undo on the board removes this batch."),Mint);
                });
            }
            void StopJob()
            {
                active?.Cancel();StopOwn();Report("Stopped");
            }
            void Keys(object sender,KeyEventArgs e)
            {
                if(e.Handled||history==null)return;
                if(e.Key==Key.Escape){if(Working)StopJob();else Close();e.Handled=true;return;}
                if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.S){commitField?.Invoke();Flush(true);e.Handled=true;return;}
                if(Working||e.OriginalSource is TextBoxBase||Keyboard.FocusedElement is TextBoxBase)return;
                bool ctrl=Keyboard.Modifiers==ModifierKeys.Control;
                Key k=e.Key==Key.System?e.SystemKey:e.Key;
                if(ctrl&&k==Key.Z)History(false);
                else if(ctrl&&k==Key.Y)History(true);
                else if(ctrl&&k==Key.D)Duplicate();
                else if(Keyboard.Modifiers==ModifierKeys.Alt&&(k==Key.Up||k==Key.Down))Move(k==Key.Up?-1:1);
                else if(Keyboard.Modifiers!=ModifierKeys.None)return;
                else if(k==Key.S)SplitHere();
                else if(k==Key.M)AddMark();
                else if(k==Key.Delete)RemoveCut();
                else if(k==Key.Space&&!(Keyboard.FocusedElement is ButtonBase)){if(!e.IsRepeat){if(app.StudioPlaying(cueToken))StopJob();else _=Hear(1);}}
                else return;
                e.Handled=true;
            }
        }
    }
}
