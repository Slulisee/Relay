using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> RecoveryTables(){
            yield return @"B1 · App mute|B1 · App-Stummschaltung|B1 · Sourdine dans Relay|B1 · Silencio en Relay
Recover while muted|Stumm wiederherstellen|Récupérer en sourdine|Recuperar en silencio
Relay closed unexpectedly. Sounds and recording stopped. The previous audio engine is keeping B1 muted.|Relay wurde unerwartet beendet. Klänge und Aufnahme wurden gestoppt. Die Audio-Engine hält B1 weiterhin stumm.|Relay s’est fermé de manière inattendue. Les sons et l’enregistrement se sont arrêtés. Le moteur audio maintient B1 en sourdine.|Relay se cerró inesperadamente. Los sonidos y la grabación se detuvieron. El motor de audio mantiene B1 en silencio.
Keep the same microphone and headphones. Relay checks the route and leaves live output off.|Verwende dasselbe Mikrofon und dieselben Kopfhörer. Relay prüft das Routing und lässt die Live-Ausgabe ausgeschaltet.|Gardez le même micro et le même casque. Relay vérifie le routage et laisse la sortie en direct désactivée.|Usa el mismo micrófono y los mismos auriculares. Relay comprueba la ruta y deja la salida en directo desactivada.
Previous session interrupted. Recover while muted in Audio setup.|Letzte Sitzung unterbrochen. Wähle in den Audioeinstellungen „Stumm wiederherstellen“.|Session interrompue. Choisissez « Récupérer en sourdine » dans les réglages audio.|Sesión interrumpida. Elige «Recuperar en silencio» en los ajustes de audio.
Recovered with App mute on. Unmute and enable B1 separately.|Stumm wiederhergestellt. Hebe die Stummschaltung auf und aktiviere B1 getrennt.|Session récupérée en sourdine. Réactivez le son et activez B1 séparément.|Sesión recuperada en silencio. Reactiva el sonido y activa B1 por separado.
Recovery requires the previous Potato route.|Zur Wiederherstellung ist das vorherige Potato-Routing erforderlich.|La récupération nécessite le routage Potato précédent.|La recuperación requiere la ruta anterior de Potato.
No interrupted Potato session is ready.|Keine unterbrochene Potato-Sitzung bereit.|Aucune session Potato interrompue n’est prête.|No hay ninguna sesión interrumpida de Potato lista.
Check the Potato audio clock before recovery.|Prüfe vor der Wiederherstellung den Audiotakt in Potato.|Vérifiez l’horloge audio de Potato avant la récupération.|Comprueba el reloj de audio de Potato antes de recuperar.
Restore the previous B1 and A1 route before recovery.|Stelle zuerst das vorherige Routing für B1 und A1 wieder her.|Rétablissez d’abord le routage précédent de B1 et A1.|Restablece primero la ruta anterior de B1 y A1.
The audio route changed during recovery.|Das Routing hat sich während der Wiederherstellung geändert.|Le routage a changé pendant la récupération.|La ruta cambió durante la recuperación.
Recovery failed.|Wiederherstellung fehlgeschlagen.|Échec de la récupération.|Error al recuperar la sesión.
Another desktop owns this session.|Ein anderes Relay-Fenster steuert diese Sitzung.|Une autre fenêtre Relay contrôle cette session.|Otra ventana de Relay controla esta sesión.
Audio control is busy. Try recovery again.|Audiosteuerung beschäftigt. Versuche die Wiederherstellung erneut.|Contrôle audio occupé. Réessayez la récupération.|Control de audio ocupado. Intenta recuperar la sesión de nuevo.";
        }
    }
}
