using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> PhoneTables(){
            yield return @"Phone remote|Handy-Steuerung|Télécommande mobile|Control desde el móvil
Pair a phone|Handy koppeln|Associer un téléphone|Vincular un móvil
Waiting for phone|Warte auf Handy|En attente du téléphone|Esperando al móvil
Phone connected|Handy verbunden|Téléphone connecté|Móvil conectado
Phone access ended|Handy-Zugriff beendet|Accès mobile terminé|Acceso del móvil finalizado
This session ended. Choose an address to start again.|Die Sitzung ist beendet. Wähle eine Adresse für eine neue Sitzung.|La session est terminée. Choisissez une adresse pour recommencer.|La sesión ha terminado. Elige una dirección para volver a empezar.
Control pads and voices from one phone on the same trusted private network. Only this PC can arm or unmute.|Steuere Pads und Stimmen mit einem Handy im selben vertrauenswürdigen privaten Netzwerk. Aktivieren und Ton einschalten geht nur am PC.|Pilotez les pads et les voix avec un seul téléphone sur le même réseau privé de confiance. Seul ce PC peut activer la diffusion ou rétablir le son.|Controla pads y voces desde un móvil en la misma red privada de confianza. Solo este PC puede activar la salida o quitar el silencio.
Use a trusted private network only. The phone can read pad names, play sounds when armed, stop sounds and mute Relay.|Nutze nur ein vertrauenswürdiges privates Netzwerk. Das Handy kann Pad-Namen lesen, bei aktiver Ausgabe Klänge abspielen, Klänge stoppen und Relay stummschalten.|Utilisez uniquement un réseau privé de confiance. Le téléphone peut lire les noms des pads, jouer des sons si la diffusion est activée, les arrêter et couper le son de Relay.|Usa solo una red privada de confianza. El móvil puede leer los nombres de los pads, reproducir sonidos si la salida está activa, detenerlos y silenciar Relay.
Choose this PC’s address|Adresse dieses PCs auswählen|Choisir l’adresse de ce PC|Elige la dirección de este PC
No private Wi-Fi or Ethernet address found. Connect to your private network and refresh.|Keine private WLAN- oder Ethernet-Adresse gefunden. Verbinde dich mit deinem privaten Netzwerk und aktualisiere die Liste.|Aucune adresse Wi-Fi ou Ethernet privée détectée. Connectez-vous à votre réseau privé et actualisez la liste.|No se encontró una dirección privada de wifi o Ethernet. Conéctate a tu red privada y actualiza la lista.
Refresh addresses|Adressen aktualisieren|Actualiser les adresses|Actualizar direcciones
Simulation uses this PC only. A phone cannot connect.|Die Simulation läuft nur auf diesem PC. Ein Handy kann sich nicht verbinden.|La simulation reste sur ce PC. Aucun téléphone ne peut se connecter.|La simulación solo funciona en este PC. No se puede conectar un móvil.
Pairing opens HTTPS port 47633 for this session. Relay leaves firewall settings unchanged.|Zum Koppeln öffnet Relay für diese Sitzung den HTTPS-Port 47633. Die Firewall-Einstellungen bleiben unverändert.|L’association ouvre le port HTTPS 47633 pour cette session. Relay ne modifie pas le pare-feu.|La vinculación abre el puerto HTTPS 47633 para esta sesión. Relay no cambia el cortafuegos.
Start pairing|Kopplung starten|Démarrer l’association|Iniciar vinculación
Preparing certificate…|Zertifikat wird erstellt…|Création du certificat…|Creando el certificado…
Pairing could not start. Refresh the address list and check that port 47633 is available.|Kopplung fehlgeschlagen. Aktualisiere die Adressen und prüfe, ob Port 47633 frei ist.|Échec de l’association. Actualisez les adresses et vérifiez que le port 47633 est libre.|No se pudo iniciar la vinculación. Actualiza las direcciones y comprueba que el puerto 47633 esté libre.
Scan or enter this address|Scannen oder Adresse eingeben|Scanner ou saisir cette adresse|Escanea o escribe esta dirección
Pairing time left|Verbleibende Zeit|Temps restant|Tiempo restante
Before entering the code, compare the certificate’s SHA-256 fingerprint in your phone browser. Stop if you can’t verify every digit.|Vergleiche vor der Codeeingabe den SHA-256-Fingerabdruck des Zertifikats im Handy-Browser. Brich ab, wenn du nicht alle Zeichen prüfen kannst.|Avant de saisir le code, comparez l’empreinte SHA-256 du certificat dans le navigateur du téléphone. Arrêtez si vous ne pouvez pas vérifier chaque caractère.|Antes de introducir el código, compara la huella SHA-256 del certificado en el navegador del móvil. Si no puedes verificar todos los caracteres, cancela.
Show code|Code anzeigen|Afficher le code|Mostrar código
Hide code|Code ausblenden|Masquer le code|Ocultar código
Pairing code|Kopplungscode|Code d’association|Código de vinculación
Cancel pairing|Kopplung abbrechen|Annuler l’association|Cancelar vinculación
Revoke access|Zugriff widerrufen|Révoquer l’accès|Revocar acceso
One phone has access. Closing this panel keeps it connected.|Ein Handy hat Zugriff. Beim Schließen dieses Bereichs bleibt die Verbindung bestehen.|Un téléphone a accès. Fermer ce panneau ne coupe pas la connexion.|Un móvil tiene acceso. Al cerrar este panel, se mantiene la conexión.
Access ends after two minutes without contact, after eight hours, or when Relay quits.|Der Zugriff endet nach zwei Minuten ohne Kontakt, nach acht Stunden oder beim Beenden von Relay.|L’accès prend fin après deux minutes sans contact, au bout de huit heures ou à la fermeture de Relay.|El acceso termina después de dos minutos sin contacto, al cabo de ocho horas o al cerrar Relay.
This PC and USB|Dieser PC und USB|Ce PC et USB|Este PC y USB
The local bridge and phone pairing run independently. Both start off.|Lokale Brücke und Handy-Kopplung laufen unabhängig voneinander. Beide sind beim Start aus.|La passerelle locale et l’association mobile sont indépendantes. Les deux sont désactivées au démarrage.|El puente local y la vinculación móvil son independientes. Ambos están desactivados al inicio.";
        }
    }
}
