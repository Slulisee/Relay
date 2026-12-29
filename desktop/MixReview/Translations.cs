using System.Collections.Generic;
namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> MixReviewTables(){
            yield return @"Mix check|Mix prüfen|Test du mix|Probar mezcla
Duration|Dauer|Durée|Duración
Closing this panel discards the recording.|Beim Schließen wird die Aufnahme verworfen.|Fermer ce panneau supprime l’enregistrement.|Cerrar el panel descarta la grabación.
Waiting for audio…|Warte auf Audio…|En attente du signal…|Esperando audio…
Preparing your take…|Aufnahme wird vorbereitet…|Préparation de la prise…|Preparando la toma…
Speak, then try a pad. Recording stops at the end of the timer.|Sprich und spiele dann einen Sound ab. Die Aufnahme endet automatisch.|Parlez puis jouez un son. L’enregistrement s’arrête à la fin du décompte.|Habla y luego prueba un sonido. La grabación termina al agotarse el tiempo.
Speak at a normal level. Recording stops at the end of the timer.|Sprich in normaler Lautstärke. Die Aufnahme endet automatisch.|Parlez normalement. L’enregistrement s’arrête à la fin du décompte.|Habla a un volumen normal. La grabación termina al agotarse el tiempo.
Relay mix|Relay-Mix|Mix Relay|Mezcla de Relay
B1 receiver|B1-Empfang|Réception B1|Recepción B1
Both signals|Beide Signale|Les deux signaux|Ambas señales
Record mix|Mix aufnehmen|Enregistrer le mix|Grabar mezcla
Record B1|B1 aufnehmen|Enregistrer B1|Grabar B1
Record both|Beide aufnehmen|Enregistrer les deux|Grabar ambas
Disarm output|Ausgabe deaktivieren|Couper la diffusion|Desactivar envío
Discard take|Aufnahme verwerfen|Jeter la prise|Descartar toma
Recorded stereo|Stereoaufnahme|Stéréo enregistrée|Estéreo grabado
Listen through|Abhörmodus|Mode d’écoute|Modo de escucha
Connect an unmuted route first.|Zuerst eine aktive, nicht stummgeschaltete Verbindung herstellen.|Connectez d’abord une sortie non coupée.|Conecta primero una ruta sin silenciar.
The B1 receiver needs Potato.|B1-Empfang benötigt Potato.|La réception B1 nécessite Potato.|La recepción B1 requiere Potato.
Enable output to check the processed mix.|Ausgabe aktivieren, um den bearbeiteten Mix zu prüfen.|Activez la diffusion pour vérifier le mix traité.|Activa el envío para comprobar la mezcla procesada.
Finish the current recording or preview first.|Beende zuerst die Aufnahme oder Vorschau.|Terminez d’abord l’enregistrement ou l’écoute en cours.|Termina la grabación o la escucha antes de continuar.
Disarm output before listening.|Vor dem Anhören die Ausgabe deaktivieren.|Coupez la diffusion avant d’écouter.|Desactiva el envío antes de escuchar.
Your output is live. Others may hear it.|Die Ausgabe ist aktiv. Andere können sie hören.|La diffusion est active. D’autres personnes peuvent l’entendre.|Estás en directo. Otras personas pueden oírte.
Your usual mic can still reach B1.|Das normale Mikrofonsignal kann weiterhin B1 erreichen.|Votre micro habituel peut toujours alimenter B1.|Tu micrófono habitual puede seguir llegando a B1.
Capture your processed voice and live pads before the output fader. Private previews stay out.|Nimm Stimme und Live-Sounds vor dem Ausgangsregler auf. Private Vorschauen bleiben außen vor.|Enregistrez voix traitée et sons diffusés avant le fader de sortie. Les écoutes privées sont exclues.|Graba la voz procesada y los sonidos en directo antes del control de salida. Se excluyen las escuchas privadas.
Record the Windows B1 input after the Potato master. Other apps must release B1 first.|Nimm den B1-Eingang in Windows nach dem Potato-Master auf. Andere Apps müssen B1 zuerst freigeben.|Enregistrez l’entrée B1 de Windows après le master de Potato. Les autres applis doivent libérer B1.|Graba la entrada B1 de Windows después del máster de Potato. Otras aplicaciones deben liberar B1.
Record the Relay mix and Windows B1 input together. Other apps must release B1 first.|Nimm den Relay-Mix und den B1-Eingang in Windows gleichzeitig auf. Andere Apps müssen B1 zuerst freigeben.|Enregistrez simultanément le mix Relay et l’entrée B1 de Windows. Les autres applis doivent libérer B1.|Graba la mezcla de Relay y la entrada B1 de Windows a la vez. Otras aplicaciones deben liberar B1.
Nothing plays automatically. Closing or minimizing discards this check. No pad is created.|Keine automatische Wiedergabe. Schließen oder Minimieren verwirft den Test. Kein neuer Sound.|Pas de lecture automatique. Fermer ou réduire la fenêtre supprime le test. Aucun son n’est ajouté.|No se reproduce nada automáticamente. Al cerrar o minimizar se descarta la prueba. No se crea un sonido.
Playback goes to headphones only.|Wiedergabe nur auf dem Kopfhörer.|Écoute au casque uniquement.|Reproducción solo por auriculares.
These recordings start on separate clocks. Use them for level checks only.|Die Aufnahmen starten mit getrennten Takten. Nur die Pegel vergleichen.|Les deux prises utilisent des horloges distinctes. Comparez uniquement les niveaux.|Las tomas usan relojes diferentes. Compara solo los niveles.
Very quiet signal. Check your input and mute controls.|Sehr leise. Eingang und Stummschaltung prüfen.|Signal très faible. Vérifiez l’entrée et la sourdine.|Señal muy débil. Revisa la entrada y el silencio.
Check cancelled. Nothing saved.|Test abgebrochen. Nichts gespeichert.|Test annulé. Rien n’a été enregistré.|Prueba cancelada. No se guardó nada.
Checking the mix. Close the panel to discard.|Mix wird geprüft. Zum Verwerfen das Fenster schließen.|Test du mix en cours. Fermez le panneau pour annuler.|Comprobando la mezcla. Cierra el panel para descartarla.
Another app is using B1. Wait until it is idle.|Eine andere App nutzt B1. Warte, bis B1 frei ist.|Une autre appli utilise B1. Attendez que B1 se libère.|Otra aplicación usa B1. Espera hasta que se libere.
Choose one active Voicemeeter Out B1 device in Windows.|Aktiviere genau ein Voicemeeter Out B1 in Windows.|Activez un seul périphérique Voicemeeter Out B1 dans Windows.|Activa un solo dispositivo Voicemeeter Out B1 en Windows.
The receiver lost audio. This take was discarded.|Tonaussetzer am Empfänger. Aufnahme verworfen.|Le récepteur a perdu le signal. Prise supprimée.|El receptor perdió la señal. Se descartó la toma.
B1 capture unavailable. Check the recording device and microphone access.|B1-Aufnahme nicht verfügbar. Prüfe Gerät und Mikrofonzugriff.|Capture B1 indisponible. Vérifiez le périphérique et l’accès au micro.|Captura B1 no disponible. Revisa el dispositivo y el acceso al micrófono.
The mix changed. This take was discarded.|Mix geändert. Aufnahme verworfen.|Le mix a changé. Prise supprimée.|La mezcla cambió. Se descartó la toma.
Invalid check audio.|Ungültiges Testsignal.|Signal de test invalide.|Audio de prueba no válido.";
        }
    }
}
