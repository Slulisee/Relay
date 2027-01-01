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
using System.Globalization;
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
        const string Version="0.11.0";
        static readonly string[] Names={"Relay.exe","RelayVst.exe","LICENSE-Steinberg.txt","RelayEngine.exe","RelayNeural.exe","RelayRouteCheck.exe","RelayStems.exe","RelayReceiver.exe","RelayCodec.exe","RelayCapture.exe","Relay.ico","README.md","LICENSE","NOTICE.md","Handbook.md","RelaySetup.exe"};
        static readonly string Me=Assembly.GetExecutingAssembly().Location;
        const string Marker=".relay-install";
        static readonly string[] Codes={"en","de","fr","es"};
        static readonly string[] Languages={"English","Deutsch","Français","Español"};
        static int Language(string code){return Math.Max(0,Array.IndexOf(Codes,code));}
        static int language=Language(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
        static string L(string en,string de,string fr,string es){
            switch(language){case 1:return de;case 2:return fr;case 3:return es;default:return en;}
        }
        static string SetupTitle {get{return L("Relay Setup","Relay-Setup","Installation de Relay","Instalación de Relay");}}
        static string Product {get{return L("Soundboard and live voice changer","Soundboard und Live-Stimmverzerrer","Boîte à sons et modificateur de voix en direct","Panel de sonidos y cambiador de voz en directo");}}
        static void ValidateFolder(string dir){
            var parent=new DirectoryInfo(dir);
            if(parent.Exists&&parent.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException(L("The installation folder cannot be a link.","Der Installationsordner darf keine Verknüpfung sein.","Le dossier d’installation ne peut pas être un lien.","La carpeta de instalación no puede ser un enlace."));
            if(!parent.Exists)return;
            if(!File.Exists(Path.Combine(dir,Marker))&&Names.Any(n=>File.Exists(Path.Combine(dir,n))))
                throw new IOException(L("Another installation is using the Relay folder. Move that copy before installing.","Eine andere Installation nutzt den Relay-Ordner. Verschiebe diese Kopie vor der Installation.","Une autre installation utilise le dossier Relay. Déplacez cette copie avant l’installation.","Otra instalación usa la carpeta de Relay. Mueve esa copia antes de instalar."));
            foreach(var path in Names.Concat(new[]{Marker}).Select(x=>Path.Combine(dir,x)))
                if(File.Exists(path)&&File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new IOException(L("Cannot update a linked file.","Verknüpfte Dateien können nicht aktualisiert werden.","Impossible de mettre à jour un fichier lié.","No se puede actualizar un archivo enlazado."));
        }
        static void Extract(string stage){
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload"))
            using(var zip=new ZipArchive(src,ZipArchiveMode.Read)){
                var remaining=new HashSet<string>(Names.Where(n=>n!="RelaySetup.exe"),StringComparer.Ordinal);
                foreach(var e in zip.Entries){
                    if(!remaining.Remove(e.FullName)||e.Length<=0)throw new IOException(L("Installer package is invalid.","Das Installationspaket ist ungültig.","Le programme d’installation est invalide.","El paquete de instalación no es válido."));
                    using(var input=e.Open())using(var outFile=File.Open(Path.Combine(stage,e.FullName),FileMode.CreateNew,FileAccess.Write))input.CopyTo(outFile);
                }
                if(remaining.Count!=0)throw new IOException(L("Missing Relay components.","Relay-Komponenten fehlen.","Des composants de Relay sont manquants.","Faltan componentes de Relay."));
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
            link.TargetPath=exe;link.WorkingDirectory=dir;link.Description="Relay · "+Product;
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
                    reg.SetValue("DisplayName","Relay · "+Product);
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
            if(!File.Exists(Path.Combine(dir,Marker)))throw new IOException(L("Relay installation not found.","Keine Relay-Installation gefunden.","Installation de Relay introuvable.","No se encontró la instalación de Relay."));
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
                if(!CheckLayouts())return 8;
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
            foreach(var name in new[]{"Relay","RelayEngine","RelayNeural","RelayCapture","RelayRouteCheck"}){
                foreach(var p in Process.GetProcessesByName(name)){
                    try{using(p){if(!p.HasExited&&p.SessionId==Process.GetCurrentProcess().SessionId)return true;}}catch(InvalidOperationException){}
                }
            }
            return false;
        }
        static void Guard(){
            if(!Environment.Is64BitOperatingSystem)throw new PlatformNotSupportedException(L("Relay needs 64-bit Windows.","Relay benötigt 64-Bit-Windows.","Relay nécessite Windows 64 bits.","Relay requiere Windows de 64 bits."));
            if(Running())throw new IOException(L("Quit Relay from the system tray before continuing.","Beende Relay über den Infobereich der Taskleiste, bevor du fortfährst.","Quittez Relay depuis la zone de notification avant de continuer.","Cierra Relay desde el área de notificación antes de continuar."));
        }
        sealed class SetupWindow:Form
        {
            readonly bool installed,removing;
            readonly Label brand=new Label{Text="Relay",Font=new Font("Segoe UI",24,FontStyle.Bold)};
            readonly Label version=new Label{Text="v"+Version+"   ·   Windows x64"};
            readonly Label languageLabel=new Label(),heading=new Label{Font=new Font("Segoe UI",12,FontStyle.Bold)};
            readonly Label details=new Label(),folder=new Label();
            readonly ComboBox picker=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
            readonly TextBox path=new TextBox{ReadOnly=true,BorderStyle=BorderStyle.FixedSingle};
            readonly CheckBox shortcut=new CheckBox(),launch=new CheckBox{Checked=true};
            readonly Button cancel=new Button{DialogResult=DialogResult.Cancel},go=new Button();

            public SetupWindow(bool installed,bool removing){
                this.installed=installed;this.removing=removing;
                SuspendLayout();
                AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
                Font=new Font("Segoe UI",10);
                FormBorderStyle=FormBorderStyle.FixedDialog;
                MaximizeBox=MinimizeBox=false;
                StartPosition=FormStartPosition.CenterScreen;
                Icon=Icon.ExtractAssociatedIcon(Me);
                ClientSize=new Size(572,removing?356:432);
                picker.BackColor=SystemColors.Window;picker.ForeColor=SystemColors.WindowText;
                if(!SystemInformation.HighContrast){
                    BackColor=Color.FromArgb(34,35,32);ForeColor=Color.White;
                    version.ForeColor=languageLabel.ForeColor=folder.ForeColor=Color.FromArgb(205,209,204);
                    path.BackColor=Color.FromArgb(48,50,48);path.ForeColor=Color.White;
                    go.FlatStyle=cancel.FlatStyle=FlatStyle.Flat;
                    go.BackColor=heading.ForeColor=Color.FromArgb(255,144,99);
                    go.ForeColor=Color.FromArgb(27,28,26);
                    cancel.FlatAppearance.BorderColor=Color.FromArgb(148,151,146);
                }
                brand.SetBounds(25,14,285,53);version.SetBounds(31,67,280,26);
                languageLabel.SetBounds(350,20,192,24);picker.SetBounds(350,47,192,32);
                heading.SetBounds(28,108,516,34);details.SetBounds(29,150,514,59);
                folder.SetBounds(29,211,514,24);path.SetBounds(30,237,512,28);
                path.Text=removing?Path.Combine(Local,"Relay"):Root;
                shortcut.SetBounds(30,278,512,27);launch.SetBounds(30,309,512,27);
                shortcut.Visible=launch.Visible=!removing;
                int row=removing?282:358;
                cancel.SetBounds(202,row,116,44);go.SetBounds(330,row,212,44);
                picker.Items.AddRange(Languages);picker.SelectedIndex=language;
                picker.SelectedIndexChanged+=(s,e)=>Translate();
                Controls.AddRange(new Control[]{brand,version,languageLabel,picker,heading,details,folder,path,shortcut,launch,cancel,go});
                int order=0;foreach(Control c in Controls)c.TabIndex=order++;
                AcceptButton=removing?cancel:go;CancelButton=cancel;
                // Install and Update run modelessly. DialogResult alone closes only the removal dialog.
                if(!removing)cancel.Click+=(s,e)=>Close();
                go.Click+=(s,e)=>{
                    if(removing){DialogResult=DialogResult.OK;Close();return;}
                    try{
                        go.Enabled=false;Guard();Setup(Root,shortcut.Checked);
                        if(launch.Checked)Process.Start(Path.Combine(Root,"Relay.exe"));
                        Close();
                    }catch(Exception ex){go.Enabled=true;MessageBox.Show(this,ex.Message,SetupTitle,MessageBoxButtons.OK,MessageBoxIcon.Error);}
                };
                Translate();
                ResumeLayout(true);
            }
            void Translate(){
                language=picker.SelectedIndex;
                languageLabel.Text=picker.AccessibleName=L("Language","Sprache","Langue","Idioma");
                shortcut.Text=L("Add a desktop shortcut","Desktopverknüpfung erstellen","Créer un raccourci sur le Bureau","Crear un acceso directo en el escritorio");
                launch.Text=L("Open Relay after setup","Relay nach der Installation öffnen","Ouvrir Relay après l’installation","Abrir Relay después de la instalación");
                cancel.Text=L("Cancel","Abbrechen","Annuler","Cancelar");
                if(removing){
                    Text=heading.Text=go.Text=L("Remove Relay","Relay entfernen","Désinstaller Relay","Desinstalar Relay");
                    details.Text=L("Remove Relay from this Windows account? Your sounds, settings and voice profiles will be kept.",
                        "Relay für dieses Windows-Konto entfernen? Deine Sounds, Einstellungen und Stimmprofile bleiben erhalten.",
                        "Désinstaller Relay de ce compte Windows ? Vos sons, réglages et profils vocaux seront conservés.",
                        "¿Desinstalar Relay de esta cuenta de Windows? Se conservarán tus sonidos, ajustes y perfiles de voz.");
                    folder.Text=L("Library kept in","Die Bibliothek bleibt hier gespeichert","Bibliothèque conservée dans","La biblioteca se conservará en");
                }else{
                    Text=SetupTitle;heading.Text=Product;
                    go.Text=installed?L("Update Relay","Relay aktualisieren","Mettre à jour Relay","Actualizar Relay")
                                     :L("Install Relay","Relay installieren","Installer Relay","Instalar Relay");
                    details.Text=L("Installs for your Windows account. Drivers and mixer settings stay unchanged.",
                        "Die Installation gilt für dein Windows-Konto. Treiber und Mixereinstellungen bleiben unverändert.",
                        "Installation pour votre compte Windows. Les pilotes et les réglages du mixeur restent inchangés.",
                        "Se instala para tu cuenta de Windows. Los controladores y los ajustes del mezclador se mantienen sin cambios.");
                    folder.Text=L("Installation folder","Installationsordner","Dossier d’installation","Carpeta de instalación");
                }
                path.AccessibleName=folder.Text;
                foreach(Control c in Controls)if(c!=picker&&c!=path)c.AccessibleName=c.Text;
            }
            internal bool Check(int index){
                picker.SelectedIndex=index;PerformLayout();
                if(language!=index||Text.Length==0||go.Bounds.IntersectsWith(cancel.Bounds)||
                   shortcut.Checked||!launch.Checked||AcceptButton!=(removing?cancel:go)||
                   CancelButton!=cancel||cancel.DialogResult!=DialogResult.Cancel)return false;
                var displayed=Controls.Cast<Control>().Where(c=>!removing||(c!=shortcut&&c!=launch)).ToArray();
                foreach(Control c in displayed){
                    if(string.IsNullOrWhiteSpace(c.AccessibleName)||!ClientRectangle.Contains(c.Bounds))return false;
                    foreach(var other in displayed){
                        if(other==c)continue;
                        var overlap=Rectangle.Intersect(c.Bounds,other.Bounds);
                        if(overlap.Width>1&&overlap.Height>1)return false;
                    }
                    if(c==path||c==picker)continue;
                    int width=c.ClientSize.Width-(c is CheckBox?28:c is Button?12:0);
                    Size measured=TextRenderer.MeasureText(c.Text,c.Font,new Size(width,int.MaxValue),
                        c==details?TextFormatFlags.WordBreak:TextFormatFlags.SingleLine);
                    if(measured.Height>c.ClientSize.Height||measured.Width>width)return false;
                }
                return true;
            }
        }
        static bool CheckLayouts(){
            int original=language;
            try{
                for(int state=0;state<3;state++)
                    using(var window=new SetupWindow(state==1,state==2)){
                        var titles=new HashSet<string>();
                        for(int i=0;i<Languages.Length;i++){
                            if(!window.Check(i)||!titles.Add(window.Text))return false;
                        }
                    }
                return true;
            }finally{language=original;}
        }
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [STAThread] public static int Main(string[] args){
            bool testing=args.Length==1&&args[0]=="/test";
            try{
                try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
                Application.EnableVisualStyles();
                if(testing)return SelfTest();
                if((args.Length==2||args.Length==3)&&args[0]=="/finish-remove"){
                    if(args.Length==3)language=Language(args[2]);
                    int pid=int.Parse(args[1]);
                    try{using(var p=Process.GetProcessById(pid))if(!p.WaitForExit(6000))throw new IOException(
                        L("Close the uninstaller first.","Schließe zuerst das Deinstallationsprogramm.","Fermez d’abord le programme de désinstallation.","Cierra primero el desinstalador."));}
                    catch(ArgumentException){}
                    Guard();Remove(Root);
                    MessageBox.Show(L("Relay was removed. Your library remains in","Relay wurde entfernt. Deine Bibliothek bleibt hier gespeichert",
                        "Relay a été désinstallé. Votre bibliothèque reste dans","Relay se ha desinstalado. Tu biblioteca sigue en")+Environment.NewLine+Path.Combine(Local,"Relay"),"Relay");
                    return 0;
                }
                if(args.Length==1&&args[0]=="/uninstall"){
                    using(var window=new SetupWindow(true,true))if(window.ShowDialog()!=DialogResult.OK)return 0;
                    Guard();
                    var helper=Path.Combine(Path.GetTempPath(),"RelayRemove-"+Guid.NewGuid().ToString("N")+".exe");
                    File.Copy(Me,helper);
                    Process.Start(new ProcessStartInfo(helper,"/finish-remove "+Process.GetCurrentProcess().Id+" "+Codes[language]){UseShellExecute=false});
                    return 0;
                }
                using(var window=new SetupWindow(File.Exists(Path.Combine(Root,Marker)),false))Application.Run(window);
                return 0;
            }catch(Exception e){if(testing)return 7;MessageBox.Show(e.Message,SetupTitle,MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
        }
    }
}
