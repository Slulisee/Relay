using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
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
        string ActiveProfile=>app.ActiveTimbrePath;
        static string QuotePath(string path)
        {
            if(String.IsNullOrWhiteSpace(path)||path.Contains("\""))throw new ArgumentException("Choose a local file.");
            path=Path.GetFullPath(path);
            if(path.StartsWith(@"\\",StringComparison.Ordinal))throw new ArgumentException("Copy the sample to local storage first.");
            return "\""+path+"\"";
        }
        async Task<string> RunTrainer(string args,CancellationToken cancel=default,string workingLibrary=null)
        {
            string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayNeural.exe");
            if(!File.Exists(exe))throw new IOException("RelayNeural.exe is missing from this installation.");
            using(var child=new Process())
            {
                child.StartInfo=new ProcessStartInfo(exe,args){
                    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe),
                    RedirectStandardError=true,RedirectStandardOutput=true
                };
                child.StartInfo.EnvironmentVariables["RELAY_DATA"]=workingLibrary??app.Root;
                child.Start();
                var err=child.StandardError.ReadToEndAsync();var output=child.StandardOutput.ReadToEndAsync();
                int timeout=args.StartsWith("--train ",StringComparison.Ordinal)?120000:15000;
                bool done;
                using(cancel.Register(()=>{try{if(!child.HasExited)child.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}))
                    done=await Task.Run(()=>child.WaitForExit(timeout));
                cancel.ThrowIfCancellationRequested();
                if(!done){child.Kill();throw new TimeoutException("Profile preparation timed out.");}
                string message=(await err).Trim();
                string report=(await output).Trim();
                if(child.ExitCode!=0)throw new IOException(message.Length>0?message:report.Length>0?report:"Could not prepare this profile.");
                return report;
            }
        }
        async Task InstallTimbrePackage(string path,string digest,CancellationToken cancel,string approved){
            cancel.ThrowIfCancellationRequested();
            if(Live.Armed)throw new InvalidOperationException(TimbreDisarm);
            string scratch=Path.Combine(app.Root,"Cache","package-"+Guid.NewGuid().ToString("N"));
            string staged=new TimbreStore(scratch).Active;
            try{
                await RunTrainer("--activate-pack "+QuotePath(path)+" "+digest,cancel,scratch);
                cancel.ThrowIfCancellationRequested();
                await app.InstallTimbreAsync(staged,approved);
            }finally{
                try{
                    File.Delete(staged);
                    Directory.Delete(Path.GetDirectoryName(staged));
                    Directory.Delete(scratch);
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        string ChooseTrainingAudio(string label){
            var dlg=new OpenFileDialog{Title=Loc.Text(label),Filter=AudioFilter};
            return dlg.ShowDialog(this)==true?dlg.FileName:null;
        }
        // Train into an unpublished scratch file. A later arm, panel change or
        // trainer failure cannot silently replace the profile in active use.
        async Task TrainTimbre(string source,string reference,CancellationToken cancel,string approved){
            await app.Offline.Ready(cancel);
            cancel.ThrowIfCancellationRequested();
            if(Live.Armed)throw new InvalidOperationException(TimbreDisarm);
            var dir=Directory.CreateDirectory(Path.Combine(app.Root,"Cache"));
            string scratch=Path.Combine(dir.FullName,"train-"+Guid.NewGuid().ToString("N")+".rvcprofile");
            try{
                await RunTrainer("--train "+QuotePath(source)+" "+QuotePath(reference)+" "+QuotePath(scratch),cancel);
                cancel.ThrowIfCancellationRequested();
                if(Live.Armed)throw new InvalidOperationException(TimbreDisarm);
                await app.InstallTimbreAsync(scratch,approved);
            }finally{if(File.Exists(scratch))File.Delete(scratch);}
        }
        void TrainingPanel(Func<string,bool> confirm,Func<string,string> choose){
            var panel=PanelView("Train my timbre");
            var lifetime=new CancellationTokenSource();
            bool closed=false;
            panelCleanup=()=>{closed=true;lifetime.Cancel();lifetime.Dispose();};
            Add(panel,Note("Use two recordings of the same phrase, 3–120 seconds each. Record your own voice and choose a reference you have permission to use. Avoid music and background effects.",Ink),0);
            string source="",reference="";
            Button Sample(string id,string label,Action<string> assign){
                var button=TimbreButton(id,"Choose audio…");
                Ui.Name(button,label);
                button.Click+=(s,e)=>{
                    var path=choose(label);
                    if(String.IsNullOrEmpty(path))return;
                    assign(path);
                    button.Content=Loc.Raw(Path.GetFileName(path),13);
                    Loc.RawAction(button,Loc.Text(label)+" · "+Path.GetFileName(path),path);
                };
                return button;
            }
            var original=Sample("Source","Source recording",x=>source=x);
            var target=Sample("Reference","Reference recording",x=>reference=x);
            Add(panel,Labeled("Source · original mic",original));
            Add(panel,Labeled("Reference · desired color",target));
            Add(panel,Note("Training runs on this PC and replaces the active profile. Saved copies stay in your library."));
            var note=Note("",Gold);Ui.LiveRegion(note);
            var train=TimbreButton("Train","Train locally",null,Mint,MintInk);
            var back=TimbreButton("Back","My timbres");
            back.Click+=(s,e)=>OpenTraining();
            Footer(Col(note,Space(Pair(back,train,8),0,6)));
            bool armed=false;
            panelTick=()=>{
                if(armed!=Live.Armed){
                    armed=Live.Armed;
                    note.Text=armed?TimbreDisarm:"";
                    note.Foreground=B(Gold);Ui.Announce(note);
                }
                original.IsEnabled=target.IsEnabled=!learning;
                train.IsEnabled=!learning&&!armed;
            };
            train.Click+=async(s,e)=>{
                if(learning||closed||Live.Armed)return;
                if(!File.Exists(source)||!File.Exists(reference)){
                    note.Text="Choose both recordings first.";Ui.Announce(note);return;
                }
                try{
                    learning=true;panelTick();
                    var previous=await app.ListTimbresAsync();
                    if(closed||Live.Armed)return;
                    if(previous.HasActive&&!confirm(Loc.Text(previous.ActiveSaved?"Replace your current My timbre profile?":TimbreReplace)))return;
                    if(closed||Live.Armed)return;
                    note.Text="Preparing your profile locally…";note.Foreground=B(Lilac);Ui.Announce(note);
                    await TrainTimbre(source,reference,lifetime.Token,previous.HasActive?previous.ActiveId:null);
                    if(!closed){learning=false;OpenTraining();}
                }catch(OperationCanceledException){}
                catch(Exception ex){if(!closed){note.Text=ex.GetBaseException().Message;note.Foreground=B(Red);Ui.Announce(note);}}
                finally{learning=false;panelTick?.Invoke();}
            };
            panelTick();
        }
    }
}
