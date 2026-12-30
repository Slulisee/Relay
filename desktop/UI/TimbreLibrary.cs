using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using Microsoft.Win32;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        const string TimbreDisarm="Disarm live output to train, import or preview.";
        const string TimbreReplace="Replace the unsaved active profile? Save a copy first to keep it.";
        const string TimbreReady="Profile active. Select My timbre in Voice studio to use it.";
        const string TimbreFilter="Relay voice profile|*.rvcprofile";
        static Button TimbreButton(string key,string label,string icon=null,string bg=Tile,string fg=Ink){
            var button=Btn(label,null,icon,bg,fg);
            button.Padding=new Thickness(7,0,7,0);
            AutomationProperties.SetAutomationId(button,"Timbre"+key);
            return button;
        }
        static ListBox TimbreListBox(string key,string label){
            var list=new ListBox{BorderThickness=new Thickness(0),Background=B(Bg),Foreground=B(Ink),FontSize=14,
                SelectionMode=System.Windows.Controls.SelectionMode.Single,HorizontalContentAlignment=HorizontalAlignment.Stretch,MaxHeight=128};
            Ui.Name(list,label);AutomationProperties.SetAutomationId(list,"Timbre"+key);
            ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);
            VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
            var style=new Style(typeof(ListBoxItem));
            style.Setters.Add(new Setter(Control.TemplateProperty,XamlReader.Parse(
                @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ListBoxItem'>
                    <Grid Height='40' Background='{TemplateBinding Background}'>
                      <Border x:Name='Hover' Background='Transparent'/>
                      <Border BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='3,0,0,0' Padding='10,0'>
                        <ContentPresenter VerticalAlignment='Center'/>
                      </Border>
                      <Border x:Name='Focus' IsHitTestVisible='False' BorderThickness='2'/>
                    </Grid>
                    <ControlTemplate.Triggers>
                      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Hover' Property='Background' Value='#16898989'/></Trigger>
                      <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Focus' Property='BorderBrush' Value='{DynamicResource {x:Static SystemColors.HighlightBrushKey}}'/></Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>")));
            // WPF freezes style values. Never let the shared theme brushes
            // become read-only when this panel first displays a selected row.
            style.Setters.Add(new Setter(Control.BackgroundProperty,System.Windows.Media.Brushes.Transparent));
            style.Setters.Add(new Setter(Control.BorderBrushProperty,System.Windows.Media.Brushes.Transparent));
            var selection=new Trigger{Property=ListBoxItem.IsSelectedProperty,Value=true};
            selection.Setters.Add(new Setter(Control.BackgroundProperty,B(LilacDim).Clone()));
            selection.Setters.Add(new Setter(Control.BorderBrushProperty,B(Lilac).Clone()));
            style.Triggers.Add(selection);list.ItemContainerStyle=style;
            return list;
        }
        bool ConfirmTimbre(string localized){
            return MessageBox.Show(this,localized,"Relay",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK;
        }
        string ImportTimbreFile(){
            var dlg=new OpenFileDialog{Title=Loc.Text("Activate local voice profile"),Filter=TimbreFilter};
            return dlg.ShowDialog(this)==true?dlg.FileName:null;
        }
        string ExportTimbreFile(string label){
            var invalid=Path.GetInvalidFileNameChars();
            var dlg=new SaveFileDialog{Title=Loc.Text("Export voice profile"),Filter=TimbreFilter,
                FileName=new string(label.Select(x=>invalid.Contains(x)?'_':x).ToArray())+".rvcprofile",
                DefaultExt=".rvcprofile",AddExtension=true,OverwritePrompt=true};
            return dlg.ShowDialog(this)==true?dlg.FileName:null;
        }
        void OpenTraining(){ShowTimbres(null);}
        void ShowTimbres(string selected){
            TimbrePanel(selected,ConfirmTimbre,ImportTimbreFile,ExportTimbreFile);
        }
        void TimbrePanel(string requested,Func<string,bool> confirm,Func<string> importFile,Func<string,string> exportFile){
            var panel=PanelView("My timbres");
            bool closed=false,busy=false,editing=false,refreshing=false;
            panelCleanup=()=>closed=true;
            TimbreList snapshot=null;
            TimbreEntry selected=null,renameTarget=null;
            var active=Loc.Raw("",19,Ink,true);
            AutomationProperties.SetAutomationId(active,"TimbreActiveName");
            var activeTag=T("Active profile",12,Mint,true);
            var save=TimbreButton("SaveCopy","Save a copy",null,MintDim,Mint);
            var activeExport=TimbreButton("ExportActive","Export active profile");
            var activeBlock=Col(activeTag,Space(active,0,2));
            Add(panel,Split(activeBlock,Space(save,8)),2);
            var hint=Note("",Muted,12);
            Add(panel,hint,5);
            var warning=Note("",Gold,12);
            Add(panel,warning,6);

            var editor=Col();
            var nameLabel=Label("Profile name");
            var name=Entry("","Profile name");name.MaxLength=48;
            AutomationProperties.SetAutomationId(name,"TimbreName");
            var cancel=TimbreButton("Cancel","Cancel");
            var commit=TimbreButton("Commit","Save",null,Mint,MintInk);
            Add(editor,nameLabel,0);Add(editor,Field(name),0);Add(editor,Pair(cancel,commit,8),8);
            Add(panel,editor,8);
            var start=Col();
            Add(panel,start,7);

            var group=Col();
            var list=TimbreListBox("Saved","Saved timbres");
            var total=T("",13,Muted,true);
            Add(group,new Border{Height=1,Background=B(Line)},0);
            Add(group,Split(T("Saved timbres",15,Ink,true),total),13);
            Add(group,Box(list,Bg,2,7,Line),8);
            var preview=TimbreButton("Preview","Preview","phones",LilacDim,Lilac);
            var activate=TimbreButton("Activate","Activate",null,Mint,MintInk);
            var live=TimbreButton("UseLive","Use live","mic",GoldDim,Gold);
            var mode=new Grid();mode.Children.Add(activate);mode.Children.Add(live);
            Add(group,Pair(preview,mode,8),8);
            var rename=TimbreButton("Rename","Rename",null,Clear);
            var export=TimbreButton("Export","Export",null,Clear);
            var remove=TimbreButton("Remove","Remove",null,Clear,Red);
            var operations=Columns(-1,-1,-1);
            Put(operations,rename);Put(operations,export,1);Put(operations,remove,2);
            Add(group,operations,3);
            Add(panel,group,15);
            var links=Pair(Btn("Voice studio",OpenStudio),Btn("Voice lab",OpenVoiceLab),8);
            var empty=Col();
            Section(empty,"Saved timbres");
            Add(empty,Note("Save a named copy to preview it privately with a pad. You can compare timbres without changing the active profile."),6);
            Add(panel,empty,0);Add(panel,activeExport,10);
            var guide=Note("Use Voice studio for live effects or Voice lab to compare recordings.",Muted,12);
            Add(panel,guide,13);
            Add(panel,links,8);

            var train=TimbreButton("New","Train my timbre");
            var load=TimbreButton("Import","Import profile");
            var note=Note("",Muted,12);Ui.LiveRegion(note);
            AutomationProperties.SetAutomationId(note,"TimbreStatus");
            var footerButtons=Pair(train,load,8);
            var footer=Col(note,Space(footerButtons,0,6));
            Footer(footer);
            void Report(string message,string color){
                if(closed)return;
                note.Text=message;note.Foreground=B(color);
                Ui.Show(note,message.Length!=0);Ui.Announce(note);
            }
            void Update(){
                bool idle=!busy&&!learning&&snapshot!=null;
                bool chosen=idle&&selected!=null;
                bool armed=Live.Armed;
                bool hasActive=snapshot!=null&&!String.IsNullOrEmpty(snapshot.ActiveId);
                bool first=snapshot!=null&&snapshot.Items.Length==0;
                Ui.Show(save,hasActive&&!snapshot.ActiveSaved&&!editing);
                Ui.Show(activeExport,hasActive&&!snapshot.ActiveSaved&&!editing);
                Ui.Show(group,snapshot!=null&&snapshot.Items.Length!=0&&!editing);
                Ui.Show(start,first&&!editing);Ui.Show(empty,first&&!editing);Ui.Show(guide,first&&!editing);
                Ui.Show(editor,editing);Ui.Show(links,!editing);Ui.Show(footerButtons,!editing);
                Ui.Show(warning,snapshot!=null&&snapshot.Damaged>0&&!editing);
                Ui.Show(activate,!armed);Ui.Show(live,armed);
                list.IsEnabled=save.IsEnabled=activeExport.IsEnabled=idle;
                rename.IsEnabled=export.IsEnabled=remove.IsEnabled=chosen;
                preview.IsEnabled=chosen&&!armed;
                activate.IsEnabled=chosen&&!armed&&selected.Id!=snapshot.ActiveId;
                live.IsEnabled=chosen&&app.CanUseLiveTimbre;
                load.IsEnabled=train.IsEnabled=idle&&!armed;
                cancel.IsEnabled=name.IsEnabled=idle;
                commit.IsEnabled=idle&&!String.IsNullOrWhiteSpace(name.Text)&&name.Text.Trim()!=renameTarget?.Name;
            }
            void Display(TimbreList next,string id){
                snapshot=next;
                var match=next.Items.FirstOrDefault(x=>x.Id==next.ActiveId);
                active.Text=match?.Name??Loc.Text(!next.HasActive?"No active voice profile.":
                    String.IsNullOrEmpty(next.ActiveId)?"Unreadable profile":"Unsaved profile");
                active.ToolTip=active.Text;
                hint.Text=!next.HasActive?"Train or import a profile to get started.":String.IsNullOrEmpty(next.ActiveId)?
                    "Import a valid profile or activate a saved copy.":next.ActiveSaved?
                    "Selecting a saved timbre leaves the active profile unchanged.":"Save this profile before replacing it.";
                warning.Text="Unreadable profiles were skipped. Import a valid copy to restore one.";
                var location=next.Items.Length==0?start:footer;
                if(footerButtons.Parent!=location){
                    ((StackPanel)footerButtons.Parent).Children.Remove(footerButtons);
                    location.Children.Add(footerButtons);
                }
                Look(train,"Train my timbre",null,next.Items.Length==0&&!next.HasActive?Mint:Tile,next.Items.Length==0&&!next.HasActive?MintInk:Ink);
                total.Text=next.Items.Length.ToString(Inv);
                refreshing=true;
                list.Items.Clear();
                foreach(var entry in next.Items){
                    bool current=entry.Id==next.ActiveId;
                    var label=Loc.Raw(entry.Name,14,Ink,current);
                    var row=new ListBoxItem{Tag=entry,Content=current?Split(label,Space(T("Active",12,Mint,true),8)):(UIElement)label};
                    TextSearch.SetText(row,entry.Name);
                    Loc.RawAction(row,entry.Name+(current?" · "+Loc.Text("Active"):""),entry.Name);
                    list.Items.Add(row);
                }
                int idx=Array.FindIndex(next.Items,x=>x.Id==id);
                if(idx<0)idx=Array.FindIndex(next.Items,x=>x.Id==next.ActiveId);
                list.SelectedIndex=next.Items.Length==0?-1:Math.Max(0,idx);
                selected=(list.SelectedItem as ListBoxItem)?.Tag as TimbreEntry;
                if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
                refreshing=editing=false;renameTarget=null;Update();
            }
            list.SelectionChanged+=(s,e)=>{
                if(refreshing)return;
                selected=(list.SelectedItem as ListBoxItem)?.Tag as TimbreEntry;
                Report(Live.Armed?TimbreDisarm:"",Gold);Update();
            };
            async Task Work(Func<Task> action,string success="",string progress=""){
                if(closed||busy||learning)return;
                busy=true;Update();Report(progress,Lilac);
                try{await action();if(!closed)Report(success,Mint);}
                catch(OperationCanceledException){}
                catch(Exception ex){
                    // A second operation or external replacement may have
                    // changed the active file since the confirmation opened.
                    if(!closed&&!editing&&snapshot!=null){
                        try{await Refresh(selected?.Id);}
                        catch(Exception failure){Report(failure.GetBaseException().Message,Red);return;}
                    }
                    Report(ex.GetBaseException().Message,Red);
                }
                finally{busy=false;if(!closed)Update();}
            }
            async Task Refresh(string id){
                var next=await app.ListTimbresAsync();
                if(!closed)Display(next,id);
            }
            void Edit(TimbreEntry entry){
                renameTarget=entry;editing=true;
                nameLabel.Text=entry==null?"Profile name":"Rename saved timbre";
                name.Text=entry?.Name??"";
                Report("",Muted);Update();name.Focus();name.SelectAll();
            }
            save.Click+=(s,e)=>Edit(null);rename.Click+=(s,e)=>Edit(selected);
            name.TextChanged+=(s,e)=>Update();
            cancel.Click+=(s,e)=>{
                editing=false;Report("",Muted);Update();
                (renameTarget==null?save:rename).Focus();renameTarget=null;
            };
            commit.Click+=async(s,e)=>{
                string text=name.Text.Trim();
                var old=renameTarget;
                await Work(async()=>{
                    if(old!=null)await app.RenameTimbreAsync(old.Id,text);
                    var id=old?.Id??(await app.SaveTimbreAsync(text)).Id;
                    await Refresh(id);
                },old==null?"Timbre saved.":"Timbre renamed.");
                if(!closed&&!editing)list.Focus();
            };
            async Task Export(string id,string label){
                string path=exportFile(label);
                if(!String.IsNullOrEmpty(path))await Work(()=>app.ExportTimbreAsync(id,path),"Profile exported.");
            }
            export.Click+=async(s,e)=>await Export(selected.Id,selected.Name);
            activeExport.Click+=async(s,e)=>await Export(snapshot.ActiveId,Loc.Text("My timbre"));
            remove.Click+=async(s,e)=>{
                var item=selected;
                if(!confirm(Loc.ActionLabel("Remove “{0}” from saved timbres? The active profile stays in place.",item.Name)))return;
                await Work(async()=>{await app.RemoveTimbreAsync(item.Id);await Refresh(null);},"Saved copy removed.");
            };
            bool AllowReplace(out string approved){
                approved=snapshot.HasActive&&!snapshot.ActiveSaved?snapshot.ActiveId:null;
                return approved==null||confirm(Loc.Text(approved==""?"Replace the unreadable profile?":TimbreReplace));
            }
            activate.Click+=async(s,e)=>{
                var item=selected;
                string approved;
                if(Live.Armed||!AllowReplace(out approved)||Live.Armed)return;
                await Work(async()=>{await app.ActivateTimbreAsync(item.Id,approved);await Refresh(item.Id);},TimbreReady);
            };
            live.Click+=async(s,e)=>{
                var item=selected;
                string approved=null;
                if(!app.CanUseLiveTimbre||item.Id!=snapshot.ActiveId&&!AllowReplace(out approved))return;
                if(!confirm(Loc.ActionLabel("Use “{0}” live now? This changes the voice others hear.",item.Name))||!app.CanUseLiveTimbre)return;
                await Work(async()=>{
                    bool applied=await app.UseLiveTimbreAsync(item.Id,approved);
                    await Refresh(item.Id);
                    if(!applied)throw new InvalidOperationException("Live switch did not complete. Check the current voice.");
                },"Live voice switched.");
            };
            preview.Click+=(s,e)=>{if(!Live.Armed&&selected!=null)TimbrePreview(selected);};
            train.Click+=(s,e)=>{if(!Live.Armed)TrainingPanel(confirm,ChooseTrainingAudio);};
            load.Click+=async(s,e)=>{
                if(Live.Armed)return;
                string path=importFile();
                string approved;
                if(String.IsNullOrEmpty(path)||Live.Armed||!AllowReplace(out approved)||Live.Armed)return;
                await Work(async()=>{await app.InstallTimbreAsync(path,approved);await Refresh(null);},TimbreReady,"Preparing your profile locally…");
            };
            bool wasArmed=Live.Armed,wasReady=app.CanUseLiveTimbre,waiting=learning;
            panelTick=()=>{
                if(waiting&&!learning){waiting=false;_ = Work(()=>Refresh(requested));}
                if(wasArmed==Live.Armed&&wasReady==app.CanUseLiveTimbre)return;
                wasArmed=Live.Armed;wasReady=app.CanUseLiveTimbre;
                if(!busy)Report(wasArmed?TimbreDisarm:"",Gold);
                Update();
            };
            Update();
            if(!waiting)_ = Work(()=>Refresh(requested),Live.Armed?TimbreDisarm:"");
        }
    }
}
