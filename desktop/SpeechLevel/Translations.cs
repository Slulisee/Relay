using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> SpeechLevelTables()
        {
            yield return @"Speech reference|Sprachreferenz|Référence vocale|Referencia de voz
Measure ten seconds of existing mic meter readings. Only the reference level and input selection are saved.|Zehn Sekunden des Mikrofonpegels auswerten. Nur Referenzpegel und Eingangsauswahl werden gespeichert.|Mesurez dix secondes sur l’indicateur micro existant. Seuls le niveau de référence et le choix d’entrée sont conservés.|Mide diez segundos del medidor de micrófono existente. Solo se guardan el nivel de referencia y la entrada elegida.
A disarmed board can still pass your microphone to other apps. Use a private test.|Auch bei deaktiviertem Live-Ausgang kann das Mikrofon in anderen Apps hörbar sein. Teste privat.|Même si les pads sont désarmés, les autres applications peuvent entendre le micro. Faites un essai privé.|Aunque los pads estén desactivados, otras aplicaciones pueden oír el micrófono. Haz la prueba en privado.
Stay quiet for the first 1.5 seconds. When prompted, speak in short phrases at your usual distance.|Sei zuerst 1,5 Sekunden still. Sprich danach auf Aufforderung kurze Sätze mit dem üblichen Abstand.|Gardez le silence pendant 1,5 seconde. Au signal, dites quelques phrases courtes à votre distance habituelle.|Guarda silencio durante 1,5 segundos. Cuando se indique, di frases cortas a tu distancia habitual.
Measure · 10 s|Messen · 10 s|Mesurer · 10 s|Medir · 10 s
Use reference|Übernehmen|Utiliser|Usar referencia
Clear reference|Löschen|Effacer|Borrar referencia
This estimates speech peaks. Noise can resemble speech. Both channels use an average of their peaks. Repeat after changing inputs or gain.|Schätzt Sprachspitzen. Geräusche können Sprache ähneln. Bei beiden Kanälen gilt der Mittelwert der Spitzen. Nach Eingangs- oder Pegelwechsel erneut messen.|Cette estimation des crêtes peut confondre bruit et voix. Avec deux canaux, leurs crêtes sont moyennées. Recommencez si vous changez d’entrée ou de gain.|La estimación de picos puede confundir ruido y voz. Con dos canales se promedian sus picos. Repite al cambiar la entrada o la ganancia.
No reference saved.|Keine Referenz gespeichert.|Aucune référence enregistrée.|Sin referencia guardada.
Measure a reference for this mic channel first.|Miss zuerst eine Referenz für diesen Mikrofonkanal.|Mesurez une référence pour ce canal micro.|Mide una referencia para este canal del micrófono.
Saved level|Gespeicherter Pegel|Niveau enregistré|Nivel guardado
Connect, choose a mic channel, disarm and stop previews or recording.|Verbinde die Route, wähle den Mikrofonkanal, deaktiviere die Live-Ausgabe und stoppe Vorschau oder Aufnahme.|Connectez la route, choisissez un canal micro, désarmez et arrêtez l’écoute ou l’enregistrement.|Conecta la ruta, elige el canal del micrófono, desactiva la salida en directo y detén la escucha o grabación.
Route changed. Start a new measurement.|Route geändert. Starte eine neue Messung.|Routage modifié. Recommencez la mesure.|La ruta cambió. Vuelve a medir.
Stay quiet|Still bleiben|Gardez le silence|Guarda silencio
Typical active peak|Typische Sprachspitze|Crête vocale typique|Pico vocal típico
Reference unavailable. Measure again.|Referenz nicht verfügbar. Erneut messen.|Référence indisponible. Recommencez.|Referencia no disponible. Vuelve a medir.
Reference saved. Choose Match speech level in a pad editor.|Referenz gespeichert. Wähle im Pad-Editor die Pegelanpassung an Sprache.|Référence enregistrée. Choisissez Aligner sur la voix dans l’éditeur de pad.|Referencia guardada. Elige Ajustar a la voz en el editor de pad.
Match speech level|Pegel an Sprache anpassen|Aligner sur la voix|Ajustar a la voz
Below speech|Unter Sprachpegel|Sous la voix|Por debajo de la voz
Uses the full source peak and send levels. Boost is capped at 6 dB. Check the preview and save the pad to keep the gain.|Nutzt die Spitze der ganzen Quelle und die Sendepegel. Anhebung bis 6 dB. Höre die Vorschau und speichere das Pad.|Utilise la crête de la source entière et les niveaux d’envoi. Hausse limitée à 6 dB. Écoutez puis enregistrez le pad.|Usa el pico de toda la fuente y los niveles de envío. Aumento máximo de 6 dB. Escucha y guarda el pad para conservar la ganancia.
Set draft gain|Pegel im Entwurf setzen|Régler le gain du brouillon|Ajustar ganancia del borrador
Too few readings. Keep Relay visible for ten seconds.|Zu wenige Messwerte. Relay zehn Sekunden sichtbar lassen.|Pas assez de mesures. Gardez Relay visible dix secondes.|Faltan lecturas. Mantén Relay visible diez segundos.
Input is too loud. Lower the mic gain and repeat.|Eingang zu laut. Mikrofonverstärkung senken und erneut messen.|Entrée trop forte. Baissez le gain du micro et recommencez.|Entrada demasiado alta. Reduce la ganancia y repite.
The quiet interval was loud. Reduce background noise and try again.|Die Ruhephase war zu laut. Senke die Nebengeräusche und versuche es erneut.|La phase de silence était trop forte. Réduisez le bruit de fond et réessayez.|Mucho ruido en el intervalo de silencio. Reduce el ruido de fondo y repite.
Too little speech. Speak in several natural phrases.|Zu wenig Sprache. Sprich mehrere natürliche Sätze.|Trop peu de voix. Dites plusieurs phrases naturelles.|Se detectó poca voz. Di varias frases naturales.
Level too steady. Use natural speech and pause between phrases.|Pegel zu gleichmäßig. Sprich natürlich mit Pausen zwischen den Sätzen.|Niveau trop constant. Parlez naturellement avec des pauses.|Nivel demasiado constante. Habla con naturalidad y haz pausas.
Unlock the pad volume first.|Entsperre zuerst den Pad-Pegel.|Déverrouillez le volume du pad.|Desbloquea el volumen del pad.
Use an audible source with a nonzero live send.|Wähle eine hörbare Quelle mit Live-Pegel über null.|Choisissez une source audible avec un envoi direct supérieur à zéro.|Elige una fuente audible con envío directo mayor que cero.
Check the pad levels.|Prüfe die Pad-Pegel.|Vérifiez les niveaux du pad.|Comprueba los niveles del pad.";
        }
    }
}
