using System.Collections.Generic;
namespace Relay
{
    internal static partial class Loc
    {
        internal static IEnumerable<string> ClipTables()
        {
            yield return @"Clip Studio|Clip-Studio|Studio de montage|Estudio de clips
Source waveform|Quellwellenform|Forme d’onde source|Onda original
Output timeline|Zeitachse der Ausgabe|Chronologie de sortie|Línea de tiempo de salida
Loading waveform…|Lade Wellenform…|Chargement de l’onde…|Cargando forma de onda…
Fit|Einpassen|Ajuster|Ajustar
Fit region|Bereich einpassen|Ajuster la région|Ajustar región
Zoom in|Vergrößern|Agrandir|Ampliar
Zoom out|Verkleinern|Réduire|Reducir
Cursor · s|Cursor · s|Curseur · s|Cursor · s
Cursor in seconds|Cursor in Sekunden|Curseur en secondes|Cursor en segundos
Marker|Marker|Repère|Marca
Add marker · M|Marker setzen · M|Ajouter un repère · M|Añadir marca · M
Split here|Hier teilen|Scinder ici|Dividir aquí
Split at cursor · S|Am Cursor teilen · S|Scinder au curseur · S|Dividir en el cursor · S
Nearest zero crossing|Nächster Nulldurchgang|Passage par zéro le plus proche|Cruce por cero más cercano
Click to position the cursor. Drag either edge to trim. Scroll to zoom, Shift + scroll to pan.|Klicke, um den Cursor zu setzen. Ziehe die Ränder zum Kürzen. Mausrad zoomt, Umschalt + Mausrad verschiebt.|Cliquez pour placer le curseur. Tirez un bord pour rogner. Molette pour zoomer, Maj + molette pour déplacer.|Haz clic para colocar el cursor. Arrastra los bordes para recortar. La rueda acerca, Mayús + rueda desplaza.
Phase warning|Phasenwarnung|Risque d’annulation|Aviso de fase
Hear region|Bereich hören|Écouter la région|Oír región
S splits. M adds a marker. Alt + arrows reorder. Ctrl + Z undoes.|S teilt, M setzt einen Marker. Alt + Pfeil sortiert. Strg + Z macht den Schritt rückgängig.|S scinde. M ajoute un repère. Alt + flèches réordonne. Ctrl + Z annule.|S divide. M añade una marca. Alt + flechas reordena. Ctrl + Z deshace.
Undo|Rückgängig|Annuler|Deshacer
Redo|Wiederholen|Rétablir|Rehacer
Reset|Zurücksetzen|Réinitialiser|Reiniciar
Save draft|Entwurf sichern|Enregistrer le projet|Guardar borrador
Saving…|Speichern…|Enregistrement…|Guardando…
Draft restored|Entwurf geladen|Projet restauré|Borrador restaurado
Draft saved|Gespeichert|Projet enregistré|Borrador guardado
Unsaved draft|Ungespeichert|Projet non enregistré|Sin guardar
The draft could not be loaded. A new edit starts from the pad.|Der Entwurf ließ sich nicht laden. Die Bearbeitung beginnt mit dem Pad.|Impossible de charger le projet. Un nouveau montage part du pad.|No se pudo cargar el borrador. El nuevo montaje parte del pad.
Region|Bereich|Région|Región
Markers|Marker|Repères|Marcas
Mix|Mix|Mixage|Mezcla
Region name|Bereichsname|Nom de la région|Nombre de región
Start here|Start hier|Début ici|Inicio aquí
End here|Ende hier|Fin ici|Fin aquí
Fade in · ms|Einblenden · ms|Fondu initial · ms|Entrada · ms
Fade out · ms|Ausblenden · ms|Fondu final · ms|Salida · ms
Gap first · ms|Pause davor · ms|Pause avant · ms|Pausa previa · ms
Duck envelope|Absenkung|Atténuation|Atenuación
From · %|Von · %|De · %|Desde · %
To · %|Bis · %|À · %|Hasta · %
Lower a section of this region. Enter its start and end as percentages of the region. Set depth to 0 dB to bypass.|Senke einen Abschnitt ab. Gib Start und Ende in Prozent dieses Bereichs ein. Bei 0 dB ist die Absenkung aus.|Atténuez une partie de la région. Indiquez son début et sa fin en pourcentage de la région. Réglez à 0 dB pour désactiver.|Atenúa una parte de esta región. Indica el inicio y el fin como porcentajes de la región. Pon 0 dB para desactivar.
Marker name|Markername|Nom du repère|Nombre de marca
Add marker|Marker setzen|Ajouter un repère|Añadir marca
Split at markers|An Markern teilen|Scinder aux repères|Dividir por marcas
Remove marker|Marker entfernen|Retirer le repère|Quitar marca
Markers stay on the source as regions move.|Die Marker bleiben beim Verschieben der Bereiche an der Quellposition.|Les repères restent sur la source si les régions changent de place.|Las marcas se quedan en el original al mover regiones.
Select a time to jump there. A split uses the marker name for the next region.|Klicke auf eine Zeit, um dorthin zu springen. Beim Teilen erhält der nächste Bereich den Markernamen.|Cliquez sur un temps pour y aller. La région suivante prend le nom du repère à la découpe.|Elige un tiempo para saltar a él. El corte usa el nombre de la marca para la siguiente región.
Variant name|Variantenname|Nom de la variante|Nombre de variante
Stereo image|Stereobild|Image stéréo|Imagen estéreo
Selected region after mixing|Gewählter Bereich nach dem Mix|Région choisie après mixage|Región elegida tras la mezcla
100% keeps the source width. 0% renders mono. If the channels cancel in mono, try inverting the right channel.|100 % behält die ursprüngliche Breite. 0 % erzeugt Mono. Löschen sich die Kanäle in Mono aus, invertiere testweise den rechten Kanal.|100 % garde la largeur initiale. 0 % produit du mono. Si les canaux s’annulent en mono, inversez le canal droit pour essayer.|100 % conserva la anchura original. 0 % produce mono. Si los canales se anulan en mono, prueba a invertir el canal derecho.
Compare|Vergleichen|Comparer|Comparar
A plays the saved pad. B plays the edit. The louder preview is reduced to match the quieter one. Mono checks the edit without changing its width setting.|A spielt das gespeicherte Pad. B spielt die Bearbeitung. Die lautere Vorschau wird an die leisere angeglichen. Mono prüft den Mix ohne die Breite zu ändern.|A lit le pad enregistré. B lit le montage. Le plus fort des deux est atténué au niveau de l’autre. Mono vérifie le montage sans changer la largeur.|A reproduce el pad guardado. B reproduce el montaje. Se reduce el nivel más alto para igualar el más bajo. Mono comprueba la mezcla sin cambiar la anchura.
Preview matching does not change saved levels. High peaks are reduced before saving.|Der Vorschauabgleich ändert die gespeicherten Pegel nicht. Zu hohe Spitzen werden vor dem Speichern reduziert.|La comparaison ne change pas les niveaux enregistrés. Les crêtes excessives sont réduites avant l’enregistrement.|La comparación no cambia los niveles guardados. Se reducen los picos excesivos al guardar.
Maximum length is 180 seconds. Each draft can hold 64 regions and 64 markers.|Maximal 180 Sekunden mit bis zu 64 Bereichen und 64 Markern pro Entwurf.|Durée maximale de 180 secondes avec 64 régions et 64 repères par projet.|Duración máxima de 180 segundos con 64 regiones y 64 marcas por borrador.
A · Original|A · Original|A · Original|A · Original
B · Edit|B · Schnitt|B · Montage|B · Montaje
Mono|Mono|Mono|Mono
Level-matched original|Original mit Pegelabgleich|Original à niveau égal|Original a igual nivel
Level-matched edit|Schnitt mit Pegelabgleich|Montage à niveau égal|Montaje a igual nivel
Hear the edited mix in mono|Bearbeitung in Mono hören|Écouter le montage en mono|Oír la mezcla en mono
Level-matched preview · monitor only|Pegelabgleich · nur Kopfhörer|Niveau égalisé · retour seul|Nivel igualado · solo monitor
Mono check · monitor only|Monotest · nur Kopfhörer|Test mono · retour seul|Prueba mono · solo monitor
Private region preview|Private Bereichsvorschau|Écoute privée de la région|Escucha privada de la región
Private previews use your monitor. The original pad stays unchanged.|Private Vorschau über den Monitor. Das Originalpad bleibt unverändert.|Écoute privée sur votre retour. Le pad initial reste intact.|Escucha privada por el monitor. El pad original queda intacto.
Too quiet to match levels. Playing at rendered gain.|Zu leise für den Pegelabgleich. Wiedergabe mit dem berechneten Pegel.|Trop faible pour équilibrer les niveaux. Lecture au niveau du rendu.|Demasiado bajo para igualar niveles. Se usa el nivel del montaje.
Stop preview or cancel render|Vorschau stoppen oder Berechnung abbrechen|Arrêter l’écoute ou annuler le rendu|Parar escucha o cancelar proceso
Stopped|Gestoppt|Arrêté|Detenido
Slice to pads|Pads trennen|Découper en pads|Dividir en pads
Save variant|Variante sichern|Créer une variante|Guardar variante
One pad for the full edit|Ein Pad für den gesamten Schnitt|Un pad pour tout le montage|Un pad para todo el montaje
One pad per region|Ein Pad pro Bereich|Un pad par région|Un pad por región
Save variant joins the running order into one pad. Slice to pads creates one pad per region.|Variante sichern verbindet alle Bereiche zu einem Pad. Pads trennen erzeugt je ein Pad pro Bereich.|Créer une variante regroupe le montage en un pad. Découper en pads crée un pad par région.|Guardar variante une el montaje en un pad. Dividir en pads crea un pad por región.
Saved pads|Gespeicherte Pads|Pads enregistrés|Pads guardados
Undo on the board removes this batch.|Rückgängig auf dem Board entfernt die Gruppe.|Annuler sur le tableau retire ce lot.|Deshacer en el tablero quita este lote.
The source changed. Reopen Clip Studio.|Quelle geändert. Öffne das Clip-Studio erneut.|Source modifiée. Rouvrez le studio de montage.|El original cambió. Vuelve a abrir el estudio de clips.
Enter a time inside the source.|Gib eine Zeit innerhalb der Quelle ein.|Indiquez un temps dans la source.|Indica un tiempo dentro del original.
Check your region, marker and mix settings.|Prüfe Bereiche, Marker und Mix.|Vérifiez les régions, les repères et le mixage.|Revisa las regiones, las marcas y la mezcla.
Select up to 180 seconds in Edit sound first.|Wähle in Sound bearbeiten zuerst bis zu 180 Sekunden aus.|Sélectionnez d’abord 180 secondes maximum dans Modifier le son.|Selecciona hasta 180 segundos en Editar sonido.
Place the cursor inside a region.|Setze den Cursor in einen Bereich.|Placez le curseur dans une région.|Pon el cursor dentro de una región.
Add a marker inside a region first.|Setze zuerst einen Marker in einem Bereich.|Ajoutez d’abord un repère dans une région.|Añade primero una marca dentro de una región.
Use up to 64 markers.|Bis zu 64 Marker möglich.|Utilisez 64 repères maximum.|Usa hasta 64 marcas.
Use up to 64 regions and 180 seconds of output.|Bis zu 64 Bereiche und 180 Sekunden Ausgabe möglich.|Maximum de 64 régions et 180 secondes de sortie.|Máximo de 64 regiones y 180 segundos de salida.
Use up to 360 seconds of source regions.|Nutze höchstens 360 Sekunden Quellmaterial.|Utilisez 360 secondes de source au maximum.|Usa hasta 360 segundos de material original.";
        }
    }
}
