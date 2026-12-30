using System.Collections.Generic;
namespace Relay {
    internal static partial class Loc {
        static IEnumerable<string> AppReplayMessages(){
            yield return @"Choose a running app in this Windows session.|Wähle eine laufende App dieser Windows-Sitzung.|Choisissez une application ouverte dans cette session Windows.|Elige una aplicación abierta en esta sesión de Windows.
Connect audio and turn off mic replay first.|Verbinde zuerst Audio und schalte den Mikrofonrückblick aus.|Connectez l’audio et désactivez d’abord le replay du micro.|Conecta el audio y desactiva primero la repetición del micrófono.
Select the app again. It closed or restarted.|Wähle die App erneut. Sie wurde geschlossen oder neu gestartet.|Sélectionnez à nouveau l’application. Elle a été fermée ou relancée.|Vuelve a elegir la aplicación. Se ha cerrado o reiniciado.
App replay needs an accessible app on a supported Windows audio service.|Der App-Rückblick benötigt eine zugängliche App und einen unterstützten Windows-Audiodienst.|Le replay d’application exige une application accessible et un service audio Windows compatible.|La repetición necesita una aplicación accesible y un servicio de audio compatible de Windows.
The app replay timed out. Its audio was discarded.|Zeitüberschreitung beim App-Rückblick. Das Audio wurde verworfen.|Le délai du replay est dépassé. L’audio a été supprimé.|Se agotó el tiempo de la repetición. Se descartó el audio.
App replay stopped. Select a source to try again.|App-Rückblick beendet. Wähle eine Quelle für einen neuen Versuch.|Replay arrêté. Choisissez une source pour réessayer.|La repetición se ha detenido. Elige una fuente para volver a intentarlo.
This app replay is empty or incomplete.|Der App-Rückblick ist leer oder unvollständig.|Ce replay est vide ou incomplet.|Esta repetición está vacía o incompleta.
App replay is unavailable in simulation.|Der App-Rückblick ist in der Simulation nicht verfügbar.|Le replay d’application est indisponible en simulation.|La repetición de aplicaciones no está disponible en simulación.";
        }
    }
}
