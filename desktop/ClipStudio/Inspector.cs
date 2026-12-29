using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        internal sealed partial class StudioWindow
        {
            TextBlock mixReadout;
            FrameworkElement Number(string label,double value,Action<double> set)
            {
                var field=Entry(value.ToString("0.######",Inv),label);field.MaxLength=15;
                string last=field.Text;
                Action sync=()=>{
                    if(field.Text==last)return;
                    double v=Num(field,double.NaN);
                    if(double.IsNaN(v)){field.Text=last;Report(StudioProject.Invalid,Gold);return;}
                    last=field.Text;set(v);
                };
                field.GotKeyboardFocus+=(s,e)=>commitField=sync;
                field.LostKeyboardFocus+=(s,e)=>{if(commitField==sync)commitField=null;sync();};
                field.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){sync();e.Handled=true;}};
                return main.Labeled(label,Field(field));
            }
            FrameworkElement TextField(string label,string initial,int maximum,Action<string> set)
            {
                var field=Entry(initial,label);field.MaxLength=maximum;field.TextChanged+=(s,e)=>set(field.Text);
                return Field(field);
            }
            void Inspector()
            {
                mixReadout=null;
                for(int i=0;i<tabs.Count;i++)Look(tabs[i],pages[i],null,tab==i?Ink:Tile,tab==i?Bg:Ink);
                details.Children.Clear();
                if(tab==0)RegionPage();
                else if(tab==1)MarkerPage();
                else MixPage();
            }
            void RegionPage()
            {
                int i=selected;
                var c=Cut;
                Action<Action<StudioCut>,string> set=(apply,field)=>Change(p=>apply(p.Cuts[i]),null,false,field+i);
                void updateRange(bool start,double seconds){
                    int frame=seconds<0||seconds>audio.Frames/48000d+.000001?-1:(int)Math.Round(seconds*48000);
                    if(Change(p=>{if(start)p.Cuts[i].Start=frame;else p.Cuts[i].End=frame;},null,false))Wave.Seek(frame);
                }
                main.Add(details,main.Labeled("Region name",TextField("Region name",c.Name,48,v=>set(x=>x.Name=v,"name"))),1);
                main.Add(details,Pair(Number("Start · sec",c.Start/48000d,v=>updateRange(true,v)),
                    Number("End · sec",c.End/48000d,v=>updateRange(false,v)),8),4);
                var setStart=Small("Start here",()=>Change(p=>p.Cuts[i].Start=Wave.Frame,null,true));
                var setEnd=Small("End here",()=>Change(p=>p.Cuts[i].End=Wave.Frame,null,true));
                main.Add(details,Pair(setStart,setEnd,8),7);
                main.Add(details,Pair(Number("Fade in · ms",c.FadeIn,v=>set(x=>x.FadeIn=v,"in")),
                    Number("Fade out · ms",c.FadeOut,v=>set(x=>x.FadeOut=v,"out")),8),6);
                main.Add(details,Pair(Number("Gap first · ms",c.GapMs,v=>set(x=>x.GapMs=v>=0&&v<=10000?(int)Math.Round(v):-1,"gap")),
                    Space(main.Switch("Reverse",c.Reverse,v=>set(x=>x.Reverse=v,"reverse")),0,23),8),5);
                main.Add(details,main.Tune("Gain",-60,12,c.Gain,.5,Db,v=>set(x=>x.Gain=v,"gain")),13);
                main.Add(details,main.Tune("Speed",.25,4,c.Speed,.05,v=>v.ToString("0.##",Inv)+"×",v=>set(x=>x.Speed=v,"speed")));
                main.Add(details,main.Tune("Pitch",-12,12,c.Pitch,.5,Semitones,v=>set(x=>x.Pitch=v,"pitch")));
                main.Section(details,"Duck envelope");
                main.Add(details,main.Tune("Depth",-48,0,c.Duck,1,Db,v=>set(x=>x.Duck=v,"duck"),Lilac));
                main.Add(details,Pair(Number("From · %",c.From,v=>set(x=>x.From=v,"from")),
                    Number("To · %",c.To,v=>set(x=>x.To=v,"to")),8),3);
                main.Add(details,Note("Lower a section of this region. Enter its start and end as percentages of the region. Set depth to 0 dB to bypass.",Muted,12),6);
            }
            void MarkerPage()
            {
                main.Add(details,Note("Markers stay on the source as regions move."),8);
                var split=Small("Split at markers",()=>Change(p=>p.SplitMarked(),0,true),null,null,Ink,Bg);
                split.IsEnabled=Project.Marks.Count>0;
                main.Add(details,Pair(Small("Add marker",AddMark),split,7));
                main.Add(details,Note("Select a time to jump there. A split uses the marker name for the next region.",Muted,12),6);
                for(int i=0;i<Project.Marks.Count;i++){
                    var mark=Project.Marks[i];int index=i;
                    var row=Columns(82,6,-1,6,34);
                    Put(row,Small(StudioTime.Label(mark.At),()=>Wave.Seek(mark.At)));
                    Put(row,TextField("Marker name",mark.Name,48,v=>Change(p=>p.Marks[index].Name=v,null,false,"marker"+index)),2);
                    Put(row,Small("",()=>Change(p=>p.Marks.RemoveAt(index),null,true),"close","Remove marker",RedDim,Red),4);
                    main.Add(details,row);
                }
            }
            void MixReadout()
            {
                if(mixReadout==null)return;
                var result=audio.Phase(Cut.Start,Cut.End,Project.Invert,Project.Width);
                mixReadout.Text=Loc.Text("Correlation")+"  "+(result.Pair?result.Correlation.ToString("0.00",Inv):"—")+"   ·   "+Loc.Text("Mono change")+"  "+Db(result.MonoDb);
                mixReadout.Foreground=B(result.MonoDb< -6?Gold:Muted);
            }
            void MixPage()
            {
                main.Add(details,main.Labeled("Variant name",TextField("Variant name",Project.Name,104,v=>Change(p=>p.Name=v,null,false,"title"))),4);
                main.Add(details,Note("Save variant joins the running order into one pad. Slice to pads creates one pad per region.",Muted,12),7);
                main.Section(details,"Stereo image");
                main.Add(details,main.Tune("Stereo width",0,200,Project.Width,5,v=>v.ToString("0",Inv)+"%",v=>{
                    Change(p=>p.Width=(int)v,null,false,"width");MixReadout();
                }));
                main.Add(details,main.Switch("Invert right",Project.Invert,v=>{
                    Change(p=>p.Invert=v);MixReadout();
                }));
                main.Add(details,T("Selected region after mixing",13,Ink,true),14);
                mixReadout=Note("",Muted,12);main.Add(details,mixReadout,4);MixReadout();
                main.Add(details,Note("100% keeps the source width. 0% renders mono. If the channels cancel in mono, try inverting the right channel.",Muted,12));
                main.Section(details,"Compare");
                main.Add(details,Note("A plays the saved pad. B plays the edit. The louder preview is reduced to match the quieter one. Mono checks the edit without changing its width setting.",Muted,12));
                main.Add(details,Note("Preview matching does not change saved levels. High peaks are reduced before saving.",Muted,12));
                main.Add(details,Note("Maximum length is 180 seconds. Each draft can hold 64 regions and 64 markers.",Muted,12));
            }
        }
    }
}
