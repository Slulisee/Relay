using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> LibraryTables(){
            yield return @"Check sounds|Sounds prüfen|Vérifier les sons|Revisar sonidos
Not on list|Nicht auf der Liste|Hors liste|Fuera de la lista
Includes alternate takes and endings. Memory estimates include your existing ready list. This checks sounds only.|Varianten und Endtöne sind enthalten. Die Schätzung umfasst deine vorgemerkten Sounds. Nur die Sounds werden geprüft.|Inclut les variantes et les sons de fin. La mémoire estimée comprend la liste existante. Seuls les sons sont vérifiés.|Incluye tomas alternativas y finales. La estimación de memoria incluye tu lista actual. Solo se comprueban los sonidos.
No sounds to prepare.|Keine Sounds vorzubereiten.|Aucun son à préparer.|No hay sonidos que preparar.
All sounds are ready.|Alle Sounds sind bereit.|Tous les sons sont prêts.|Todos los sonidos están listos.
This would exceed 64 sounds. Free slots in the ready list.|Mehr als 64 Sounds. Gib Plätze auf der Liste frei.|Plus de 64 sons. Libérez des places dans la liste.|Más de 64 sonidos. Libera espacios en la lista.
This would exceed 64 MiB. Free space in the ready list.|Mehr als 64 MiB. Gib Speicher in der Liste frei.|Plus de 64 Mio. Libérez de la mémoire dans la liste.|Más de 64 MiB. Libera memoria en la lista.
New sounds to add · {0}. Existing choices stay on the list.|Neue Sounds · {0}. Deine bisherige Auswahl bleibt erhalten.|Sons à ajouter · {0}. Vos choix actuels sont conservés.|Sonidos para añadir · {0}. Se conserva tu selección actual.";
            yield return @"Ready list|Startbereite Sounds|Sons prêts|Sonidos listos
Keep ready|Bereithalten|Garder prêt|Mantener listo
On ready list|Vorgemerkt|En attente|Pendiente
Remove from ready list|Nicht mehr bereithalten|Retirer de la liste|Quitar de la lista
Add favorites|Favoriten laden|Ajouter favoris|Añadir favoritos
Add the first four starred sounds in the current results.|Die ersten vier markierten Favoriten aus den aktuellen Ergebnissen hinzufügen.|Ajouter les quatre premiers favoris des résultats actuels.|Añade los cuatro primeros favoritos de los resultados actuales.
Prepare again|Neu laden|Réessayer|Reintentar
Keep up to 64 sounds ready.|Bis zu 64 Sounds können bereitgehalten werden.|Vous pouvez garder jusqu’à 64 sons prêts.|Puedes mantener hasta 64 sonidos listos.
The ready list exceeds 64 MiB.|Die Liste überschreitet 64 MiB.|La liste dépasse 64 Mio.|La lista supera los 64 MiB.
Could not verify the audio cache.|Audiopuffer konnte nicht geprüft werden.|Impossible de vérifier le cache audio.|No se pudo verificar la caché de audio.
Remove {0} from the ready list|{0} nicht mehr bereithalten|Retirer {0} de la liste|Quitar {0} de la lista
Choose Keep ready from a sound’s menu or add your first four favorites.|Wähle im Soundmenü „Bereithalten“ oder lade deine ersten vier Favoriten.|Choisissez « Garder prêt » dans le menu d’un son ou ajoutez vos quatre premiers favoris.|Elige «Mantener listo» en el menú de un sonido o añade tus cuatro primeros favoritos.
Connect to prepare these sounds. Output can stay off.|Verbinde die Audiogeräte. Die Ausgabe kann ausgeschaltet bleiben.|Connectez les appareils audio. La sortie peut rester coupée.|Conecta el audio para preparar los sonidos. La salida puede seguir desactivada.
Waiting for the game profile to end|Wartet auf das Ende des Spielprofils|En attente de la fin du profil de jeu|En espera del fin del perfil de juego
Loading audio…|Audio wird geladen…|Chargement audio…|Cargando audio…
Not ready|Nicht bereit|Non prêt|No está listo
Ready sounds stay in memory across boards. For audio over 8 seconds, Relay keeps the first 250 ms from the trim point and streams the rest.|Bereite Sounds bleiben beim Boardwechsel im Speicher. Bei mehr als 8 Sekunden hält Relay 250 ms ab dem Schnittpunkt bereit und liest den Rest beim Abspielen.|Les sons prêts restent en mémoire quand vous changez de tableau. Au-delà de 8 s, Relay garde 250 ms à partir du début choisi et lit la suite depuis le disque.|Los sonidos listos siguen en memoria al cambiar de tablero. Para audios de más de 8 s, Relay conserva 250 ms desde el recorte y lee el resto del disco.";
            yield return @"Library tools|Bibliothek|Bibliothèque|Biblioteca
Now playing|Wiedergabe|En lecture|En reproducción
Nothing is playing.|Keine Wiedergabe.|Aucun son en cours.|No se reproduce nada.
Copy anonymous report|Anonymen Bericht kopieren|Copier le rapport anonyme|Copiar informe anónimo
Saved search|Gespeicherte Suche|Recherche enregistrée|Búsqueda guardada
SAVED SEARCHES|SUCHANFRAGEN|RECHERCHES|BÚSQUEDAS
Save search|Suche speichern|Enregistrer|Guardar búsqueda
Update search|Suche aktualisieren|Mettre à jour|Actualizar búsqueda
Remove search|Suche löschen|Supprimer|Borrar búsqueda
Remove saved search?|Gespeicherte Suche löschen?|Supprimer la recherche enregistrée ?|¿Eliminar búsqueda guardada?
Show results|Ergebnisse|Voir les résultats|Ver resultados
Board folders|Board-Ordner|Dossiers de tableaux|Carpetas de tableros
Folder name|Ordnername|Nom du dossier|Nombre de carpeta
Clear folder|Zuordnung lösen|Retirer du dossier|Quitar de carpeta
Apply folder|Zuordnen|Appliquer|Aplicar carpeta
Watch folders|Ordner überwachen|Surveiller des dossiers|Vigilar carpetas
New files go to the board selected above. Scans pause during recording and live sends.|Neue Dateien kommen auf das gewählte Board. Beim Aufnehmen und Senden pausiert der Import.|Les nouveaux fichiers vont au tableau choisi. Pause pendant l’enregistrement et la diffusion.|Los archivos nuevos se añaden al tablero elegido. Se pausa al grabar o emitir.
Include subfolders|Unterordner einbeziehen|Inclure les sous-dossiers|Incluir subcarpetas
Choose folder to watch|Ordner auswählen|Choisir un dossier|Elegir carpeta
Background work|Hintergrundaufgaben|Tâches de fond|Tareas en segundo plano
Pause library scans, WAV exports and speech generation while a linked app is in front.|Pausiert Bibliotheksscans, WAV-Exporte und Sprachausgabe, wenn eine verknüpfte App im Vordergrund ist.|Suspend l’analyse de la bibliothèque, les exports WAV et la synthèse vocale quand une appli liée est au premier plan.|Pausa el análisis de la biblioteca, la exportación WAV y la síntesis de voz cuando una aplicación vinculada está en primer plano.
Background work paused|Hintergrundaufgaben pausiert|Tâches de fond en pause|Tareas en pausa
Pause for app profiles|Bei App-Profilen pausieren|Pause pour les profils d’appli|Pausar con perfiles de aplicación
Paused|Pausiert|En pause|En pausa
Unwatch|Überwachung beenden|Arrêter le suivi|Dejar de vigilar
Scan now|Jetzt prüfen|Analyser|Escanear ahora
Import problems|Importfehler|Problèmes d’importation|Problemas de importación
Private backup|Private Sicherung|Sauvegarde privée|Copia privada
Includes your library, media and settings, including local paths. Keep this archive private.|Enthält Bibliothek, Medien und Einstellungen mit lokalen Pfaden. Dieses Archiv privat halten.|Inclut bibliothèque, médias, réglages et chemins locaux. Gardez cette archive privée.|Incluye biblioteca, archivos, ajustes y rutas locales. Mantén el archivo en privado.
Recover missing audio|Audio wiederherstellen|Récupérer les sons|Recuperar audio
Choose a Relay backup or board pack. Only missing audio with an exact match will be copied. Your settings and edits stay as they are.|Wähle eine Relay-Sicherung oder ein Board-Paket. Nur fehlende Audiodateien mit exakt gleichem Inhalt werden kopiert. Einstellungen und Bearbeitungen bleiben erhalten.|Choisissez une sauvegarde Relay ou un pack. Seuls les sons manquants et strictement identiques seront copiés. Vos réglages et modifications restent intacts.|Elige una copia de Relay o un paquete. Solo se copiarán los sonidos que falten y coincidan exactamente. Tus ajustes y ediciones se conservarán.
Choose archive|Archiv auswählen|Choisir une archive|Elegir archivo
Checking archive…|Archiv wird geprüft…|Vérification de l’archive…|Comprobando archivo…
Missing pads|Fehlende Pads|Pads manquants|Pads sin audio
Exact matches|Exakte Treffer|Correspondances exactes|Coincidencias exactas
Files to copy|Zu kopierende Dateien|Fichiers à copier|Archivos que se copiarán
No missing sounds.|Es fehlen keine Sounds.|Aucun son manquant.|No falta ningún sonido.
No matching audio in this archive.|Keine passenden Sounds im Archiv.|Aucun son correspondant dans cette archive.|No hay sonidos coincidentes en este archivo.
Review the matches before copying.|Prüfe die Treffer vor dem Kopieren.|Vérifiez les correspondances avant la copie.|Revisa las coincidencias antes de copiar.
Checking and copying audio…|Audio wird geprüft und kopiert…|Vérification et copie des sons…|Comprobando y copiando audio…
Files recovered|Dateien wiederhergestellt|Fichiers récupérés|Archivos recuperados
Show missing sounds|Fehlende Sounds|Voir les sons manquants|Ver sonidos ausentes
This backup or board pack is incomplete or damaged.|Die Sicherung oder das Paket ist unvollständig oder beschädigt.|La sauvegarde ou le pack est incomplet ou endommagé.|La copia o el paquete está incompleto o dañado.
The library changed. Scan again.|Die Bibliothek hat sich geändert. Erneut prüfen.|La bibliothèque a changé. Relancez l’analyse.|La biblioteca ha cambiado. Vuelve a analizarla.
Wait for the current job to finish.|Warte, bis die laufende Aufgabe abgeschlossen ist.|Attendez la fin de la tâche en cours.|Espera a que termine la tarea actual.
Stop recording and disarm before recovery.|Beende die Aufnahme und deaktiviere die Ausgabe vor der Wiederherstellung.|Arrêtez l’enregistrement et désactivez la sortie avant la récupération.|Detén la grabación y desactiva la salida antes de recuperar.
Back up to ZIP|Als ZIP sichern|Créer un ZIP|Guardar en ZIP
Backing up library|Bibliothek sichern|Sauvegarde en cours|Guardando biblioteca
Backup complete.|Sicherung fertig.|Sauvegarde terminée.|Copia completada.
Import as a new board?|Als neues Board importieren?|Importer dans un nouveau tableau ?|¿Importar en un tablero nuevo?
Already in library|Bereits vorhanden|Déjà présents|Ya en la biblioteca
Text transcripts|Transkripte|Transcriptions|Transcripciones
Voice changes|Stimmwechsel|Effets vocaux|Cambios de voz
Keys are cleared. Nothing plays automatically.|Die Tastenbelegung wird entfernt. Keine automatische Wiedergabe.|Les raccourcis sont supprimés. Aucune lecture automatique.|Se borran los atajos. Nada se reproduce automáticamente.
Export WAV files|WAV-Dateien exportieren|Exporter en WAV|Exportar archivos WAV
Prepare WAV drag|WAV zum Ziehen vorbereiten|Préparer le glisser-déposer|Preparar WAV para arrastrar
Drag WAV to another app|WAV in eine andere App ziehen|Glisser le WAV dans une appli|Arrastra el WAV a otra app
Enter a search of 1 to 512 characters.|Suche mit 1 bis 512 Zeichen eingeben.|Entrez de 1 à 512 caractères.|Escribe de 1 a 512 caracteres.
Local timbre effects|Lokale Klangfarben|Timbres locaux|Timbres locales";
        }
    }
}
