using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        internal static IEnumerable<string> RelinkTables(){
            yield return @"This sound changed. Select it again to relink.|Dieser Sound wurde geändert. Wähle ihn zum Neuverknüpfen erneut aus.|Ce son a changé. Sélectionnez-le à nouveau pour le relier.|Este sonido cambió. Vuelve a seleccionarlo para vincularlo.
The saved cut is longer than this file. Choose a longer file or adjust the trim first.|Der gespeicherte Ausschnitt passt nicht in diese Datei. Wähle eine längere Datei oder passe den Ausschnitt an.|La sélection dépasse la fin du fichier. Choisissez un fichier plus long ou ajustez la sélection.|El recorte supera la duración del archivo. Elige un archivo más largo o ajusta el recorte.
Audio repaired. The previous file is in the Damaged folder.|Audio repariert. Die vorherige Datei liegt im Ordner Damaged.|Audio réparé. Le fichier précédent se trouve dans le dossier Damaged.|Audio reparado. El archivo anterior está en la carpeta Damaged.
Sound relinked. Preview it before playing live.|Sound neu verknüpft. Höre ihn vor der Live-Wiedergabe vor.|Son relié. Vérifiez-le en écoute privée avant de le diffuser.|Sonido vinculado. Escúchalo en privado antes de reproducirlo en directo.";
        }
    }
}
