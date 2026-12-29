using System;
using System.Collections.Generic;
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
            static WrapPanel Wrap(params FrameworkElement[] controls)
            {
                var panel=new WrapPanel();
                foreach(var e in controls){e.Margin=new Thickness(0,0,6,5);panel.Children.Add(e);}
                return panel;
            }
            static Button Small(string label,Action action,string icon=null,string tip=null,string bg=Tile,string fg=Ink)
            {
                var button=Btn(label,action,icon,bg,fg,tip);
                button.Padding=new Thickness(String.IsNullOrEmpty(label)?0:9,0,String.IsNullOrEmpty(label)?0:9,0);
                button.MinWidth=32;button.Height=33;button.FontSize=13;
                if(label.Length<=1&&tip!=null)Ui.Name(button,tip);
                return button;
            }
            static ScrollViewer Scroll(StackPanel child){
                return new ScrollViewer{Focusable=false,Content=child,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            }
            void Build()
            {
                undo=Small("",()=>History(false),"undo","Undo");
                redo=Small("Redo",()=>History(true));
                reset=Small("Reset",Reset);
                keep=Small("Save draft",()=>Flush(true),"check");
                var label=Row(Icon("wave",Mint,22),Space(T("Clip Studio",21,Ink,true),10));
                var title=Split(Col(label,Space(Loc.Raw(source.Name,13,Muted),0,3)),Row(Space(draft,7,0,14),undo,Space(redo,6),Space(reset,6),Space(keep,6)));
                Ui.Dock(root,Space(title,21,14,21,12));
                var a=Small("A · Original",()=>{_=Hear(0);},null,"Level-matched original",LilacDim,Lilac);
                var b=Small("B · Edit",()=>{_=Hear(1);},"phones","Level-matched edit",LilacDim,Lilac);
                var mono=Small("Mono",()=>{_=Hear(2);},null,"Hear the edited mix in mono");
                preview=Wrap(a,b,mono);
                stop=Small("",StopJob,"stop","Stop preview or cancel render",RedDim,Red);
                splitSave=Small("Slice to pads",()=>{_=Commit(true);},null,"One pad per region");
                save=Small("Save variant",()=>{_=Commit(false);},"plus","One pad for the full edit",Mint,MintInk);
                status.MaxHeight=42;status.TextTrimming=TextTrimming.CharacterEllipsis;
                var bottom=Split(Split(preview,Space(stop,0,0,5,5)),Row(Space(splitSave,10,0,0,5),Space(save,7,0,0,5)));
                Ui.Dock(root,Space(Col(bottom,status),21,13,21,11),System.Windows.Controls.Dock.Bottom);
                var g=Columns(-1,13,333);center=g;
                root.Children.Add(Space(g,18,0,18,0));
                var left=Col();
                arrangement=Scroll(left);
                Put(g,Box(arrangement,Sheet,15,12,Line));
                var right=new DockPanel();
                Put(g,Box(right,Sheet,14,12,Line),2);
                var nav=Columns(-1,5,-1,5,-1);
                for(int i=0;i<pages.Length;i++){
                    int id=i;
                    var button=Small(pages[id],()=>{tab=id;Inspector();inspect.ScrollToTop();});
                    tabs.Add(button);Put(nav,button,i*2);
                }
                Ui.Dock(right,Space(nav,0,0,0,7));
                inspect=Scroll(details);
                right.Children.Add(inspect);
                Wave=new StudioWave(audio);
                Wave.Seeked=at=>cursor.Text=StudioTime.Exact(at);
                Wave.Trimmed=(lo,hi)=>Change(p=>{p.Cuts[selected].Start=lo;p.Cuts[selected].End=hi;},null,true);
                Wave.Zoomed=z=>zoom.Text=z.ToString("0.#",Inv)+"×";
                var minus=Small("−",()=>Wave.Magnify(Wave.Scale/2),null,"Zoom out");
                var plus=Small("+",()=>Wave.Magnify(Wave.Scale*2),null,"Zoom in");
                var fit=Small("Fit",Wave.Fit,null,"Fit region");
                var full=Small("1×",()=>Wave.Magnify(1),null,"Full range");
                zoom.MinWidth=30;zoom.TextAlignment=TextAlignment.Center;
                main.Add(left,Split(T("Source waveform",15,Ink,true),Row(minus,Space(zoom,6,0,6),plus,Space(fit,6),Space(full,6))),0);
                main.Add(left,Wave,8);
                main.Add(left,phase,4);
                cursor=Entry("","Cursor in seconds");cursor.MaxLength=14;
                var time=Field(cursor);time.Width=102;time.MinHeight=33;
                Action read=()=>{
                    int pos=ParseFrame(cursor);
                    if(pos>=0&&pos<=audio.Frames)Wave.Seek(pos);
                    else{Wave.Seek(Wave.Frame);Report("Enter a time inside the source.",Gold);}
                };
                cursor.LostKeyboardFocus+=(s,e)=>read();
                cursor.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){read();e.Handled=true;}};
                var snap=Small("Snap",()=>Wave.Seek(audio.Snap(Wave.Frame)),null,"Nearest zero crossing");
                var mark=Small("Marker",AddMark,"pin","Add marker · M");
                var split=Small("Split here",SplitHere,null,"Split at cursor · S",Ink,Bg);
                main.Add(left,Wrap(T("Cursor · s",12,Muted,true),time,snap,mark,split),10);
                main.Add(left,Note("Click to position the cursor. Drag either edge to trim. Scroll to zoom, Shift + scroll to pan.",Muted,12),2);
                main.Add(left,new Border{Height=1,Background=B(Line)},14);
                main.Add(left,Split(T("Running order",15,Ink,true),timing),13);
                timeline.Select=Select;
                main.Add(left,timeline,9);
                up=Small("↑",()=>Move(-1),null,"Move earlier");
                down=Small("↓",()=>Move(1),null,"Move later");
                clone=Small("Duplicate",Duplicate);
                remove=Small("Remove",RemoveCut);
                var single=Small("Hear region",()=>{_=Hear(3);},"phones",null,LilacDim,Lilac);
                main.Add(left,Wrap(up,down,clone,remove,single),9);
                main.Add(left,rows,0);
                main.Add(left,summary,10);
                main.Add(left,Note("S splits. M adds a marker. Alt + arrows reorder. Ctrl + Z undoes.",Muted,12),3);
            }
            int ParseFrame(TextBox field)
            {
                double seconds=Num(field,-1);
                return seconds>=0&&seconds<=audio.Frames/48000d+.000001?(int)Math.Round(seconds*48000):-1;
            }
            void Select(int index)
            {
                if(Working||index<0||index>=Project.Cuts.Count)return;
                selected=index;tab=0;
                Refresh(false,true);
                Wave.Seek((Cut.Start+Cut.End)/2);inspect.ScrollToTop();
                if(Wave.Scale>1)Wave.Fit();
            }
            void Move(int delta){
                int pos=selected+delta;
                if(pos<0||pos>=Project.Cuts.Count)return;
                if(Change(p=>p.Move(selected,pos),pos,true))choices[pos].BringIntoView();
            }
            void Duplicate()
            {
                int pos=selected+1;
                if(Change(p=>p.Cuts.Insert(pos,p.Cuts[selected].Copy()),pos,true))choices[pos].BringIntoView();
            }
            void RemoveCut()
            {
                if(Project.Cuts.Count<2)return;
                if(Change(p=>p.Cuts.RemoveAt(selected),Math.Min(selected,Project.Cuts.Count-2),true))
                    Wave.Seek((Cut.Start+Cut.End)/2);
            }
            void SplitHere()
            {
                if(Change(p=>p.Split(selected,Wave.Frame),selected+1,true)){
                    Wave.Seek((Cut.Start+Cut.End)/2);
                    if(tab!=0){tab=0;Inspector();}
                }
            }
            void AddMark(){
                int at=Wave.Frame;
                int available=1;
                while(Project.Marks.Any(x=>x.Name=="M"+available.ToString("00")))available++;
                if(Project.Marks.All(x=>x.At!=at)&&!Change(p=>p.Mark(at,"M"+available.ToString("00"))))return;
                tab=1;Inspector();
                Report("Markers stay on the source as regions move.",Lilac);
            }
            void Refresh(bool rebuild,bool redraw)
            {
                selected=Math.Min(Project.Cuts.Count-1,Math.Max(0,selected));
                undo.IsEnabled=history.CanUndo;redo.IsEnabled=history.CanRedo;
                up.IsEnabled=selected>0;down.IsEnabled=selected+1<Project.Cuts.Count;
                remove.IsEnabled=Project.Cuts.Count>1;clone.IsEnabled=Project.Cuts.Count<StudioProject.Limit;
                Wave.Bind(Project,selected);timeline.Bind(Project,selected);
                timing.Text=Project.Cuts.Count.ToString("00")+"  ·  "+StudioTime.Label(Project.Total);
                summary.Text=Loc.Text("Markers")+"  "+Project.Marks.Count+"   ·   "+Loc.Text("Stereo width")+"  "+Project.Width+"%";
                var raw=audio.Phase(Cut.Start,Cut.End,false,100);
                var mix=audio.Phase(Cut.Start,Cut.End,Project.Invert,Project.Width);
                bool risk=raw.MonoDb< -6||mix.MonoDb< -6;
                phase.Foreground=B(risk?Gold:Muted);
                phase.Text=Loc.Text("Correlation")+"  "+(raw.Pair?raw.Correlation.ToString("0.00",Inv):"—")+"    ·    "+
                    Loc.Text("Mono change")+"  "+Db(raw.MonoDb)+(risk?"   ·   "+Loc.Text("Phase warning"):"");
                if(rebuild||choices.Count!=Project.Cuts.Count)
                {
                    rows.Children.Clear();names.Clear();times.Clear();choices.Clear();
                    for(int i=0;i<Project.Cuts.Count;i++)
                    {
                        int id=i;
                        var name=Loc.Raw("",14,Ink,true);var duration=Loc.Raw("",13,Muted);
                        var button=Small("",()=>Select(id));
                        button.Height=39;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                        button.Padding=new Thickness(10,0,10,0);
                        button.Content=Split(name,Space(duration,6));
                        names.Add(name);times.Add(duration);choices.Add(button);main.Add(rows,button,4);
                    }
                }
                int t=0;
                for(int i=0;i<choices.Count;i++)
                {
                    var c=Project.Cuts[i];var hit=i==selected;
                    choices[i].Background=B(hit?MintDim:Bg);
                    names[i].Foreground=B(hit?Mint:Ink);
                    names[i].Text=(i+1).ToString("00")+"    "+(String.IsNullOrWhiteSpace(c.Name)?Loc.Text("Region"):c.Name)+(c.Reverse?"  ↶":"");
                    times[i].Text=StudioTime.Label(t)+"   →   "+StudioTime.Label(t+c.WithGap);
                    Ui.Name(choices[i],names[i].Text+"  "+times[i].Text);
                    t+=c.WithGap;
                }
                if(redraw)Inspector();
            }
        }
    }
}
