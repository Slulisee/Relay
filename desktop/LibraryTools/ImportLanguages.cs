using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> ImportTables(){
            yield return @"Review import|Import prüfen|Vérifier l’import|Revisar importación
Import report|Importbericht|Rapport d’import|Informe de importación
Added|Hinzugefügt|Ajoutés|Añadidos
Duplicates|Duplikate|Doublons|Duplicados
Failed|Fehler|Échecs|Fallidos
{0} failed|{0} fehlgeschlagen|{0} en échec|{0} fallidos
{0} skipped during folder scans|Beim Durchsuchen übersprungen · {0}|Éléments ignorés dans les dossiers · {0}|Elementos omitidos en carpetas · {0}
Dismiss|Ausblenden|Fermer|Descartar
Retry failed files|Erneut versuchen|Réessayer tout|Reintentar todo
Retry file|Erneut versuchen|Réessayer|Reintentar
Choose another file|Andere Datei wählen|Choisir un autre fichier|Elegir otro archivo
Choose a board|Board wählen|Choisir un tableau|Elegir tablero
Unknown file|Unbekannte Datei|Fichier inconnu|Archivo desconocido
Filter by name or folder|Nach Name oder Ordner filtern|Filtrer par nom ou dossier|Filtrar por nombre o carpeta
No files match this search.|Keine passenden Dateien.|Aucun fichier trouvé.|No se encontraron archivos.
Nothing left to retry.|Alle Dateien geprüft.|Plus rien à réessayer.|No quedan archivos pendientes.
Unsupported file type. Choose an audio or video file.|Dateityp nicht unterstützt. Wähle eine Audio- oder Videodatei.|Format non pris en charge. Choisissez un fichier audio ou vidéo.|Formato no compatible. Elige un archivo de audio o vídeo.
Choose a file on a local disk.|Wähle eine lokale Datei.|Choisissez un fichier local.|Elige un archivo local.
Cannot read this folder. Check access and retry.|Ordner nicht lesbar. Prüfe den Zugriff und versuche es erneut.|Dossier illisible. Vérifiez les droits puis réessayez.|No se puede leer esta carpeta. Comprueba los permisos y reinténtalo.
No supported audio found. Add files and retry.|Keine passenden Audiodateien gefunden. Füge Dateien hinzu und versuche es erneut.|Aucun son compatible. Ajoutez des fichiers puis réessayez.|No hay audio compatible. Añade archivos y reinténtalo.
Restore RelayCodec.exe from the download.|Stelle RelayCodec.exe aus dem Download wieder her.|Restaurez RelayCodec.exe à partir du téléchargement.|Restaura RelayCodec.exe desde la descarga.
Check file access and available storage.|Prüfe Dateizugriff und freien Speicherplatz.|Vérifiez les droits et l’espace disponible.|Comprueba los permisos y el espacio disponible.
The destination changed. Choose a board and retry.|Das Ziel hat sich geändert. Wähle ein Board und versuche es erneut.|La destination a changé. Choisissez un tableau et réessayez.|El destino ha cambiado. Elige un tablero y reinténtalo.
Choose a destination for all remaining files.|Wähle ein Ziel für alle übrigen Dateien.|Choisissez une destination pour tous les fichiers restants.|Elige un destino para los archivos restantes.
Library unchanged. Check available storage and retry.|Bibliothek unverändert. Prüfe den freien Speicherplatz und versuche es erneut.|Bibliothèque inchangée. Vérifiez l’espace disponible et réessayez.|La biblioteca no cambió. Comprueba el espacio disponible y reinténtalo.";
        }
    }
}
