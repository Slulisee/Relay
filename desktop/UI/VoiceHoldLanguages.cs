using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> VoiceHoldTables(){
            yield return @"Hold voice buttons|Stimmtasten halten|Maintenir pour parler|Mantener para hablar
Hold voice buttons · On|Stimmtasten halten · Ein|Maintenir pour parler · Activé|Mantener para hablar · Sí
Hold voice buttons · Off|Stimmtasten halten · Aus|Maintenir pour parler · Désactivé|Mantener para hablar · No
Hold a favorite or studio voice with the mouse, Space or Enter. Release to return. Clean always resets the voice.|Halte eine Favoriten- oder Studiostimme mit der Maus, Leertaste oder Eingabetaste. Lass los, um zurückzukehren. „Klar“ setzt die Stimme zurück.|Maintenez un favori ou une voix du studio avec la souris, Espace ou Entrée. Relâchez pour revenir. « Naturel » rétablit votre voix.|Mantén pulsada una voz favorita o del estudio con el ratón, Espacio o Intro. Suelta para volver. «Natural» restablece tu voz.
Hold with the mouse, Space or Enter. Release to return.|Mit Maus, Leertaste oder Eingabetaste halten. Zum Zurückkehren loslassen.|Maintenez avec la souris, Espace ou Entrée. Relâchez pour revenir.|Mantén pulsado con el ratón, Espacio o Intro. Suelta para volver.
For temporary voices, turn on Hold voice buttons in Voice studio.|Für vorübergehende Stimmen aktiviere im Stimmstudio „Stimmtasten halten“.|Pour une voix temporaire, activez « Maintenir pour parler » dans le studio vocal.|Para usar voces temporales, activa «Mantener para hablar» en el estudio de voz.";
        }
    }
}
