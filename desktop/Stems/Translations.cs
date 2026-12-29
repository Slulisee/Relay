using System.Collections.Generic;
namespace Relay
{
    internal static partial class Loc
    {
        internal static IEnumerable<string> StemTables()
        {
            yield return @"Stem separation|Spuren trennen|Séparation de pistes|Separación de pistas
Sustain and percussion|Töne und Percussion|Sons tenus et percussion|Sonidos sostenidos y percusión
Learn room noise|Raumgeräusch lernen|Apprendre le bruit de fond|Aprender ruido ambiente
Speech · DTLN|Sprache · DTLN|Parole · DTLN|Voz hablada · DTLN
Vocals · Kim Vocal 2|Gesang · Kim Vocal 2|Chant · Kim Vocal 2|Voces · Kim Vocal 2
Split steady tones from short attacks using time and frequency patterns. No model needed.|Trenne anhaltende Töne von kurzen Impulsen anhand von Zeit und Frequenz. Ohne Modell.|Séparez les sons tenus des attaques brèves grâce aux motifs temporels et fréquentiels. Aucun modèle requis.|Separa tonos sostenidos de ataques breves mediante patrones de tiempo y frecuencia. No requiere modelo.
Select a short section of room noise alone. Relay learns its spectrum and separates matching noise from the foreground.|Wähle einen kurzen Abschnitt nur mit Raumgeräusch. Relay lernt das Spektrum und trennt den passenden Anteil vom Vordergrund.|Sélectionnez un court passage de bruit de fond seul. Relay apprend son spectre et sépare le bruit correspondant du premier plan.|Selecciona un tramo corto de ruido ambiente solo. Relay aprende su espectro y separa el ruido correspondiente del primer plano.
Choose model_1.onnx with model_2.onnx beside it. DTLN estimates a mono speech track at 16 kHz.|Wähle model_1.onnx mit model_2.onnx im selben Ordner. DTLN schätzt eine Mono-Sprachspur mit 16 kHz.|Choisissez model_1.onnx avec model_2.onnx dans le même dossier. DTLN estime une piste de parole mono à 16 kHz.|Elige model_1.onnx con model_2.onnx en la misma carpeta. DTLN estima una pista de voz mono a 16 kHz.
Choose Kim_Vocal_2.onnx to estimate stereo vocals. The remaining audio becomes the accompaniment.|Wähle Kim_Vocal_2.onnx für eine Stereo-Gesangsspur. Der Rest bildet die Begleitung.|Choisissez Kim_Vocal_2.onnx pour estimer le chant stéréo. Le reste forme l’accompagnement.|Elige Kim_Vocal_2.onnx para estimar voces en estéreo. El audio restante forma el acompañamiento.
Offline separation|Lokal trennen|Séparation hors ligne|Separación sin conexión
Method|Methode|Méthode|Método
Run separation again for the new sample.|Trenne erneut mit der neuen Probe.|Relancez la séparation pour le nouvel extrait.|Repite la separación con la nueva muestra.
Noise sample|Geräuschprobe|Échantillon de bruit|Muestra de ruido
Drag the edges to select 43 ms to 10 seconds. Ctrl + drag moves the selection.|Ziehe die Ränder für 43 ms bis 10 Sekunden. Strg + Ziehen verschiebt die Auswahl.|Faites glisser les bords pour choisir de 43 ms à 10 secondes. Ctrl + glisser déplace la sélection.|Arrastra los bordes para elegir entre 43 ms y 10 segundos. Ctrl + arrastrar mueve la selección.
Hear sample|Probe hören|Écouter l’extrait|Oír muestra
Choose ONNX file|ONNX-Datei auswählen|Choisir le fichier ONNX|Elegir archivo ONNX
Windows ML · CPU only. Only verified weights run. Find file links and model credits in Stems.md.|Windows ML · Nur CPU. Nur verifizierte Modelle werden ausgeführt. Links und Urheber stehen in Stems.md.|Windows ML · Processeur seul. Seuls les modèles vérifiés sont acceptés. Liens et auteurs dans Stems.md.|Windows ML · Solo CPU. Solo se ejecutan modelos verificados. Enlaces y autores en Stems.md.
Separate|Trennen|Séparer|Separar
Separating offline…|Trenne lokal…|Séparation locale…|Separando sin conexión…
Paused at the next block.|Pause am nächsten Block.|Pause au prochain bloc.|Pausa en el siguiente bloque.
Paused for an app profile.|Pause wegen App-Profil.|Pause liée au profil d’application.|Pausa por perfil de aplicación.
Nothing plays until you choose a preview.|Erst die Vorschau startet die Wiedergabe.|Le son démarre uniquement à votre demande.|El sonido se reproduce al elegir una escucha.
Ready. Listen before saving. Some sound can leak between stems.|Fertig. Höre vor dem Speichern auf mögliche Übersprechungen.|Prêt. Écoutez avant de sauvegarder. Des sons peuvent rester sur les deux pistes.|Listo. Escucha antes de guardar. Puede quedar sonido en ambas pistas.
Private review|Privat vorhören|Écoute privée|Escucha privada
Entire clip|Ganzer Clip|Extrait entier|Clip entero
Drag to audition a range. Saves and exports always use the full edit.|Ziehe zum Vorhören eines Bereichs. Speichern und Exportieren nutzen die gesamte Bearbeitung.|Faites glisser pour écouter une partie. L’enregistrement et l’export utilisent tout le montage.|Arrastra para oír una sección. Al guardar y exportar se usa toda la edición.
One stem is almost silent. Check the method and source.|Eine Spur ist fast stumm. Prüfe Methode und Quelle.|Une piste est presque muette. Vérifiez la méthode et la source.|Una pista está casi en silencio. Comprueba el método y la fuente.
Both stems receive the same peak reduction when saved.|Beim Speichern werden beide Spuren gleich stark abgesenkt.|Les deux pistes sont atténuées du même niveau à l’enregistrement.|Al guardar se aplica la misma reducción de pico a ambas pistas.
Faders affect Stem mix only. Adjusting a playing mix restarts its preview.|Die Regler verändern nur den Spurmix. Änderungen beim Hören starten die Mixvorschau neu.|Les curseurs agissent sur le mixage seul. Une modification pendant l’écoute relance le mixage.|Los controles afectan solo a la mezcla. Ajustarla durante la escucha reinicia su reproducción.
Private preview · monitor only|Privat · nur Monitor|Écoute privée · retour seul|Escucha privada · solo monitor
Keep the result|Ergebnis speichern|Conserver le résultat|Guardar resultado
Result|Ergebnis|Résultat|Resultado
Save both stems|Beide Spuren speichern|Enregistrer les deux pistes|Guardar ambas pistas
Sustained|Gehalten|Sons tenus|Sostenidos
Percussion|Percussion|Percussion|Percusión
Foreground|Vordergrund|Premier plan|Primer plano
Room noise|Raumgeräusch|Bruit de fond|Ruido ambiente
Speech|Sprache|Parole|Voz hablada
Background|Hintergrund|Arrière-plan|Fondo
Vocals|Gesang|Chant|Voces
Accompaniment|Begleitung|Accompagnement|Acompañamiento
Stem mix|Spurmix|Mixage|Mezcla
This stem is nearly silent.|Diese Spur ist fast stumm.|Cette piste est presque muette.|Esta pista está casi en silencio.
Exporting stem…|Exportiere Spur…|Export de la piste…|Exportando pista…
WAV exported.|WAV exportiert.|WAV exporté.|WAV exportado.
Save a trim up to 120 seconds in Edit sound first.|Speichere zuerst unter Sound bearbeiten einen Bereich bis 120 Sekunden.|Enregistrez d’abord une sélection de 120 secondes maximum dans Modifier le son.|Guarda antes una selección de hasta 120 segundos en Editar sonido.
Choose a WAV file.|Wähle eine WAV-Datei.|Choisissez un fichier WAV.|Elige un archivo WAV.
Choose the verified ONNX files listed in Stems.md.|Wähle die verifizierten ONNX-Dateien aus Stems.md.|Choisissez les fichiers ONNX vérifiés de Stems.md.|Elige los archivos ONNX verificados de Stems.md.
Choose an audible room noise sample.|Wähle eine hörbare Geräuschprobe.|Choisissez un extrait de bruit audible.|Elige una muestra de ruido audible.
Install the matching RelayStems helper.|Installiere die passende RelayStems-Version.|Installez la version correspondante de RelayStems.|Instala la versión correspondiente de RelayStems.
Select 43 ms to 10 seconds of room noise.|Wähle 43 ms bis 10 Sekunden Raumgeräusch.|Sélectionnez de 43 ms à 10 secondes de bruit de fond.|Selecciona de 43 ms a 10 segundos de ruido ambiente.
Separation timed out.|Zeitlimit beim Trennen erreicht.|Délai de séparation dépassé.|Tiempo de separación agotado.
Windows ML could not run this model.|Windows ML konnte das Modell nicht ausführen.|Windows ML n’a pas pu exécuter ce modèle.|Windows ML no pudo ejecutar el modelo.
Separation failed. Check the source and model.|Trennen fehlgeschlagen. Prüfe Quelle und Modell.|Échec de la séparation. Vérifiez la source et le modèle.|No se pudo separar. Revisa la fuente y el modelo.
The source changed. Reopen stem separation.|Quelle geändert. Öffne Spuren trennen erneut.|La source a changé. Rouvrez la séparation de pistes.|La fuente cambió. Vuelve a abrir la separación de pistas.
Invalid stem output.|Ungültige Spur.|Piste de sortie incorrecte.|Pista de salida no válida.";
        }
    }
}
