using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> SoundcheckTables(){
            yield return @"
Soundcheck|Soundcheck|Test audio|Prueba de audio
Stop the headphone test before enabling output.|Beende den Kopfhörertest vor dem Einschalten der Ausgabe.|Arrêtez le test du casque avant d’activer la sortie.|Detén la prueba de auriculares antes de activar la salida.
Headphone test|Kopfhörertest|Test du casque|Prueba de auriculares
Test headphones|Hörtest starten|Tester le casque|Probar auriculares
Use left mic|Linkes Mikro wählen|Utiliser le micro gauche|Usar micro izquierdo
Use right mic|Rechtes Mikro wählen|Utiliser le micro droit|Usar micro derecho
Left mic confirmed. Output is still off.|Linkes Mikro bestätigt. Ausgabe bleibt aus.|Micro gauche confirmé. La sortie reste coupée.|Micro izquierdo confirmado. La salida sigue desactivada.
Right mic confirmed. Output is still off.|Rechtes Mikro bestätigt. Ausgabe bleibt aus.|Micro droit confirmé. La sortie reste coupée.|Micro derecho confirmado. La salida sigue desactivada.
Apply your route edits first.|Übernimm zuerst die Audioeinstellungen.|Appliquez d’abord les changements audio.|Aplica primero los cambios de audio.
Finish playback and disarm the output first.|Beende die Wiedergabe und deaktiviere die Ausgabe.|Arrêtez la lecture et désactivez la sortie.|Detén la reproducción y desactiva la salida.
Potato can still send your dry mic to B1. Leave calls first and make sure your headphone monitor is private.|Potato kann dein Mikro weiter direkt an B1 senden. Verlasse zuerst Anrufe und prüfe, ob nur du den Kopfhörermix hörst.|Potato peut toujours envoyer le micro brut à B1. Quittez les appels et vérifiez que vous seul entendez le casque.|Potato aún puede enviar tu micro sin efectos a B1. Sal de las llamadas y comprueba que solo tú oyes los auriculares.
Disarm output before listening.|Deaktiviere die Ausgabe vor dem Test.|Désactivez la sortie avant l’écoute.|Desactiva la salida antes de escuchar.
Original mic can still reach B1|Direktes Mikrofonsignal auf B1 möglich|Le micro brut peut encore arriver sur B1|El micro sin efectos puede llegar a B1
Did you hear left, center, then right? Check your monitor if a side is missing.|Links, Mitte, rechts gehört? Fehlt eine Seite, prüfe den Kopfhörerweg.|Avez-vous entendu gauche, centre puis droite ? Si un côté manque, vérifiez le retour.|¿Oíste izquierda, centro y derecha? Si falta un lado, comprueba el retorno.
Connect your monitor in Audio setup.|Verbinde die Kopfhörer in den Audioeinstellungen.|Connectez le retour dans les réglages audio.|Conecta el retorno en los ajustes de audio.
Lower your headphone volume. Three quiet pulses play only on the monitor.|Stelle den Kopfhörer leiser. Drei leise Töne erklingen nur im Kopfhörermix.|Baissez le volume du casque. Trois sons discrets passent uniquement dans le retour.|Baja el volumen de los auriculares. Oirás tres pulsos suaves solo en el retorno.
Unmute Relay to test your headphones.|Hebe die Stummschaltung von Relay für den Test auf.|Réactivez le son de Relay pour tester le casque.|Activa el sonido de Relay para probar los auriculares.
Both sides match. Confirm left if this is your mic.|Beide Seiten stimmen überein. Bestätige links, wenn es dein Mikro ist.|Les deux côtés correspondent. Confirmez à gauche si c’est votre micro.|Ambos lados coinciden. Confirma el izquierdo si es tu micro.
Speech is strongest on the left.|Deine Stimme ist links am lautesten.|La voix est plus forte à gauche.|La voz es más fuerte a la izquierda.
Speech is strongest on the right.|Deine Stimme ist rechts am lautesten.|La voix est plus forte à droite.|La voz es más fuerte a la derecha.
No microphone selected.|Kein Mikrofon gewählt.|Aucun micro sélectionné.|Ningún micrófono seleccionado.
Preview unavailable. Check your monitor in Audio setup.|Vorhören fehlgeschlagen. Prüfe den Kopfhörerweg in den Audioeinstellungen.|Écoute indisponible. Vérifiez le retour dans les réglages audio.|Escucha no disponible. Revisa el retorno en los ajustes de audio.
B1 status unavailable.|B1-Status nicht verfügbar.|État de B1 indisponible.|Estado de B1 no disponible.
";
        }
    }
}
