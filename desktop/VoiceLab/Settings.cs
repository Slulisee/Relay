using System.Collections.Generic;

namespace Relay
{
    public sealed partial class Settings
    {
        public bool VoiceStudio;
        public double VoiceFormant;
        public Dictionary<string,double[]> LabPresets=new Dictionary<string,double[]>();
    }

    internal static partial class Loc
    {
        static IEnumerable<string> VoiceLabTables()
        {
            yield return @"Scene mix|Szenenmix|Mix de scène|Mezcla de escena
Temporary phrase|Temporäre Aufnahme|Phrase temporaire|Frase temporal
Saved scene|Gespeicherte Szene|Scène enregistrée|Escena guardada
Hear scene|Szene anhören|Écouter la scène|Escuchar escena
Start with selected voice|Mit gewählter Stimme starten|Démarrer avec la voix choisie|Empezar con la voz elegida
Release at|Loslassen bei|Relâcher à|Soltar en
The scene took over 20 seconds to prepare. Try fewer voices.|Die Szene brauchte mehr als 20 Sekunden. Versuche es mit weniger Stimmen.|La préparation a dépassé 20 secondes. Essayez moins de voix.|La escena tardó más de 20 segundos en prepararse. Prueba con menos voces.
Too many overlapping sounds. Shorten a loop or remove a cue.|Zu viele gleichzeitige Sounds. Kürze eine Schleife oder entferne eine Aktion.|Trop de sons simultanés. Raccourcissez une boucle ou retirez un repère.|Demasiados sonidos a la vez. Acorta un bucle o elimina una acción.
Mixing scene…|Szene wird gemischt…|Mixage de la scène…|Mezclando escena…
Save a scene to hear it with your phrase.|Speichere eine Szene, um sie mit deiner Aufnahme zu hören.|Enregistrez une scène pour l’écouter avec votre phrase.|Guarda una escena para escucharla con tu frase.
Save a scene before mixing.|Speichere zuerst eine Szene.|Enregistrez une scène avant le mixage.|Guarda una escena antes de mezclar.
Check the scene sounds and voices.|Prüfe die Sounds und Stimmen der Szene.|Vérifiez les sons et les voix de la scène.|Revisa los sonidos y las voces de la escena.
Hear the first three seconds in mono with voices, loops and overlapping sounds. Your live output stays off.|Höre die ersten drei Sekunden in Mono mit Stimmen, Schleifen und überlagerten Sounds. Die Live-Ausgabe bleibt aus.|Écoutez les trois premières secondes en mono avec les voix, boucles et sons superposés. La sortie en direct reste désactivée.|Escucha los primeros tres segundos en mono con voces, bucles y sonidos superpuestos. La salida en directo sigue desactivada.";
            yield return @"Try my voice|Stimme testen|Essayer ma voix|Probar mi voz
Listen needs a selected mic channel and live output. Try my voice works with output off.|Zum Mithören brauchst du einen Mikrofonkanal und eine aktive Ausgabe. Stimme ausprobieren funktioniert bei ausgeschalteter Ausgabe.|L’écoute exige un canal micro et une sortie active. Essayer ma voix fonctionne avec la sortie coupée.|La escucha requiere un canal de micrófono y la salida activa. Probar mi voz funciona con la salida apagada.
Temporary phrase. Close the panel to discard.|Temporäre Aufnahme. Zum Verwerfen das Fenster schließen.|Phrase temporaire. Fermez le panneau pour l’effacer.|Frase temporal. Cierra el panel para descartarla.
Record three seconds of your selected mic in memory. Compare voices through headphones. Nothing plays automatically.|Nimm drei Sekunden vom gewählten Mikrofon im Arbeitsspeicher auf. Vergleiche Stimmen über Kopfhörer. Nichts spielt automatisch ab.|Enregistrez en mémoire trois secondes du micro choisi. Comparez les voix au casque. La lecture reste manuelle.|Graba en memoria tres segundos del micrófono elegido. Compara voces con auriculares. Nada se reproduce automáticamente.
Potato can still send your dry mic to B1. Leave calls first and make sure your headphone monitor is private.|Potato kann dein unbearbeitetes Mikrofon weiterhin an B1 senden. Verlasse zuerst alle Anrufe und prüfe, ob nur du die Kopfhörer hörst.|Potato peut toujours envoyer votre micro sans effet vers B1. Quittez les appels et vérifiez que vous seul entendez le retour casque.|Potato aún puede enviar tu micrófono sin efectos a B1. Sal de las llamadas y comprueba que solo tú oyes el retorno de los auriculares.
Uses the current studio controls. Change the voice to reuse your phrase. Both versions are level matched.|Nutzt die aktuellen Studioeinstellungen. Wechsle die Stimme für dieselbe Aufnahme. Beide Versionen sind in der Lautheit angeglichen.|Les réglages du studio sont appliqués. Changez de voix pour réutiliser la phrase. Les volumes sont harmonisés.|Usa los ajustes del estudio. Cambia la voz para reutilizar la frase. Se iguala el volumen de ambas versiones.
No pad or audio file is saved. Closing or hiding this panel, muting or waiting 90 seconds discards the phrase.|Kein Pad und keine Audiodatei werden gespeichert. Die Aufnahme wird beim Schließen, Ausblenden, Stummschalten oder nach 90 Sekunden verworfen.|Aucun pad ni fichier audio enregistré. La phrase est effacée à la fermeture ou au masquage du panneau, à la coupure du micro ou après 90 secondes.|No se guarda ningún pad ni archivo de audio. La frase se borra al cerrar u ocultar el panel, al silenciar o tras 90 segundos.
Recording phrase|Aufnahme läuft|Enregistrement de la phrase|Grabando frase
Record 3 seconds|3 Sekunden aufnehmen|Enregistrer 3 secondes|Grabar 3 segundos
Hear Clean|Original hören|Écouter sans effet|Oír original
Hear voice|Stimme hören|Écouter la voix|Oír voz
Playing in headphones|Wiedergabe über Kopfhörer|Lecture au casque|Reproduciendo en auriculares
Choose a version to hear.|Wähle eine Version zum Anhören.|Choisissez une version à écouter.|Elige una versión para escuchar.
Turn off replay before recording a temporary phrase.|Schalte die Rückschau vor der temporären Aufnahme aus.|Désactivez la réécoute avant d’enregistrer une phrase temporaire.|Desactiva la repetición antes de grabar una frase temporal.
Preview failed. The phrase was discarded.|Vorschau fehlgeschlagen. Die Aufnahme wurde verworfen.|Échec de l’écoute. La phrase a été effacée.|Falló la escucha. Se descartó la frase.
Check My timbre. The phrase was discarded.|Prüfe Mein Klang. Die Aufnahme wurde verworfen.|Vérifiez Mon timbre. La phrase a été effacée.|Revisa Mi timbre. Se descartó la frase.
The temporary phrase expired.|Die temporäre Aufnahme ist abgelaufen.|La phrase temporaire a expiré.|La frase temporal ha caducado.";
            yield return @"Voice lab|Stimmlabor|Labo vocal|Laboratorio de voz
Compare local voices, adjust formants or import a voice package.|Lokale Stimmen vergleichen, Formanten anpassen oder ein Stimmpaket importieren.|Comparez les voix locales, ajustez les formants ou importez un pack vocal.|Compara voces locales, ajusta los formantes o importa un paquete de voz.
No audio plays automatically.|Es wird nichts automatisch abgespielt.|Aucun son ne démarre automatiquement.|No se reproduce audio automáticamente.
Save timbre pad|Klang speichern|Sauver le pad|Guardar el pad
Blind test|Blindtest|Test à l’aveugle|Prueba a ciegas
Reveal voices|Auflösen|Révéler|Mostrar voces
Apply live|Live anwenden|Appliquer en direct|Aplicar en vivo
CPU live|Live per CPU|Direct sur CPU|Directo por CPU
Pitch adds delay|Tonhöhe erhöht die Latenz|La hauteur ajoute un délai|El tono añade retardo
Pitch may push delay over 80 ms|Die Tonhöhenänderung kann die Latenz auf über 80 ms erhöhen|Le changement de hauteur peut porter le délai au-delà de 80 ms|El cambio de tono puede elevar el retardo por encima de 80 ms
Delayed|Verzögert|Retardé|Con retardo
No pitch delay|Kein Tonhöhenversatz|Sans délai de hauteur|Sin retardo de tono
Worker ready|Prozess bereit|Moteur prêt|Motor listo
Worker offline|Prozess inaktiv|Moteur inactif|Motor inactivo
Silence on missed audio|Stille bei Aussetzern|Silence en cas de retard|Silencio en caso de retraso
Radio on missed audio|Funkklang bei Aussetzern|Effet radio en cas de retard|Efecto de radio en caso de retraso
Render to compare the new settings.|Zum Vergleichen bitte erneut rendern.|Générez pour comparer les nouveaux réglages.|Procesa para comparar los nuevos ajustes.
Compare one recording|Eine Aufnahme vergleichen|Comparer un enregistrement|Comparar una grabación
Audition Clean, pitch alone and the converted voice at matched loudness. This panel only changes the live mic when you choose Apply live.|Vergleiche Original, Tonhöhe und Stimmklang bei gleicher Lautheit. Erst Live anwenden ändert dein Mikrofon.|Comparez l’original, la hauteur seule et la voix convertie à volume égal. Seul Appliquer en direct modifie le micro en direct.|Compara la voz limpia, el tono y la conversión al mismo volumen. Solo Aplicar en vivo cambia el micrófono en directo.
Choose a recording between 0.4 and 60 seconds.|Wähle eine Aufnahme von 0,4 bis 60 Sekunden.|Choisissez un enregistrement de 0,4 à 60 secondes.|Elige una grabación de 0,4 a 60 segundos.
Recording|Aufnahme|Enregistrement|Grabación
Find a recording|Aufnahme suchen|Rechercher un enregistrement|Buscar una grabación
Local voice|Lokale Stimme|Voix locale|Voz local
Formant shift|Formanten|Décalage des formants|Ajuste de formantes
Pitch-guided studio|Studio mit Tonhöhenerkennung|Studio avec suivi de hauteur|Estudio con detección de tono
Studio estimates pitch to protect consonants and adjust vowel resonances. Zero aims to keep the original resonances after a pitch change.|Studio erkennt die Tonhöhe, schont Konsonanten und verändert Vokalresonanzen. Null soll die Resonanzen bei Tonhöhenänderungen erhalten.|Le studio estime la hauteur pour préserver les consonnes et ajuster les résonances des voyelles. Zéro cherche à préserver les résonances quand la hauteur change.|El estudio estima el tono para proteger consonantes y ajustar resonancias vocálicas. Cero intenta mantener las resonancias al cambiar el tono.
Timbre|Klangfarbe|Timbre|Timbre
Private preview|Privates Vorhören|Écoute privée|Escucha privada
Rendering on this PC…|Wird lokal gerendert…|Génération locale…|Procesando en este equipo…
Pitch matches Clean. Change Pitch to compare three variants.|Tonhöhe entspricht dem Original. Ändere sie, um drei Varianten zu vergleichen.|La hauteur est celle de l’original. Modifiez-la pour comparer trois versions.|El tono coincide con el original. Cámbialo para comparar tres versiones.
Saving new pad…|Pad wird gespeichert…|Enregistrement du pad…|Guardando el pad…
Model settings|Modelleinstellungen|Réglages du modèle|Ajustes del modelo
When locked, missed speech becomes silence. Otherwise a delayed radio voice takes over. Three misses in two seconds pause conversion. A disconnected host can restore the dry mic.|Bei aktiver Sperre bleiben Aussetzer stumm. Sonst übernimmt eine zeitversetzte Funkstimme. Drei Aussetzer in zwei Sekunden pausieren die Umwandlung. Bei Trennung kann die Originalstimme wieder hörbar sein.|En cas de retard, le verrou impose le silence. Sinon, une voix radio différée prend le relais. Trois retards en deux secondes suspendent la conversion. Une déconnexion peut rétablir la voix originale.|Con bloqueo, el audio tardío se silencia. Sin bloqueo se usa una voz de radio retardada. Tres retrasos en dos segundos pausan la conversión. Una desconexión puede restaurar la voz original.
Save setup|Speichern|Enregistrer|Guardar ajuste
Load setup|Laden|Charger|Cargar ajuste
Checking profile…|Profil wird geprüft…|Vérification du profil…|Verificando el perfil…
Saved for this model.|Für dieses Modell gespeichert.|Enregistré pour ce modèle.|Guardado para este modelo.
No saved setup for this model.|Keine Einstellungen für dieses Modell gespeichert.|Aucun réglage enregistré pour ce modèle.|No hay ajustes guardados para este modelo.
Change the active microphone voice and loss policy now?|Aktive Mikrofonstimme und Verhalten bei Aussetzern jetzt ändern?|Modifier la voix du micro et le comportement en cas de retard maintenant ?|¿Cambiar ahora la voz del micrófono y la respuesta a los retrasos?
Live voice requested|Live-Stimme angefordert|Voix demandée|Voz en directo solicitada
Confirm the mic channel and enable live output first.|Zuerst Mikrofonkanal bestätigen und Live-Ausgabe aktivieren.|Confirmez le canal du micro et activez la sortie en direct.|Confirma el canal del micrófono y activa la salida en vivo.
Offline acceleration|Offline-Beschleunigung|Accélération hors ligne|Aceleración sin conexión
CPU is always used live. CUDA only runs the neural layers of offline conversions. Compare full processing time before enabling it.|Live arbeitet immer die CPU. CUDA übernimmt nur die neuronalen Schichten beim Offline-Rendern. Vergleiche vorab die gesamte Laufzeit.|Le direct utilise toujours le CPU. CUDA ne traite que les couches neuronales hors ligne. Comparez le temps total avant de l’activer.|El directo siempre usa la CPU. CUDA solo calcula las capas neuronales sin conexión. Compara el tiempo completo antes de activarlo.
Test CPU|CPU testen|Tester le CPU|Probar CPU
Test CUDA|CUDA testen|Tester CUDA|Probar CUDA
Testing synthetic speech…|Synthetische Sprache wird getestet…|Test de parole synthétique…|Probando voz sintética…
Warm-up|Startzeit|Initialisation|Inicialización
Studio processing per 256 samples at 48 kHz. Device and mixer delay excluded.|Studio pro 256 Samples bei 48 kHz. Ohne Geräte- und Mixerlatenz.|Traitement par 256 échantillons à 48 kHz. Hors matériel et mixage.|Procesamiento por 256 muestras a 48 kHz. Se excluye el retardo del dispositivo y del mezclador.
Detailed pitch|Präzise Tonhöhe|Hauteur détaillée|Tono detallado
Timbre uses the live voice settings. The rack is off.|Klangfarbe nutzt die Live-Einstellungen. Das Stimmrack ist aus.|Timbre utilise les réglages du direct. Le rack est désactivé.|Timbre usa los ajustes del directo. El rack está desactivado.
Timbre uses the live voice and rack. Clean and Pitch skip the rack.|Klangfarbe nutzt die Live-Stimme mit Stimmrack. Klar und Tonhöhe bleiben ohne Rack.|Timbre utilise la voix du direct avec le rack. Naturel et Hauteur passent sans rack.|Timbre usa la voz en directo con el rack. Natural y Altura omiten el rack.
Offline only. Detailed pitch preserves short endings and skips the rack.|Nur für Aufnahmen. Präzise Tonhöhe erhält kurze Wortenden und lässt das Rack aus.|Pour les enregistrements uniquement. La hauteur détaillée préserve les fins de mots et ignore le rack.|Solo para grabaciones. El tono detallado conserva los finales breves y omite el rack.
The active rack is invalid. Repair it or turn it off in Voice rack.|Das aktive Stimmrack ist ungültig. Korrigiere es oder schalte es unter Stimmrack aus.|Le rack actif est invalide. Corrigez-le ou désactivez-le dans Rack vocal.|El rack activo no es válido. Corrígelo o desactívalo en Rack vocal.
The rack changed. Render again to hear it.|Das Stimmrack hat sich geändert. Rendere erneut, um es zu hören.|Le rack a changé. Relancez le rendu pour l’écouter.|El rack ha cambiado. Vuelve a procesar para escucharlo.
Live uses fast pitch and your current rack settings.|Live gelten die schnelle Tonhöhenänderung und die aktuellen Stimmrack-Einstellungen.|Le direct utilise la correction de hauteur rapide et les réglages actuels du rack.|En directo se usan el cambio de tono rápido y los ajustes actuales del rack.
Use CUDA offline|CUDA offline nutzen|Utiliser CUDA hors ligne|Usar CUDA sin conexión
My timbre packages|Meine Stimmpakete|Packs de mon timbre|Paquetes de mi timbre
A .relayvoice file carries one personal model and its controls. No recordings or executable code are included.|Eine .relayvoice-Datei enthält ein persönliches Modell samt Einstellungen. Aufnahmen und Programmcode bleiben außen vor.|Un fichier .relayvoice contient un modèle personnel et ses réglages, sans enregistrement ni code exécutable.|Un archivo .relayvoice incluye un modelo personal y sus ajustes, sin grabaciones ni código ejecutable.
Import package|Paket laden|Importer un pack|Importar paquete
Export package|Paket erstellen|Exporter un pack|Exportar paquete
Select My timbre and train or import a profile first.|Wähle Mein Klang und trainiere oder importiere zuerst ein Profil.|Sélectionnez Mon timbre et créez ou importez un profil.|Elige Mi timbre y entrena o importa un perfil primero.
Preparing package…|Paket wird erstellt…|Création du pack…|Preparando el paquete…
Saved a personal voice package.|Persönliches Stimmpaket gespeichert.|Pack vocal personnel enregistré.|Paquete de voz personal guardado.
I own both recordings|Beide Aufnahmen gehören mir|Je détiens les deux enregistrements|Soy titular de ambas grabaciones
I have permission for the reference|Ich darf die Referenz verwenden|J’ai l’autorisation pour la référence|Tengo permiso para la referencia
Verifying package…|Paket wird geprüft…|Vérification du pack…|Verificando el paquete…
Personal use only. The exporter declared the source permissions.|Nur zur persönlichen Nutzung. Die Rechteangaben stammen vom Ersteller.|Usage personnel uniquement. Les autorisations sont déclarées par l’auteur du pack.|Solo para uso personal. El autor declaró los permisos de origen.
Own recordings|Eigene Aufnahmen|Enregistrements personnels|Grabaciones propias
Licensed reference|Lizenzierte Referenz|Référence sous licence|Referencia con licencia
Replace My timbre? Export your current profile first to keep it.|Mein Klang ersetzen? Exportiere zuerst dein aktuelles Profil, um es zu behalten.|Remplacer Mon timbre ? Exportez le profil actuel pour le conserver.|¿Reemplazar Mi timbre? Exporta antes el perfil actual para conservarlo.
Package activated. Reselect My timbre to use it live.|Paket aktiviert. Wähle Mein Klang für den Live-Einsatz erneut.|Pack activé. Sélectionnez à nouveau Mon timbre pour le direct.|Paquete activado. Vuelve a elegir Mi timbre para usarlo en vivo.
Check the voice controls.|Prüfe die Stimmregler.|Vérifiez les réglages vocaux.|Revisa los controles de voz.
This recording is too quiet to compare.|Diese Aufnahme ist für einen Vergleich zu leise.|Cet enregistrement est trop faible pour une comparaison.|La grabación es demasiado silenciosa para comparar.
Unsupported voice package.|Nicht unterstütztes Stimmpaket.|Pack vocal non pris en charge.|Paquete de voz no compatible.
Train or import My timbre first.|Trainiere oder importiere zuerst Mein Klang.|Créez ou importez d’abord Mon timbre.|Entrena o importa Mi timbre primero.";
        }
    }
}
