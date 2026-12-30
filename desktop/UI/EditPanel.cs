using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        static double Num(TextBox t,double fallback)
        {
            double n;
            if(!double.TryParse(t.Text.Trim().Replace(',','.'),NumberStyles.Float,Inv,out n)||double.IsNaN(n)||double.IsInfinity(n))return fallback;
            return n;
        }
        // PCM is stored as interleaved stereo float at 48 kHz. Scan both channels and
        // minimize the distance from a crossing in the dominant channel within 5 ms.
        static double Snap(Pad p,double at)
        {
            int frame=(int)Math.Round(at*48000);
            if(frame<=0||at>=p.Duration)return at;
            int first=Math.Max(0,frame-240),last=Math.Min((int)(p.Duration*48000),frame+241);
            if(last<=first+1)return at;
            using(var br=new BinaryReader(File.OpenRead(p.File)))
            {
                br.BaseStream.Position=first*8L;
                float l=br.ReadSingle(),r=br.ReadSingle();double best=double.MaxValue;
                int index=frame;
                for(int f=first+1;f<last;f++)
                {
                    float nl=br.ReadSingle(),nr=br.ReadSingle();
                    bool left=Math.Abs(nl)+Math.Abs(l)>=Math.Abs(nr)+Math.Abs(r);
                    if((left?nl*l:nr*r)<=0)
                    {
                        double cost=Math.Abs(nl)+Math.Abs(nr)+Math.Abs(l)+Math.Abs(r)+Math.Abs(f-frame)/480.0;
                        if(cost<best){best=cost;index=f;}
                    }
                    l=nl;r=nr;
                }
                return index/48000.0;
            }
        }
        static double[] SilenceRange(Pad p)
        {
            using(var f=File.OpenRead(p.File))
            {
                if(f.Length<8||f.Length>134217728||f.Length%8!=0)return null;
                long start=-1,end=-1;
                byte[] b=new byte[65536];
                long total=f.Length/8;
                double threshold=Math.Max(.0005,Math.Pow(10,(p.PeakDb-42)/20));
                for(long i=0;i<total;)
                {
                    int bytes=f.Read(b,0,b.Length);
                    if(bytes==0||bytes%8!=0)throw new EndOfStreamException();
                    for(int j=0;j<bytes;j+=8,i++)
                    {
                        if(Math.Max(Math.Abs(BitConverter.ToSingle(b,j)),Math.Abs(BitConverter.ToSingle(b,j+4)))<threshold)continue;
                        if(start<0)start=i;
                        end=i+1;
                    }
                }
                if(start<0)return null;
                return new[]{Math.Max(0,start-240)/48000.0,Math.Min(total,end+720)/48000.0};
            }
        }
        void OpenPad(Pad original)
        {
            Pad draft=original.Clone();
            var content=PanelView("Edit sound");
            var name=Entry(draft.Name,"Pad name");name.MaxLength=128;
            var favorite=Switch("Starred",draft.Favorite,v=>draft.Favorite=v);
            var title=Columns(-1,9,119);Put(title,Field(name));Put(title,favorite,2);Add(content,title,1);
            if(draft.Missing)
            {
                Add(content,Note("The source file is missing. Relink it to preview or play.",Gold));
                Add(content,Btn("Relink file",()=>Relink(original),"link"));
            }
            var meta=Note(Time(draft.Duration)+" source   ·   "+draft.PeakDb.ToString("0.#",Inv)+" dBFS peak   ·   "+draft.Loudness.ToString("0.#",Inv)+" LUFS",draft.PeakDb>=0?Gold:Muted,12);
            meta.ToolTip=String.IsNullOrEmpty(draft.Source)?Loc.Text("Local source"):draft.Source;
            Add(content,meta,8);
            var wave=new Waveform(draft,true){Height=95};Add(content,wave,9);
            var start=Entry("","Start in seconds");
            var end=Entry("","End in seconds");
            var selection=T("",12,Mint,true);
            Ui.LiveRegion(selection);
            string startLabel="",endLabel="";
            void ShowCut(){
                start.Text=startLabel=draft.Start.ToString("0.######",Inv);
                double high=draft.End==0?draft.Duration:draft.End;
                end.Text=endLabel=high.ToString("0.######",Inv);
                selection.Foreground=B(Mint);
                double seconds=(high-draft.Start)/Math.Max(.25,draft.Speed);
                selection.Text=seconds<.05?Math.Round((Math.Round(high*Media.Hz)-Math.Round(draft.Start*Media.Hz))/Math.Max(.25,draft.Speed)).ToString(Inv)+" frames selected":Time(seconds)+" selected";
            }
            wave.SelectionChanged+=(low,high)=>{
                draft.Start=low;draft.End=high>=draft.Duration?0:high;ShowCut();
            };
            ShowCut();
            bool SyncCut(){
                // Unchanged labels are display values only. Re-parsing them can
                // move a cut across a sample boundary, even with six decimals.
                double low=start.Text==startLabel?draft.Start:Num(start,double.NaN);
                bool sameEnd=end.Text==endLabel;
                double high=sameEnd?(draft.End==0?draft.Duration:draft.End):Num(end,double.NaN);
                if(!(high<=draft.Duration)||!wave.TrySetCut(low,high)){
                    selection.Text="Select a nonempty audio range.";selection.Foreground=B(Red);
                    Ui.Announce(selection);return false;
                }
                draft.Start=low;
                if(!sameEnd)draft.End=high==draft.Duration?0:high;
                ShowCut();return true;
            }
            foreach(var value in new[]{start,end})
            {
                value.LostKeyboardFocus+=(s,e)=>SyncCut();
                value.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){SyncCut();e.Handled=true;}};
            }
            var leftCol=Columns(-1,9,-1,9,106);Put(leftCol,Labeled("Start · sec",Field(start)));Put(leftCol,Labeled("End · sec",Field(end)),2);
            var zoomButton=Btn("1×",()=>wave.Magnify(wave.Zoom>=16?1:wave.Zoom*2));Loc.Tip(zoomButton,"Zoom in or reset. Scroll over the waveform to zoom, Shift + scroll to pan.");
            wave.ZoomChanged+=z=>{
                var label=z.ToString("0.#",Inv)+"×";
                zoomButton.Content=label;Ui.Name(zoomButton,label);
            };
            Put(leftCol,Col(Label("Zoom"),zoomButton),4);Add(content,leftCol,2);
            var silence=Btn("Trim silence",null);var snap=Btn("Snap",()=>{
                if(!SyncCut())return;
                try {wave.Set(Snap(draft,wave.Low),Snap(draft,wave.High),true);}
                catch(Exception e){Message("Snap unavailable. "+e.Message);}
            });
            Loc.Tip(snap,"Snap trim points to nearby zero crossings");
            silence.Click+=async(s,e)=>{
                if(!SyncCut())return;
                silence.IsEnabled=false;
                try
                {
                    var r=await Task.Run(()=>SilenceRange(draft));
                    if(r==null)Message("No audible region was detected.");else wave.Set(r[0],r[1],true);
                }
                catch(Exception ex){Message("Cannot analyze the file. "+ex.Message);}
                finally{silence.IsEnabled=true;}
            };
            var trimControls=Columns(-1.3,5,-.88,5,-1);
            var full=Btn("Full range",()=>{wave.Set(0,draft.Duration,true);wave.Magnify(1);});
            silence.Padding=snap.Padding=full.Padding=new Thickness(5,0,5,0);
            Put(trimControls,silence);Put(trimControls,snap,2);Put(trimControls,full,4);
            Add(content,trimControls);
            Add(content,selection,7);
            Add(content,Note("Drag either edge to trim. Ctrl-drag moves the whole selection. Loop modes repeat this region.",Muted,12),2);
            var key=BindingButton(draft.Key,"Pad hotkey",k=>draft.Key=k);
            int draftToken=0;
            Func<bool> loops=()=>draft.Mode=="Loop"||draft.Mode=="Hold loop";
            var loopControls=Col(
                Tune("Loop crossfade",0,200,draft.LoopCrossfadeMs,1,Ms,x=>draft.LoopCrossfadeMs=x),
                Note("Preview repeats this selection. Crossfade blends up to half the loop and replaces fades at each repeat.",Muted,12));
            Action loopMode=()=>Ui.Show(loopControls,loops());
            Add(content,Pair(Labeled("Playback",Pick("Playback",Controller.Modes.ToList(),draft.Mode,v=>{
                app.StopDraft(draftToken);draft.Mode=v;loopMode();
            })),Labeled("Hotkey",key)));
            loopMode();Add(content,loopControls);
            var gainSlider=Ui.Range("Gain",-60,12,draft.GainDb,.5,x=>draft.GainDb=x);
            var gain=RangeLabel(gainSlider,"Gain",Db);
            var pan=Tune("Headphone pan",-1,1,draft.Pan,.05,x=>x==0?Loc.Text("Center"):Pct(Math.Abs(x))+(x<0?" L":" R"),x=>draft.Pan=x);
            Add(content,Pair(gain,pan));
            var liveSend=Tune("Live send",0,2,draft.LiveSend,.01,Pct,x=>draft.LiveSend=x);
            var monitorSend=Tune("Headphone send",0,2,draft.MonitorSend,.01,Pct,x=>draft.MonitorSend=x,Lilac);
            Add(content,Pair(liveSend,monitorSend));
            var normalize=Switch("Normalize",draft.Normalize,v=>draft.Normalize=v);
            Action lockMix=()=>gain.IsEnabled=pan.IsEnabled=liveSend.IsEnabled=monitorSend.IsEnabled=normalize.IsEnabled=!draft.VolumeLocked;
            lockMix();
            Add(content,Pair(Switch("Volume lock",draft.VolumeLocked,v=>{draft.VolumeLocked=v;lockMix();}),normalize));
            AddSpeechMatch(content,draft,value=>gainSlider.Value=value);
            Add(content,Note("Preview uses headphone pan and ignores both sends. WAV exports include pan. Volume lock protects levels, pan and normalization.",Muted,12),6);
            Add(content,Pair(Tune("Fade in",0,2000,draft.FadeInMs,1,Ms,x=>draft.FadeInMs=x),Tune("Fade out",0,2000,draft.FadeOutMs,1,Ms,x=>draft.FadeOutMs=x)));
            Add(content,Pair(Switch("Duck for speech",draft.DuckUnderSpeech,v=>draft.DuckUnderSpeech=v),Switch("Reverse",draft.Reverse,v=>draft.Reverse=v)));
            Add(content,Pair(Tune("Speed",.25,4,draft.Speed,.05,x=>x.ToString("0.##",Inv)+"×",x=>{draft.Speed=x;SyncCut();}),Tune("Pitch",-12,12,draft.Pitch,.5,Semitones,x=>draft.Pitch=x)));
            var colors=new UniformGrid{Columns=8};
            var buttons=new List<Button>();
            Action repaint=()=>{
                for(int i=0;i<buttons.Count;i++)
                {
                    bool mark=String.Equals(Palette[i],draft.Color,StringComparison.OrdinalIgnoreCase);
                    buttons[i].Content=mark?(object)Icon("check",MintInk,18):null;
                }
            };
            for(int i=0;i<Palette.Length;i++)
            {
                var shade=Palette[i];
                var pick=Btn("",()=>{draft.Color=shade;repaint();},null,shade,MintInk,"Set color "+shade,7);
                pick.Height=30;pick.MinWidth=25;buttons.Add(pick);colors.Children.Add(Space(pick,3,0,3));
            }
            repaint();Add(content,Labeled("Pad color",colors));
            var shapes=new UniformGrid{Columns=8};
            var choices=new List<Button>();
            Action markArt=()=>{
                for(int i=0;i<choices.Count;i++)choices[i].BorderBrush=B((draft.Artwork<0?(draft.Id-1)%8:draft.Artwork)==i?Mint:Clear);
            };
            for(int i=0;i<8;i++){
                int id=i;var button=Btn("",()=>{draft.Artwork=id;markArt();},null,Tile,Ink,"Print "+(id+1),4);
                button.Content=new Print(i,Ink){Height=22,Width=31};button.MinWidth=25;
                choices.Add(button);shapes.Children.Add(Space(button,2,0,2));
            }
            markArt();Add(content,Labeled("Artwork",shapes));
            Section(content,"Library & performance");
            var tags=Entry(draft.Tags,"Tags");var group=Entry(draft.Group,"Exclusive group");
            Add(content,Pair(Labeled("Board",Pick("Board",app.Boards.ToList(),draft.Board,v=>draft.Board=v)),Labeled("Exclusive group",Field(group))));
            var others=new List<string>{"Mix normally","Mute other pads","Stop other pads"};
            var behavior=Pick("Other pads",others,others[Math.Max(0,Math.Min(2,draft.OtherPads))],v=>draft.OtherPads=others.IndexOf(v));
            var stopGroup=Btn("Stop group",()=>app.StopGroup(original),"stop");
            stopGroup.IsEnabled=!String.IsNullOrWhiteSpace(original.Group);
            Add(content,Pair(Labeled("During playback",behavior),Labeled("Saved group",stopGroup)));
            Add(content,Note("Muted pads keep playing silently and return when this pad ends. Stopped pads stay stopped. A zero live send skips these actions and the scene voice.",Muted,12),6);
            Add(content,Labeled("Tags",Field(tags)));
            var transcript=Entry(draft.Transcript,"Transcript or searchable description");
            transcript.AcceptsReturn=true;transcript.TextWrapping=TextWrapping.Wrap;transcript.Height=64;transcript.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            Add(content,Labeled("Transcript or searchable description",Field(transcript)));
            Add(content,Pair(Tune("Cooldown",0,5000,draft.CooldownMs,25,Ms,x=>draft.CooldownMs=x),Tune("Max copies",1,16,draft.MaxCopies,1,x=>x.ToString("0"),x=>draft.MaxCopies=(int)x)));
            var priorities=new List<string>{"Low","Normal","High"};
            var priority=Pick("Playback priority",priorities,priorities[Math.Max(0,Math.Min(2,draft.Priority))],v=>draft.Priority=priorities.IndexOf(v));
            Add(content,Pair(Labeled("Playback priority",priority),Labeled("At capacity",Switch("Protect",draft.ProtectPlayback,v=>draft.ProtectPlayback=v))));
            Add(content,Note("When all 16 slots are full, new sounds can replace unprotected sounds of equal or lower priority. Group stops and repeat behavior still apply.",Muted,12),6);
            var sceneOptions=new[]{"Keep current voice"}.Concat(Controller.Voices).ToList();
            Add(content,Labeled("Scene voice",Pick("Scene voice",sceneOptions,sceneOptions[Math.Max(0,Math.Min(sceneOptions.Count-1,draft.SceneVoice+1))],x=>draft.SceneVoice=sceneOptions.IndexOf(x)-1)));
            Add(content,Note("Choose a voice to pair it with this sound on a live trigger. Headphone previews only audition the sound.",Muted,12));
            Section(content,"Manage");
            Add(content,Pair(Btn("Duplicate",()=>{app.Duplicate(original);ClosePanel();}),Btn("Relink",()=>Relink(original))));
            Add(content,Pair(Btn("Move earlier",()=>app.Move(original,-1)),Btn("Move later",()=>app.Move(original,1))));
            bool Collect(){
                if(!SyncCut()){Message("Select a nonempty audio range.");return false;}
                draft.Name=name.Text.Trim();
                draft.Tags=tags.Text.Trim();draft.Group=group.Text.Trim();draft.Transcript=transcript.Text.Trim();
                return true;
            }
            Add(content,Btn("Listen as caller",()=>{if(Collect())OpenCaller(draft.Clone());},"phones",LilacDim,Lilac,"Hear the edited sound in a simulated voice call on "+Monitor));
            Add(content,Pair(Btn("Export WAV",()=>{if(Collect())ExportClip(draft.Clone());}),Btn("Remove pad",()=>Remove(original),null,RedDim,Red)));
            var audition=new EditAudition(this,draft,Collect,()=>app.StopDraft(draftToken));
            var preview=Btn("Preview",()=>{
                if(!audition.Active&&app.IsPreview(original)){app.StopPreview();return;}
                audition.Cancel();if(Collect())draftToken=app.PreviewDraft(draft,loops());
            },"phones",LilacDim,Lilac);
            var save=Btn("Save",()=>{
                if(!Collect())return;
                if(String.IsNullOrWhiteSpace(draft.Name)){Message("Choose a name for the pad.");name.Focus();return;}
                if(draft.Duration<=0||wave.High<=wave.Low){Message("Select a nonempty audio range.");return;}
                string conflict=KeyConflict(draft.Key,draft.Id);
                if(conflict!=null){Message("Shortcut already used by "+conflict+". Choose another.");return;}
                if(app.IsPreview(original))app.StopPreview();
                if(!app.TrySavePad(draft))return;
                ClosePanel();RefreshBoard(false);
            },"check",Mint,MintInk);
            bool playing=false;
            panelTick=()=>{
                audition.Tick();
                bool any=app.IsPreview(original),next=any&&!audition.Active;
                if(next!=playing){playing=next;Look(preview,next?"Stop":"Preview",next?"stop":"phones",LilacDim,Lilac);}
                wave.Position(any&&!audition.OriginalActive?app.Progress(original):-1);
            };
            panelCleanup=()=>{audition.Close();app.StopDraft(draftToken);};
            Footer(Col(audition.Controls,Space(Pair(preview,save,7),0,7)));
        }
    }
}
