using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        // One owner per editor drawer. A completion from an old panel must
        // never start a cue or stop a newer preview in a different drawer.
        sealed class EditAudition
        {
            readonly MainWindow window;
            readonly Controller app;
            readonly Pad draft;
            readonly Func<bool> collect;
            readonly Action stopDirect;
            readonly Button a,b,stop;
            readonly TextBlock status;
            readonly FrameworkElement panel;
            readonly string idle="Level match · Press A or B to compare";
            internal readonly FrameworkElement Controls;
            CancellationTokenSource job;
            QuickPair pair;
            long epoch;
            bool closed,launching;
            int current=-1,token;
            internal bool OriginalActive=>current==0;
            internal bool Active=>current>=0;
            internal EditAudition(MainWindow window,Pad draft,Func<bool> collect,Action stopDirect){
                this.window=window;this.draft=draft;this.collect=collect;this.stopDirect=stopDirect;
                app=window.app;panel=window.openPanel;
                a=Btn("A · Original",()=>Choose(0));
                b=Btn("B · Edited",()=>Choose(1));
                stop=Btn("",Cancel,"stop",Tile,Muted,"Stop comparison");
                a.Padding=b.Padding=new Thickness(4,0,4,0);
                Loc.Tip(a,"A plays the full source. Only the monitor receives the comparison.");
                Loc.Tip(b,"B plays the current edit at matched loudness. Preview uses the actual edit level.");
                status=Note(idle,Muted,12);LiveRegion(status);
                var row=Columns(-1,7,-1,7,40);Put(row,a);Put(row,b,2);Put(row,stop,4);
                Controls=Col(status,Space(row,0,5));
                panel.PreviewKeyDown+=KeyDown;
                Draw(-1);
            }
            void KeyDown(object sender,KeyEventArgs e){
                if(e.Handled||window.keyGrab||closed||Keyboard.Modifiers!=ModifierKeys.None||
                    (e.Key!=Key.A&&e.Key!=Key.B)||Keyboard.FocusedElement is TextBoxBase||
                    Keyboard.FocusedElement is PasswordBox||e.OriginalSource is TextBoxBase)return;
                e.Handled=true;
                if(!e.IsRepeat)Choose(e.Key==Key.A?0:1);
            }
            void Report(string message,string color){
                if(closed)return;
                var prior=status.Text;status.Text=message;status.Foreground=B(color);
                if(prior!=status.Text)Announce(status);
            }
            void Draw(int side){
                current=side;
                stop.IsEnabled=side>=0;
                a.IsEnabled=b.IsEnabled=!draft.Missing;
                Look(a,"A · Original",side==0?"phones":null,side==0?LilacDim:Tile,side==0?Lilac:Ink);
                Look(b,"B · Edited",side==1?"phones":null,side==1?LilacDim:Tile,side==1?Lilac:Ink);
            }
            internal void Cancel(){
                var pending=job;job=null;pending?.Cancel();
                int old=token;token=0;
                if(old!=0)app.StopDraft(old);
                if(!closed){Draw(-1);Report(idle,Muted);}
            }
            internal void Close(){
                closed=true;panel.PreviewKeyDown-=KeyDown;Cancel();pair=null;
            }
            internal void Tick(){
                if(closed||!Active||launching)return;
                if(!app.QuickReady||job!=null&&app.StudioEpoch!=epoch||
                    job==null&&(!app.StudioPlaying(token)||!pair.Same(draft,app.Settings.LocalDb)))Cancel();
            }
            async void Choose(int side){
                if(closed||draft.Missing)return;
                if(current==side){Cancel();return;}
                Cancel();stopDirect();
                if(!collect())return;
                if(!app.QuickReady){
                    Report(app.State.Attached?"Finish the current recording or preview first.":"Connect a headphone monitor to preview.",Gold);
                    return;
                }
                var request=job=new CancellationTokenSource();
                var cancel=request.Token;
                epoch=app.StudioEpoch;
                Draw(side);
                Report("Matching levels…",Lilac);
                try{
                    var result=await app.CompareQuick(draft,pair,cancel);
                    cancel.ThrowIfCancellationRequested();
                    if(!result.Same(draft,app.Settings.LocalDb))throw new OperationCanceledException();
                    pair=result;
                    launching=true;
                    try{token=app.PlayQuick(result,side==1,epoch,cancel);}
                    finally{launching=false;}
                    if(token==0)throw new OperationCanceledException();
                    Report((side==0?"A · Original":"B · Edited")+" · Matched · "+result.Target.ToString("0.#",Inv)+" LUFS",Lilac);
                }catch(OperationCanceledException){
                    if(job==request)Cancel();
                }catch(Exception e){
                    if(job!=request)return;
                    pair=null;Cancel();
                    Report(e is InvalidDataException?e.Message:QuickPair.Unreadable,Gold);
                }finally{
                    if(job==request)job=null;
                    request.Dispose();
                }
            }
        }
    }
}
