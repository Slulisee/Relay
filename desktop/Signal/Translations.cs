using System.Collections.Generic;
namespace Relay {
    internal static partial class Loc {
        static IEnumerable<string> SignalTables(){
            yield return @"Signal check|Signalprüfung|Diagnostic audio|Probar señal
Save recent audio|Letzte Sekunden sichern|Garder l’audio récent|Guardar audio reciente
Connect in Audio setup. Keep pads disarmed while you check the mic and timing.|In den Audioeinstellungen verbinden. Lass die Live-Ausgabe beim Prüfen von Mikrofon und Timing aus.|Connectez-vous dans les réglages audio. Laissez la diffusion coupée pour vérifier le micro et les délais.|Conecta en la configuración de audio. Mantén el envío desactivado para comprobar el micrófono y los tiempos.
Microphone → Relay → monitor|Mikrofon → Relay → Kopfhörer|Micro → Relay → casque|Micrófono → Relay → auriculares
Strip 1 → Relay → B1|Kanal 1 → Relay → B1|Tranche 1 → Relay → B1|Canal 1 → Relay → B1
This panel reads levels and timing. It never plays a test sound.|Die Anzeige misst Pegel und Timing ohne Testton.|Ce panneau indique les niveaux et les temps sans émettre de son.|Este panel muestra niveles y tiempos sin reproducir sonidos.
Callback time in µs since connection. Upper bounds exclude the driver, device and chat delay.|Audiozeit in µs seit Verbindung. Obergrenzen ohne Treiber, Hardware und Chat.|Durée des blocs en µs depuis la connexion. Bornes hors pilote, matériel et chat.|Tiempo por bloque en µs desde la conexión. Límites sin controlador, dispositivo ni chat.
Pad response|Pad-Reaktion|Réponse des pads|Respuesta de pads
Last pad|Letztes Pad|Dernier pad|Último pad
Starts|Starts|Départs|Inicios
Reset pad timing|Pad-Zeiten zurücksetzen|Réinitialiser les mesures des pads|Reiniciar tiempos de pads
Play a pad live to measure its response.|Starte ein Pad live, um seine Reaktionszeit zu messen.|Lancez un pad en direct pour mesurer sa réponse.|Reproduce un pad en directo para medir su respuesta.
Direct starts only, from desktop trigger to first rendered block. Includes loading. Excludes device and chat delay. p95 uses 20 to 100 starts.|Nur direkte Starts, vom Auslösen am PC bis zum ersten berechneten Audioblock. Ladezeit zählt mit, Gerät und Chat bleiben außen vor. p95 aus 20 bis 100 Starts.|Départs directs uniquement, de la commande sur PC au premier bloc audio calculé. Chargement inclus, appareil et chat exclus. p95 sur 20 à 100 départs.|Solo inicios directos, desde la orden en el PC hasta el primer bloque procesado. Incluye la carga y excluye el dispositivo y el chat. p95 usa de 20 a 100 inicios.
Signal path|Signalweg|Trajet du signal|Ruta de la señal
Mixer levels|Mixerpegel|Niveaux du mixeur|Niveles del mezclador
Hold peaks for 1 s|Spitzen 1 s halten|Garder les crêtes 1 s|Retener picos 1 s
Now|Jetzt|Actuel|Ahora
1 s peak|Max. 1 s|Max. 1 s|Máx. 1 s
Each peak is the highest dBFS reading over the last second. Peaks can occur at different times.|Pro Signal wird der höchste dBFS-Wert der letzten Sekunde angezeigt. Die Spitzen können zu unterschiedlichen Zeiten auftreten.|Chaque crête est le niveau maximal en dBFS de la dernière seconde. Les crêtes peuvent survenir à des moments différents.|Cada pico es el nivel máximo en dBFS del último segundo. Los picos pueden ocurrir en momentos distintos.
Pads|Pads|Sons|Pads
Mic|Mikro|Micro|Micro
Mix · B1|Mix · B1|Mixage · B1|Mezcla · B1
Speech and pads are measured before summing. The B1 mix includes limiting.|Sprache und Pads werden vor dem Mischen gemessen. Der B1-Mix enthält die Pegelbegrenzung.|La parole et les sons sont mesurés séparément avant le mixage. Le mixage B1 est mesuré après le limiteur.|La voz y los pads se miden por separado antes de mezclarse. La mezcla de B1 se mide después del limitador.
These levels are before Windows output. Sending requires a destination and live output.|Pegel vor der Windows-Ausgabe. Zum Senden ein Ziel wählen und die Live-Ausgabe einschalten.|Niveaux avant la sortie Windows. Pour diffuser, choisissez une destination et activez la sortie en direct.|Niveles antes de la salida de Windows. Para emitir, elige un destino y activa la salida en directo.
Mic gap flags|Gemeldete Mikrolücken|Ruptures signalées par le micro|Interrupciones indicadas por el micro
Missing frames|Fehlende Frames|Trames manquantes|Tramas que faltan
Discarded frames|Verworfene Frames|Trames écartées|Tramas descartadas
Check Windows audio queues|Windows-Audiopuffer prüfen|Vérifiez les tampons audio Windows|Comprueba los búferes de audio de Windows
Share of each block’s period|Anteil an der Zeit jedes Audioblocks|Part de la durée de chaque bloc|Porcentaje de la duración de cada bloque
EQ and gain on the B1 master act after Relay. Confirm the final level with the Windows meter.|EQ und Gain von B1 wirken nach Relay. Prüfe den Endpegel mit der Windows-Anzeige.|Le gain et l’égaliseur B1 agissent après Relay. Vérifiez le niveau final sous Windows.|La ganancia y el ecualizador de B1 actúan tras Relay. Comprueba el nivel final en Windows.
Near full scale. Check B1 gain and EQ for clipping.|Fast Vollpegel. Prüfe Gain und EQ von B1 auf Übersteuerung.|Niveau presque maximal. Vérifiez le gain et l’égaliseur B1.|Nivel casi máximo. Revisa la ganancia y el ecualizador de B1.
Missed audio deadline or dropped work|Aussetzer oder verworfene Daten|Retard ou perte de données|Retraso o pérdida de datos
Above target|Über dem Zielwert|Au-dessus de la cible|Por encima del objetivo
Collecting timing samples…|Erfasse Laufzeiten…|Mesure en cours…|Midiendo tiempos…
Within timing targets|Im Zielbereich|Délais respectés|Dentro del objetivo
Callbacks|Audioblöcke|Blocs audio|Bloques de audio
Misses|Zu spät|Retards|Retrasos
Drops|Verworfen|Pertes|Descartes
Overflows|Überläufe|Dépassements|Desbordamientos
Limiter|Limiter|Limiteur|Limitador
Correlation|Korrelation|Corrélation|Correlación
B1 gain adds level after limiting. Check for clipping.|B1 verstärkt nach dem Limiter. Auf Übersteuerung prüfen.|Le gain B1 agit après le limiteur. Vérifiez la saturation.|La ganancia B1 actúa después del limitador. Comprueba la saturación.
B1 EQ can change peak levels.|Der EQ von B1 kann Spitzenpegel ändern.|L’égaliseur B1 peut modifier les crêtes.|El ecualizador de B1 puede cambiar los picos.
Check mono compatibility.|Monokompatibilität prüfen.|Vérifiez la compatibilité mono.|Comprueba la compatibilidad mono.
Timing unavailable|Messung nicht verfügbar|Mesure indisponible|Medición no disponible
Mute not confirmed. Check hardware mute.|Stummschaltung unbestätigt. Hardware prüfen.|Coupure non confirmée. Vérifiez le micro physique.|Silencio sin confirmar. Revisa el micrófono físico.
Session interrupted. Playback and replay cleared.|Sitzung unterbrochen. Wiedergabe beendet und Puffer geleert.|Session interrompue. Lecture arrêtée et mémoire vidée.|Sesión interrumpida. Se detuvo el audio y se borró la memoria.";
        }
    }
}
