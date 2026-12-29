using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        sealed class TransportCard
        {
            public FrameworkElement Body;
            public Action Refresh;
            public bool Closed,OwnsSolo;
        }
        static string PlayheadTime(double frame)
        {
            var t=TimeSpan.FromSeconds(Math.Max(0,frame)/48000d);
            return ((int)t.TotalMinutes)+":"+t.Seconds.ToString("00")+"."+t.Milliseconds/100;
        }
        TransportCard MakeTransportCard(TransportRow r)
        {
            var card=new TransportCard();
            var body=Col();
            int token=r.Token;
            card.Body=Box(body,Bg,12,10,Line);
            card.Body.Tag=r;
            var caption=Loc.Raw(r.Pad.Name,16,Ink,true);
            caption.TextTrimming=TextTrimming.CharacterEllipsis;
            caption.ToolTip=r.Pad.Name;
            Add(body,Split(caption,T("  #"+token,13,Muted)),0);
            var route=Loc.Raw("",12,Mint,true);
            var position=Loc.Raw("",12,Ink,true);
            Add(body,Split(route,position),5);
            // Editing a position is local to this row until the user confirms the jump.
            bool editing=false,syncing=false;
            var seek=Ui.Range("Seek position",0,Math.Max(1,r.Frames-1),r.Position,1);
            seek.LargeChange=48000;
            seek.SmallChange=4800;
            var jump=Btn("Seek",async ()=>{
                if(!editing||card.Closed)return;
                int frame=(int)seek.Value;
                editing=false;
                await app.SeekItem(token,frame);
            });
            jump.IsEnabled=false;
            var cancel=Btn("",()=>{editing=false;card.Refresh();},"close",Tile,Ink,"Cancel");
            cancel.Visibility=Visibility.Hidden;
            Add(body,Split(seek,Row(Space(jump,9),Space(cancel,5))),6);
            seek.ValueChanged+=(s,e)=>{
                if(syncing)return;
                editing=true;jump.IsEnabled=true;Ui.Show(cancel,true);
                position.Text=PlayheadTime(seek.Value)+" / "+PlayheadTime(r.Frames);
            };
            var level=Ui.Range("Copy level",0,2000,r.Level,10);
            var levelBox=RangeLabel(level,"Copy level",v=>Math.Round(v/10)+"%");
            Add(body,levelBox,8);
            var locked=Note("Level locked",Muted,12);
            Add(body,locked,6);
            bool busy=false;
            int change=-1;
            level.ValueChanged+=async (s,e)=>{
                if(syncing||card.Closed)return;
                change=(int)level.Value;
                if(busy)return;
                busy=true;
                try{
                    while(!card.Closed&&change>=0){
                        int value=change;change=-1;
                        if(!await app.LevelItem(token,value))break;
                    }
                }finally{busy=false;}
            };
            var pause=Btn("Pause",async ()=>{await app.PauseItem(token,!r.Paused);});
            var stop=Btn("Stop",async ()=>{await app.StopItem(token);});
            bool hasSolo=false;
            var solo=Btn("Solo",async ()=>{
                if(hasSolo)app.EndTransportSolo();
                else await app.SoloItem(token);
            });
            if(r.Preview)Add(body,Pair(pause,stop,7),7);
            else {
                var controls=Columns(-1,7,-1,7,-1);
                Put(controls,pause);Put(controls,solo,2);Put(controls,stop,4);
                Add(body,controls,7);
            }
            int ms=1000;
            var choices=new List<string>{"250 ms","500 ms","1 s","2 s","5 s","10 s","30 s"};
            var duration=Pick("Fade duration",choices,"1 s",s=>ms=new[]{250,500,1000,2000,5000,10000,30000}[choices.IndexOf(s)]);
            var fade=Btn("Fade stop",async ()=>{await app.FadeItem(token,ms);});
            Add(body,Pair(duration,fade,7),7);
            if(!r.Preview&&!String.IsNullOrWhiteSpace(r.Pad.Group))
                Add(body,Btn("Stop group",()=>app.StopGroup(r.Pad)),7);
            bool wasPaused=false;
            card.Refresh=()=>{
                if(card.Closed)return;
                bool monitoring=S.Monitor&&r.Pad.MonitorSend>0;
                string target=r.Solo?Loc.Text("Private solo"):r.Preview?Loc.Text("Monitor"):
                    r.Pad.LiveSend>0?Loc.Text("Live")+(monitoring?" + "+Loc.Text("Monitor"):""):
                    monitoring?Loc.Text("Monitor"):Loc.Text("No pad send");
                route.Text=target+(r.Fading?" · "+Loc.Text("Fading")+" "+(r.FadeMs/1000d).ToString("0.0")+" s":
                    r.Paused?" · "+Loc.Text("Paused"):r.Loop?" · "+Loc.Text("Loop"):"");
                if(wasPaused!=r.Paused){
                    wasPaused=r.Paused;Look(pause,r.Paused?"Resume":"Pause",null,Tile);
                }
                bool active=card.OwnsSolo;
                if(active!=hasSolo){
                    hasSolo=active;Look(solo,active?"End solo":"Solo",null,Tile);
                }
                bool isLocked=app.TransportLocked(r);
                Ui.Show(levelBox,!isLocked);Ui.Show(locked,isLocked);
                seek.IsEnabled=pause.IsEnabled=level.IsEnabled=!r.Fading;
                solo.IsEnabled=active||!r.Fading;
                duration.IsEnabled=fade.IsEnabled=!r.Fading&&!r.Paused;
                if(r.Fading)editing=false;
                jump.IsEnabled=editing;cancel.Visibility=editing?Visibility.Visible:Visibility.Hidden;
                syncing=true;
                if(!editing){seek.Value=r.Position;position.Text=PlayheadTime(r.Position)+" / "+PlayheadTime(r.Frames);}
                if(!busy&&!level.IsMouseCaptureWithin)level.Value=r.Level;
                syncing=false;
            };
            return card;
        }
        void OpenPlaying()
        {
            var panel=PanelView("Now playing");
            var cards=new Dictionary<int,TransportCard>();
            Add(panel,Note("Each row controls one copy. Solo replaces the private preview while live playback continues."),0);
            var blank=Note("Nothing is playing.");
            Add(panel,blank);
            panelTick=()=>{
                var current=app.TransportRows().ToArray();
                int source=current.FirstOrDefault(x=>x.Solo)?.SoloSource??0;
                foreach(int key in cards.Keys.Where(k=>!current.Any(r=>r.Token==k)).ToArray()){
                    cards[key].Closed=true;panel.Children.Remove(cards[key].Body);cards.Remove(key);
                }
                Ui.Show(blank,current.Length==0);
                if(current.Length==0)blank.Text=Loc.Text(app.PlayingPads().Length==0?"Nothing is playing.":"Waiting for playback details…");
                foreach(var row in current){
                    TransportCard card;
                    if(!cards.TryGetValue(row.Token,out card)){
                        cards.Add(row.Token,card=MakeTransportCard(row));
                        Add(panel,card.Body);
                    }
                    card.OwnsSolo=source==row.Token;
                    card.Refresh();
                }
            };
            panelCleanup=()=>{
                foreach(var card in cards.Values)card.Closed=true;
                app.EndTransportSolo();
            };
            panelTick();Footer(Btn("Stop sounds",app.Stop,"stop"));
        }
    }
}
