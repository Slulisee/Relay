using System.Collections.Generic;
namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> LevelTables(){
            yield return @"Match levels|Pegel angleichen|Égaliser les niveaux|Igualar niveles
Default effect onset · simulated p95 at 48 kHz / 512. Device and chat delay excluded.|Voreinstellungen · simulierter Effektbeginn (p95) bei 48 kHz / 512. Ohne Geräte- und Chatlatenz.|Début de l’effet par défaut · p95 simulé à 48 kHz / 512. Hors latence du matériel et du chat.|Inicio del efecto predeterminado · p95 simulado a 48 kHz / 512. Sin el retardo del dispositivo ni del chat.
Match to|Zielwert|Référence|Referencia
Loudness target|Ziellautheit|Sonie cible|Sonoridad objetivo
Match first sound|Wie erster Sound|Premier son|Primer sonido
Speech|Sprache|Parole|Voz
Impact|Akzent|Impact|Impacto
Ambience|Atmosphäre|Ambiance|Ambiente
Scan sounds|Sounds messen|Analyser les sons|Analizar sonidos
Apply gains|Pegel übernehmen|Appliquer les gains|Aplicar ganancias
Target|Ziel|Cible|Objetivo
Live send is off|Live-Ausgabe aus|Envoi en direct coupé|Envío en directo apagado
Reference sound|Referenzton|Son de référence|Sonido de referencia
Volume locked|Lautstärke gesperrt|Volume verrouillé|Volumen bloqueado
No reference|Keine Referenz|Aucune référence|Sin referencia
Outside gain range|Außerhalb des Regelbereichs|Gain hors plage|Fuera de rango
Missing audio|Audio fehlt|Audio manquant|Falta el audio
Too quiet to match|Zu leise zum Abgleich|Son trop faible|Demasiado bajo
Cannot read audio|Audio nicht lesbar|Lecture impossible|Audio ilegible
Levels changed. Scan again.|Pegel geändert. Bitte erneut messen.|Les niveaux ont changé. Relancez l’analyse.|Los niveles cambiaron. Vuelve a analizar.
Connect headphones and disarm the output to compare.|Zum Vergleichen Kopfhörer anschließen und Live-Ausgabe deaktivieren.|Branchez un casque et désactivez la sortie pour comparer.|Conecta los auriculares y desactiva la salida para comparar.
Disarm before matching levels.|Vor dem Abgleich die Live-Ausgabe deaktivieren.|Désactivez la sortie avant de régler les niveaux.|Desactiva la salida antes de igualar los niveles.
Compare in headphones|Mit Kopfhörern vergleichen|Comparer au casque|Comparar con auriculares
Scan the selected edits. Sources stay unchanged.|Die gewählten Bearbeitungen messen. Die Originale bleiben unverändert.|Analysez les sons modifiés. Les originaux restent intacts.|Analiza los sonidos editados. Se conservan los originales.
Gain changes|Pegeländerungen|Gains modifiés|Cambios de ganancia
Aim for at most −3 dBTP per sound.|Zielwert höchstens −3 dBTP pro Sound.|Crête visée de −3 dBTP au maximum par son.|Pico objetivo de −3 dBTP como máximo por sonido.
Loop previews repeat. Use Stop preview.|Schleifen wiederholen sich. Mit Vorhören beenden stoppen.|Les boucles se répètent. Utilisez Arrêter l’écoute.|Los bucles se repiten. Pulsa Detener escucha.
The first sound sets the reference and stays unchanged.|Der erste Sound ist die Referenz und bleibt unverändert.|Le premier son sert de référence et reste intact.|El primer sonido sirve de referencia y no cambia.
Uses your saved speech peak for this input.|Nutzt die gespeicherte Sprachspitze dieses Eingangs.|Utilise la crête vocale enregistrée pour cette entrée.|Usa el pico de voz guardado para esta entrada.
Choose an audible first sound.|Einen hörbaren ersten Sound wählen.|Choisissez un premier son audible.|Elige un primer sonido audible.
Live level|Live-Pegel|Niveau en direct|Nivel en directo
before → after|vorher → nachher|avant → après|antes → después
New gain|Neuer Pegel|Nouveau gain|Nueva ganancia
Preview matched|Angepasst anhören|Écouter après réglage|Escuchar ajuste
Preview original|Original anhören|Écouter l’original|Escuchar original
Include sound|Sound einbeziehen|Inclure le son|Incluir sonido
Edited source|Bearbeitete Quelle|Source modifiée|Fuente editada
Matched|Angepasst|Ajusté|Ajustado
Amber values stay below target to protect headroom or limit boost.|Gelbe Werte bleiben unter dem Ziel, damit Reserve bleibt oder die Verstärkung begrenzt wird.|Les valeurs en jaune restent sous la cible pour conserver une marge ou limiter le gain.|Los valores ámbar quedan por debajo del objetivo para dejar margen o limitar la ganancia.
Short hits use a 400 ms window.|Kurze Sounds werden über 400 ms gemessen.|Les sons courts sont mesurés sur 400 ms.|Los sonidos breves se miden en 400 ms.
Hide settings|Einstellungen ausblenden|Masquer les réglages|Ocultar ajustes
Previous page|Vorherige Seite|Page précédente|Página anterior
Next page|Nächste Seite|Page suivante|Página siguiente
Original   →   B|Original   →   B|Original   →   B|Original   →   B
Select a name for measurements. A and B play privately.|Für Messwerte auf den Namen klicken. A und B sind nur lokal zu hören.|Sélectionnez un nom pour afficher les mesures. A et B restent privés.|Elige un nombre para ver las mediciones. A y B se oyen en privado.
Scanning…|Messung läuft…|Analyse en cours…|Analizando…
Levels saved|Pegel gespeichert|Niveaux enregistrés|Niveles guardados";
        }
    }
}
