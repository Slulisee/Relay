using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> PadTables()
        {
            yield return @"Live send|Live-Pegel|Niveau direct|Envío directo
Headphone send|Kopfhörerpegel|Niveau casque|Envío a cascos
Headphone pan|Kopfhörer-Pan|Pan casque|Pan de cascos
Volume lock|Pegelsperre|Verrouillage|Bloquear nivel
Duck for speech|Bei Sprache leiser|Baisser si voix|Bajar al hablar
Other pads|Andere Pads|Autres pads|Otros pads
Mix normally|Normal mischen|Mixage normal|Mezcla normal
Mute other pads|Andere stumm|Couper les autres|Silenciar otros
Stop other pads|Andere stoppen|Arrêter les autres|Parar otros
Stop group|Gruppe stoppen|Arrêter le groupe|Parar grupo
During playback|Bei Wiedergabe|En lecture|Al reproducir
Saved group|Feste Gruppe|Groupe enregistré|Grupo guardado
Loop crossfade|Loop-Überblendung|Fondu de boucle|Fundido de bucle
Preview repeats this selection. Crossfade blends up to half the loop and replaces fades at each repeat.|Die Vorschau wiederholt die Auswahl. Die Überblendung dauert höchstens eine halbe Schleife und ersetzt die Blenden bei jeder Wiederholung.|L’écoute répète la sélection. Le fondu enchaîné couvre au maximum la moitié de la boucle et remplace les fondus à chaque reprise.|La escucha repite la selección. El fundido cruzado cubre como máximo la mitad del bucle y sustituye los fundidos en cada vuelta.
Preview uses headphone pan and ignores both sends. WAV exports include pan. Volume lock protects levels, pan and normalization.|Die Vorschau nutzt das Kopfhörer-Pan und ignoriert beide Pegel. WAV übernimmt das Pan. Die Sperre schützt Pegel, Pan und Normalisierung.|L’écoute utilise le panoramique du casque et ignore les deux envois. Les exports WAV incluent le panoramique. Le verrou protège niveaux, panoramique et normalisation.|La escucha aplica el panorama de cascos e ignora ambos envíos. El WAV incluye el panorama. El bloqueo protege los niveles, el panorama y la normalización.
Muted pads keep playing silently and return when this pad ends. Stopped pads stay stopped. A zero live send skips these actions and the scene voice.|Stumme Pads laufen weiter und werden am Ende wieder hörbar. Gestoppte bleiben aus. Bei Live-Pegel null entfallen diese Aktionen und die Szenenstimme.|Les pads coupés avancent en silence et redeviennent audibles à la fin. Les pads arrêtés le restent. Un niveau direct nul désactive ces actions et la voix de scène.|Los pads silenciados siguen avanzando y vuelven a sonar al terminar. Los detenidos no se reanudan. Un envío directo a cero omite las acciones y la voz de escena.
Volume-locked pads keep their gain, sends, pan and normalization.|Bei gesperrten Pads bleiben Verstärkung, Pegel, Pan und Normalisierung erhalten.|Les pads verrouillés conservent leur gain, leurs envois, leur panoramique et leur normalisation.|Los pads bloqueados conservan su ganancia, envíos, panorama y normalización.
Both pad sends are silent. Check pad levels and monitoring.|Beide Ausgänge des Pads sind stumm. Pegel und Monitoring prüfen.|Les deux envois sont muets. Vérifiez les niveaux et le retour casque.|Los dos envíos están en silencio. Comprueba los niveles y la monitorización.";
        }
    }
}
