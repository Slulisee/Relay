using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> CalibrationTables()
        {
            yield return @"
Stay quiet for two seconds, then speak for four. Relay checks levels and channel correlation without recording.|Sei zwei Sekunden still, dann sprich vier Sekunden lang. Relay prüft Pegel und Kanalkorrelation ohne Aufnahme.|Gardez le silence deux secondes, puis parlez quatre secondes. Relay vérifie les niveaux et la corrélation des canaux sans enregistrer.|Guarda silencio dos segundos y habla durante cuatro. Relay comprueba los niveles y la correlación de los canales sin grabar.
Opposite polarity. A mono sum could cancel your voice and is blocked. Choose one mic channel or fix the routing and check again.|Umgekehrte Polarität. Die Monosumme könnte deine Stimme auslöschen und ist gesperrt. Wähle einen Mikrofonkanal oder korrigiere das Routing und prüfe erneut.|Polarité inversée. La somme mono risque d’annuler votre voix et reste bloquée. Choisissez un seul canal ou corrigez le routage et refaites le test.|Polaridad invertida. La suma mono podría cancelar tu voz y queda bloqueada. Elige un solo canal o corrige el enrutamiento y repite la prueba.
Insufficient clean speech. Check the input, avoid clipping and repeat the quiet and speech steps.|Zu wenig klare Sprache. Prüfe den Eingang, vermeide Übersteuerung und wiederhole die Ruhe- und Sprechphasen.|Parole insuffisamment claire. Vérifiez l’entrée, évitez la saturation et répétez les étapes de silence et de parole.|Falta voz clara. Revisa la entrada, evita la saturación y repite los pasos de silencio y voz.
No reliable single source. Isolate your mic and check again before combining channels.|Keine eindeutige Einzelquelle. Isoliere das Mikrofon und prüfe erneut, bevor du Kanäle kombinierst.|Impossible d’identifier une source unique. Isolez le micro et refaites le test avant de combiner les canaux.|No se detecta una única fuente fiable. Aísla el micrófono y repite la prueba antes de combinar canales.
Both channels carry the same signal. If this is your mic, choose Left mic above and apply the route.|Beide Kanäle führen dasselbe Signal. Wenn es dein Mikrofon ist, wähle oben „Mikro links“ und wende die Route an.|Les deux canaux portent le même signal. Si c’est votre micro, choisissez « Micro gauche » ci-dessus et appliquez le routage.|Ambos canales llevan la misma señal. Si es tu micrófono, elige «Micro izquierdo» arriba y aplica la ruta.
Left mic dominates. Choose Left mic above and apply the route to confirm.|Das linke Mikrofon überwiegt. Wähle oben „Mikro links“ und wende die Route an.|Le canal gauche domine. Choisissez « Micro gauche » ci-dessus et appliquez le routage.|Predomina el canal izquierdo. Elige «Micro izquierdo» arriba y aplica la ruta para confirmar.
Right mic dominates. Choose Right mic above and apply the route to confirm.|Das rechte Mikrofon überwiegt. Wähle oben „Mikro rechts“ und wende die Route an.|Le canal droit domine. Choisissez « Micro droit » ci-dessus et appliquez le routage.|Predomina el canal derecho. Elige «Micro derecho» arriba y aplica la ruta para confirmar.
Disarm output before checking the microphone.|Deaktiviere die Live-Ausgabe vor der Mikrofonprüfung.|Coupez la diffusion avant de tester le micro.|Desactiva la salida antes de probar el micrófono.
Finish or cancel the microphone check before enabling output.|Beende die Mikrofonprüfung oder brich sie ab, bevor du die Ausgabe aktivierst.|Terminez ou annulez le test du micro avant d’activer la sortie.|Termina o cancela la prueba del micrófono antes de activar la salida.
Finish the microphone check before applying the route.|Beende die Mikrofonprüfung, bevor du die Route anwendest.|Terminez le test du micro avant d’appliquer le routage.|Termina la prueba del micrófono antes de aplicar la ruta.
Unmute the microphone before checking the channel.|Hebe die Stummschaltung auf, bevor du den Kanal prüfst.|Réactivez le micro avant de tester le canal.|Activa el micrófono antes de comprobar el canal.
Input changed. Check the microphone again.|Eingang geändert. Prüfe das Mikrofon erneut.|Entrée modifiée. Testez à nouveau le micro.|La entrada ha cambiado. Vuelve a comprobar el micrófono.
Microphone changed. Choose the channel again in Audio setup.|Mikrofon geändert. Wähle den Kanal erneut unter Audio-Einrichtung.|Le micro a changé. Sélectionnez à nouveau le canal dans la configuration audio.|Ha cambiado el micrófono. Vuelve a elegir el canal en Configuración de audio.
Channels cancel in mono. Choose Left mic or Right mic.|Die Kanäle löschen sich in Mono aus. Wähle „Mikro links“ oder „Mikro rechts“.|Les canaux s’annulent en mono. Choisissez « Micro gauche » ou « Micro droit ».|Los canales se cancelan en mono. Elige «Micro izquierdo» o «Micro derecho».";
        }
    }
}
