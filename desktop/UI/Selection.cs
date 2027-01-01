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
        readonly HashSet<int> marked=new HashSet<int>();
        Button selectPads,bulkEdit;
        Border selectionBar;
        TextBlock selectedLabel;
        bool selecting;
        int anchor=-1;
        void BuildSelectionBar()
        {
            selectedLabel=T("Select pads",14,Gold,true);
            Ui.LiveRegion(selectedLabel);
            bulkEdit=Btn("Edit batch",BulkEditor,"edit",GoldDim,Gold);
            var actions=Row(Btn("All",MarkAll),Space(Btn("Clear",()=>{marked.Clear();anchor=-1;SelectionStatus();}),6),
                Space(bulkEdit,6),Space(Btn("Done",()=>SelectionMode(false),"check"),6));
            selectionBar=Box(Split(selectedLabel,actions),Bg,0,0);
            selectionBar.Padding=new Thickness(25,1,25,11);
            Ui.Show(selectionBar,false);Ui.Dock(chrome,selectionBar);
        }
        void SelectionMode(bool on)
        {
            if(compact&&on)return;
            // Done and Escape can hide the control that currently owns focus.
            // Leave the active pad alone when selection ends from the board.
            bool returnFocus=!on&&selectionBar.IsKeyboardFocusWithin;
            selecting=on;anchor=-1;marked.Clear();
            if(on)ReleaseHeld();
            LayoutPanel();Look(selectPads,"","check",on?GoldDim:Tile,on?Gold:Muted);
            SelectionStatus();
            if(returnFocus&&!selectPads.Focus())find.Focus();
        }
        void SelectionStatus()
        {
            string prior=selectedLabel.Text;
            selectedLabel.Text=marked.Count==0?"Select pads · live clicks off":marked.Count+" selected";
            bulkEdit.IsEnabled=marked.Count>0;
            UpdateTiles();
            if(selecting&&prior!=selectedLabel.Text)Ui.Announce(selectedLabel);
        }
        void MarkAll()
        {
            if(!selecting)SelectionMode(true);
            marked.UnionWith(hits.Select(x=>x.Id));anchor=0;SelectionStatus();
        }
        static bool ModifiedSelection(){return (Keyboard.Modifiers&(ModifierKeys.Control|ModifierKeys.Shift))!=0;}
        void Mark(int index,bool range)
        {
            if(index<0||index>=hits.Count)return;
            if(!selecting)SelectionMode(true);
            if(range&&anchor>=0)
            {
                for(int i=Math.Min(index,anchor);i<=Math.Max(index,anchor)&&i<hits.Count;i++)marked.Add(hits[i].Id);
            }
            else
            {
                int id=hits[index].Id;
                if(!marked.Add(id))marked.Remove(id);
                anchor=index;
            }
            SelectionStatus();
        }
        void BulkEditor()
        {
            var picked=hits.Where(x=>marked.Contains(x.Id)).ToList();
            if(picked.Count==0)return;
            var panel=PanelView("Edit "+picked.Count+" pads");
            Add(panel,Note("This batch uses the selection captured when you opened the editor. Ctrl+Z undoes a batch in one step."),0);
            Add(panel,Btn("Match levels",()=>MatchLevels(picked),"wave",Ink,Bg));
            if(picked.Count<=Controller.ReadyLimit)Add(panel,Btn("Keep ready",()=>ChangeReady(picked,true),"pin"));
            if(picked.Count<=64)Add(panel,Btn("Build a scene in board order",()=>OpenSequence(ChainSounds(picked)),"board",LilacDim,Lilac));
            Add(panel,Btn("Export WAV files",()=>ExportMany(picked),"wave"));
            Add(panel,Btn("Export pack…",()=>OpenPackReview(picked),"board"));
            var tags=Entry("","Add tags");tags.MaxLength=200;
            var prefix=Entry("","Add name prefix");prefix.MaxLength=40;
            Add(panel,Pair(Labeled("Add tags",Field(tags)),Labeled("Prefix",Field(prefix))));
            double gain=0;
            Add(panel,Tune("Adjust gain",-18,18,0,.5,Db,x=>gain=x),14);
            if(picked.Any(p=>p.VolumeLocked))Add(panel,Note("Volume-locked pads keep their gain, sends, pan and normalization.",Gold,12),5);
            string unchanged="Keep individual values";
            string board=unchanged,mode=unchanged,favorite=unchanged,normalize=unchanged;
            var on=new List<string>{unchanged,"On","Off"};
            Add(panel,Labeled("Move to board",Pick("Target board",new[]{unchanged}.Concat(app.Boards).ToList(),board,x=>board=x)));
            Add(panel,Labeled("Playback mode",Pick("Playback",new[]{unchanged}.Concat(Controller.Modes).ToList(),mode,x=>mode=x)));
            Add(panel,Pair(Labeled("Starred",Pick("Starred",on,unchanged,x=>favorite=x)),Labeled("Normalize",Pick("Normalize",on,unchanged,x=>normalize=x))));
            string shortcuts=unchanged;
            var keyOptions=new List<string>{unchanged,"Clear bindings"};
            if(picked.Count<=11)keyOptions.Add("Ctrl+Alt+F1 through F"+picked.Count);
            Add(panel,Labeled("Shortcut assignment",Pick("Key sequence",keyOptions,shortcuts,s=>shortcuts=s)));
            Add(panel,Note(picked.Count<=11?"Assign keys in visible order. Conflicts cancel the whole batch.":"Choose 11 or fewer pads for automatic function keys.",Muted,12));
            Section(panel,"Remove from library");
            Add(panel,Btn("Remove "+picked.Count+" pads",()=>{
                if(!Confirm("Remove all "+picked.Count+" selected pads from the library?"))return;
                app.Bulk(new List<Pad>(),picked.Select(x=>x.Id).ToList());
                ClosePanel();SelectionMode(false);RefreshBoard(false);
            },null,RedDim,Red));
            Footer(Btn("Apply to "+picked.Count+" pads",()=>{
                var changing=new HashSet<int>(picked.Select(x=>x.Id));
                var keys=new HashSet<string>(KeysFor(Controls(),S.VoiceKeys).Select(x=>x.Value).Where(x=>!String.IsNullOrWhiteSpace(x)),StringComparer.OrdinalIgnoreCase);
                keys.UnionWith(app.Pads.Where(p=>!changing.Contains(p.Id)&&!String.IsNullOrWhiteSpace(p.Key)).Select(p=>p.Key));
                var updates=new List<Pad>();
                var current=app.Pads.Where(p=>changing.Contains(p.Id)).ToDictionary(x=>x.Id);
                foreach(var old in picked)
                {
                    if(!current.ContainsKey(old.Id)){Message("Selection changed. Reopen the batch.");return;}
                    var p=current[old.Id].Clone();
                    if(board!=unchanged)p.Board=board;
                    if(mode!=unchanged)p.Mode=mode;
                    if(favorite!=unchanged)p.Favorite=favorite=="On";
                    if(!p.VolumeLocked){
                        if(normalize!=unchanged)p.Normalize=normalize=="On";
                        p.GainDb=Math.Max(-60,Math.Min(12,p.GainDb+gain));
                    }
                    if(prefix.Text.Length>0)p.Name=prefix.Text+p.Name;
                    if(!String.IsNullOrWhiteSpace(tags.Text))p.Tags=(p.Tags+" "+tags.Text.Trim()).Trim();
                    if(shortcuts!=unchanged)p.Key=shortcuts=="Clear bindings"?"":"Ctrl+Alt+F"+(updates.Count+1);
                    if(!String.IsNullOrWhiteSpace(p.Key)&&!keys.Add(p.Key)){Message("Shortcut conflict · "+p.Key);return;}
                    if(p.Name.Length>128||p.Tags.Length>1024){Message("A name or tag list is too long. Use a shorter value.");return;}
                    updates.Add(p);
                }
                app.Bulk(updates,new List<int>());
                ClosePanel();SelectionMode(false);RefreshBoard(false);
            },"check",Mint,MintInk));
        }
        void OpenGuide()
        {
            var panel=PanelView("Quick guide");
            Add(panel,Note("One button sends a sound. The separate headphones icon auditions it locally. Relay starts disarmed. A disconnected route never queues a send.",Mint),0);
            Add(panel,Btn("Soundcheck",OpenSoundcheck,"phones",LilacDim,Lilac));
            Add(panel,Pair(Btn("Audio setup",OpenRoutes,"link"),Btn("Hotkeys",OpenHotkeys,"tune")));
            Add(panel,Pair(Btn("Voice studio",OpenStudio,"wave"),Btn("Scenes",OpenScenes,"board")));
            Add(panel,Btn("Search handbook",OpenManual,"search",Ink,Bg));
            Section(panel,"First connection");
            Add(panel,Note("Potato users can keep Voicemeeter Out B1 selected. Connect while your mic alone feeds B1, with headphones on A1. Check the mic channel before switching voices."));
            Add(panel,Note("Without Potato, select Windows audio and choose a microphone and monitor. A virtual cable playback endpoint can send the mix to its paired recording endpoint in chat. Choose no output to rehearse locally."));
            Section(panel,"Keyboard");
            string[,] shortcuts={
                {"Ctrl+K","Search all boards"},{"Down","Focus the first search result"},{"Arrow keys","Move between pads"},
                {"Home / End","First or last pad"},{"PgUp / PgDn","Move one page of pads"},
                {"Space","Preview the focused pad"},{"Enter","Perform or select the focused pad"},{"F2","Edit the focused pad"},
                {"Shift+F10","Open pad menu"},
                {"Ctrl+O / Ctrl+V","Import files / paste copied files"},{"Ctrl+click","Select multiple pads"},
                {"Shift+click","Select a range"},{"Ctrl+A","Select search results"},{"Ctrl+Z","Undo a library change"},
                {"Ctrl+J","Now playing"},{"Ctrl+M","Toggle the compact board"},{"Esc","Close a panel, selection or preview"},{"F1","Open this guide"}
            };
            for(int i=0;i<shortcuts.GetLength(0);i++)
            {
                var g=Columns(114,-1);
                Put(g,T(shortcuts[i,0],13,Lilac,true));Put(g,Note(shortcuts[i,1]));
                Add(panel,g,6);
            }
            Section(panel,"Search and edit");
            Add(panel,Note("Try tag:effect <3s, key:F8, loop:true or board:\"Sound FX\". Right-click a sound to edit it or assign MIDI. Drag to reorder within a board. Favorite sounds have priority in compact view."));
            Add(panel,Note("In Edit sound, drag a trim handle or enter seconds directly. Wheel zooms, Shift + wheel pans, Ctrl-drag moves the whole selection. Arrow keys move the start, Shift moves the end, and Ctrl uses fine adjustments."));
            Section(panel,"Quick recovery");
            Add(panel,Note("Stop sounds ends clips. Clean restores your original voice. Mute silences the app return while the engine is attached. For privacy, use a physical mute or the mixer master mute."));
            Add(panel,Note("If a listener misses a sound, check push-to-talk, input sensitivity, noise suppression and the mic selected in the receiving app. Keep monitor audio out of the microphone path."));
        }
    }
}
