using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        bool learning;
        static string ActiveProfile
        {
            get {
                var root=Environment.GetEnvironmentVariable("RELAY_DATA");
                if(String.IsNullOrWhiteSpace(root))root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Relay");
                return Path.Combine(Path.GetFullPath(root),"Profiles","Active.rvcprofile");
            }
        }
        static string QuotePath(string path)
        {
            if(String.IsNullOrWhiteSpace(path)||path.Contains("\""))throw new ArgumentException("Choose a local file.");
            path=Path.GetFullPath(path);
            if(path.StartsWith(@"\\",StringComparison.Ordinal))throw new ArgumentException("Copy the sample to local storage first.");
            return "\""+path+"\"";
        }
        async Task<string> RunTrainer(string args)
        {
            string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayNeural.exe");
            if(!File.Exists(exe))throw new IOException("RelayNeural.exe is missing from this installation.");
            using(var child=new Process())
            {
                child.StartInfo=new ProcessStartInfo(exe,args){
                    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe),
                    RedirectStandardError=true,RedirectStandardOutput=true
                };
                child.Start();
                var err=child.StandardError.ReadToEndAsync();var output=child.StandardOutput.ReadToEndAsync();
                int timeout=args.StartsWith("--train ",StringComparison.Ordinal)?120000:15000;
                bool done=await Task.Run(()=>child.WaitForExit(timeout));
                if(!done){child.Kill();throw new TimeoutException("Profile preparation timed out.");}
                string message=(await err).Trim();
                string report=(await output).Trim();
                if(child.ExitCode!=0)throw new IOException(message.Length>0?message:report.Length>0?report:"Could not prepare this profile.");
                return report;
            }
        }
        void OpenTraining()
        {
            var panel=PanelView("Train my timbre");
            var lifetime=new System.Threading.CancellationTokenSource();
            panelCleanup=()=>{lifetime.Cancel();lifetime.Dispose();};
            Add(panel,Btn("Voice lab",OpenVoiceLab,"wave",LilacDim,Lilac),0);
            Add(panel,Note("Compare local voices, adjust formants or import a voice package.",Muted,12),5);
            Add(panel,Note("Learn a local voice color from two 3–120 second recordings. Use your own voice as the source, plus a reference you have permission to use. Read the same phrase in both clips with no music or background effects."),0);
            string source="",reference="";
            Func<string,Action<string>,Button> sample=(label,set)=>{
                var b=Btn("Choose audio…",null);
                b.Click+=(s,e)=>{
                    var dlg=new OpenFileDialog{Title=Loc.Text(label),Filter=AudioFilter};
                    if(dlg.ShowDialog(this)!=true)return;
                    set(dlg.FileName);b.Content=Loc.Raw(Path.GetFileName(dlg.FileName),13,Ink);b.ToolTip=dlg.FileName;
                };
                return b;
            };
            Add(panel,Labeled("Source · original mic",sample("Source recording",x=>source=x)));
            Add(panel,Labeled("Reference · desired color",sample("Reference recording",x=>reference=x)));
            var note=Note(File.Exists(ActiveProfile)?"An active profile exists. Export it first to keep a copy.":"No active voice profile.",Muted);
            Add(panel,note);
            var train=Btn("Train locally",null,"wave",Mint,MintInk);
            var load=Btn("Import profile",null);
            var save=Btn("Export profile",null);
            Section(panel,"Profile files");
            Add(panel,Pair(load,save));
            Add(panel,Note("Training and import replace My timbre. The profile stores learned parameters locally. Reselect My timbre after changing it."));
            const string filter="Relay voice profile|*.rvcprofile";
            Func<string,Task> run=async args=>{
                if(learning)return;
                if(File.Exists(ActiveProfile)&&!Confirm("Replace your current My timbre profile?"))return;
                try
                {
                    learning=true;
                    load.IsEnabled=train.IsEnabled=save.IsEnabled=false;
                    note.Text="Preparing your profile locally…";note.Foreground=B(Lilac);
                    Directory.CreateDirectory(Path.GetDirectoryName(ActiveProfile));
                    await app.Offline.Ready(lifetime.Token);
                    var result=await RunTrainer(args);
                    note.Text="Profile ready. Select My timbre in Voice studio.";note.Foreground=B(Mint);
                    note.ToolTip=result;Message(note.Text);
                }
                catch(OperationCanceledException){}
                catch(Exception ex){note.Text=ex.Message;note.Foreground=B(Red);Message(ex.Message);}
                finally{learning=false;load.IsEnabled=train.IsEnabled=true;save.IsEnabled=File.Exists(ActiveProfile);}
            };
            train.Click+=async(s,e)=>{
                if(!File.Exists(source)||!File.Exists(reference)){note.Text="Choose both recordings first.";return;}
                try {await run("--train "+QuotePath(source)+" "+QuotePath(reference)+" "+QuotePath(ActiveProfile));}
                catch(Exception ex){Message(ex.Message);}
            };
            load.Click+=async(s,e)=>{
                var dlg=new OpenFileDialog{Title=Loc.Text("Activate local voice profile"),Filter=filter};
                if(dlg.ShowDialog(this)!=true)return;
                try {await run("--activate "+QuotePath(dlg.FileName));}
                catch(Exception ex){Message(ex.Message);}
            };
            save.Click+=(s,e)=>{
                var dlg=new SaveFileDialog{Title=Loc.Text("Export voice profile"),FileName="My timbre",Filter=filter,DefaultExt=".rvcprofile",AddExtension=true,OverwritePrompt=true};
                if(dlg.ShowDialog(this)!=true)return;
                try {File.Copy(ActiveProfile,dlg.FileName,true);Message("Saved a copy of My timbre.");}
                catch(Exception ex){Message(ex.Message);}
            };
            save.IsEnabled=File.Exists(ActiveProfile)&&!learning;
            train.IsEnabled=load.IsEnabled=!learning;
            Footer(Pair(Btn("Voice studio",OpenStudio),train));
        }
        void LoopbackControls(StackPanel panel)
        {
            Section(panel,"Capture an app");
            Add(panel,Note("Choose a running app. Recording includes its child processes. This creates a draft sound and has no path to the live mic."));
            var selector=Col();int id=0;
            Action refresh=()=>{
                var options=new SortedDictionary<string,int>(StringComparer.OrdinalIgnoreCase);
                int session;
                using(var current=Process.GetCurrentProcess())session=current.SessionId;
                foreach(var proc in Process.GetProcesses())
                using(proc)
                {
                    try
                    {
                        if(proc.MainWindowHandle==IntPtr.Zero||proc.SessionId!=session)continue;
                        var name=proc.ProcessName;
                        if(name.StartsWith("Relay",StringComparison.OrdinalIgnoreCase)||name.StartsWith("voicemeeter",StringComparison.OrdinalIgnoreCase))continue;
                        options[name+"   ·   "+proc.Id]=proc.Id;
                    }
                    catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                }
                id=0;selector.Children.Clear();
                selector.Children.Add(Pick("Application to record",options.Keys.ToList(),"Choose an app…",name=>id=options[name]));
            };
            refresh();
            Add(panel,Split(selector,Space(Btn("",refresh,"undo",Tile,Muted,"Refresh app list"),8)));
            var launch=Btn("Record app",()=>{
                if(Live.Loopback){app.StopLoopback(true);return;}
                if(!app.CanUseMic){Message(Controller.MutedStripNotice);return;}
                if(id==0){Message("Select a running app first.");return;}
                app.StartLoopback(id);
            },"record",RedDim,Red);
            launch.Padding=new Thickness(4,0,4,0);
            var cancel=Btn("Discard",()=>app.StopLoopback(false));
            Add(panel,Pair(launch,cancel));
            bool active=!Live.Loopback;
            panelTick+=()=>{
                launch.IsEnabled=app.CanUseMic&&!Live.Muted&&!app.PreparingCapture&&!app.CheckingMix&&(!Live.Recording||Live.Loopback);
                if(active!=Live.Loopback)
                {
                    active=Live.Loopback;
                    Look(launch,active?(app.ReviewRecording?"Finish & review":"Finish & save"):"Record app",active?"stop":"record",RedDim,Red);
                    cancel.IsEnabled=active;selector.IsEnabled=!active;
                }
            };
        }
    }
}
