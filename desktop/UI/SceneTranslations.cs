using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> SceneTables(){
            yield return @"Pick one|Zufallsauswahl|Choix aléatoire|Elegir al azar
Show prompt|Hinweis|Rappel|Mostrar aviso
Mint · sound   /   Violet · voice   /   Amber · stop or prompt|Mint · Sound   /   Lila · Stimme   /   Gold · Stopp oder Hinweis|Menthe · son   /   Violet · voix   /   Ambre · arrêt ou rappel|Menta · sonido   /   Violeta · voz   /   Ámbar · fin o aviso
Prompt text|Hinweistext|Message|Texto del aviso
Display time · ms|Anzeigedauer · ms|Durée · ms|Duración · ms
Add a choice|Auswahl hinzufügen|Ajouter un choix|Añadir opción
Remove choice|Auswahl entfernen|Retirer ce choix|Quitar opción
Edit cue|Einsatz bearbeiten|Modifier le repère|Editar señal
Remove cue|Einsatz entfernen|Retirer le repère|Quitar señal
Choose 2 to 12 different sounds.|Wähle 2 bis 12 verschiedene Sounds.|Choisissez entre 2 et 12 sons différents.|Elige de 2 a 12 sonidos diferentes.
Rehearsal repeats the next draw. Live playback advances it.|Die Probe wiederholt die nächste Auswahl. Live wird danach neu gewählt.|La répétition conserve le prochain choix. La lecture en direct le renouvelle.|El ensayo conserva la próxima elección. El directo la renueva.
Enter one line of text, up to 64 characters.|Gib eine Zeile mit bis zu 64 Zeichen ein.|Saisissez une ligne de 64 caractères maximum.|Escribe una línea de hasta 64 caracteres.
Use a display time from 250 to 15,000 ms.|Wähle eine Anzeigedauer von 250 bis 15.000 ms.|Choisissez une durée entre 250 et 15 000 ms.|Elige una duración de entre 250 y 15 000 ms.
Use the same start time as a sound to show a reminder in Relay.|Nutze dieselbe Startzeit wie beim Sound, um in Relay einen Hinweis anzuzeigen.|Utilisez le même départ qu’un son pour afficher un rappel dans Relay.|Usa el mismo inicio que un sonido para mostrar un aviso en Relay.
Check the scene action and its details.|Prüfe die Szenenaktion und ihre Angaben.|Vérifiez l’action de la scène et ses paramètres.|Revisa la acción de la escena y sus datos.
Enter a nonnegative seed.|Gib einen Startwert ab null ein.|Saisissez une graine positive ou nulle.|Introduce una semilla de cero o más.
Add a sound or prompt to rehearse this scene.|Füge für die Probe einen Sound oder Hinweis hinzu.|Ajoutez un son ou un message pour répéter cette scène.|Añade un sonido o aviso para ensayar esta escena.";
        }
    }
}
