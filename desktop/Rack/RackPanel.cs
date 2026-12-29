using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        void OpenRack(){
            var panel=PanelView("Voice rack");
            var note=Note("Clean skips the rack. Pads stay separate.",Muted,12);
            var chain=Note("",Mint,12);
            var editor=Col();
            var bank=Col();
            var applied=Note("",Muted,12);
            var working=new[]{RackPatch.Recipe(0),RackPatch.Recipe(0)};
            bool add=S.RackEnabled,linked=false,closed=false,previewing=false;
            int current=0,id=1;
            var rng=new Random();
            CancellationTokenSource pending=null;
            Action<string,string> report=(s,color)=>{if(!closed){applied.Text=Loc.Text(s);applied.Foreground=B(color);}};
            try{
                if(!String.IsNullOrEmpty(S.RackData))working[0]=RackPatch.Decode(S.RackData);
                working[1]=RackPatch.Decode(working[0].Encode());
            }catch(InvalidDataException ex){report(ex.Message,Gold);}
            var a=Btn("A",null);var b=Btn("B",null);
            var duplicate=Btn("A → B",null);
            var vary=Btn("Vary",null);
            var apply=Btn("Apply",null,null,Mint,MintInk);
            var activate=Btn("Rack only",null,"mic",MintDim,Mint);
            var linkBox=Col();
            Action draw=null,drawBank=null,drawLink=null;
            Func<bool> live=()=>Live.Armed&&Live.Attached&&!Live.Muted&&S.Channel!=0;
            Func<bool> processing=()=>live()&&(Live.Voice==25||(Live.Voice>0&&S.RackEnabled));
            Action commit=()=>{
                S.RackData=working[current].Encode();S.RackEnabled=add;app.ApplySettings();
                report("Rack applied",Mint);
            };
            drawLink=()=>{
                linkBox.Children.Clear();
                var button=Switch("Edit live",linked,value=>{
                    linked=value&&processing();
                    if(linked)commit();
                    drawLink();
                });
                button.IsEnabled=processing();
                Add(linkBox,button,0);
            };
            Action stop=()=>{pending?.Cancel();if(previewing)app.StopPreview();previewing=false;};
            Action changed=()=>{
                stop();
                if(linked&&processing())commit();
                else report("Draft · Apply to save changes",Gold);
            };
            Action redraw=()=>{changed();draw();};
            Action<int> select=index=>{if(index!=current){current=index;redraw();}};
            a.Click+=(s,e)=>select(0);b.Click+=(s,e)=>select(1);
            duplicate.Click+=(s,e)=>{working[1-current]=RackPatch.Decode(working[current].Encode());report("Copied",Mint);};
            vary.Click+=(s,e)=>{working[current].Vary(rng);redraw();};
            apply.Click+=(s,e)=>commit();
            activate.Click+=(s,e)=>{
                if(!live()||!Confirm("Switch the live microphone to this rack without a character voice?"))return;
                commit();app.Voice(25);
            };
            panelCleanup=()=>{closed=true;stop();};
            bool? last=null;
            panelTick=()=>{
                activate.IsEnabled=live();
                bool enabled=processing();
                if(last!=enabled){
                    last=enabled;if(!enabled)linked=false;drawLink();
                }
            };
            Footer(Col(applied,Space(Pair(activate,apply,9),0,7)));
            Add(panel,note,0);
            Add(panel,Pair(Pair(a,b,5),Pair(duplicate,vary,5),7),9);
            var recipes=RackPatch.Recipes.ToList();
            var recipe=Btn("Factory racks",null);
            recipe.Click+=(s,e)=>Pop(recipe,recipes.Select((title,i)=>Item(title,()=>{working[current]=RackPatch.Recipe(i);redraw();})).ToList());
            Add(panel,Pair(recipe,linkBox,9),7);
            Add(panel,chain,9);Add(panel,editor,6);
            draw=()=>{
                var patch=working[current];
                Look(a,"A",null,current==0?MintDim:Tile,current==0?Mint:Ink);
                Look(b,"B",null,current==1?MintDim:Tile,current==1?Mint:Ink);
                Look(duplicate,current==0?"A → B":"B → A",null,Tile,Ink);
                chain.Text=String.Join("  →  ",patch.Rows.Where(r=>r[1]!=0).Select(r=>Loc.Text(RackPatch.Blocks[r[0]].Name)+(r[1]==2?" ◌":"")));
                editor.Children.Clear();
                var row=patch.Node(id);int index=patch.Rows.IndexOf(row);
                var block=RackPatch.Blocks[id];
                var choices=patch.Rows.Select((r,n)=>(n+1).ToString("00")+"   "+(r[1]==0?"○  ":r[1]==2?"◌  ":"●  ")+Loc.Text(RackPatch.Blocks[r[0]].Name)).ToList();
                var choose=Pick("Block",choices,choices[index],label=>{id=patch.Rows[choices.IndexOf(label)][0];draw();});
                var up=Btn("↑",()=>{patch.Move(id,-1);redraw();},null,Tile,Ink,"Move up");
                var down=Btn("↓",()=>{patch.Move(id,1);redraw();},null,Tile,Ink,"Move down");
                Ui.Name(up,"Move up");Ui.Name(down,"Move down");
                up.IsEnabled=index>0;down.IsEnabled=index<choices.Count-1;
                var header=Columns(-1,5,42,5,42);Put(header,choose);Put(header,up,2);Put(header,down,4);
                Add(editor,header,0);
                if(id==0){
                    Add(editor,Note("One source. Move it to choose which blocks run before and after the selected voice.",Muted,12));
                    return;
                }
                var modeNames=new[]{"Off","On","Match"};
                var modes=Columns(-1,5,-1,5,-1);
                for(int i=0;i<3;i++){
                    int mode=i;bool on=row[1]==mode;
                    var btn=Btn(modeNames[i],()=>{row[1]=mode;redraw();},null,on?MintDim:Tile,on?Mint:Ink);
                    Put(modes,btn,i*2);
                }
                Add(editor,modes,7);
                if(row[1]==2)Add(editor,Note("Match bypasses the block at its measured level, within ±9 dB.",Gold,12),6);
                else if(row[1]==0)Add(editor,Note("Off · controls stay stored",Muted,12),6);
                if(id==2)Add(editor,Note("Leave off if your mixer already gates the microphone.",Gold,12),6);
                for(int j=0;j<block.Controls.Length;j++){
                    int k=j+2;var dial=block.Controls[j];
                    Add(editor,Tune(dial.Name,dial.Min,dial.Max,row[k],1,dial.Format,x=>{row[k]=(int)Math.Round(x);changed();}),7);
                }
                Action<int[]> set=values=>{values.CopyTo(row,2);redraw();};
                Add(editor,Labeled("Block presets",Pair(Btn(RackPatch.PresetNames[id,0],()=>set(block.Normal)),
                    Btn(RackPatch.PresetNames[id,1],()=>set(block.Alt)),9)),7);
            };
            draw();panelTick();
            Add(panel,Switch("Use with other voices",add,x=>{add=x;changed();}));
            Add(panel,Note("Rack only always uses this chain. Edit live follows the active voice until you leave this panel.",Muted,12),5);

            var sources=app.Pads.Where(p=>!p.Missing&&Media.Seconds(p)>0&&Media.Seconds(p)<=45&&Media.Seconds(p)*p.Speed<=60)
                .OrderByDescending(p=>p.Id).Take(100).ToList();
            if(sources.Count!=0){
                Section(panel,"Private preview");
                int source=0;
                var names=sources.Select(p=>"#"+p.Id+"   "+p.Name).ToList();
                Add(panel,Pick("Recording",names,names[0],x=>{stop();source=names.IndexOf(x);}),4);
                var play=Btn("Preview rack",null,"phones",LilacDim,Lilac);
                Add(panel,Pair(play,Btn("Stop preview",stop),9),7);
                play.Click+=async(s,e)=>{
                    if(pending!=null||closed)return;
                    if(!Live.Attached){report("Connect a monitor to hear the private preview.",Gold);return;}
                    pending=new CancellationTokenSource();play.IsEnabled=false;
                    try{
                        app.StopPreview();report("Rendering on this PC…",Lilac);
                        var result=await app.RenderRack(sources[source],working[current].Encode(),pending.Token);
                        pending.Token.ThrowIfCancellationRequested();
                        previewing=true;await app.PreviewCaller(result);
                        pending.Token.ThrowIfCancellationRequested();
                        report("Private preview",Mint);
                    }catch(OperationCanceledException){report("Cancelled.",Muted);}
                    catch(Exception ex){report(ex.GetBaseException().Message,Red);}
                    finally{pending.Dispose();pending=null;play.IsEnabled=true;}
                };
            }
            Section(panel,"Saved racks");
            var name=Entry("","Rack name");name.MaxLength=48;
            Add(panel,Labeled("Rack name",Field(name)),4);
            Action<Action> attempt=action=>{try{action();}catch(Exception ex){report(ex.Message,Red);}};
            var save=Btn("Save copy",()=>attempt(()=>{
                string key=name.Text.Trim();
                if(S.RackSets!=null&&S.RackSets.ContainsKey(key)&&!Confirm("Replace this saved rack?"))return;
                app.RememberRack(key,working[current].Encode());drawBank();report("Saved",Mint);
            }));
            var remove=Btn("Delete",()=>attempt(()=>{
                string key=name.Text.Trim();
                if(S.RackSets!=null&&S.RackSets.ContainsKey(key)&&Confirm("Delete this saved rack?")){
                    app.RememberRack(key,null);name.Text="";drawBank();report("Deleted",Mint);
                }
            }));
            Add(panel,Pair(save,remove,9));Add(panel,bank,7);
            drawBank=()=>{
                bank.Children.Clear();
                var saved=S.RackSets??new Dictionary<string,string>();
                foreach(string key in saved.Keys.OrderBy(x=>x).Take(128)){
                    var btn=Btn("",()=>attempt(()=>{working[current]=RackPatch.Decode(saved[key]);name.Text=key;redraw();}));
                    btn.Content=Loc.Raw(key);Ui.Name(btn,key);
                    Add(bank,btn,4);
                }
            };
            drawBank();
            var load=Btn("Import",()=>attempt(()=>{
                var dialog=new OpenFileDialog{Filter="Relay|*.relayrack",CheckFileExists=true};
                if(dialog.ShowDialog(this)!=true)return;
                working[current]=RackPatch.Read(dialog.FileName);redraw();
            }));
            var export=Btn("Export",()=>attempt(()=>{
                var dialog=new SaveFileDialog{Filter="Relay|*.relayrack",DefaultExt=".relayrack",FileName="Voice.relayrack",OverwritePrompt=true};
                if(dialog.ShowDialog(this)!=true)return;
                working[current].Write(dialog.FileName);report("Saved",Mint);
            }));
            Add(panel,Pair(load,export,9));
        }
    }
}
