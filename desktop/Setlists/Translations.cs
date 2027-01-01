using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        internal static IEnumerable<string> SetlistTables()
        {
            yield return QueueTable;
            yield return @"Setlists|Setlisten|Listes de lecture|Listas de audio
Setlist|Setliste|Liste de lecture|Lista
New setlist|Neue Setliste|Nouvelle liste|Nueva lista
From selection|Aus Auswahl|Par sélection|De selección
From board|Aus Board|Du tableau|Del tablero
Build a running order, shuffle alternate takes or play an intro over a looping bed.|Lege die Reihenfolge fest, rotiere Varianten oder spiele ein Intro über einer Hintergrundschleife.|Créez un ordre de lecture, alternez des prises ou jouez une intro sur une boucle de fond.|Elige un orden, alterna tomas o reproduce una introducción sobre un fondo en bucle.
From board uses the first 64 playable results. Select pads with Ctrl+click to narrow it down.|Aus Board übernimmt die ersten 64 abspielbaren Treffer. Mit Ctrl+Klick wählst du bestimmte Pads.|Du tableau prend les 64 premiers sons disponibles. Ctrl+clic limite la sélection.|Del tablero usa los primeros 64 sonidos disponibles. Selecciona pads con Ctrl+clic para limitarla.
Intro, loop and outro|Intro, Schleife und Outro|Intro, boucle et fin|Intro, bucle y final
Stinger over a bed|Akzent über einer Schleife|Ponctuation sur fond sonore|Golpe sobre fondo sonoro
Rehearse on your monitor first. The separate bed only plays live. Stop sounds cancels every pending start.|Höre zuerst auf deinem Monitor vor. Der Hintergrund spielt nur live. Alles stoppen löscht alle ausstehenden Starts.|Répétez avec le retour. Le fond séparé ne joue qu’en direct. Tout arrêter annule les départs prévus.|Ensaya primero en tu monitor. El fondo solo suena en directo. Parar sonidos cancela los inicios pendientes.
Choose setlist|Setliste wählen|Choisir une liste|Elegir lista
Skip|Weiter|Passer|Saltar
Finish|Beenden|Terminer|Finalizar
Tap|Tippen|Tempo|Pulso
Tap at least twice.|Tippe mindestens zweimal.|Tapez au moins deux fois.|Pulsa al menos dos veces.
Free timing|Ohne Raster|Libre|Libre
Every beat|Jeder Schlag|Chaque temps|Cada pulso
Every 2 beats|Alle 2 Schläge|Tous les 2 temps|Cada 2 pulsos
Every 4 beats|Alle 4 Schläge|Tous les 4 temps|Cada 4 pulsos
Beat grid|Taktraster|Grille de temps|Rejilla de pulsos
Tap before starting. The talk delay lets you hold your own push-to-talk key.|Tippe vor dem Start das Tempo. Der Vorlauf gibt dir Zeit für die Sprechtaste.|Tapez le tempo avant le départ. Le délai laisse le temps d’appuyer sur la touche de parole.|Marca el tempo antes de empezar. El retardo te da tiempo para pulsar la tecla de hablar.
Queue next|Einreihen|Ajouter après|Poner en cola
Clear queue|Warteschlange leeren|Vider la file|Vaciar cola
Running order|Reihenfolge|Ordre de passage|Orden de reproducción
Rehearsal skips the bed and live voices. Finish jumps to the outro. Closing this panel keeps playback running.|Die Probe lässt Hintergrund und Live-Stimmen aus. Beenden springt zum Outro. Die Wiedergabe läuft bei geschlossenem Panel weiter.|La répétition ignore le fond et les voix. Terminer passe à la fin. La lecture continue après fermeture du volet.|El ensayo omite el fondo y las voces en directo. Finalizar salta al cierre. La reproducción continúa al cerrar el panel.
{0} queued|{0} vorgemerkt|{0} en file|{0} en cola
Random|Zufällig|Aléatoire|Aleatoria
Seed|Startwert|Graine|Semilla
Bed|Hintergrund|Fond|Fondo
Track|Titel|Piste|Pista
Intro|Intro|Intro|Intro
Outro|Outro|Fin|Final
Queue|Warteschlange|File|Cola
Weight|Gewicht|Poids|Peso
Takes|Varianten|Prises|Tomas
In order|Reihenfolge|Dans l’ordre|En orden
Shuffle|Zufällig|Aléatoire|Aleatorio
Weighted shuffle|Gewichtet|Pondéré|Ponderado
Edit setlist|Setliste bearbeiten|Modifier la liste|Editar lista
Setlist name|Setlistenname|Nom de la liste|Nombre de lista
Role|Rolle|Rôle|Función
Loop count|Durchläufe|Répétitions|Repeticiones
Weight gives this track extra tickets in weighted shuffle. Alternates rotate on each draw.|Bei gewichteter Auswahl erhält dieser Titel mehr Lose. Die Varianten wechseln je Ziehung.|La pondération accorde plus de tirages à cette piste. Les prises alternent à chaque tirage.|El peso da más oportunidades en el sorteo ponderado. Las tomas rotan con cada selección.
Add take|Variante|Ajouter prise|Añadir toma
The bed loops under the intro and tracks, then stops before the outro.|Der Hintergrund läuft unter Intro und Titeln und stoppt vor dem Outro.|Le fond boucle pendant l’intro et les pistes, puis s’arrête avant la fin.|El fondo se repite bajo la intro y las pistas y se para antes del final.
Remove track|Titel entfernen|Retirer la piste|Quitar pista
Choose a sound below to begin.|Wähle unten einen Sound.|Choisissez un son ci-dessous.|Elige un sonido abajo.
Edit track|Titel bearbeiten|Modifier la piste|Editar pista
Play order|Reihenfolge|Ordre de lecture|Orden
Main passes|Hauptdurchläufe|Passages|Pasadas
Tap a row to change its role, loop count or alternate takes. Intros run first and outros run last.|Wähle eine Zeile für Rolle, Durchläufe und Varianten. Intros kommen zuerst, Outros zuletzt.|Touchez une ligne pour le rôle, les répétitions ou prises. Les intros passent d’abord, les fins en dernier.|Pulsa una fila para ajustar función, repeticiones o tomas. Las intros van primero y los finales al final.
Add track|Hinzufügen|Ajouter|Añadir
Fixed seed|Fester Startwert|Graine fixe|Semilla fija
Avoid last|Letzte meiden|Éviter les derniers|Evitar últimos
A fixed seed repeats the same order. Shuffle avoids recent tracks while alternatives remain.|Ein fester Startwert wiederholt die Reihenfolge. Die Zufallswahl meidet letzte Titel, solange Alternativen verfügbar sind.|Une graine fixe répète le même ordre. Le tirage évite les dernières pistes tant que possible.|La semilla fija repite el orden. El modo aleatorio evita pistas recientes mientras haya alternativas.
Timing|Zeitsteuerung|Minutage|Tiempos
Tempo in BPM|Tempo in BPM|Tempo en BPM|Tempo en BPM
Tap tempo|Tempo tippen|Battre la mesure|Marcar tempo
Tap to set|Zum Einstellen tippen|Taper pour régler|Pulsa para ajustar
Count in|Einzählen|Décompte|Cuenta atrás
beats|Schläge|temps|pulsos
Talk delay|Sprechvorlauf|Délai de parole|Retardo de voz
Relay waits for your talk delay, then counts in and aligns starts to the next grid line. It never presses a talk key.|Relay wartet den Vorlauf ab, zählt ein und startet am nächsten Rasterpunkt. Es drückt keine Sprechtaste.|Relay attend le délai, décompte puis aligne le départ sur la grille. Il n’appuie jamais sur votre touche de parole.|Relay espera el retardo, cuenta y alinea el inicio con la rejilla. Nunca pulsa tu tecla de hablar.
Delete setlist|Setliste löschen|Supprimer la liste|Eliminar lista
Save setlist|Speichern|Enregistrer|Guardar lista
Enter a tempo from 40 to 240 BPM.|Tempo von 40 bis 240 BPM eingeben.|Entrez un tempo de 40 à 240 BPM.|Introduce un tempo de 40 a 240 BPM.
Enter a whole number for the seed.|Gib eine ganze Zahl als Startwert an.|Utilisez une graine entière.|Usa una semilla entera.
Choose a setlist name up to 64 characters.|Wähle einen Namen bis 64 Zeichen.|Choisissez un nom de 64 caractères au plus.|Elige un nombre de hasta 64 caracteres.
Add between 1 and 64 tracks.|Füge 1 bis 64 Titel hinzu.|Ajoutez 1 à 64 pistes.|Añade entre 1 y 64 pistas.
Check the order, number of passes and repeat limit.|Prüfe Reihenfolge, Durchläufe und Wiederholungsgrenze.|Vérifiez l’ordre, les passages et la limite de répétition.|Revisa orden, pasadas y límite de repetición.
Check tempo, countdown and talk delay.|Prüfe Tempo, Einzählen und Vorlauf.|Vérifiez le tempo, le décompte et le délai.|Revisa tempo, cuenta atrás y retardo.
Check each track, weight and loop count.|Prüfe Titel, Gewichtung und Durchläufe.|Vérifiez pistes, poids et répétitions.|Revisa pistas, peso y repeticiones.
Use up to seven distinct alternate takes.|Nutze bis zu sieben verschiedene Varianten.|Utilisez jusqu’à sept prises différentes.|Usa hasta siete tomas distintas.
Use one background bed per setlist.|Nutze einen Hintergrund pro Setliste.|Utilisez un seul fond par liste.|Usa un fondo por lista.
Add a track or intro above the bed.|Füge einen Titel oder ein Intro zum Hintergrund hinzu.|Ajoutez une piste ou une intro sur le fond.|Añade una pista o intro sobre el fondo.
Reduce passes, weights or loops to stay within 512 plays.|Reduziere Durchläufe oder Gewichte auf maximal 512 Starts.|Réduisez passages, poids ou répétitions pour rester sous 512 lectures.|Reduce pasadas, pesos o bucles para no superar 512 reproducciones.
Hold talk|Sprechtaste halten|Maintenez la touche|Mantén pulsado
Waiting for beat|Warte auf Schlag|Attente du temps|Esperando pulso
Missing pad #{0}. Relink it or change the list.|Pad #{0} fehlt. Neu zuordnen oder Liste ändern.|Pad nº {0} absent. Réassociez-le ou modifiez la liste.|Falta el pad n.º {0}. Enlázalo o cambia la lista.
Choose a separate pad for the bed.|Wähle ein eigenes Pad für den Hintergrund.|Choisissez un pad de fond distinct.|Elige un pad aparte para el fondo.
That setlist name is taken.|Setlistenname vergeben.|Nom déjà utilisé.|Nombre de lista en uso.
Unmute before starting a setlist.|Vor dem Start die Stummschaltung aufheben.|Réactivez le son avant le départ.|Quita el silencio antes de empezar.
Stop the current setlist first.|Stoppe zuerst die laufende Setliste.|Arrêtez la liste en cours.|Detén primero la lista actual.
Stop the current scene first.|Stoppe zuerst die aktuelle Szene.|Arrêtez d’abord la scène.|Detén la escena actual primero.
Start a setlist before queuing a pad.|Starte zuerst eine Setliste.|Lancez une liste avant d’ajouter un pad.|Inicia una lista antes de poner un pad en cola.
This run has reached its queue limit.|Warteschlange für diesen Durchlauf voll.|Limite de file atteinte pour cette lecture.|Se alcanzó el límite de cola de esta sesión.
Choose a playable pad.|Wähle ein abspielbares Pad.|Choisissez un pad disponible.|Elige un pad disponible.
A pad was unavailable or cooling down. Setlist stopped.|Pad nicht verfügbar oder gesperrt. Setliste gestoppt.|Pad indisponible ou en délai. Liste arrêtée.|Pad no disponible o en espera. Lista detenida.
Playback did not start in time. Setlist stopped.|Wiedergabe zu spät. Setliste gestoppt.|Départ en retard. Liste arrêtée.|La reproducción no empezó a tiempo. Lista detenida.
A scheduled start was late. Setlist stopped.|Geplanter Start verspätet. Setliste gestoppt.|Départ prévu en retard. Liste arrêtée.|Inicio programado tardío. Lista detenida.";
        }
    }
}
