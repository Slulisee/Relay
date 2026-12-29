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
        void ChangeReady(IEnumerable<Pad> items,bool keep){
            if(!app.SetReady(items,keep))return;
            if(selecting)SelectionMode(false);
            UpdateTiles();OpenReady();
        }
        void OpenReady(){
            var panel=PanelView("Ready list");
            var count=Loc.Raw("",19,Ink,true);
            var size=Loc.Raw("",13,Muted,true);
            var track=Columns(-1,-1);
            Put(track,Box(new Border{Height=5},Mint,0,2));
            Add(panel,Split(count,size),4);
            Add(panel,Box(track,Tile,0,2),8);
            var hint=Note("");
            Ui.LiveRegion(hint);
            Add(panel,hint,12);
            Func<List<Pad>> picks=()=>hits.Where(x=>x.Favorite&&!x.Missing).Take(4).ToList();
            var add=Btn("Add favorites",()=>ChangeReady(picks(),true),"star",Tile,Ink,
                        "Add the first four starred sounds in the current results.");
            var retry=Btn("Prepare again",app.PrepareReady,null,Ink,Bg);
            Add(panel,Pair(add,retry,8),14);
            var rows=Col();
            Add(panel,rows,4);
            Add(panel,Note("Ready sounds stay in memory across boards. For audio over 8 seconds, Relay keeps the first 250 ms from the trim point and streams the rest."),14);
            int revision=-1;
            var shown=new List<Pad>();
            var labels=new List<TextBlock>();
            bool connected=false;
            List<Pad> previousHits=null;
            panelTick=()=>{
                if(revision==app.ReadyRevision&&connected==Live.Attached&&previousHits==hits)return;
                previousHits=hits;
                revision=app.ReadyRevision;connected=Live.Attached;
                var list=app.ReadyList();
                if(!shown.SequenceEqual(list)){
                    shown=list;rows.Children.Clear();labels.Clear();
                    foreach(var pad in list){
                        var label=Note("");
                        labels.Add(label);
                        var name=Loc.Raw(pad.Name,15,Ink,true);
                        var release=Btn("",()=>ChangeReady(new[]{pad},false),"close",Clear,Muted);
                        string remove=Loc.ActionLabel("Remove {0} from the ready list",pad.Name);
                        Loc.RawAction(release,remove,remove);
                        Add(rows,new Border{Height=1,Background=B(Line)},11);
                        Add(rows,Split(Col(name,Space(label,0,3)),release),9);
                    }
                }
                int bytes=0,ready=0;
                for(int i=0;i<list.Count;i++){
                    var p=list[i];int n=p.Missing?0:app.ReadyBytes(p.Id);
                    string error=app.ReadyError(p.Id);
                    bytes+=n;if(n>0)ready++;
                    var label=labels[i];
                    label.Foreground=B(n>0?Ink:p.Missing||error.Length>0?Red:Muted);
                    label.Text=p.Missing?"Missing source":n>0?Loc.Text("Ready")+"  ·  "+MemorySize(n):
                        error.Length>0?error:!connected?"On ready list":
                        app.Offline.Paused?"Waiting for the game profile to end":app.PreparingReady?"Loading audio…":"Not ready";
                }
                count.Text=Loc.Text("Ready")+"   "+ready+" / "+list.Count;
                size.Text=MemorySize(bytes)+" / 64 MiB";
                double fraction=bytes/(64d*1024*1024);
                track.ColumnDefinitions[0].Width=new GridLength(fraction,GridUnitType.Star);
                track.ColumnDefinitions[1].Width=new GridLength(1-fraction,GridUnitType.Star);
                hint.Text=list.Count==0?"Choose Keep ready from a sound’s menu or add your first four favorites.":
                    !connected?"Connect to prepare these sounds. Output can stay off.":
                    ready==list.Count?"":app.Offline.Paused?"Waiting for the game profile to end":app.PreparingReady?"Loading audio…":"Not ready";
                Ui.Show(hint,hint.Text.Length>0);
                retry.IsEnabled=connected&&!app.Offline.Paused&&!app.PreparingReady&&list.Count!=0;
                add.IsEnabled=picks().Any(x=>!app.WantsReady(x.Id));
            };
            panelTick();
        }
        static string MemorySize(int n){
            if(n==0||n>=1048576)return (n/1048576d).ToString("0.##")+" MiB";
            return Math.Ceiling(n/1024d).ToString("0")+" KiB";
        }
    }
}
