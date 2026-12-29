using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> PriorityTables()
        {
            yield return @"Playback priority|Wiedergabepriorität|Priorité de lecture|Prioridad de reproducción
Low|Niedrig|Basse|Baja
Normal|Normal|Normale|Normal
High|Hoch|Haute|Alta
At capacity|Bei Auslastung|À capacité maximale|Al alcanzar el límite
Protect|Schützen|Protéger|Proteger
When all 16 slots are full, new sounds can replace unprotected sounds of equal or lower priority. Group stops and repeat behavior still apply.|Wenn alle 16 Plätze belegt sind, können neue Sounds ungeschützte Sounds mit gleicher oder niedrigerer Priorität ersetzen. Gruppenstopps und Wiederholungen gelten weiter.|Quand les 16 places sont prises, un son peut remplacer un son non protégé de priorité égale ou inférieure. Les arrêts de groupe et les règles de répétition restent actifs.|Al ocupar los 16 espacios, un sonido nuevo puede sustituir a otro sin protección de igual o menor prioridad. Se mantienen las paradas de grupo y la repetición.
Playback full. Stop a sound or change its playback protection or priority.|Alle Plätze belegt. Stoppe einen Sound oder ändere seinen Schutz oder seine Priorität.|Toutes les places sont prises. Arrêtez un son ou modifiez sa protection ou sa priorité.|No quedan espacios. Detén un sonido o cambia su protección o prioridad.
Update the audio engine to use protected playback or priority.|Aktualisiere die Audio-Engine, um Wiedergabeschutz und Priorität zu nutzen.|Mettez à jour le moteur audio pour utiliser la protection ou la priorité de lecture.|Actualiza el motor de audio para usar la protección o la prioridad de reproducción.";
        }
    }
}
