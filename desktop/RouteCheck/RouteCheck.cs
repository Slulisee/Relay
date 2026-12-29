using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using static Relay.Ui;

namespace Relay
{
    internal sealed class B1Report
    {
        public string Status;
        public int Sessions,Clients;
        public bool Partial;
        public double Peak;
        public double? InputDb;
        public bool InputMuted;
        internal bool NearFullScale {get{return Peak>=Math.Pow(10,-0.1/20);}}
        internal static B1Report Parse(string line)
        {
            string[] fields=(line??"").TrimEnd('\r','\n').Split('\t');
            int sessions,clients;
            double peak;
            var inv=CultureInfo.InvariantCulture;
            bool extended=fields.Length==8&&fields[0]=="RelayRoute2";
            if(!(extended||fields.Length==6&&fields[0]=="RelayRoute1")||
                (fields[1]!="ok"&&fields[1]!="missing"&&fields[1]!="ambiguous"&&fields[1]!="unavailable")||
                !int.TryParse(fields[2],NumberStyles.None,inv,out sessions)||
                !int.TryParse(fields[3],NumberStyles.None,inv,out clients)||clients>sessions||
                (fields[4]!="0"&&fields[4]!="1")||
                !double.TryParse(fields[5],NumberStyles.Float,inv,out peak)||
                !(peak==-1||peak==-2||peak>=0&&peak<=1))throw new InvalidDataException();
            var report=new B1Report{Status=fields[1],Sessions=sessions,Clients=clients,Partial=fields[4]=="1",Peak=peak};
            if(extended&&(fields[6]!="-"||fields[7]!="-")){
                double volume;
                if(report.Status!="ok"||(fields[6]!="0"&&fields[6]!="1")||
                    !double.TryParse(fields[7],NumberStyles.Float,inv,out volume)||!(volume>=-200&&volume<=100))
                    throw new InvalidDataException();
                report.InputDb=volume;report.InputMuted=fields[6]=="1";
            }
            return report;
        }
        internal static B1Report Query(bool meter,bool simulated,CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RelayRouteCheck.exe");
            string args=simulated?(meter?"--levels-fixture active":"--levels-fixture idle"):(meter?"--levels-peak":"--levels");
            using(var child=new Process()){
                child.StartInfo=new ProcessStartInfo(exe,args){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,
                    WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory
                };
                if(!child.Start())throw new IOException();
                try{
                    var timeout=Stopwatch.StartNew();
                    while(!child.WaitForExit(50)){
                        cancel.ThrowIfCancellationRequested();
                        if(timeout.ElapsedMilliseconds>4500)throw new TimeoutException();
                    }
                    if(child.ExitCode!=0)throw new IOException();
                    return Parse(child.StandardOutput.ReadToEnd());
                }finally{
                    if(!child.HasExited)try{child.Kill();}catch(InvalidOperationException){}
                }
            }
        }
    }

    public sealed partial class MainWindow
    {
        void OpenRouteCheck()
        {
            var panel=PanelView("Check B1");
            var cancel=new CancellationTokenSource();
            bool busy=false;
            Add(panel,T("Voicemeeter Out B1",18,Ink,true),0);
            Add(panel,Note("Windows capture endpoint · read only",Muted,12),2);
            if(app.Fake)Add(panel,Note("Simulation · example results",Gold));
            var state=Note("Checking B1…",Lilac);
            var results=Col();
            var refresh=Btn("Check clients",null);
            var listen=Btn("Peak · 1 s",null,"wave",Mint,MintInk);
            Add(panel,Pair(refresh,listen));
            Add(panel,state);
            Add(panel,results,3);
            Add(panel,Note("Windows may miss clients or group several streams. These counts cannot prove who is listening or what they hear.",Muted,12));
            Section(panel,"Verify the receiver");
            Add(panel,Btn("Mix check",OpenMixReview,"phones"));
            Add(panel,Note("Select Voicemeeter Out B1 in the receiving app. Check its input meter during a private test. If the level is low, inspect the B1 master, input gain and noise suppression."));
            Add(panel,Note("Peak reads the Windows level meter for one second. No stream opens, no sound is played and no audio is saved.",Muted,12));
            Func<bool,Task> check=async meter=>{
                if(busy||cancel.IsCancellationRequested)return;
                busy=true;refresh.IsEnabled=listen.IsEnabled=false;
                results.Children.Clear();
                state.Text=meter?"Reading peak…":"Checking B1…";state.Foreground=B(Lilac);
                try{
                    bool simulated=app.Fake;
                    var r=await Task.Run(()=>B1Report.Query(meter,simulated,cancel.Token));
                    if(cancel.IsCancellationRequested)return;
                    state.Foreground=B(Gold);
                    if(r.Status!="ok"){
                        state.Text=r.Status=="missing"?"B1 is unavailable. Check that the B1 recording device is enabled.":
                            r.Status=="ambiguous"?"Several B1 endpoints match. Check Windows sound settings.":"Windows could not read the B1 endpoint.";
                        return;
                    }
                    state.Text=r.Partial?"Partial snapshot":r.Sessions==0?"No active sessions reported":"Active sessions reported";
                    state.Foreground=B(r.Partial?Gold:Mint);
                    Add(results,Pair(Labeled("Client processes",T(r.Clients.ToString(Inv),23,Ink,true)),
                        Labeled("Active sessions",T(r.Sessions.ToString(Inv),23,Ink,true))),3);
                    Add(results,T("Windows input level",14,Ink,true));
                    if(!r.InputDb.HasValue)Add(results,Note("Windows did not report the input level.",Muted,12),2);
                    else if(r.InputMuted)Add(results,Note("Windows has muted B1. Check the input device in Sound settings.",Gold),2);
                    else {
                        double db=r.InputDb.Value;
                        Add(results,T(db.ToString("+0.##;-0.##;0",Inv)+" dB",20,db>0?Gold:Ink,true),2);
                        if(Math.Abs(db)>=.05)Add(results,Note(db<0?
                            "Windows lowers the B1 signal after Potato. Compare this with the receiver level before raising a pad.":
                            "Windows boosts B1 after Potato. Check the receiver for clipping.",Muted,12),2);
                    }
                    if(meter){
                        Add(results,T("Peak · 1 s",14,Ink,true));
                        if(r.Peak>0){
                            bool hot=r.NearFullScale;
                            Add(results,T((20*Math.Log10(r.Peak)).ToString("0.##",Inv)+" dBFS",22,hot?Red:Mint,true),2);
                            if(hot)Add(results,Note("Near full scale. Check B1 gain and EQ for clipping.",Gold));
                        }
                        else Add(results,Note(r.Peak<0?"Windows did not provide a level.":"No level reported. The endpoint may be idle or silent.",Gold),2);
                    }
                }catch(OperationCanceledException){}
                catch(Exception){if(!cancel.IsCancellationRequested){state.Text="B1 check failed. Verify the installation and retry.";state.Foreground=B(Red);}}
                finally{busy=false;refresh.IsEnabled=listen.IsEnabled=true;}
            };
            refresh.Click+=async(s,e)=>await check(false);
            listen.Click+=async(s,e)=>await check(true);
            panelCleanup=()=>cancel.Cancel();
            _=check(false);
        }
    }

    internal static partial class Loc
    {
        static IEnumerable<string> RouteCheckTables()
        {
            yield return @"Windows input level|Windows-Eingangspegel|Niveau d’entrée Windows|Nivel de entrada de Windows
Windows did not report the input level.|Windows meldet keinen Eingangspegel.|Windows n’a pas indiqué le niveau d’entrée.|Windows no indicó el nivel de entrada.
Windows has muted B1. Check the input device in Sound settings.|Windows hat B1 stummgeschaltet. Prüfe das Eingabegerät in den Soundeinstellungen.|Windows a coupé B1. Vérifiez le périphérique d’entrée dans les paramètres audio.|Windows ha silenciado B1. Comprueba el dispositivo de entrada en la configuración de sonido.
Windows lowers the B1 signal after Potato. Compare this with the receiver level before raising a pad.|Windows senkt den B1-Pegel hinter Potato. Vergleiche ihn mit dem Empfangspegel, bevor du ein Pad lauter stellst.|Windows atténue B1 après Potato. Comparez au niveau reçu avant de monter le volume du pad.|Windows atenúa B1 después de Potato. Compara el nivel recibido antes de subir el volumen del pad.
Windows boosts B1 after Potato. Check the receiver for clipping.|Windows verstärkt B1 hinter Potato. Prüfe das Signal beim Empfänger auf Übersteuerung.|Windows amplifie B1 après Potato. Vérifiez si le signal reçu sature.|Windows amplifica B1 después de Potato. Comprueba si hay saturación en el receptor.
Check B1|B1 prüfen|Vérifier B1|Comprobar B1
Windows capture endpoint · read only|Windows-Aufnahmegerät · nur lesen|Entrée Windows · lecture seule|Entrada de Windows · solo lectura
Simulation · example results|Simulation · Beispielwerte|Simulation · exemples|Simulación · ejemplos
Checking B1…|Prüfe B1…|Vérification de B1…|Comprobando B1…
Check clients|Clients prüfen|Vérifier les clients|Ver clientes
Peak · 1 s|Spitze · 1 s|Crête · 1 s|Pico · 1 s
Windows may miss clients or group several streams. These counts cannot prove who is listening or what they hear.|Windows kann Clients übersehen oder Streams gruppieren. Die Zahlen verraten nicht, wer zuhört oder was ankommt.|Windows peut omettre des clients ou regrouper des flux. Ces chiffres ne prouvent ni qui écoute ni ce qui est entendu.|Windows puede omitir clientes o agrupar flujos. Estas cifras no demuestran quién escucha ni qué oye.
Verify the receiver|Empfang prüfen|Vérifier la réception|Comprobar la recepción
Select Voicemeeter Out B1 in the receiving app. Check its input meter during a private test. If the level is low, inspect the B1 master, input gain and noise suppression.|Wähle Voicemeeter Out B1 in der Ziel-App. Prüfe den Eingangspegel in einem privaten Test. Prüfe bei niedrigem Pegel B1-Master, Eingangsverstärkung und Rauschunterdrückung.|Choisissez Voicemeeter Out B1 dans l’application cible. Vérifiez le niveau en privé. S’il est faible, contrôlez le master B1, le gain d’entrée et la suppression du bruit.|Selecciona Voicemeeter Out B1 en la aplicación receptora. Comprueba el nivel en privado. Si es bajo, revisa el máster B1, la ganancia de entrada y la supresión de ruido.
Peak reads the Windows level meter for one second. No stream opens, no sound is played and no audio is saved.|Die Spitzenmessung liest eine Sekunde den Windows-Pegel. Kein Stream wird geöffnet und kein Ton abgespielt oder gespeichert.|La crête est lue sur l’indicateur Windows pendant une seconde. Aucun flux ouvert, aucun son lu ou enregistré.|El pico se lee en el medidor de Windows durante un segundo. No se abre ningún flujo ni se reproduce o guarda audio.
Reading peak…|Lese Spitze…|Lecture de la crête…|Midiendo pico…
B1 is unavailable. Check that the B1 recording device is enabled.|B1 ist nicht verfügbar. Prüfe, ob das B1-Aufnahmegerät aktiviert ist.|B1 est indisponible. Vérifiez que le périphérique d’enregistrement B1 est activé.|B1 no está disponible. Comprueba que el dispositivo de grabación B1 esté activo.
Several B1 endpoints match. Check Windows sound settings.|Mehrere B1-Geräte gefunden. Prüfe die Windows-Soundeinstellungen.|Plusieurs entrées B1 correspondent. Vérifiez les paramètres audio Windows.|Hay varias entradas B1. Revisa los ajustes de sonido de Windows.
Windows could not read the B1 endpoint.|Windows konnte B1 nicht abfragen.|Windows n’a pas pu lire l’entrée B1.|Windows no pudo consultar B1.
Partial snapshot|Unvollständige Abfrage|Résultat partiel|Resultado parcial
No active sessions reported|Keine aktiven Sitzungen gemeldet|Aucune session active signalée|No se detectan sesiones activas
Active sessions reported|Aktive Sitzungen gemeldet|Sessions actives signalées|Se detectan sesiones activas
Client processes|Clientprozesse|Processus clients|Procesos cliente
Active sessions|Aktive Sitzungen|Sessions actives|Sesiones activas
Windows did not provide a level.|Windows meldet keinen Pegel.|Windows ne fournit aucun niveau.|Windows no ofreció un nivel.
No level reported. The endpoint may be idle or silent.|Kein Pegel gemeldet. Das Gerät ist inaktiv oder stumm.|Aucun niveau signalé. L’entrée est peut-être inactive ou silencieuse.|No hay nivel. La entrada puede estar inactiva o en silencio.
B1 check failed. Verify the installation and retry.|B1-Prüfung fehlgeschlagen. Prüfe die Installation und versuche es erneut.|Échec de la vérification de B1. Vérifiez l’installation et réessayez.|Falló la prueba de B1. Revisa la instalación e inténtalo otra vez.";
        }
    }
}
