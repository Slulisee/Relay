using System.Collections.Generic;
namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> QuickCompareTables(){
            yield return @"
B · Edited|B · Bearbeitet|B · Modifié|B · Editado
Edited|Bearbeitet|Modifié|Editado
Level match · Press A or B to compare|Pegelabgleich · Mit A oder B vergleichen|Niveaux ajustés · Appuyez sur A ou B pour comparer|Volumen igualado · Pulsa A o B para comparar
Stop comparison|Vergleich stoppen|Arrêter la comparaison|Detener comparación
A plays the full source. Only the monitor receives the comparison.|A spielt die vollständige Quelle ab. Der Vergleich läuft nur über den Monitor.|A lit la source entière. La comparaison passe uniquement par le retour.|A reproduce el original completo. La comparación solo se oye en el monitor.
B plays the current edit at matched loudness. Preview uses the actual edit level.|B spielt die Bearbeitung mit angepasster Lautheit. Vorhören nutzt den eingestellten Pegel.|B lit la version modifiée au même niveau sonore. Écouter utilise le niveau réel du montage.|B reproduce la edición con volumen igualado. Escuchar usa el nivel real de la edición.
Matching levels…|Pegel werden abgeglichen…|Ajustement des niveaux…|Igualando niveles…
Audio changed. Reopen the editor.|Audio geändert. Öffne den Editor erneut.|L’audio a changé. Rouvrez l’éditeur.|El audio cambió. Vuelve a abrir el editor.
Too quiet to match. Use Preview to check the edit.|Zu leise zum Abgleich. Prüfe den Schnitt mit Vorhören.|Son trop faible pour l’ajustement. Utilisez Écouter pour vérifier le montage.|Audio demasiado bajo para igualarlo. Usa Escuchar para revisar la edición.
Cannot compare this audio. Check the source file.|Vergleich nicht möglich. Prüfe die Quelldatei.|Comparaison impossible. Vérifiez le fichier source.|No se puede comparar el audio. Comprueba el archivo original.
";
        }
    }
}
