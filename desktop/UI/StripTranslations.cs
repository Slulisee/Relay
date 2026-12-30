using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> StripTables(){
            yield return @"Mic strip muted|Mikrofonkanal stumm|Tranche micro coupée|Canal de micro silenciado
Pads only|Nur Pads|Pads seuls|Solo pads
Preview only|Nur Vorhören|Écoute seule|Solo escucha
Enable pads|Pads aktivieren|Activer les pads|Activar pads
Disarm pads|Pads deaktivieren|Couper les pads|Desactivar pads
A1 preview available|Vorhören auf A1 möglich|Écoute disponible sur A1|Escucha disponible en A1
Route fault|Routingfehler|Erreur de routage|Error de ruta
Open Audio setup|Audio einrichten|Ouvrir les réglages audio|Abrir ajustes de audio
Mic strip muted. Only sound pads are available.|Der Mikrofonkanal ist stumm. Nur Soundpads sind verfügbar.|La tranche micro est coupée. Seuls les pads audio sont disponibles.|El canal del micrófono está silenciado. Solo puedes usar los pads de sonido.
Microphone strip muted. Headphone preview available|Mikrofonkanal stumm. Vorhören über Kopfhörer möglich|Tranche micro coupée. Écoute au casque disponible|Canal del micrófono silenciado. Puedes escuchar por auriculares
Microphone strip muted. Headphone preview available{0}|Mikrofonkanal stumm. Vorhören über Kopfhörer möglich{0}|Tranche micro coupée. Écoute au casque disponible{0}|Canal del micrófono silenciado. Puedes escuchar por auriculares{0}
Allow pads with strip 1 muted|Pads bei stummem Kanal 1|Pads si la tranche 1 est coupée|Pads con el canal 1 silenciado
Allow pads with strip 1 muted?|Pads bei stummem Kanal 1 zulassen?|Autoriser les pads quand la tranche 1 est coupée ?|¿Permitir pads con el canal 1 silenciado?
With strip 1 muted, use the headphones button to preview on A1. Sending pads to B1 requires a separate click.|Bei stummem Kanal 1 hörst du über die Kopfhörertaste auf A1 vor. Für B1 musst du die Pads separat aktivieren.|Si la tranche 1 est coupée, utilisez le bouton casque pour écouter sur A1. L’envoi des pads vers B1 demande une action distincte.|Con el canal 1 silenciado, usa el botón de auriculares para escuchar por A1. Debes activar el envío a B1 por separado.
This does not go live. Choose Enable pads to send only sound pads to B1. The mic stays muted. Use the headphones button for A1 preview.|Du bist noch nicht live. Wähle „Pads aktivieren“, um nur Pads an B1 zu senden. Das Mikro bleibt stumm. Mit der Kopfhörertaste hörst du auf A1 vor.|Rien n’est encore diffusé. Choisissez « Activer les pads » pour envoyer uniquement les pads vers B1. Le micro reste coupé. Utilisez le bouton casque pour écouter sur A1.|Esto no inicia la emisión. Elige «Activar pads» para enviar solo los pads a B1. El micrófono sigue silenciado. Usa el botón de auriculares para escuchar por A1.
Disarm pads turns on App mute. Choose Unmute in Relay before using B1 again.|„Pads deaktivieren“ schaltet Relay stumm. Wähle in Relay „Ton an“, bevor du B1 wieder verwendest.|« Couper les pads » coupe aussi le son de Relay. Choisissez « Réactiver » dans Relay avant de réutiliser B1.|«Desactivar pads» también silencia Relay. Elige «Activar» en Relay antes de volver a usar B1.
Route changes can take a polling interval to detect. If the audio host stops, your original mic may reach B1. For privacy, mute the hardware mic or Potato’s master output.|Relay erkennt Routingänderungen erst bei der nächsten Abfrage. Fällt der Audiohost aus, kann dein Originalmikrofon auf B1 hörbar werden. Schalte für mehr Privatsphäre dein Mikrofon am Gerät oder den Masterausgang in Potato stumm.|Relay détecte les changements de routage à la vérification suivante. Si le moteur audio s’arrête, votre voix d’origine peut passer sur B1. Pour préserver votre confidentialité, coupez le micro physique ou la sortie principale de Potato.|Relay detecta los cambios de ruta en la siguiente comprobación. Si el motor de audio se detiene, el micrófono original podría oírse en B1. Por privacidad, silencia el micrófono físico o la salida principal de Potato.
Allow pads with strip 1 muted in Audio setup first.|Erlaube unter „Audio einrichten“ zuerst Pads bei stummem Kanal 1.|Autorisez d’abord les pads quand la tranche 1 est coupée dans les réglages audio.|Permite primero los pads con el canal 1 silenciado en los ajustes de audio.
Use Enable pads to send sounds to B1.|Wähle „Pads aktivieren“, um Sounds an B1 zu senden.|Choisissez « Activer les pads » pour envoyer les sons vers B1.|Elige «Activar pads» para enviar sonidos a B1.
Mute test strip|Testkanal stummschalten|Couper le micro simulé|Silenciar micro de prueba
Unmute test strip|Testkanal einschalten|Réactiver le micro simulé|Activar micro de prueba
Mute strip 1 and verify A1 before enabling pads|Schalte Kanal 1 stumm und prüfe A1, bevor du Pads aktivierst.|Coupez la tranche 1 et vérifiez A1 avant d’activer les pads.|Silencia el canal 1 y comprueba A1 antes de activar los pads.
Stop pads-only output before unmuting|Deaktiviere zuerst die Pads, bevor du den Ton einschaltest.|Coupez les pads avant de réactiver le son.|Desactiva los pads antes de volver a activar el sonido.
Use a fresh pads-only trigger|Drücke das Pad erneut.|Appuyez à nouveau sur le pad.|Vuelve a pulsar el pad.";
        }
    }
}
