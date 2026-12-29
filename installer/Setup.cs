using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RelaySetup
{
    internal static class Install
    {
        static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        static readonly string Root=Path.Combine(Local,"Programs","Relay");
        const string Key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Slulisee.Relay";
        static readonly string Menu=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Relay.lnk");
        static readonly string Desktop=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Relay.lnk");
        const string Version="0.1.0";
        static readonly string[] Names={"Relay.exe","RelayVst.exe","LICENSE-Steinberg.txt","RelayEngine.exe","RelayNeural.exe","RelayCodec.exe","RelayCapture.exe","Relay.ico","README.md","LICENSE","NOTICE.md","Handbook.md","RelaySetup.exe"};
        static readonly string Me=Assembly.GetExecutingAssembly().Location;
        const string Marker=".relay-install";
        static void ValidateFolder(string dir){
            var parent=new DirectoryInfo(dir);
            if(parent.Exists&&parent.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException("Please choose an installation folder without links.");
            if(!parent.Exists)return;
            if(!File.Exists(Path.Combine(dir,Marker))&&Names.Any(n=>File.Exists(Path.Combine(dir,n))))
                throw new IOException("Another installation is using the Relay folder. Move that copy before installing.");
            foreach(var path in Names.Concat(new[]{Marker}).Select(x=>Path.Combine(dir,x)))
                if(File.Exists(path)&&File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new IOException("Cannot update a linked file.");
        }
        static void Extract(string stage){
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload"))
            using(var zip=new ZipArchive(src,ZipArchiveMode.Read)){
                var remaining=new HashSet<string>(Names.Where(n=>n!="RelaySetup.exe"),StringComparer.Ordinal);
                foreach(var e in zip.Entries){
                    if(!remaining.Remove(e.FullName)||e.Length<=0)throw new IOException("Installer package is invalid.");
                    using(var input=e.Open())using(var outFile=File.Open(Path.Combine(stage,e.FullName),FileMode.CreateNew,FileAccess.Write))input.CopyTo(outFile);
                }
                if(remaining.Count!=0)throw new IOException("Missing Relay components.");
            }
            File.Copy(Me,Path.Combine(stage,"RelaySetup.exe"));
            File.WriteAllText(Path.Combine(stage,Marker),Version);
        }
        static void Shortcut(string dir,string path,bool remove){
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            var exe=Path.Combine(dir,"Relay.exe");
            if(File.Exists(path)){
                dynamic existing=shell.CreateShortcut(path);
                if(!String.Equals((string)existing.TargetPath,exe,StringComparison.OrdinalIgnoreCase))return;
                if(remove){File.Delete(path);return;}
            }
            if(remove)return;
            dynamic link=shell.CreateShortcut(path);
            link.TargetPath=exe;link.WorkingDirectory=dir;link.Description="Relay soundboard and voice changer";
            link.IconLocation=exe+",0";link.Save();
        }
        static void Setup(string dir,bool desktop,bool isolated=false){
            ValidateFolder(dir);
            Directory.CreateDirectory(dir);
            var stage=Path.Combine(dir,"stage-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            var applied=new List<string>();
            bool completed=false;
            try{
                Extract(stage);
                foreach(string n in Names.Concat(new[]{Marker})){
                    var src=Path.Combine(stage,n);var dest=Path.Combine(dir,n);
                    if(File.Exists(dest))File.Replace(src,dest,src+".bak");else File.Move(src,dest);
                    applied.Add(n);
                }
                if(isolated){Shortcut(dir,Path.Combine(dir,"test.lnk"),false);completed=true;return;}
                Directory.CreateDirectory(Path.GetDirectoryName(Menu));
                Shortcut(dir,Menu,false);if(desktop)Shortcut(dir,Desktop,false);
                using(var reg=Registry.CurrentUser.CreateSubKey(Key)){
                    reg.SetValue("DisplayName","Relay · Soundboard & Voice Changer");
                    reg.SetValue("DisplayIcon",Path.Combine(dir,"Relay.exe"));
                    reg.SetValue("InstallLocation",dir);
                    reg.SetValue("Publisher","Slulisee");
                    reg.SetValue("DisplayVersion",Version);
                    reg.SetValue("URLInfoAbout","https://github.com/Slulisee/Relay");
                    reg.SetValue("NoModify",1);reg.SetValue("NoRepair",1);
                    reg.SetValue("UninstallString","\""+Path.Combine(dir,"RelaySetup.exe")+"\" /uninstall");
                }
                completed=true;
            }catch{
                foreach(var n in applied.AsEnumerable().Reverse()){
                    string prev=Path.Combine(stage,n+".bak"),dest=Path.Combine(dir,n);
                    if(File.Exists(prev))File.Replace(prev,dest,null);else if(File.Exists(dest))File.Delete(dest);
                }
                throw;
            }finally{
                foreach(string n in Names.Concat(new[]{Marker})){
                    string f=Path.Combine(stage,n);if(File.Exists(f))File.Delete(f);
                    if(completed&&File.Exists(f+".bak"))File.Delete(f+".bak");
                }
                if(!Directory.EnumerateFileSystemEntries(stage).Any())Directory.Delete(stage,false);
            }
        }
        static void Remove(string dir,bool isolated=false){
            ValidateFolder(dir);
            if(!File.Exists(Path.Combine(dir,Marker)))throw new IOException("Relay installation not found.");
            if(!isolated){
                Shortcut(dir,Menu,true);Shortcut(dir,Desktop,true);
            }else Shortcut(dir,Path.Combine(dir,"test.lnk"),true);
            foreach(string n in Names.Concat(new[]{Marker})){
                string path=Path.Combine(dir,n);
                if(File.Exists(path))File.Delete(path);
            }
            if(!isolated)Registry.CurrentUser.DeleteSubKey(Key,false);
            if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);
        }
        static int SelfTest(){
            string dir=Path.Combine(Path.GetTempPath(),"RelayTest-"+Guid.NewGuid().ToString("N"));
            try{
                Setup(dir,true,true);
                string other=Path.Combine(dir,"user-note.txt");File.WriteAllText(other,"preserve");
                Setup(dir,true,true);
                foreach(string n in Names.Concat(new[]{"test.lnk",Marker}))if(!File.Exists(Path.Combine(dir,n)))return 5;
                Remove(dir,true);
                if(Directory.GetFiles(dir).Length!=1||File.ReadAllText(other)!="preserve")return 6;
                File.Delete(other);Directory.Delete(dir,false);return 0;
            }catch(Exception e){Trace.WriteLine(e);return 7;}
        }
        static bool Running(){
            foreach(var name in new[]{"Relay","RelayEngine","RelayNeural","RelayCapture"}){
                foreach(var p in Process.GetProcessesByName(name)){
                    try{using(p){if(!p.HasExited&&p.SessionId==Process.GetCurrentProcess().SessionId)return true;}}catch(InvalidOperationException){}
                }
            }
            return false;
        }
        static void Guard(){
            if(!Environment.Is64BitOperatingSystem)throw new PlatformNotSupportedException("Relay needs 64-bit Windows.");
            if(Running())throw new IOException("Close Relay and its tray icon before continuing.");
        }
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [STAThread] public static int Main(string[] args){
            try{
                if(args.Length==1&&args[0]=="/test")return SelfTest();
                try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
                Application.EnableVisualStyles();
                if(args.Length==2&&args[0]=="/finish-remove"){
                    int pid=int.Parse(args[1]);
                    try{using(var p=Process.GetProcessById(pid))if(!p.WaitForExit(6000))throw new IOException("Close the uninstaller first.");}
                    catch(ArgumentException){}
                    Guard();Remove(Root);
                    MessageBox.Show("Relay was removed. Your library remains in "+Path.Combine(Local,"Relay")+".","Relay");
                    return 0;
                }
                if(args.Length==1&&args[0]=="/uninstall"){
                    if(MessageBox.Show("Remove Relay from this Windows account? Your sounds, settings and profiles will be kept.","Relay",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return 0;
                    Guard();
                    var helper=Path.Combine(Path.GetTempPath(),"RelayRemove-"+Guid.NewGuid().ToString("N")+".exe");
                    File.Copy(Me,helper);
                    Process.Start(new ProcessStartInfo(helper,"/finish-remove "+Process.GetCurrentProcess().Id){UseShellExecute=false});
                    return 0;
                }
                var form=new Form{Text="Relay Setup",ClientSize=new Size(525,345),Font=new Font("Segoe UI",10),
                    BackColor=Color.FromArgb(34,35,32),ForeColor=Color.White,FormBorderStyle=FormBorderStyle.FixedDialog,
                    MaximizeBox=false,MinimizeBox=false,StartPosition=FormStartPosition.CenterScreen,Icon=Icon.ExtractAssociatedIcon(Me),AutoScaleMode=AutoScaleMode.Dpi};
                bool installed=File.Exists(Path.Combine(Root,Marker));
                form.Controls.Add(new Label{Text="Relay",Font=new Font("Segoe UI",24,FontStyle.Bold),Location=new Point(24,18),AutoSize=true});
                form.Controls.Add(new Label{Text="Soundboard and live voice changer   /   Windows x64",ForeColor=Color.FromArgb(255,127,82),Location=new Point(29,72),AutoSize=true});
                form.Controls.Add(new Label{Text="Installs for your account. No driver or mixer settings will change.\n"+Root,Location=new Point(29,112),Size=new Size(462,67),AutoEllipsis=true});
                var shortcut=new CheckBox{Text="Add a desktop shortcut",Location=new Point(29,183),AutoSize=true};
                var launch=new CheckBox{Text="Open Relay after setup",Checked=true,Location=new Point(29,215),AutoSize=true};
                var go=new Button{Text=installed?"Update Relay":"Install Relay",Size=new Size(160,44),Location=new Point(330,271),
                    FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(255,127,82),ForeColor=Color.FromArgb(27,28,26)};
                var cancel=new Button{Text="Cancel",FlatStyle=FlatStyle.Flat,Size=new Size(110,44),Location=new Point(201,271)};
                form.Controls.AddRange(new Control[]{shortcut,launch,go,cancel});
                form.AcceptButton=go;form.CancelButton=cancel;
                cancel.Click+=(s,e)=>form.Close();
                go.Click+=(s,e)=>{
                    try{
                        go.Enabled=false;Guard();Setup(Root,shortcut.Checked);
                        if(launch.Checked)Process.Start(Path.Combine(Root,"Relay.exe"));
                        form.Close();
                    }catch(Exception ex){go.Enabled=true;MessageBox.Show(ex.Message,"Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);}
                };
                Application.Run(form);return 0;
            }catch(Exception e){MessageBox.Show(e.Message,"Relay Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
        }
    }
}
