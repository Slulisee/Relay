using System.Collections.Generic;
namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> CaptureTables(){
            yield return @"
Review before saving|Vor dem Speichern prüfen|Vérifier avant d’enregistrer|Revisar antes de guardar
Review recording|Aufnahme prüfen|Vérifier la prise|Revisar grabación
Review recent audio|Rückschau prüfen|Vérifier l’audio récent|Revisar audio reciente
Finish & review|Beenden und prüfen|Terminer et vérifier|Terminar y revisar
Review your recording in Capture & replay.|Prüfe deine Aufnahme unter Aufnahme & Rückschau.|Vérifiez votre prise dans Capture et rappel.|Revisa tu grabación en Captura y repetición.
Review or discard your pending recording first.|Prüfe oder verwirf zuerst deine Aufnahme.|Vérifiez ou jetez d’abord la prise en attente.|Primero revisa o descarta la grabación pendiente.
The recording is empty or incomplete.|Die Aufnahme ist leer oder unvollständig.|La prise est vide ou incomplète.|La grabación está vacía o incompleta.
Check the start and end times.|Prüfe die Start- und Endzeit.|Vérifiez les temps de début et de fin.|Comprueba los tiempos de inicio y fin.
Saved the selection to your board.|Auswahl auf deinem Board gespeichert.|La sélection a été ajoutée au tableau.|Se guardó la selección en el tablero.
Save selection|Auswahl speichern|Garder la sélection|Guardar selección
Trim mic, app and replay recordings before adding a pad. No automatic playback.|Schneide Mikro-, App- und Rückschauaufnahmen vor dem Speichern zu. Keine automatische Wiedergabe.|Découpez les prises du micro, d’une appli ou du rappel avant de créer un pad. Pas de lecture automatique.|Recorta las grabaciones del micrófono, de aplicaciones y de repetición antes de crear un pad. Sin reproducción automática.
Finish adds a pad immediately. New clips never play automatically.|Beim Beenden wird sofort ein Pad erstellt. Neue Clips starten nie automatisch.|Terminer ajoute aussitôt un pad. Les extraits ne sont jamais lus automatiquement.|Al terminar se crea un pad. Los clips nuevos nunca se reproducen automáticamente.
Only the selected audio is saved. Mute, reconnect, lock or exit discards this take.|Nur die Auswahl wird gespeichert. Stummschalten, erneutes Verbinden, Sperren oder Beenden verwirft diese Aufnahme.|Seule la sélection sera conservée. Couper le micro, se reconnecter, verrouiller ou quitter efface la prise.|Solo se guarda la selección. Al silenciar, reconectar, bloquear o salir se descarta la toma.
Save or discard this take before connecting.|Speichere oder verwirf die Aufnahme vor dem Verbinden.|Gardez ou jetez cette prise avant de vous connecter.|Guarda o descarta esta toma antes de conectarte.
Save failed. Try again or discard the take.|Speichern fehlgeschlagen. Versuche es erneut oder verwirf die Aufnahme.|Échec de l’enregistrement. Réessayez ou jetez la prise.|Error al guardar. Inténtalo otra vez o descarta la toma.
App recording is unavailable in simulation.|App-Aufnahme ist in der Simulation nicht verfügbar.|La capture d’appli est indisponible en simulation.|No se pueden grabar aplicaciones en la simulación.
Could not remove temporary audio. Restart Relay to retry.|Temporäres Audio konnte nicht gelöscht werden. Starte Relay erneut.|Suppression de l’audio temporaire impossible. Redémarrez Relay pour réessayer.|No se pudo borrar el audio temporal. Reinicia Relay para volver a intentarlo.
";
        }
    }
}
