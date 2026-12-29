using System.Collections.Generic;
namespace Relay
{
    internal static partial class Loc
    {
        static IEnumerable<string> RackTables()
        {
            yield return @"Voice rack|Stimmrack|Rack vocal|Rack vocal
Rack only|Nur Rack|Rack seul|Solo rack
Clean skips the rack. Pads stay separate.|Klar umgeht das Rack. Pads bleiben getrennt.|Naturel ignore le rack. Les pads restent séparés.|Natural omite el rack. Los pads quedan separados.
Rack applied|Rack übernommen|Rack appliqué|Rack aplicado
Draft|Entwurf|Brouillon|Borrador
Apply to save changes|Zum Speichern übernehmen|Appliquer pour enregistrer|Aplica para guardar
Switch the live microphone to this rack without a character voice?|Das Live-Mikrofon nur mit diesem Rack und ohne Stimmeneffekt verwenden?|Utiliser ce rack en direct sans effet de voix supplémentaire ?|¿Usar este rack en el micro en directo sin un efecto de voz adicional?
Factory racks|Werksracks|Racks d’origine|Racks de fábrica
Vary|Variieren|Varier|Variar
Edit live|Live ändern|Édition en direct|Editar en vivo
Voice source|Stimmquelle|Source vocale|Fuente de voz
One source. Move it to choose which blocks run before and after the selected voice.|Verschiebe die Quelle, um Effekte vor und nach der gewählten Stimme anzuordnen.|Déplacez la source pour placer des effets avant ou après la voix choisie.|Mueve la fuente para situar efectos antes o después de la voz elegida.
Match|Abgleich|Comparer|Igualar
Match bypasses the block at its measured level, within ±9 dB.|Abgleich umgeht den Effekt und gleicht den Pegel um bis zu ±9 dB an.|Comparer désactive l’effet tout en ajustant le niveau de ±9 dB au maximum.|Igualar omite el efecto y adapta el nivel hasta ±9 dB.
controls stay stored|Einstellungen bleiben erhalten|réglages conservés|se conservan los ajustes
Leave off if your mixer already gates the microphone.|Aus lassen, wenn dein Mixer schon ein Gate auf dem Mikrofon hat.|Laissez désactivé si le mixeur utilise déjà une porte de bruit.|Déjalo apagado si tu mezclador ya aplica una puerta de ruido.
Use with other voices|Für andere Stimmen|Avec les autres voix|Usar con otras voces
Rack only always uses this chain. Edit live follows the active voice until you leave this panel.|Nur Rack verwendet immer diese Kette. Live ändern gilt für die aktive Stimme, solange das Fenster geöffnet ist.|Rack seul utilise toujours cette chaîne. L’édition en direct suit la voix active jusqu’à la fermeture du panneau.|Solo rack usa siempre esta cadena. Editar en vivo sigue la voz activa hasta cerrar este panel.
Preview rack|Rack vorhören|Écouter le rack|Oír el rack
Saved racks|Gespeicherte Racks|Racks enregistrés|Racks guardados
Rack name|Rackname|Nom du rack|Nombre del rack
Save copy|Kopie speichern|Enregistrer une copie|Guardar copia
Replace this saved rack?|Gespeichertes Rack ersetzen?|Remplacer ce rack ?|¿Reemplazar este rack?
Delete this saved rack?|Gespeichertes Rack löschen?|Supprimer ce rack ?|¿Eliminar este rack?
Invalid voice rack|Ungültiges Stimmrack|Rack vocal non valide|Rack vocal no válido
Use a short name. Up to 128 racks can be saved.|Kurzen Namen wählen. Bis zu 128 Racks sind möglich.|Choisissez un nom court. Limite de 128 racks.|Usa un nombre corto. Se admiten hasta 128 racks.
Close mic|Nahbesprechung|Micro proche|Micro cercano
Soft speech|Leise Sprache|Voix douce|Voz suave
AM booth|Mittelwelle|Radio AM|Radio AM
Steel mask|Stahlmaske|Masque d’acier|Máscara de acero
Long hall|Großer Saal|Grande salle|Sala amplia
Blank rack|Leeres Rack|Rack vide|Rack vacío
Block|Effekt|Bloc|Bloque
Low cut|Hochpass|Coupe-bas|Corte de graves
Expander|Expander|Expanseur|Expansor
Compressor|Kompressor|Compresseur|Compresor
De-esser|De-Esser|Déesseur|De-esser
Bell EQ|Glocken-EQ|Égaliseur en cloche|EQ de campana
Drive|Sättigung|Saturation|Saturación
Tremolo / ring|Tremolo / Ring|Trémolo / anneau|Trémolo / anillo
Chorus|Chorus|Chorus|Coro
Room reflections|Raumreflexionen|Réflexions de salle|Reflexiones de sala
Output trim|Pegelkorrektur|Niveau de sortie|Nivel de salida
Hum notch|Brummfilter|Filtre anti-ronflement|Filtro de zumbido
Bit crusher|Bitreduktion|Réducteur de bits|Reductor de bits
Exciter|Exciter|Exciteur|Excitador
High cut|Tiefpass|Coupe-haut|Corte de agudos
Threshold|Schwelle|Seuil|Umbral
Floor|Untergrenze|Plancher|Mínimo
Release|Rücklauf|Relâchement|Liberación
Ratio|Verhältnis|Rapport|Relación
Makeup|Aufholpegel|Compensation|Compensación
Split|Trennfrequenz|Fréquence de coupure|Frecuencia de corte
Reduction|Reduktion|Réduction|Reducción
Frequency|Frequenz|Fréquence|Frecuencia
Blend|Mischung|Mélange|Mezcla
Bias|Asymmetrie|Asymétrie|Asimetría
Rate|Rate|Fréquence|Frecuencia
Depth|Tiefe|Profondeur|Profundidad
Ring|Ringmodulation|Anneau|Anillo
Delay|Verzögerung|Retard|Retardo
Feedback|Rückkopplung|Réinjection|Realimentación
Return|Effektpegel|Retour|Retorno
Decay|Abklingzeit|Déclin|Caída
Damping|Dämpfung|Amortissement|Amortiguación
Bits|Bits|Bits|Bits
Cutoff|Grenzfrequenz|Fréquence de coupure|Frecuencia de corte
Block presets|Effektvorlagen|Préréglages du bloc|Ajustes del bloque
Presence|Präsenz|Présence|Presencia
Less mud|Weniger Mulm|Moins de graves|Menos graves
Flange|Flanger|Flanger|Flanger
Small room|Kleiner Raum|Petite pièce|Sala pequeña
Light air|Sanfte Höhen|Aigus doux|Agudos suaves
Bright air|Helle Höhen|Aigus clairs|Agudos brillantes
Sample hold|Haltezeit|Maintien|Retención
samples|Samples|échantillons|muestras
Move up|Nach oben|Monter|Subir
Move down|Nach unten|Descendre|Bajar
Apply|Übernehmen|Appliquer|Aplicar
Copied|Kopiert|Copié|Copiado
Deleted|Gelöscht|Supprimé|Eliminado";
        }
    }
}
