using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        internal static IEnumerable<string> ObsTables()
        {
            yield return @"Local sessions only. Relay never starts a stream or changes the OBS scene.|Nur lokal. Relay startet keinen Stream und wechselt keine OBS-Szene.|Session locale. Relay ne lance pas de diffusion et ne change pas la scène OBS.|Sesión local. Relay nunca inicia una emisión ni cambia la escena de OBS.
In OBS, open Tools → WebSocket Server Settings. Enable the server and authentication. Use the same port and password here.|Öffne in OBS Werkzeuge → WebSocket-Servereinstellungen. Aktiviere Server und Authentifizierung. Gib hier denselben Port und dasselbe Passwort ein.|Dans OBS, ouvrez Outils → Paramètres du serveur WebSocket. Activez le serveur et l’authentification. Saisissez ici le même port et mot de passe.|En OBS, abre Herramientas → Ajustes del servidor WebSocket. Activa el servidor y la autenticación. Usa el mismo puerto y contraseña aquí.
OBS password|OBS-Passwort|Mot de passe OBS|Contraseña de OBS
The password is never saved. Closing this panel keeps an active session connected.|Das Passwort wird nie gespeichert. Die Verbindung bleibt beim Schließen dieses Bereichs aktiv.|Le mot de passe ne sera pas enregistré. La session reste active si vous fermez ce panneau.|La contraseña nunca se guarda. La sesión sigue conectada al cerrar este panel.
Enter a port from 1 to 65535 and the OBS password.|Gib einen Port von 1 bis 65535 und das OBS-Passwort ein.|Entrez un port de 1 à 65535 et le mot de passe OBS.|Introduce un puerto de 1 a 65535 y la contraseña de OBS.
Check the OBS port, password and authentication setting.|Prüfe Port, Passwort und Authentifizierung in OBS.|Vérifiez le port, le mot de passe et l’authentification dans OBS.|Verifica el puerto, la contraseña y la autenticación en OBS.
OBS disconnected. Session links cleared.|OBS getrennt. Sitzungsverknüpfungen gelöscht.|OBS déconnecté. Liens de session effacés.|OBS desconectado. Se borraron los enlaces de sesión.
Connecting to OBS…|Verbinde mit OBS…|Connexion à OBS…|Conectando a OBS…
Program scene|Programmszene|Scène en direct|Escena de programa
When this scene goes live, open the linked board. Links last until disconnect.|Öffne das verknüpfte Board, wenn diese Szene live geht. Die Zuordnung gilt bis zur Trennung.|Ouvrez le tableau associé au passage en direct de cette scène. Les liens expirent à la déconnexion.|Abre el tablero vinculado al emitir esta escena. Los enlaces duran hasta desconectar.
Linked|Verknüpft|Associé|Vinculado
Link board|Verknüpfen|Associer|Vincular
Create a board first.|Erstelle zuerst ein Board.|Créez d’abord un tableau.|Primero crea un tablero.
Unlink|Trennen|Dissocier|Desvincular
Clear all links|Alle Verknüpfungen löschen|Effacer tous les liens|Borrar todos los enlaces
Source visibility|Sichtbarkeit der Quelle|Visibilité de la source|Visibilidad de fuente
Choose a top-level source in the program scene. Visibility changes only when you press Show or Hide.|Wähle eine Quelle der obersten Ebene der Programmszene. Nur Einblenden oder Ausblenden ändern die Sichtbarkeit.|Choisissez une source au premier niveau de la scène en direct. Seuls Afficher et Masquer en modifient la visibilité.|Elige una fuente de primer nivel en la escena de programa. La visibilidad solo cambia al pulsar Mostrar u Ocultar.
Refresh sources|Quellen aktualisieren|Actualiser les sources|Actualizar fuentes
Choose source|Quelle wählen|Choisir une source|Elegir fuente
Source|Quelle|Source|Fuente
Hide source|Ausblenden|Masquer la source|Ocultar fuente
Show source|Einblenden|Afficher la source|Mostrar fuente
Source shown|Quelle eingeblendet|Source affichée|Fuente visible
Source hidden|Quelle ausgeblendet|Source masquée|Fuente oculta
No sources in this scene.|Diese Szene hat keine Quellen.|Aucune source dans cette scène.|Esta escena no tiene fuentes.
Check the program scene and refresh sources.|Prüfe die Programmszene und aktualisiere die Quellen.|Vérifiez la scène en direct et actualisez les sources.|Revisa la escena de programa y actualiza las fuentes.
Port|Port|Port|Puerto";
        }
    }
}
