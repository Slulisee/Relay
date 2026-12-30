using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> AppReplayUiTables(){
            yield return @"App replay|App-Rückblick|Replay d’appli|Repetición de app
Start app replay|App-Rückblick starten|Démarrer le replay|Iniciar repetición de app
Stop & review|Stoppen & prüfen|Arrêter et revoir|Parar y revisar
Stop & forget|Stoppen & löschen|Arrêter et effacer|Parar y borrar
Replay running|Rückblick aktiv|Replay actif|Repetición activa
Keep the last|Letzte Sekunden|Durée conservée|Conservar los últimos
Includes this app and its child processes.|Erfasst diese App und ihre Unterprozesse.|Inclut cette appli et ses processus enfants.|Incluye esta aplicación y sus procesos secundarios.
Closing this panel keeps replay running in memory. Review stops recording. Nothing is saved automatically.|Der Rückblick läuft im Arbeitsspeicher weiter, wenn du dieses Fenster schließt. Die Prüfung stoppt die Aufnahme. Nichts wird automatisch gespeichert.|Le replay continue en mémoire quand vous fermez ce panneau. La vérification arrête la capture. Rien n’est enregistré automatiquement.|La repetición sigue en memoria al cerrar este panel. Al revisar se detiene la grabación. No se guarda nada automáticamente.
Trim recordings before adding a pad. No automatic playback.|Schneide Aufnahmen vor dem Speichern zu. Keine automatische Wiedergabe.|Découpez les prises avant de créer un pad. Pas de lecture automatique.|Recorta las grabaciones antes de añadir un pad. Sin reproducción automática.
App replay is on. Open Capture & replay to review or stop.|App-Rückblick aktiv. Öffne Aufnahme & Rückschau zum Prüfen oder Stoppen.|Replay d’appli actif. Ouvrez Capture et rappel pour vérifier ou arrêter.|Repetición de app activa. Abre Captura y repetición para revisar o parar.";
        }
    }
}
