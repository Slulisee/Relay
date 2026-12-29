using System.Collections.Generic;
namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> TransportTables()
        {
            yield return @"Each row controls one copy. Solo replaces the private preview while live playback continues.|Jede Zeile steuert eine Kopie. Solo ersetzt die private Vorschau. Die Live-Wiedergabe läuft weiter.|Chaque ligne pilote une copie. Solo remplace l’écoute privée sans interrompre le direct.|Cada fila controla una copia. Solo sustituye la escucha privada mientras continúa el directo.
Seek|Springen|Aller|Saltar
Seek position|Zielposition|Position cible|Posición de destino
End solo|Solo aus|Fin solo|Fin solo
Copy level|Pegel dieser Kopie|Niveau de la copie|Nivel de copia
Level locked|Pegel gesperrt|Niveau verrouillé|Nivel bloqueado
Pause|Pause|Pause|Pausar
Resume|Weiter|Reprendre|Reanudar
Solo|Solo|Solo|Solo
Private solo|Privates Solo|Solo privé|Solo privado
Fade stop|Ausblenden|Fondu final|Atenuar
Fade duration|Ausblenddauer|Durée du fondu|Duración del fundido
Fading|Blendet aus|En fondu|Atenuando
No pad send|Kein Send aktiv|Aucun envoi|Sin envío
Waiting for playback details…|Warte auf Wiedergabedetails…|En attente des détails de lecture…|Esperando los datos de reproducción…";
        }
    }
}
