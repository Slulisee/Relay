using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        void TimbrePreview(TimbreEntry timbre){
            var panel=PanelView("Private preview");
            var back=TimbreButton("Back","My timbres");
            var profile=Loc.Raw(timbre.Name,18,Ink,true);profile.ToolTip=timbre.Name;
            Add(panel,Split(profile,Space(back,10)),0);
            Add(panel,Note("Hear a pad through this timbre on your monitor. The active profile stays in place."),5);
            var search=Entry("","Find a pad by name or #ID");
            AutomationProperties.SetAutomationId(search,"TimbreSearch");
            Add(panel,Labeled("Find a pad by name or #ID",Field(search)),6);
            var list=TimbreListBox("Sources","Preview source");
            list.MaxHeight=205;
            Add(panel,Box(list,Bg,2,7,Line),9);
            var chosen=Loc.Raw("",13,Muted);chosen.TextWrapping=TextWrapping.Wrap;
            Add(panel,chosen,6);
            var report=Note("",Muted,12);Ui.LiveRegion(report);
            AutomationProperties.SetAutomationId(report,"TimbrePreviewStatus");
            var play=TimbreButton("Play","Play preview","phones",LilacDim,Lilac);
            var stop=TimbreButton("Stop","Stop preview");
            Footer(Col(report,Space(Pair(play,stop,8),0,6)));
            bool closed=false,heard=false;
            long owner=-1;
            CancellationTokenSource render=null;
            // Bind text to a virtualized list. Pad names are user data, so
            // neither translation nor menu accelerator parsing applies.
            var eligible=app.Pads.Where(p=>!p.Missing&&Media.Seconds(p)>=.4&&Media.Seconds(p)<=60&&Media.Seconds(p)*p.Speed<=90)
                .OrderByDescending(p=>p.Id).Select(p=>new{Pad=p,Title="#"+p.Id+"   "+p.Name}).ToArray();
            var matches=eligible;
            Pad Source()=>list.SelectedIndex>=0&&list.SelectedIndex<matches.Length?matches[list.SelectedIndex].Pad:null;
            void ShowStatus(string message,string color){
                if(closed)return;
                report.Text=message;report.Foreground=B(color);
                Ui.Show(report,message.Length!=0);Ui.Announce(report);
            }
            void Update(){
                bool ready=!Live.Armed&&Live.Attached&&!app.HasRetainedMute;
                play.IsEnabled=ready&&Source()!=null&&render==null;
                stop.IsEnabled=render!=null||owner==app.StudioEpoch;
            }
            void Stop(){
                render?.Cancel();
                if(owner==app.StudioEpoch)app.StopPreview();
                owner=-1;heard=false;
                if(!closed)Update();
            }
            void Hint(){
                if(Live.Armed||app.HasRetainedMute)ShowStatus(TimbreDisarm,Gold);
                else if(!Live.Attached)ShowStatus("Connect a monitor to hear the private preview.",Gold);
                else if(eligible.Length==0)ShowStatus("Choose a recording between 0.4 and 60 seconds.",Gold);
                else ShowStatus(matches.Length==0?"No matching pads.":"",Muted);
            }
            void Filter(){
                Stop();
                string text=search.Text.Trim();
                matches=text.Length==0?eligible:eligible.Where(x=>x.Title.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
                list.ItemsSource=matches.Select(x=>x.Title).ToArray();
                list.SelectedIndex=matches.Length>0?0:-1;
                Hint();Update();
            }
            list.SelectionChanged+=(s,e)=>{
                Stop();
                var pad=Source();
                chosen.Text=pad==null?"":pad.Name+"  ·  "+Ui.Time(Media.Seconds(pad));
                Hint();Update();
            };
            search.TextChanged+=(s,e)=>Filter();
            stop.Click+=(s,e)=>{Stop();Hint();};
            back.Click+=(s,e)=>ShowTimbres(timbre.Id);
            panelCleanup=()=>{closed=true;Stop();};
            play.Click+=async(s,e)=>{
                var source=Source();
                if(closed||render!=null||Live.Armed||!Live.Attached||source==null)return;
                Stop();
                render=new CancellationTokenSource();
                var token=render.Token;
                long before=app.StudioEpoch;
                try{
                    Update();ShowStatus("Rendering on this PC…",Lilac);
                    var result=await app.RenderTimbreAsync(timbre.Id,source,token);
                    token.ThrowIfCancellationRequested();
                    if(Live.Armed||!Live.Attached||before!=app.StudioEpoch||!app.Pads.Contains(source)){Hint();return;}
                    var playback=app.PreviewCaller(result);
                    owner=app.StudioEpoch;
                    await playback;
                    token.ThrowIfCancellationRequested();
                    if(owner==app.StudioEpoch)ShowStatus("Private preview · monitor only",Mint);
                    else Hint();
                }catch(OperationCanceledException){if(!closed)Hint();}
                catch(Exception ex){owner=-1;ShowStatus(ex.GetBaseException().Message,Red);}
                finally{render.Dispose();render=null;if(!closed)Update();}
            };
            bool attached=Live.Attached,armed=Live.Armed;
            panelTick=()=>{
                if(attached!=Live.Attached||armed!=Live.Armed){
                    attached=Live.Attached;armed=Live.Armed;Stop();Hint();
                }
                if(owner==app.StudioEpoch&&Live.Preview)heard=true;
                if(owner!=-1&&render==null&&(owner!=app.StudioEpoch||heard&&!Live.Preview)){
                    owner=-1;heard=false;Hint();Update();
                }
            };
            Filter();
        }
    }
}
