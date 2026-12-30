using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> SceneTables(){
            yield return @"Click a marker to edit. Click empty space to set a time.|Klicke zum Bearbeiten auf eine Marke oder setze die Zeit im freien Bereich.|Cliquez sur un repère pour le modifier, ou dans un espace libre pour régler l’heure de départ.|Pulsa una marca para editarla o un espacio libre para fijar el inicio.
Audio clock|Audiotakt|Horloge audio|Reloj de audio
Short sounds, fades and stops follow the audio engine. Use the regular clock for voice changes or long files.|Kurze Sounds, Blenden und Stopps folgen dem Audiotakt. Für Stimmwechsel und lange Dateien schalte ihn aus.|Le moteur audio synchronise les sons courts, les fondus et les arrêts. Désactivez cette option pour les voix et les fichiers longs.|El motor de audio sincroniza los sonidos cortos, los fundidos y las paradas. Desactiva esta opción para cambios de voz o archivos largos.
Cue times start at zero. At the end, sounds stop and temporary voices return to normal. Rehearsal plays single sounds privately and skips voices.|Die Zeiten beginnen bei null. Am Ende stoppen Sounds und vorübergehende Stimmen. Die Probe spielt einzelne Sounds privat ohne Stimmwechsel.|Les temps commencent à zéro. À la fin, les sons s’arrêtent et les voix temporaires sont retirées. La répétition joue les sons seuls, en privé.|Los tiempos empiezan en cero. Al terminar, se detienen los sonidos y las voces temporales. El ensayo reproduce sonidos individuales en privado, sin voces.
Sounds took too long to prepare. Use Keep ready and try again.|Die Vorbereitung hat zu lange gedauert. Nutze „Bereithalten“ und versuche es erneut.|La préparation a pris trop de temps. Gardez les sons prêts et réessayez.|La preparación tardó demasiado. Mantén los sonidos listos y vuelve a intentarlo.
Audio clock needs short sounds that fit in memory.|Der Audiotakt braucht kurze Sounds, die in den Speicher passen.|L’horloge audio nécessite des sons courts qui tiennent en mémoire.|El reloj de audio necesita sonidos cortos que quepan en la memoria.
Turn off Audio clock to use voice cues.|Für Stimmwechsel schalte den Audiotakt aus.|Désactivez l’horloge audio pour changer de voix.|Desactiva el reloj de audio para cambiar de voz.
Audio clock needs a Play sound cue.|Der Audiotakt braucht mindestens einen Sound.|L’horloge audio nécessite au moins un son à jouer.|El reloj de audio necesita al menos un sonido para reproducir.
Turn off Audio clock for sounds with a linked voice or cooldown.|Schalte den Audiotakt für Sounds mit verknüpfter Stimme oder Wartezeit aus.|Désactivez l’horloge audio pour les sons avec une voix liée ou un délai de réutilisation.|Desactiva el reloj de audio si un sonido tiene una voz vinculada o un tiempo de espera.
Audio clock busy or route changed. Nothing was queued.|Audiotakt belegt oder Signalweg geändert. Nichts wurde vorgemerkt.|Horloge audio occupée ou routage modifié. Rien n’a été programmé.|Reloj de audio ocupado o ruta modificada. No se programó nada.
Fade level|Pegel ändern|Fondu|Transición
Target level|Zielpegel|Niveau cible|Nivel final
Fade time · ms|Dauer · ms|Durée du fondu · ms|Duración · ms
Play the sound first. Only this scene’s copies change. 100% restores the original level. 0% keeps playing silently.|Starte den Sound zuerst. Nur diese Szene ändert die Lautstärke. 100 % stellt den Ausgangspegel wieder her. Bei 0 % läuft der Sound lautlos weiter.|Lancez le son d’abord. Seules les lectures de cette scène changent. 100 % rétablit le niveau initial. À 0 %, la lecture continue en silence.|Reproduce el sonido primero. Solo cambian las copias de esta escena. El 100 % restaura el nivel inicial. Al 0 % continúa en silencio.
Choose a level from 0 to 200% and a fade of 1 to 180,000 ms.|Wähle einen Pegel von 0 bis 200 % und eine Dauer von 1 bis 180.000 ms.|Choisissez un niveau de 0 à 200 % et une durée de 1 à 180 000 ms.|Elige un nivel del 0 al 200 % y una duración de 1 a 180 000 ms.";
            yield return @"Push-to-talk|Sprechtaste|Appuyer pour parler|Pulsar para hablar
Pad delay|Pad-Verzögerung|Délai des sons|Retardo de sonidos
Already waiting for 16 sounds.|Es warten bereits 16 Sounds.|16 sons sont déjà en attente.|Ya hay 16 sonidos en espera.
Hold Space or press here|Leertaste oder hier halten|Maintenir Espace ou appuyer ici|Mantén Espacio o pulsa aquí
Test with output off. This exercise is silent.|Übe bei ausgeschalteter Ausgabe. Der Test bleibt stumm.|Testez avec la sortie coupée. Cet exercice est silencieux.|Prueba con la salida apagada. El ejercicio es silencioso.
Turn off live output to practice.|Zum Üben die Live-Ausgabe ausschalten.|Coupez la sortie en direct pour vous entraîner.|Desactiva la salida en directo para practicar.
Released before the start. Try holding longer.|Vor dem Start losgelassen. Halte die Taste länger.|Relâché trop tôt. Maintenez plus longtemps.|Has soltado antes del inicio. Mantén más tiempo.
You held through the start. Keep holding until the sound ends.|Start erreicht. Halte die Taste bis zum Ende des Sounds.|Départ atteint. Maintenez jusqu’à la fin du son.|Has llegado al inicio. Mantén hasta el final del sonido.
If chat cuts off the start, hold your talk key as you trigger a pad. Try 150 ms, then adjust with a listener.|Wenn der Anfang im Chat fehlt, halte beim Start die Sprechtaste. Probiere 150 ms und passe die Zeit mit einem Zuhörer an.|Si le début est coupé dans le chat, maintenez la touche de parole en lançant le son. Essayez 150 ms puis ajustez avec un auditeur.|Si el chat corta el inicio, mantén tu tecla de voz al lanzar el sonido. Prueba 150 ms y ajústalo con alguien que te escuche.
Only direct sends wait. Previews, local-only playback, scenes and setlists keep their own timing.|Nur direkte Live-Sounds warten. Vorschau, rein lokale Ausgabe, Szenen und Setlisten behalten ihr eigenes Timing.|Seuls les envois directs attendent. Les écoutes privées, la lecture locale, les scènes et les listes gardent leur rythme.|Solo esperan los envíos directos. Las vistas previas, la escucha local, las escenas y las listas conservan sus propios tiempos.
Try the timing|Timing testen|Tester le délai|Probar el retardo
Space stands in for your talk key here. Relay cannot open or verify a game’s voice gate.|Die Leertaste ersetzt hier deine Sprechtaste. Relay kann die Sprachübertragung im Spiel weder öffnen noch prüfen.|Ici, Espace remplace votre touche de parole. Relay ne peut ni ouvrir ni vérifier la transmission vocale du jeu.|Aquí Espacio sustituye a tu tecla de voz. Relay no puede abrir ni verificar la transmisión del juego.
Save delay|Verzögerung speichern|Enregistrer le délai|Guardar retardo";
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
