using System.Collections.Generic;

namespace Relay
{
    internal static partial class Loc
    {
        // Each row is English | German | French | Spanish. {0} marks one dynamic value.
        static IEnumerable<string> Tables()
        {
            yield return @"The library is locked. Wait a moment and try again.|Die Bibliothek ist gesperrt. Warte kurz und versuche es erneut.|La bibliothèque est verrouillée. Patientez un instant et réessayez.|La biblioteca está bloqueada. Espera un momento y vuelve a intentarlo.
The library is read-only. Check write access to its folder.|Die Bibliothek ist schreibgeschützt. Prüfe die Schreibrechte für den Ordner.|La bibliothèque est en lecture seule. Vérifiez les droits d’écriture du dossier.|La biblioteca es de solo lectura. Comprueba los permisos de escritura de la carpeta.
The database or disk is full. Check free space before retrying.|Datenbank oder Laufwerk voll. Prüfe den freien Speicherplatz und versuche es erneut.|La base de données ou le disque est plein. Vérifiez l’espace libre avant de réessayer.|La base de datos o el disco están llenos. Comprueba el espacio libre antes de volver a intentarlo.
Listen as caller|Anruf simulieren|Simuler un appel|Simular llamada
Original|Original|Original|Original
Caller|Anruf|Appel|Llamada
Save as new pad|Als neues Pad speichern|Créer un pad|Guardar otro pad
Render|Rendern|Générer|Procesar
Render to update the comparison.|Zum Aktualisieren neu rendern.|Générez pour actualiser la comparaison.|Procesa para actualizar la comparación.
Receiver simulation|Empfang simulieren|Simulation de réception|Simulación del receptor
Apply a voice to this recording|Stimme auf Aufnahme anwenden|Appliquer une voix à cet extrait|Aplicar voz a esta grabación
Offline voice|Offline-Stimme|Voix hors ligne|Voz sin conexión
Gate threshold|Gate-Schwelle|Seuil de coupure|Umbral de puerta
Stop preview|Vorhören beenden|Arrêter l’écoute|Parar escucha
Back to edit|Zurück zum Editor|Modifier|Volver a editar
Processing on this PC…|Lokale Verarbeitung…|Traitement local…|Procesando en este equipo…
dBFS peak|dBFS Spitze|dBFS crête|dBFS pico
Mono level change|Mono-Pegeländerung|Écart en mono|Cambio de nivel mono
Saved|Gespeichert|Enregistré|Guardado
Mono fold-down|Mono-Mix|Mixage mono|Mezcla mono
Phone · 300–3,400 Hz|Telefon · 300–3.400 Hz|Téléphone · 300–3 400 Hz|Teléfono · 300–3.400 Hz
Voice gate|Sprach-Gate|Porte de bruit|Puerta de voz
Unexpected audio output length.|Ungültige Ausgabelänge.|Durée de sortie inattendue.|Duración de salida inesperada.
The selected conversion failed.|Umwandlung fehlgeschlagen.|Échec de la conversion.|Error al convertir.
Unexpected voice render length.|Unerwartete Stimmlänge.|Durée de voix inattendue.|Duración de voz inesperada.
No Opus packets were produced.|Keine Opus-Pakete erzeugt.|Aucun paquet Opus généré.|No se generaron paquetes Opus.
Unexpected Opus duration.|Unerwartete Opus-Dauer.|Durée Opus inattendue.|Duración Opus inesperada.
Invalid audio sample.|Ungültiges Audiosample.|Échantillon audio invalide.|Muestra de audio no válida.
Caller settings|Anrufeinstellungen|Réglages d’appel|Ajustes de llamada
Relink this sound before rendering.|Vor dem Rendern Datei neu zuordnen.|Réassociez ce son avant de le générer.|Vuelve a enlazar el sonido antes de procesarlo.
The converted samples are invalid.|Ungültige Samples nach Konvertierung.|Échantillons convertis invalides.|Muestras convertidas no válidas.
Sound|Ton|Son|Sonido
Preparing draft|Entwurf wird erstellt|Préparation du brouillon|Preparando borrador
Connect an unmuted microphone to record.|Verbinde ein aktives Mikrofon zum Aufnehmen.|Connectez un micro actif pour enregistrer.|Conecta un micrófono activo para grabar.
Voice|Stimme|Voix|Voz
Enable replay before saving a clip.|Aktiviere die Rückschau vor dem Speichern.|Activez le rappel avant de sauvegarder.|Activa la repetición antes de guardar.
Replay|Rückschau|Rappel|Repetición
App|App|Appli|Aplicación
Application stopped or capture failed.|App beendet oder Aufnahme fehlgeschlagen.|Appli fermée ou échec de la capture.|Se cerró la aplicación o falló la captura.
Favorites|Favoriten|Favoris|Favoritos
Restart|Neustart|Relancer|Reiniciar
Paper|Papier|Papier|Papel
Print|Druck|Affiche|Cartel
Signal|Signal|Signal|Señal
Starting audio engine|Audiomodul startet|Démarrage du moteur audio|Iniciando motor de audio
Clean|Klar|Naturel|Natural
Dispatch|Funk|Radio|Radio
Intercom|Interfon|Interphone|Interfono
Broadcast|Studio|Diffusion|Emisión
Automaton|Automat|Automate|Autómata
Broken link|Störung|Coupures|Cortes
Underwater|Unterwasser|Sous l’eau|Bajo el agua
Giant|Riese|Géant|Gigante
Tiny|Winzling|Mini|Mini
Choir|Chor|Chœur|Coro
Phantom|Phantom|Fantôme|Fantasma
Velvet|Samt|Velours|Terciopelo
Arcade|Arcade|Arcade|Arcade
Clone|Klon|Clone|Clon
Helix|Helix|Hélice|Hélice
Cathedral|Kathedrale|Cathédrale|Catedral
Submarine|U-Boot|Sous-marin|Submarino
Tremolo|Tremolo|Trémolo|Trémolo
Tunnel|Tunnel|Tunnel|Túnel
Pixel|Pixel|Pixel|Píxel
Echo|Echo|Écho|Eco
Ember|Glut|Braise|Brasa
Glass|Glas|Verre|Cristal";
            yield return @"Hollow|Hohl|Creux|Hueco
My timbre|Mein Klang|Mon timbre|Mi timbre
One shot|Einmal|Unique|Una vez
Play / stop|Start / Stopp|Lire / arrêter|Iniciar / parar
Pause / resume|Pause / weiter|Pause / suite|Pausa / seguir
Overlap|Überlagern|Superposer|Superponer
Hold|Halten|Maintenir|Mantener
Hold loop|Halteloop|Boucle tenue|Bucle al pulsar
Loop|Schleife|Boucle|Bucle
Windows speech unavailable|Windows-Stimme nicht verfügbar|Synthèse Windows indisponible|Voz de Windows no disponible
Pads only · no mic|Nur Pads · kein Mikrofon|Pads seuls · sans micro|Solo pads · sin micrófono
Connect your audio first.|Verbinde zuerst die Audiogeräte.|Connectez d’abord l’audio.|Conecta el audio primero.
Unmute before enabling live pads.|Hebe zuerst die Stummschaltung auf.|Réactivez le son avant les pads.|Quita el silencio antes de activar los pads.
Shortcut already in use|Kürzel bereits vergeben|Raccourci déjà utilisé|Atajo en uso
Duplicate or unknown shortcut|Doppeltes oder unbekanntes Kürzel|Raccourci inconnu ou en double|Atajo repetido o desconocido
All sounds|Alle Sounds|Tous les sons|Todos los sonidos
Starred|Markiert|Favoris|Destacados
Recent|Zuletzt|Récents|Recientes
Library unchanged|Bibliothek unverändert|Bibliothèque inchangée|Biblioteca sin cambios
Choose a destination board.|Wähle ein Zielboard.|Choisissez un tableau de destination.|Elige un tablero de destino.
Two pads would share a shortcut.|Zwei Pads hätten das gleiche Kürzel.|Deux pads partageraient le même raccourci.|Dos pads usarían el mismo atajo.
No pending library edit.|Keine Änderung zum Rückgängigmachen.|Aucune modification à annuler.|No hay cambios que deshacer.
That board name is in use.|Der Boardname ist vergeben.|Nom de tableau déjà utilisé.|Nombre de tablero en uso.
Choose a unique board name.|Wähle einen eindeutigen Boardnamen.|Choisissez un nom de tableau unique.|Elige otro nombre de tablero.
Keep at least one board.|Mindestens ein Board behalten.|Gardez au moins un tableau.|Conserva al menos un tablero.
Invalid pad format.|Ungültiges Pad-Format.|Format de pad invalide.|Formato de pad no válido.
Pad description exceeds text limits.|Pad-Beschreibung zu lang.|Description du pad trop longue.|Descripción del pad demasiado larga.
Check the selected trim range and speed.|Prüfe Schnittbereich und Tempo.|Vérifiez la sélection et la vitesse.|Comprueba el recorte y la velocidad.
Choose a board.|Wähle ein Board.|Choisissez un tableau.|Elige un tablero.
Another pad already uses this key.|Ein anderes Pad nutzt diese Taste.|Touche déjà attribuée à un pad.|Otro pad ya usa esta tecla.
Importing audio|Audio wird importiert|Import audio|Importando audio
Importing|Import läuft|Importation|Importando
Synthesizing|Synthese läuft|Synthèse|Sintetizando
Use 1 to 3,000 characters for speech.|Nutze 1 bis 3.000 Zeichen.|Saisissez 1 à 3 000 caractères.|Usa de 1 a 3.000 caracteres.
Rendering speech|Sprache wird erzeugt|Génération de la voix|Generando voz
Checking replacement|Ersatzdatei wird geprüft|Vérification du fichier|Verificando sustitución
Exporting WAV|WAV-Export|Export WAV|Exportando WAV
This board is empty.|Dieses Board ist leer.|Tableau vide.|Este tablero está vacío.
Packing board|Board wird gepackt|Création du pack|Empaquetando tablero
Board exported with embedded media.|Board mit Medien exportiert.|Tableau exporté avec ses médias.|Tablero exportado con archivos.
Checking board|Board wird geprüft|Vérification du tableau|Verificando tablero
Imported|Importiert|Importé|Importado
Invalid board manifest.|Ungültige Boardbeschreibung.|Manifeste du tableau invalide.|Manifiesto de tablero no válido.
Invalid entry size.|Ungültige Eintragsgröße.|Taille d’entrée invalide.|Tamaño no válido.
Damaged board media.|Beschädigte Boardmedien.|Médias du tableau endommagés.|Archivos del tablero dañados.
Asset failed verification.|Mediendatei konnte nicht geprüft werden.|Échec de la vérification du média.|Error al verificar el archivo.
Invalid control data|Ungültige Steuerdaten|Commande invalide|Datos de control no válidos
Audio controls are unavailable.|Audiosteuerung nicht verfügbar.|Commandes audio indisponibles.|Controles de audio no disponibles.
The audio engine stopped.|Das Audiomodul wurde beendet.|Le moteur audio s’est arrêté.|Se detuvo el motor de audio.
The audio engine rejected the request.|Audiomodul hat die Anfrage abgelehnt.|Le moteur audio a rejeté la demande.|El motor de audio rechazó la petición.
Audio connection interrupted.|Audioverbindung unterbrochen.|Connexion audio interrompue.|Conexión de audio interrumpida.
Airlock|Luftschleuse|Sas|Esclusa
Crowd cheer|Jubel|Clameur|Ovación
Glass ping|Glaston|Tintement|Tintineo
Static|Rauschen|Parasites|Estática
Vinyl stop|Plattenstopp|Arrêt vinyle|Freno de vinilo
Thunder|Donner|Tonnerre|Trueno
Camera|Kamera|Appareil photo|Cámara
Room tone|Raumklang|Ambiance|Ambiente
Radio click|Funkklick|Clic radio|Clic de radio
Soft pop|Plopp|Petit pop|Burbuja
Message|Nachricht|Message|Mensaje
Error buzz|Fehlerton|Erreur|Error
Rain|Regen|Pluie|Lluvia
Wind|Wind|Vent|Viento";
            yield return @"Laser|Laser|Laser|Láser
Heartbeat|Herzschlag|Battement|Latido
Drum hit|Trommelschlag|Tambour|Tambor
Sparkles|Funkeln|Étincelles|Destellos
Applause|Applaus|Applaudissements|Aplausos
Ocean|Meer|Océan|Océano
Whoosh|Zischen|Souffle|Ráfaga
Scanner|Scanner|Scanner|Escáner
Power down|Herunterfahren|Extinction|Apagado
Rumble|Grollen|Grondement|Retumbo
Untitled|Ohne Titel|Sans titre|Sin título
Audio decoder timed out.|Zeitlimit beim Dekodieren erreicht.|Décodage audio trop long.|Se agotó el tiempo de decodificación.
Cannot read this file. Check access or close other editors.|Datei kann nicht gelesen werden. Prüfe den Zugriff oder schließe andere Editoren.|Lecture impossible. Vérifiez les droits ou fermez les autres éditeurs.|No se puede leer el archivo. Comprueba los permisos o cierra otros editores.
Incomplete or damaged audio. Check the original file.|Audiodatei unvollständig oder beschädigt. Prüfe das Original.|Son incomplet ou endommagé. Vérifiez le fichier d’origine.|Audio incompleto o dañado. Comprueba el archivo original.
Could not save decoded audio. Check free space and folder access.|Audio konnte nicht gespeichert werden. Prüfe Speicherplatz und Ordnerzugriff.|Impossible d’enregistrer le son. Vérifiez l’espace libre et les droits du dossier.|No se pudo guardar el audio. Comprueba el espacio libre y los permisos de la carpeta.
Unsupported or missing media.|Datei fehlt oder wird nicht unterstützt.|Média manquant ou incompatible.|Archivo ausente o incompatible.
Trim this source to four hours or less.|Kürze die Quelle auf maximal vier Stunden.|Limitez la source à quatre heures.|Recorta la fuente a cuatro horas o menos.
Use an audio source up to four hours.|Nutze maximal vier Stunden Audio.|Utilisez une source de quatre heures maximum.|Usa un máximo de cuatro horas de audio.
Invalid audio samples.|Ungültige Audiosamples.|Échantillons audio invalides.|Muestras de audio no válidas.
Invalid audio length.|Ungültige Audiodauer.|Durée audio invalide.|Duración de audio no válida.
Damaged or invalid samples.|Beschädigte oder ungültige Samples.|Échantillons endommagés ou invalides.|Muestras dañadas o no válidas.
End must be after start.|Das Ende muss nach dem Start liegen.|La fin doit suivre le début.|El fin debe ir después del inicio.
Rendered clip exceeds the audio cache.|Der Clip ist zu groß für den Audiocache.|Extrait trop volumineux pour le cache audio.|El clip no cabe en la caché de audio.
Connect an audio route first.|Verbinde zuerst einen Audioweg.|Connectez d’abord une sortie audio.|Conecta primero una ruta de audio.
Relink this missing sound in Edit.|Ordne die fehlende Datei im Editor neu zu.|Réassociez le fichier manquant dans l’éditeur.|Vuelve a enlazar el archivo en el editor.
Clip loaded too late. Press again to play.|Clip zu spät geladen. Erneut drücken.|Chargement tardif. Appuyez à nouveau.|El clip tardó en cargar. Pulsa de nuevo.
No playable sounds on this board.|Keine abspielbaren Sounds auf diesem Board.|Aucun son disponible dans ce tableau.|No hay sonidos disponibles en este tablero.
Simulation|Simulation|Simulation|Simulación
Operation failed|Vorgang fehlgeschlagen|Échec de l’opération|Error en la operación
Show Relay|Relay anzeigen|Afficher Relay|Mostrar Relay
Stop sounds|Alles stoppen|Tout arrêter|Parar sonidos
Clean voice|Klare Stimme|Voix naturelle|Voz natural
Mute output|Ausgabe stumm|Couper la sortie|Silenciar salida
Exit|Beenden|Quitter|Salir
Disarmed|Inaktiv|Désactivé|Desactivado
Muted|Stumm|Muet|Silenciado
Sending|Sendet|En direct|En directo
Connected|Verbunden|Connecté|Conectado
Disconnected|Getrennt|Déconnecté|Desconectado
Exit Relay|Relay beenden|Quitter Relay|Salir de Relay
Remote control|Fernsteuerung|Télécommande|Control remoto
Bridge running|Brücke aktiv|Passerelle active|Puente activo
Bridge off|Brücke aus|Passerelle arrêtée|Puente inactivo
Stop bridge|Brücke stoppen|Arrêter la passerelle|Detener puente
Start bridge|Brücke starten|Démarrer la passerelle|Iniciar puente
Pair this session|Sitzung koppeln|Associer cette session|Vincular sesión
Session token|Sitzungstoken|Jeton de session|Token de sesión
Show / hide|Anzeigen / verbergen|Afficher / masquer|Mostrar / ocultar
Copy token|Token kopieren|Copier le jeton|Copiar token
Open controller|Steuerung öffnen|Ouvrir les commandes|Abrir controlador
Android over USB|Android per USB|Android via USB|Android por USB
USB forwarding command|USB-Weiterleitung|Redirection USB|Reenvío USB
Graphite|Graphit|Graphite|Grafito
Blueprint|Blaupause|Plan bleu|Plano azul
Plum|Pflaume|Prune|Ciruela
Frost|Frost|Givre|Escarcha
System|System|Système|Sistema
Cobalt|Kobalt|Cobalt|Cobalto
Jade|Jade|Jade|Jade
Iris|Iris|Iris|Iris
Rose|Rosa|Rose|Rosa
Appearance & language|Design & Sprache|Affichage et langue|Diseño e idioma
System language|Systemsprache|Langue du système|Idioma del sistema
Language|Sprache|Langue|Idioma
Theme|Design|Thème|Tema
Accent|Akzent|Accent|Acento
Soundboard|Soundboard|Tableau de sons|Panel de sonidos
Waveforms|Wellenformen|Formes d’onde|Ondas";
            yield return @"Plain|Schlicht|Sobre|Simple
Small|Klein|Petit|Pequeño
Medium|Mittel|Moyen|Mediano
Large|Groß|Grand|Grande
Pad style|Pad-Stil|Style des pads|Estilo de pads
Pad size|Pad-Größe|Taille des pads|Tamaño de pads
Show sidebar|Seitenleiste anzeigen|Afficher le volet|Mostrar barra lateral
Voice shortcuts|Stimmkürzel|Raccourcis vocaux|Atajos de voz
Sound durations|Sounddauer|Durée des sons|Duración de sonidos
Level meters|Pegelanzeigen|Indicateurs de niveau|Medidores de nivel
GPU drawing after restart|GPU nach Neustart|Rendu GPU au redémarrage|Usar GPU al reiniciar
Reduce motion|Bewegung reduzieren|Réduire les animations|Reducir movimiento
Reopen last board|Letztes Board öffnen|Rouvrir le dernier tableau|Reabrir último tablero
Reset appearance|Design zurücksetzen|Réinitialiser l’affichage|Restablecer diseño
Choose board|Board wählen|Choisir un tableau|Elegir tablero
Boards, library and tools|Boards, Bibliothek und Werkzeuge|Tableaux, bibliothèque et outils|Tableros, biblioteca y herramientas
Find sounds  ·  Ctrl+K|Suchen  ·  Ctrl+K|Rechercher  ·  Ctrl+K|Buscar  ·  Ctrl+K
Find sounds|Suchen|Rechercher|Buscar sonidos
Search all sounds|Alle Sounds suchen|Chercher dans tous les sons|Buscar en todos los sonidos
Clear search|Suche löschen|Effacer la recherche|Borrar búsqueda
Starred sounds|Markierte Sounds|Sons favoris|Sonidos destacados
Undo last library change  ·  Ctrl+Z|Änderung rückgängig  ·  Ctrl+Z|Annuler la modification  ·  Ctrl+Z|Deshacer cambio  ·  Ctrl+Z
Random pad from current board|Zufälliges Pad vom aktuellen Board|Pad aléatoire du tableau actuel|Pad aleatorio del tablero actual
Text to speech|Sprachausgabe|Synthèse vocale|Texto a voz
Capture, replay or record a mic clip|Mikrofon aufnehmen oder Rückschau speichern|Enregistrer le micro ou rappeler un extrait|Grabar micrófono o guardar repetición
Global hotkeys and app profiles|Globale Kürzel und App-Profile|Raccourcis globaux et profils par appli|Atajos globales y perfiles de aplicaciones
Select multiple pads  ·  Ctrl+click|Mehrere Pads auswählen  ·  Ctrl+Klick|Sélectionner plusieurs pads  ·  Ctrl+clic|Seleccionar varios pads  ·  Ctrl+clic
Import|Import|Importer|Importar
Import files or drop a folder|Dateien importieren oder Ordner ablegen|Importer des fichiers ou déposer un dossier|Importar archivos o soltar una carpeta
+   New board|+   Neues Board|+   Nouveau tableau|+   Nuevo tablero
New board|Neues Board|Nouveau tableau|Nuevo tablero
Select multiple|Mehrfachauswahl|Sélection multiple|Selección múltiple
Undo last edit|Änderung rückgängig|Annuler la modification|Deshacer último cambio
Import folder…|Ordner importieren…|Importer un dossier…|Importar carpeta…
Import pack…|Paket importieren…|Importer un pack…|Importar paquete…
Export pack…|Paket exportieren…|Exporter un pack…|Exportar paquete…
Paste copied files|Dateien einfügen|Coller les fichiers copiés|Pegar archivos copiados
Scenes|Szenen|Scènes|Escenas
Capture and replay|Aufnahme und Rückschau|Capture et rappel|Captura y repetición
Create effect|Effekt erstellen|Créer un effet|Crear efecto
Hotkeys and profiles|Kürzel und Profile|Raccourcis et profils|Atajos y perfiles
Voice studio|Stimmstudio|Studio vocal|Estudio de voz
Audio setup|Audio einrichten|Réglages audio|Ajustes de audio
MIDI & gamepad|MIDI & Gamepad|MIDI et manette|MIDI y mando
Quick guide|Kurzanleitung|Guide rapide|Guía rápida
Activity log|Aktivitätsprotokoll|Journal d’activité|Registro de actividad
Rename board…|Board umbenennen…|Renommer le tableau…|Renombrar tablero…
Remove board…|Board entfernen…|Retirer le tableau…|Eliminar tablero…
Remove|Entfernen|Retirer|Quitar
Rename board|Board umbenennen|Renommer le tableau|Renombrar tablero
Board name|Boardname|Nom du tableau|Nombre del tablero
That board name is already in use.|Dieser Boardname ist vergeben.|Nom de tableau déjà utilisé.|Este nombre ya está en uso.
Board|Board|Tableau|Tablero
Add|Hinzufügen|Ajouter|Añadir
Drop files or import|Dateien ablegen oder importieren|Déposer ou importer des fichiers|Soltar o importar archivos
Capture & replay|Aufnahme & Rückschau|Capture et rappel|Captura y repetición
Missing source|Quelle fehlt|Source absente|Falta la fuente
Play|Abspielen|Lire|Reproducir
Missing|Fehlt|Absent|Falta
Private preview|Privat vorhören|Écoute privée|Escucha privada
Edit|Bearbeiten|Modifier|Editar
Edit pad|Pad bearbeiten|Modifier le pad|Editar pad
Stop this sound|Diesen Sound stoppen|Arrêter ce son|Parar este sonido
Remove star|Markierung entfernen|Retirer des favoris|Quitar de destacados
Star for compact view|Für kompakte Ansicht markieren|Ajouter aux favoris en mode compact|Destacar para vista compacta
Assign MIDI or gamepad|MIDI oder Gamepad zuweisen|Attribuer un contrôle MIDI ou manette|Asignar MIDI o mando";
            yield return @"Duplicate|Duplizieren|Dupliquer|Duplicar
Move earlier|Nach vorne|Avancer|Adelantar
Move later|Nach hinten|Reculer|Retrasar
Export clip…|Clip exportieren…|Exporter l’extrait…|Exportar clip…
Relink file…|Datei neu zuordnen…|Réassocier le fichier…|Volver a enlazar…
Remove pad…|Pad entfernen…|Retirer le pad…|Eliminar pad…
D-pad up|Steuerkreuz hoch|Croix haut|Cruceta arriba
D-pad down|Steuerkreuz runter|Croix bas|Cruceta abajo
D-pad left|Steuerkreuz links|Croix gauche|Cruceta izquierda
D-pad right|Steuerkreuz rechts|Croix droite|Cruceta derecha
Start|Start|Début|Inicio
Back|Zurück|Retour|Volver
Left stick|Linker Stick|Stick gauche|Palanca izquierda
Right stick|Rechter Stick|Stick droit|Palanca derecha
MIDI off|MIDI aus|MIDI inactif|MIDI inactivo
Gamepad off|Gamepad aus|Manette inactive|Mando inactivo
Gamepad|Gamepad|Manette|Mando
Gamepad waiting|Warte auf Gamepad|Manette en attente|Esperando mando
Input missing · reconnect|Eingang fehlt · neu verbinden|Entrée absente · reconnectez|Falta la entrada · reconecta
MIDI input unavailable|MIDI-Eingang nicht verfügbar|Entrée MIDI indisponible|Entrada MIDI no disponible
MIDI connected|MIDI verbunden|MIDI connecté|MIDI conectado
lights missing|LEDs fehlen|LED absentes|Faltan luces
lights busy|LEDs belegt|LED occupées|Luces ocupadas
lights on|LEDs an|LED allumées|Luces activas
MIDI changed · reconnect|MIDI geändert · neu verbinden|MIDI modifié · reconnectez|MIDI cambiado · reconecta
MIDI disconnected|MIDI getrennt|MIDI déconnecté|MIDI desconectado
Gamepad disconnected|Gamepad getrennt|Manette déconnectée|Mando desconectado
MIDI active · lights unavailable|MIDI aktiv · LEDs nicht verfügbar|MIDI actif · LED indisponibles|MIDI activo · luces no disponibles
Off|Aus|Non|No
MIDI input|MIDI-Eingang|Entrée MIDI|Entrada MIDI
MIDI lights|MIDI-LEDs|LED MIDI|Luces MIDI
XInput gamepad|XInput-Gamepad|Manette XInput|Mando XInput
Controller|Controller|Manette|Mando
Apply devices|Geräte anwenden|Appliquer|Aplicar dispositivos
Refresh list|Liste aktualisieren|Actualiser|Actualizar lista
Learn a control|Steuerung lernen|Apprendre une commande|Detectar control
Mute only|Nur stummschalten|Couper seulement|Solo silenciar
Random pad|Zufälliges Pad|Pad aléatoire|Pad aleatorio
CC · sound level|CC · Soundpegel|CC · niveau des sons|CC · nivel de sonidos
CC · monitor level|CC · Monitorpegel|CC · niveau d’écoute|CC · nivel de escucha
CC · voice amount|CC · Stimmanteil|CC · intensité vocale|CC · intensidad de voz
CC · voice pitch|CC · Tonhöhe|CC · hauteur vocale|CC · altura de voz
CC · tone|CC · Klang|CC · tonalité|CC · timbre
CC · room|CC · Raum|CC · espace|CC · sala
CC · ducking|CC · Absenken|CC · atténuation|CC · atenuación
Action|Aktion|Action|Acción
Assign|Zuweisen|Attribuer|Asignar
Learn|Lernen|Détecter|Detectar
Assignments|Zuweisungen|Affectations|Asignaciones
No assignments yet.|Noch keine Zuweisungen.|Aucune affectation.|Sin asignaciones.
Missing pad|Pad fehlt|Pad absent|Falta el pad
Assigned|Zugewiesen|Attribué|Asignado
Edit sound|Sound bearbeiten|Modifier le son|Editar sonido
Pad name|Pad-Name|Nom du pad|Nombre del pad
Relink file|Datei zuordnen|Réassocier|Enlazar archivo
Local source|Lokale Quelle|Source locale|Fuente local
Start in seconds|Start in Sekunden|Début en secondes|Inicio en segundos
End in seconds|Ende in Sekunden|Fin en secondes|Fin en segundos
Start · sec|Start · s|Début · s|Inicio · s
End · sec|Ende · s|Fin · s|Fin · s
Zoom|Zoom|Zoom|Zoom
Trim silence|Stille kürzen|Couper le silence|Quitar silencio
Snap|Einrasten|Caler|Ajustar
Snap unavailable.|Einrasten nicht verfügbar.|Calage indisponible.|Ajuste no disponible.
Snap trim points to nearby zero crossings|An nahen Nulldurchgängen einrasten|Caler sur les passages à zéro voisins|Ajustar a cruces por cero cercanos";
            yield return @"No audible region was detected.|Kein hörbarer Bereich gefunden.|Aucune zone audible détectée.|No se detectó una región audible.
Cannot analyze the file.|Datei konnte nicht analysiert werden.|Impossible d’analyser le fichier.|No se pudo analizar el archivo.
Full range|Ganzer Clip|Tout le son|Todo el clip
Pad hotkey|Pad-Kürzel|Raccourci du pad|Atajo del pad
Playback|Wiedergabe|Lecture|Reproducción
Hotkey|Kürzel|Raccourci|Atajo
Gain|Pegel|Gain|Ganancia
Pan|Panorama|Panoramique|Panorama
Center|Mitte|Centre|Centro
Fade in|Einblenden|Fondu entrant|Entrada
Fade out|Ausblenden|Fondu sortant|Salida
Normalize|Normalisieren|Normaliser|Normalizar
Reverse|Rückwärts|Inverser|Invertir
Speed|Tempo|Vitesse|Velocidad
Pitch|Tonhöhe|Hauteur|Altura
Pad color|Pad-Farbe|Couleur du pad|Color del pad
Library & performance|Bibliothek & Wiedergabe|Bibliothèque et lecture|Biblioteca y reproducción
Tags|Tags|Étiquettes|Etiquetas
Exclusive group|Exklusive Gruppe|Groupe exclusif|Grupo exclusivo
Transcript or searchable description|Transkript oder Suchbeschreibung|Transcription ou description à rechercher|Transcripción o descripción de búsqueda
Cooldown|Sperrzeit|Délai|Espera
Max copies|Max. Kopien|Copies max.|Máx. copias
Keep current voice|Stimme beibehalten|Garder la voix actuelle|Mantener voz actual
Scene voice|Szenenstimme|Voix de scène|Voz de escena
Manage|Verwalten|Gérer|Gestionar
Relink|Neu zuordnen|Réassocier|Volver a enlazar
Export WAV|WAV exportieren|Exporter en WAV|Exportar WAV
Remove pad|Pad entfernen|Retirer le pad|Eliminar pad
Preview|Vorhören|Écouter|Escuchar
Save|Speichern|Enregistrer|Guardar
Choose a name for the pad.|Gib dem Pad einen Namen.|Nommez le pad.|Asigna un nombre al pad.
Select a nonempty audio range.|Wähle einen Audiobereich.|Sélectionnez un extrait non vide.|Selecciona un tramo de audio.
Stop|Stopp|Arrêter|Parar
Press keys…|Tasten drücken…|Tapez les touches…|Pulsa las teclas…
Unassigned|Nicht belegt|Non attribué|Sin asignar
Waiting for shortcut|Warte auf Kürzel|Raccourci attendu|Esperando atajo
Shortcuts & profiles|Kürzel & Profile|Raccourcis et profils|Atajos y perfiles
Global hotkeys|Globale Kürzel|Raccourcis globaux|Atajos globales
App profiles|App-Profile|Profils par appli|Perfiles de aplicaciones
Executable file name|Name der EXE-Datei|Nom du fichier exécutable|Nombre del archivo ejecutable
Executable|Anwendung|Exécutable|Ejecutable
Profile board|Profilboard|Tableau associé|Tablero del perfil
Invalid pad counter. Restore a known-good library backup.|Ungültiger Pad-Zähler. Stelle eine intakte Sicherung der Bibliothek wieder her.|Compteur de pads incorrect. Restaurez une sauvegarde fiable de la bibliothèque.|Contador de pads no válido. Restaura una copia fiable de la biblioteca.
Invalid pad identifier. Restore a known-good library backup.|Ungültige Pad-ID. Stelle eine intakte Sicherung der Bibliothek wieder her.|Identifiant de pad incorrect. Restaurez une sauvegarde fiable de la bibliothèque.|Identificador de pad no válido. Restaura una copia fiable de la biblioteca.
This library has no more pad identifiers.|In dieser Bibliothek sind keine Pad-IDs mehr frei.|Tous les identifiants de pad de cette bibliothèque sont utilisés.|No quedan identificadores de pad en esta biblioteca.
Save shortcuts|Kürzel speichern|Enregistrer les raccourcis|Guardar atajos
Wait for Mute to be confirmed before pressing again. Unmuting leaves pads disarmed.|Warte vor dem nächsten Tastendruck auf die Bestätigung der Stummschaltung. Die Pads bleiben nach dem Entstummen deaktiviert.|Attendez la confirmation de la coupure du micro avant d’appuyer à nouveau. Les pads restent désactivés à la réouverture du micro.|Espera a que se confirme el silencio antes de volver a pulsar. Los pads siguen desactivados al reactivar el micrófono.
Left mic|Mikro links|Micro gauche|Micro izquierdo
Right mic|Mikro rechts|Micro droit|Micro derecho
Headphones|Kopfhörer|Casque|Auriculares
Relay  ·  Soundboard & voice changer|Relay  ·  Soundboard und Stimmwandler|Relay  ·  Sons et modification de voix|Relay  ·  Panel de sonidos y cambio de voz
Audio route and devices|Audioweg und Geräte|Routage et appareils|Ruta y dispositivos de audio
Connect|Verbinden|Connecter|Conectar
Mute B1|B1 stumm|Couper B1|Silenciar B1
Always on top|Immer im Vordergrund|Toujours au premier plan|Siempre encima
Toggle compact board  ·  Ctrl+M|Kompaktansicht  ·  Ctrl+M|Vue compacte  ·  Ctrl+M|Vista compacta  ·  Ctrl+M
Mixer and preferences|Mixer und Einstellungen|Mixage et préférences|Mezclador y preferencias
Voice presets and tuning|Stimmprofile und Klang|Voix et réglages|Voces y ajustes
All voices and custom presets|Alle Stimmen und eigene Profile|Toutes les voix et profils personnels|Todas las voces y perfiles propios
Listen|Mithören|Retour|Oírme
Monitor the microphone locally|Mikrofon lokal mithören|Écouter le micro localement|Escuchar el micrófono localmente
Monitor|Monitor|Écoute|Monitor
Hear live pads on your monitor|Live-Pads lokal hören|Écouter les pads en direct|Oír los pads en directo
Activity and recent messages|Aktivität und letzte Meldungen|Activité et messages récents|Actividad y mensajes recientes
Listen to the mic|Mikrofon mithören|Écouter le micro|Escuchar el micrófono
Send|Senden|Diffuser|Emitir
Test active|Test aktiv|Test actif|Prueba activa
Connect and enable live sound separately|Verbinden und Live-Ton getrennt aktivieren|Connecter puis activer le direct séparément|Conectar y activar el directo por separado
Unmute|Ton an|Réactiver|Activar";
            yield return @"Mute|Stumm|Couper|Silenciar
Windows audio|Windows-Audio|Audio Windows|Audio Windows
Monitor on|Monitor an|Écoute oui|Monitor sí
Monitor off|Monitor aus|Écoute non|Monitor no
Finish|Beenden|Terminer|Finalizar
Library tasks in progress|Bibliothek wird verarbeitet|Bibliothèque en cours de traitement|Procesando la biblioteca
Import or edit offline|Offline importieren oder bearbeiten|Import ou édition hors ligne|Importar o editar sin conexión
App mute|App stumm|Appli muette|Aplicación en silencio
Audio disconnected|Audio getrennt|Audio déconnecté|Audio desconectado
Output|Ausgang|Sortie|Salida
Clean mic   ·   Pads disarmed|Originalmikrofon   ·   Pads inaktiv|Micro naturel   ·   Pads désactivés|Micro natural   ·   Pads inactivos
Rehearsal|Probe|Répétition|Ensayo
Scene|Szene|Scène|Escena
●  Recording app|●  App-Aufnahme|●  Capture de l’appli|●  Grabando aplicación
●  Recording mic|●  Mikroaufnahme|●  Capture du micro|●  Grabando micrófono
Speech muted|Sprache stumm|Micro coupé|Voz silenciada
Retry voice|Stimme neu starten|Relancer la voix|Reintentar voz
Voice paused|Stimme pausiert|Voix en pause|Voz en pausa
Radio fallback|Funkersatz|Secours radio|Voz de radio
reselect to retry|erneut auswählen|resélectionnez pour réessayer|vuelve a seleccionar
Original stereo · no voice processing|Original-Stereo · ohne Stimmeffekte|Stéréo d’origine · voix naturelle|Estéreo original · sin efectos de voz
Both channels · mono sum|Beide Kanäle · Monosumme|Deux voies · somme mono|Ambos canales · suma mono
Cancel|Abbrechen|Annuler|Cancelar
Add sounds|Sounds hinzufügen|Ajouter des sons|Añadir sonidos
Choose a folder of sounds|Soundordner auswählen|Choisir un dossier audio|Elegir carpeta de sonidos
Cannot read the clipboard.|Zwischenablage nicht lesbar.|Presse-papiers illisible.|No se puede leer el portapapeles.
Relay sounds|Relay-Sounds|Sons Relay|Sonidos de Relay
Close panel  ·  Escape|Panel schließen  ·  Esc|Fermer le volet  ·  Échap|Cerrar panel  ·  Esc
No available choices.|Keine Auswahl verfügbar.|Aucun choix disponible.|No hay opciones.
On|An|Oui|Sí
Activity|Aktivität|Activité|Actividad
Copy report|Bericht kopieren|Copier le rapport|Copiar informe
Copied the local activity report.|Lokalen Aktivitätsbericht kopiert.|Rapport d’activité local copié.|Informe de actividad local copiado.
No recent messages.|Keine aktuellen Meldungen.|Aucun message récent.|Sin mensajes recientes.
Preferences|Einstellungen|Préférences|Preferencias
Capture|Aufnahme|Capture|Captura
Hotkeys|Kürzel|Raccourcis|Atajos
More boards|Weitere Boards|Autres tableaux|Más tableros
New sequence|Neue Sequenz|Nouvelle séquence|Nueva secuencia
New scene|Neue Szene|Nouvelle scène|Nueva escena
Controllers|Controller|Contrôleurs|Mandos
Sequence|Sequenz|Séquence|Secuencia
Try a starting point|Vorlagen ausprobieren|Essayer un modèle|Probar una plantilla
Radio dispatch|Funkdurchsage|Message radio|Aviso de radio
Restore|Zurücksetzen|Rétablir|Restaurar
Chain the first four pads|Erste vier Pads verketten|Enchaîner les quatre premiers pads|Encadenar los cuatro primeros pads
No shortcut|Kein Kürzel|Sans raccourci|Sin atajo
Live|Live|Direct|Directo
Rehearsing|Probe läuft|Répétition|Ensayando
Scene editor|Szeneneditor|Éditeur de scène|Editor de escena
Scene name|Szenenname|Nom de la scène|Nombre de escena
Length in milliseconds|Länge in Millisekunden|Durée en millisecondes|Duración en milisegundos
Length · ms|Länge · ms|Durée · ms|Duración · ms
Shortcut|Kürzel|Raccourci|Atajo
Scene shortcut|Szenenkürzel|Raccourci de scène|Atajo de escena
Key behavior|Tastenverhalten|Action de touche|Acción de tecla
Hold to run|Gedrückt halten|Maintenir|Mantener
Release sound|Ton beim Loslassen|Son au relâchement|Sonido al soltar
No release sound|Kein Ton beim Loslassen|Aucun son au relâchement|Sin sonido al soltar
Preview release sound|Ton beim Loslassen vorhören|Écouter le son au relâchement|Escuchar el sonido al soltar
Clear release sound|Ton beim Loslassen entfernen|Retirer le son au relâchement|Quitar el sonido al soltar
Let go of a shortcut or controller button to play this sound once. Stop and timeouts stay silent.|Beim Loslassen der Taste oder Controller-Taste wird der Ton einmal abgespielt. Bei Stopp oder Zeitablauf bleibt er aus.|Relâchez le raccourci ou le bouton du contrôleur pour jouer ce son une fois. Aucun son à l’arrêt ou à la fin du délai.|Suelta el atajo o el botón del mando para reproducir el sonido una vez. No suena al detener la escena ni al agotarse el tiempo.
A release sound needs Hold to run.|Aktiviere Gedrückt halten für einen Ton beim Loslassen.|Activez Maintenir pour utiliser un son au relâchement.|Activa Mantener para usar un sonido al soltar.
Keep one of the 64 cues free for the release sound.|Halte für den Ton beim Loslassen einen der 64 Einsätze frei.|Réservez un des 64 repères pour le son au relâchement.|Reserva una de las 64 señales para el sonido al soltar.
Choose another release sound or clear it.|Wähle einen anderen Ton beim Loslassen oder entferne ihn.|Choisissez un autre son au relâchement ou retirez-le.|Elige otro sonido al soltar o quítalo.
Cue start in milliseconds|Startzeit in Millisekunden|Début en millisecondes|Inicio en milisegundos
Play sound|Sound abspielen|Lire un son|Reproducir
Stop sound|Sound stoppen|Arrêter un son|Parar sonido
Hold voice|Stimme halten|Maintenir la voix|Mantener voz
Restore voice|Stimme zurück|Rétablir la voix|Restaurar voz
Find a pad by name or tag|Pad nach Name oder Tag suchen|Chercher par nom ou étiquette|Buscar por nombre o etiqueta
Choose sound|Sound wählen|Choisir un son|Elegir sonido
Choose a sound|Sound wählen|Choisir un son|Elegir un sonido
No matching pads. Search by name or tag.|Keine passenden Pads. Suche nach Name oder Tag.|Aucun pad. Cherchez par nom ou étiquette.|No hay pads. Busca por nombre o etiqueta.
Find sound · blank uses board|Sound suchen · leer für aktuelles Board|Chercher · vide pour le tableau actuel|Buscar · vacío para el tablero actual";
            yield return @"Add cue|Einsatz dazu|Ajouter|Añadir
Cancel edit|Abbrechen|Annuler|Cancelar
At · ms|Bei · ms|Début · ms|Inicio · ms
Cue action|Aktion|Action|Acción
Update cue|Aktualisieren|Actualiser|Actualizar
Cue list|Einsätze|Repères|Eventos
Length must be 100 to 180,000 ms.|Dauer muss 100 bis 180.000 ms betragen.|Durée de 100 à 180 000 ms requise.|La duración debe ser de 100 a 180.000 ms.
Choose a start inside this scene.|Wähle einen Start innerhalb der Szene.|Choisissez un début dans la scène.|Elige un inicio dentro de la escena.
Each scene holds up to 64 cues.|Jede Szene erlaubt 64 Einsätze.|Chaque scène accepte 64 repères.|Cada escena admite 64 eventos.
Choose a sound first.|Wähle zuerst einen Sound.|Choisissez d’abord un son.|Elige primero un sonido.
Delete scene|Szene löschen|Supprimer la scène|Eliminar escena
Back to scenes|Zurück zu Szenen|Retour aux scènes|Volver a escenas
Update or cancel the cue edit first.|Übernimm oder verwirf zuerst die Änderung.|Confirmez ou annulez la modification.|Confirma o cancela la edición.
Enter a length in milliseconds.|Gib die Länge in Millisekunden an.|Saisissez une durée en millisecondes.|Indica la duración en milisegundos.
Rehearse|Proben|Répéter|Ensayar
Save scene|Szene speichern|Enregistrer|Guardar escena
Choose a scene name up to 64 characters.|Wähle einen Szenennamen bis 64 Zeichen.|Choisissez un nom de 64 caractères au maximum.|Escribe un nombre de hasta 64 caracteres.
Add between 1 and 64 cues.|Füge 1 bis 64 Einsätze hinzu.|Ajoutez de 1 à 64 repères.|Añade de 1 a 64 eventos.
Each cue must start before the scene ends.|Jeder Einsatz muss vor Szenenende starten.|Chaque repère doit précéder la fin de la scène.|Cada evento debe comenzar antes del final.
Choose a voice for each voice cue.|Wähle für jeden Stimmeinsatz eine Stimme.|Choisissez une voix par repère vocal.|Elige una voz por evento vocal.
Unknown cue type.|Unbekannter Einsatztyp.|Type de repère inconnu.|Tipo de evento desconocido.
A scene already has that name.|Szenenname bereits vergeben.|Une scène porte déjà ce nom.|Ya existe una escena con ese nombre.
That shortcut belongs to another scene.|Dieses Kürzel gehört einer anderen Szene.|Ce raccourci appartient à une autre scène.|Otra escena usa ese atajo.
Stop the live scene before you rehearse.|Stoppe vor der Probe die Live-Szene.|Arrêtez la scène en cours avant de répéter.|Para la escena en directo antes de ensayar.
Scene stopped because a cue was late.|Szene wegen Verspätung gestoppt.|Scène arrêtée suite à un retard.|Escena detenida por retraso.
Scene stopped because a sound is missing.|Szene gestoppt, weil ein Sound fehlt.|Scène arrêtée car un son manque.|Escena detenida porque falta un sonido.
Select pads|Pads auswählen|Sélectionner|Seleccionar pads
Edit batch|Bearbeiten|Modifier|Editar lote
All|Alle|Tout|Todo
Clear|Leeren|Effacer|Limpiar
Done|Fertig|Terminé|Hecho
Select pads · live clicks off|Auswahl · Live-Klicks aus|Sélection · lecture inactive|Selección · directo inactivo
Build a scene in board order|Szene in Board-Reihenfolge erstellen|Créer une scène dans l’ordre du tableau|Crear escena en el orden del tablero
Add tags|Tags hinzufügen|Ajouter des étiquettes|Añadir etiquetas
Add name prefix|Namenspräfix hinzufügen|Ajouter un préfixe|Añadir prefijo al nombre
Prefix|Präfix|Préfixe|Prefijo
Adjust gain|Pegel ändern|Ajuster le gain|Ajustar ganancia
Keep individual values|Einzelwerte behalten|Garder chaque valeur|Conservar valores
Move to board|Auf Board verschieben|Déplacer vers un tableau|Mover a tablero
Target board|Zielboard|Tableau cible|Tablero de destino
Playback mode|Wiedergabemodus|Mode de lecture|Modo de reproducción
Clear bindings|Kürzel löschen|Effacer les raccourcis|Borrar atajos
Shortcut assignment|Kürzel zuweisen|Attribuer les raccourcis|Asignación de atajos
Key sequence|Tastenfolge|Séquence de touches|Secuencia de teclas
Remove from library|Aus Bibliothek entfernen|Retirer de la bibliothèque|Quitar de la biblioteca
Selection changed. Reopen the batch.|Auswahl geändert. Öffne den Editor erneut.|Sélection modifiée. Rouvrez l’éditeur.|Selección modificada. Abre otra vez el editor.
Shortcut conflict|Kürzelkonflikt|Conflit de raccourcis|Conflicto de atajos
First connection|Erste Verbindung|Première connexion|Primera conexión
Keyboard|Tastatur|Clavier|Teclado
Search all boards|Alle Boards durchsuchen|Chercher dans tous les tableaux|Buscar en todos los tableros
Down|Ab|Bas|Abajo
Focus the first search result|Ersten Treffer fokussieren|Cibler le premier résultat|Ir al primer resultado
Arrow keys|Pfeiltasten|Flèches|Flechas
Move between pads|Zwischen Pads wechseln|Naviguer entre les pads|Navegar por los pads
Home / End|Pos1 / Ende|Début / Fin|Inicio / Fin
PgUp / PgDn|Bild ↑ / Bild ↓|Page ↑ / ↓|RePág / AvPág
First or last pad|Erstes oder letztes Pad|Premier ou dernier pad|Primer o último pad
Move one page of pads|Eine Seite weiter oder zurück|Changer de page de pads|Avanzar o retroceder una página
Space|Leertaste|Espace|Espacio
Preview the focused pad|Aktives Pad vorhören|Écouter le pad ciblé|Escuchar el pad enfocado
Enter|Enter|Entrée|Intro
Perform or select the focused pad|Aktives Pad abspielen oder auswählen|Lire ou sélectionner le pad ciblé|Reproducir o seleccionar el pad
Edit the focused pad|Aktives Pad bearbeiten|Modifier le pad ciblé|Editar el pad enfocado
Import files / paste copied files|Dateien importieren oder einfügen|Importer ou coller des fichiers|Importar o pegar archivos
Ctrl+click|Ctrl+Klick|Ctrl+clic|Ctrl+clic
Select multiple pads|Mehrere Pads auswählen|Sélectionner plusieurs pads|Seleccionar varios pads
Shift+click|Shift+Klick|Maj+clic|Mayús+clic
Select a range|Bereich auswählen|Sélectionner une plage|Seleccionar un rango
Select search results|Treffer auswählen|Sélectionner les résultats|Seleccionar resultados";
            yield return @"Undo a library change|Änderung rückgängig|Annuler une modification|Deshacer un cambio
Toggle the compact board|Kompaktansicht wechseln|Basculer en vue compacte|Cambiar vista compacta
Close a panel, selection or preview|Panel, Auswahl oder Vorschau schließen|Fermer volet, sélection ou écoute|Cerrar panel, selección o escucha
Open this guide|Diese Anleitung öffnen|Ouvrir ce guide|Abrir esta guía
Search and edit|Suchen und bearbeiten|Recherche et édition|Buscar y editar
Quick recovery|Schnellhilfe|Dépannage rapide|Recuperación rápida
Device missing · choose another|Gerät fehlt · anderes wählen|Appareil absent · changez d’appareil|Falta dispositivo · elige otro
Microphone|Mikrofon|Microphone|Micrófono
Default microphone|Standardmikrofon|Microphone par défaut|Micrófono predeterminado
Monitor · A1|Monitor · A1|Écoute · A1|Monitor · A1
Default playback device|Standardausgabe|Sortie par défaut|Reproducción predeterminada
Broadcast output · B1|Sendeausgang · B1|Sortie de diffusion · B1|Salida de emisión · B1
No output · preview only|Keine Ausgabe · nur Vorhören|Sans sortie · écoute seule|Sin salida · solo escucha
Refresh devices|Geräte aktualisieren|Actualiser les appareils|Actualizar dispositivos
Audio system|Audiosystem|Système audio|Sistema de audio
Microphone channel|Mikrofonkanal|Canal du micro|Canal de micrófono
Voice input|Stimmeingang|Entrée vocale|Entrada de voz
Center mic in Clean|Mikro im Klar-Modus zentrieren|Centrer le micro en mode Naturel|Centrar micro en modo Natural
Left channel|Linker Kanal|Canal gauche|Canal izquierdo
Right channel|Rechter Kanal|Canal droit|Canal derecho
Check microphone|Mikrofon prüfen|Tester le micro|Probar micrófono
Connect to your audio system first.|Verbinde zuerst das Audiosystem.|Connectez d’abord le système audio.|Conecta el sistema de audio primero.
Stay quiet for 2 seconds…|2 Sekunden still sein…|Silence pendant 2 secondes…|Silencio durante 2 segundos…
What the mute covers|Wirkung der Stummschaltung|Effet du mode muet|Qué se silencia
Disconnect|Trennen|Déconnecter|Desconectar
Apply route|Route anwenden|Appliquer|Aplicar ruta
Audio engine|Audiomodul|Moteur audio|Motor de audio
Disconnected. Reconnect and start again.|Verbindung getrennt. Verbinde dich erneut und starte neu.|Déconnexion. Reconnectez-vous et recommencez.|Desconexión. Vuelve a conectar e inténtalo de nuevo.
Stay quiet|Still sein|Silence|Guarda silencio
Speak normally|Normal sprechen|Parlez normalement|Habla normalmente
Suggested channel|Empfohlener Kanal|Canal conseillé|Canal sugerido
Mixer & preferences|Mixer & Einstellungen|Mixage et préférences|Mezclador y preferencias
Sound levels|Lautstärke|Niveaux sonores|Niveles de sonido
Live pads|Live-Pads|Pads en direct|Pads en directo
Local headphones|Lokaler Kopfhörer|Casque local|Auriculares locales
Duck sounds under speech|Sounds beim Sprechen absenken|Atténuer les sons quand vous parlez|Atenuar sonidos al hablar
Window|Fenster|Fenêtre|Ventana
Minimize to tray|In den Infobereich minimieren|Réduire dans la zone de notification|Minimizar a la bandeja
Compact board|Kompaktansicht|Vue compacte|Vista compacta
Library|Bibliothek|Bibliothèque|Biblioteca
Import pack|Paket importieren|Importer un pack|Importar paquete
Export pack|Paket exportieren|Exporter un pack|Exportar paquete
Amount|Stärke|Intensité|Intensidad
Tone|Klang|Tonalité|Timbre
Room|Raum|Espace|Sala
Reset controls|Zurücksetzen|Réinitialiser|Restablecer
Save preset|Profil speichern|Enregistrer|Guardar perfil
Save voice|Stimme speichern|Enregistrer la voix|Guardar voz
Preset name|Profilname|Nom du profil|Nombre del perfil
My presets|Meine Profile|Mes profils|Mis perfiles
Delete|Löschen|Supprimer|Eliminar
Live effects|Live-Effekte|Effets en direct|Efectos en directo
Neural color|Neuronale Klangfarbe|Timbre neuronal|Timbre neuronal
Train or import My timbre|Mein Klang trainieren oder importieren|Créer ou importer mon timbre|Entrenar o importar mi timbre
Voice lock|Stimmsperre|Verrouillage vocal|Bloqueo de voz
Live voice|Live-Stimme|Voix en direct|Voz en directo
Active|Aktiv|Actif|Activo
Worker paused, reselect to retry|Verarbeitung pausiert. Stimme erneut wählen|Traitement en pause, resélectionnez la voix|Proceso en pausa, vuelve a elegir la voz
Offline|Offline|Hors ligne|Sin conexión
Ready|Bereit|Prêt|Listo
Start recording|Aufnahme starten|Enregistrer|Grabar
Discard|Verwerfen|Abandonner|Descartar
Instant replay|Sofortrückschau|Rappel instantané|Repetición instantánea
Save recent audio|Letzte Sekunden speichern|Sauver les dernières secondes|Guardar audio reciente
Make a sound|Sound erstellen|Créer un son|Crear sonido";
            yield return @"Finish & save|Speichern|Terminer|Guardar
Record mic|Mikro aufnehmen|Enregistrer le micro|Grabar micro
Text to synthesize|Text zum Vorlesen|Texte à synthétiser|Texto para sintetizar
Text|Text|Texte|Texto
Windows voice|Windows-Stimme|Voix Windows|Voz de Windows
Speech voice|Lesestimme|Voix de synthèse|Voz de síntesis
System default|Systemstandard|Par défaut|Predeterminada
Speaking rate|Sprechtempo|Débit|Velocidad del habla
Create pad|Pad erstellen|Créer un pad|Crear pad
Enter text to synthesize.|Gib einen Text zum Vorlesen ein.|Saisissez le texte à lire.|Introduce el texto a sintetizar.
Profiles|Profile|Profils|Perfiles
Choose a local file.|Wähle eine lokale Datei.|Choisissez un fichier local.|Elige un archivo local.
Profile preparation timed out.|Zeitlimit bei Profilerstellung überschritten.|Délai de création du profil dépassé.|Tiempo de preparación agotado.
Could not prepare this profile.|Profil konnte nicht vorbereitet werden.|Impossible de préparer ce profil.|No se pudo preparar el perfil.
Train my timbre|Mein Klang trainieren|Entraîner mon timbre|Entrenar mi timbre
Choose audio…|Audio wählen…|Choisir un fichier…|Elegir audio…
Source · original mic|Quelle · Originalmikrofon|Source · micro d’origine|Fuente · micro original
Source recording|Quellaufnahme|Enregistrement source|Grabación original
Reference · desired color|Referenz · Zielklang|Référence · timbre souhaité|Referencia · timbre deseado
Reference recording|Referenzaufnahme|Enregistrement de référence|Grabación de referencia
No active voice profile.|Kein aktives Stimmprofil.|Aucun profil vocal actif.|Sin perfil de voz activo.
Train locally|Lokal trainieren|Entraîner en local|Entrenar localmente
Import profile|Profil importieren|Importer un profil|Importar perfil
Export profile|Profil exportieren|Exporter le profil|Exportar perfil
Profile files|Profildateien|Fichiers de profil|Archivos de perfil
Replace your current My timbre profile?|Dein aktuelles Profil „Mein Klang“ ersetzen?|Remplacer le profil Mon timbre actuel ?|¿Sustituir el perfil Mi timbre actual?
Preparing your profile locally…|Profil wird lokal erstellt…|Préparation locale du profil…|Preparando el perfil localmente…
Choose both recordings first.|Wähle zuerst beide Aufnahmen.|Sélectionnez d’abord les deux extraits.|Elige ambas grabaciones primero.
Activate local voice profile|Lokales Stimmprofil aktivieren|Activer un profil vocal local|Activar perfil de voz local
Export voice profile|Stimmprofil exportieren|Exporter le profil vocal|Exportar perfil de voz
Saved a copy of My timbre.|Kopie von „Mein Klang“ gespeichert.|Copie de Mon timbre enregistrée.|Copia de Mi timbre guardada.
Capture an app|App aufnehmen|Capturer une appli|Capturar una aplicación
Application to record|Aufzunehmende App|Application à enregistrer|Aplicación a grabar
Choose an app…|App auswählen…|Choisir une appli…|Elegir aplicación…
Refresh app list|App-Liste aktualisieren|Actualiser les applis|Actualizar aplicaciones
Record app|App aufnehmen|Capturer l’appli|Grabar aplicación
Select a running app first.|Wähle zuerst eine laufende App.|Choisissez une application ouverte.|Elige una aplicación abierta.
BOARDS|BOARDS|TABLEAUX|TABLEROS
LIBRARY|BIBLIOTHEK|BIBLIOTHÈQUE|BIBLIOTECA
STUDIO|STUDIO|STUDIO|ESTUDIO
Close|Schließen|Fermer|Cerrar
Previous|Zurück|Précédent|Anterior
Next|Weiter|Suivant|Siguiente
More|Mehr|Plus|Más
Enabled|Aktiviert|Activé|Activado
Disabled|Deaktiviert|Désactivé|Desactivado
Send active|Sendet|En direct|En directo
Mute Send|Stumm|Couper|Silenciar
Mute Output|Ausgabe stumm|Couper la sortie|Silenciar salida
Enable Send|Senden|Diffuser|Emitir
Enable B1|B1 aktivieren|Activer B1|Activar B1
Disable B1|B1 aus|Couper B1|Desactivar B1
B1 active|B1 aktiv|B1 actif|B1 activo
Output active|Ausgabe aktiv|Sortie active|Salida activa
output|Ausgabe|sortie|salida
monitor|Monitor|écoute|monitor
{0} selected|{0} ausgewählt|{0} sélectionnés|{0} seleccionados
{0} playing|{0} aktiv|{0} en lecture|{0} sonando
{0} frames|{0} Frames|{0} trames|{0} muestras
{0} ms period|{0} ms Periode|{0} ms par période|{0} ms por período
Board {0}|Board {0}|Tableau {0}|Tablero {0}
Edit {0}|{0} bearbeiten|Modifier {0}|Editar {0}
Pad menu for {0}|Pad-Menü für {0}|Menu du pad {0}|Menú del pad {0}
Play {0}|{0} abspielen|Lire {0}|Reproducir {0}
Select {0}|{0} auswählen|Sélectionner {0}|Seleccionar {0}
Deselect {0}|Auswahl von {0} aufheben|Désélectionner {0}|Deseleccionar {0}
Selected|Ausgewählt|Sélectionné|Seleccionado
Not selected|Nicht ausgewählt|Non sélectionné|Sin seleccionar
Open pad menu|Pad-Menü öffnen|Ouvrir le menu du pad|Abrir el menú del pad
No signal|Kein Signal|Aucun signal|Sin señal
Preview on {0}|Auf {0} vorhören|Écouter sur {0}|Escuchar en {0}
Compare on {0}|Auf {0} vergleichen|Comparer sur {0}|Comparar en {0}";
            yield return @"{0} cues|{0} Einsätze|{0} repères|{0} eventos
Sequence {0} selected pads|{0} Pads verketten|Enchaîner {0} pads|Encadenar {0} pads
{0} pads|{0} Pads|{0} pads|{0} pads
Delete {0}|{0} löschen|Supprimer {0}|Eliminar {0}
Delete scene “{0}”?|Szene „{0}“ löschen?|Supprimer la scène « {0} » ?|¿Eliminar la escena «{0}»?
Apply to {0} pads|Auf {0} Pads anwenden|Appliquer à {0} pads|Aplicar a {0} pads
Remove {0} pads|{0} Pads entfernen|Retirer {0} pads|Eliminar {0} pads
Remove “{0}” from this board?|„{0}“ von diesem Board entfernen?|Retirer « {0} » de ce tableau ?|¿Eliminar «{0}» de este tablero?
Remove all {0} selected pads from the library?|Alle {0} markierten Pads entfernen?|Retirer les {0} pads sélectionnés ?|¿Eliminar los {0} pads seleccionados?
Remove {0} and its pads from the library?|{0} und alle zugehörigen Pads entfernen?|Retirer {0} et tous ses pads ?|¿Eliminar {0} y todos sus pads?
Controller {0}|Controller {0}|Manette {0}|Mando {0}
Remove assignment for {0}|Zuweisung für {0} entfernen|Retirer l’affectation de {0}|Quitar asignación de {0}
Replace the current assignment for {0}?|Zuweisung für {0} ersetzen?|Remplacer l’affectation de {0} ?|¿Reemplazar la asignación de {0}?
Shortcut already used by {0}. Choose another.|Kürzel ist durch {0} belegt. Wähle ein anderes.|Raccourci déjà utilisé par {0}. Choisissez-en un autre.|Atajo usado por {0}. Elige otro.
Set color {0}|Farbe {0} setzen|Choisir la couleur {0}|Elegir color {0}
Start or stop {0}|{0} starten oder stoppen|Démarrer ou arrêter {0}|Iniciar o parar {0}
Rehearse sounds of {0}|{0} vorhören|Répéter les sons de {0}|Ensayar sonidos de {0}
Rehearsal on {0}|Probe auf {0}|Répétition sur {0}|Ensayo en {0}
{0} source|{0} Quelle|{0} source|{0} de origen
{0} dBFS peak|{0} dBFS Spitze|{0} dBFS crête|{0} dBFS pico
{0} added|{0} hinzugefügt|{0} ajoutés|{0} añadidos
{0} duplicates|{0} Duplikate|{0} doublons|{0} duplicados
No Voicemeeter required. B1 means the broadcast output. A1 means your local monitor.|Kein Voicemeeter erforderlich. B1 ist der Sendeausgang, A1 der lokale Monitor.|Voicemeeter est facultatif. B1 est la sortie de diffusion, A1 le retour local.|No necesitas Voicemeeter. B1 es la salida de emisión y A1 tu monitor local.
No output · local only|Keine Ausgabe · nur lokal|Pas de sortie · local uniquement|Sin salida · solo local
For chat, choose a virtual cable playback endpoint such as CABLE Input. In your chat app select its recording partner, such as CABLE Output. A speaker output plays aloud. Avoid sending the mic back to itself.|Wähle für den Chat den Wiedergabeanschluss eines virtuellen Kabels, etwa CABLE Input. Wähle im Chat den zugehörigen Aufnahmeanschluss, etwa CABLE Output. Lautsprecher spielen hörbar ab. Vermeide Rückkopplungen zum Mikro.|Pour le chat, choisissez la sortie de lecture du câble virtuel, comme CABLE Input. Dans le chat, choisissez l’entrée associée, comme CABLE Output. Des haut-parleurs diffusent à voix haute. Évitez les boucles vers le micro.|Para el chat, elige la reproducción de un cable virtual como CABLE Input. En el chat, selecciona su entrada de grabación, como CABLE Output. Los altavoces se oirán en la sala. Evita devolver el micrófono a su entrada.
Route the mic on strip 1 to B1 alone. Set A1 to your headphones. Choose Voicemeeter Out B1 in your game or chat app.|Leite das Mikrofon auf Kanalzug 1 allein an B1. Wähle für A1 den Kopfhörer und im Spiel oder Chat Voicemeeter Out B1.|Envoyez uniquement le micro de la tranche 1 vers B1. Réglez A1 sur votre casque. Dans le jeu ou le chat, choisissez Voicemeeter Out B1.|Envía solo el micrófono del canal 1 a B1. Configura los auriculares en A1. En el juego o chat, elige Voicemeeter Out B1.
Relay uses the pre-master output insert. It keeps existing mixer assignments. Route changes can take a polling interval to detect.|Relay greift vor dem Master ein und behält deine Mixerzuweisungen bei. Es kann einen Abfragezyklus dauern, bis Änderungen erkannt werden.|Relay intervient avant le master et conserve le routage existant. Les modifications peuvent prendre un cycle de détection.|Relay usa la inserción previa al máster y conserva las asignaciones del mezclador. Los cambios pueden tardar un intervalo de consulta en detectarse.
Connect first. Stay quiet for two seconds, then speak for four. Calibration uses meter levels only.|Verbinde zuerst das Gerät. Sei zwei Sekunden still, dann sprich vier Sekunden lang. Die Kalibrierung nutzt nur Pegelwerte.|Connectez d’abord l’appareil. Gardez le silence deux secondes, puis parlez quatre secondes. Seuls les niveaux servent au calibrage.|Conecta primero. Guarda silencio dos segundos y habla durante cuatro. La calibración solo usa los niveles.
Connect the new devices before checking the channel.|Verbinde die neuen Geräte vor dem Kanaltest.|Connectez les nouveaux appareils avant de tester le canal.|Conecta los dispositivos nuevos antes de probar el canal.
App mute works only while the host is attached. For privacy, use your hardware mic mute or Potato's master mute. Recording the monitor or desktop can capture local previews.|Die App schaltet nur bei aktiver Verbindung stumm. Für Privatsphäre nutze den Hardware-Schalter oder die Master-Stummschaltung von Potato. Monitor- oder Desktop-Aufnahmen können private Vorschauen enthalten.|Le mode muet de l’appli dépend de la connexion. Pour plus de confidentialité, coupez le micro physique ou le master de Potato. Les captures du retour ou du bureau peuvent inclure les écoutes privées.|El silencio de la aplicación solo funciona con el motor conectado. Para tu privacidad, silencia el micrófono físico o el máster de Potato. Las capturas del monitor o el escritorio pueden incluir escuchas privadas.
Choose different devices for monitor and broadcast to avoid double playback.|Wähle verschiedene Geräte für Monitor und Sendeausgang, um doppelte Wiedergabe zu vermeiden.|Choisissez deux appareils distincts pour le retour et la diffusion afin d’éviter la double lecture.|Elige dispositivos distintos para monitor y emisión para evitar la reproducción doble.
A selected device is unavailable. Refresh the list and choose a device.|Ein Gerät fehlt. Aktualisiere die Liste und wähle ein verfügbares Gerät.|Un appareil est indisponible. Actualisez la liste et choisissez un appareil.|Un dispositivo no está disponible. Actualiza la lista y elige otro.
Reconnecting can expose the original mic. Mute the physical mic or the mixer's master output before continuing.|Beim Neuverbinden kann das Originalmikrofon hörbar werden. Schalte vorher das Mikrofon oder den Masterausgang am Mixer stumm.|La reconnexion peut rétablir le micro d’origine. Coupez d’abord le micro physique ou la sortie master du mixeur.|Al volver a conectar, podría oírse el micrófono original. Silencia antes el micrófono físico o la salida máster del mezclador.
Disconnecting can restore the original mic. Check hardware or mixer mute first.|Beim Trennen kann das Originalmikrofon hörbar werden. Prüfe vorher die Stummschaltung am Gerät oder Mixer.|La déconnexion peut rétablir le micro d’origine. Vérifiez d’abord la coupure du micro physique ou du mixeur.|Al desconectar, podría oírse el micrófono original. Comprueba antes el silencio físico o del mezclador.
No single dominant input. Check your levels and pick a channel manually. Only combine matched sources.|Kein eindeutig stärkerer Eingang. Prüfe die Pegel und wähle einen Kanal manuell. Kombiniere nur passende Quellen.|Aucune entrée dominante. Vérifiez les niveaux et choisissez un canal manuellement. Ne combinez que des sources compatibles.|No hay una entrada dominante. Comprueba los niveles y elige un canal manualmente. Combina solo fuentes compatibles.
Ducking lowers live pads while you speak. Set it to 0 dB to keep pad levels constant.|Senkt die Lautstärke der Live-Pads beim Sprechen ab. Bei 0 dB bleiben die Pegel konstant.|Le volume des pads diminue quand vous parlez. Réglez sur 0 dB pour le garder constant.|Baja el volumen de los pads mientras hablas. Ajusta a 0 dB para mantenerlo constante.
Ctrl+K searches all boards. Space previews a focused pad. Enter sends it when active. F2 edits it. Ctrl+V imports files, Ctrl+Z undoes a library change and Ctrl+M toggles compact view.|Ctrl+K sucht überall. Leertaste hört das Pad vor, Enter spielt es bei aktiver Ausgabe, F2 öffnet den Editor. Ctrl+V importiert, Ctrl+Z macht eine Änderung rückgängig und Ctrl+M wechselt die Ansicht.|Ctrl+K recherche partout. Espace écoute le pad, Entrée le diffuse si le direct est activé et F2 le modifie. Ctrl+V importe, Ctrl+Z annule et Ctrl+M bascule la vue compacte.|Ctrl+K busca en los tableros. Espacio escucha el pad, Intro lo emite si está activo y F2 lo edita. Ctrl+V importa, Ctrl+Z deshace y Ctrl+M cambia la vista compacta.
Voice lock silences missed neural audio. Turn it off for a radio effect during worker stalls. Disconnecting Relay can restore the original microphone.|Die Stimmsperre schaltet bei neuronalen Aussetzern stumm. Ohne Sperre übernimmt ein Funkeffekt. Beim Trennen kann das Originalmikrofon hörbar werden.|Le verrouillage coupe les passages neuronaux manquants. Désactivez-le pour utiliser un effet radio en cas de panne. Déconnecter Relay peut rétablir le micro d’origine.|El bloqueo silencia los fallos del procesamiento neuronal. Desactívalo para usar un efecto de radio si se interrumpe el proceso. Desconectar Relay puede restaurar el micrófono original.
Local timbre effects. Synthetic test delay 35–69 ms, depending on buffer size.|Lokale Klangfarben. Im synthetischen Test je nach Puffer 35–69 ms Verzögerung.|Timbres locaux. Latence de test synthétique de 35 à 69 ms selon la mémoire tampon.|Timbres locales. Latencia de 35 a 69 ms en pruebas sintéticas según el tamaño del búfer.
Record a mic clip, then save it to a pad or discard it. New clips never play automatically.|Nimm einen Mikroclip auf. Speichere ihn als Pad oder verwirf ihn. Neue Clips starten nie automatisch.|Enregistrez le micro, puis créez un pad ou abandonnez la prise. Les nouveaux extraits ne démarrent jamais automatiquement.|Graba el micrófono y guarda el clip como pad o descártalo. Los clips nuevos nunca se reproducen solos.
Keep only the selected number of seconds of microphone history in memory. Choose Off to disable the replay buffer.|Nur die gewählte Anzahl Mikrofonsekunden bleibt im Arbeitsspeicher. Wähle Aus, um die Rückschau abzuschalten.|Seules les dernières secondes choisies du micro restent en mémoire. Choisissez Non pour désactiver le rappel.|Solo se guardan en memoria los últimos segundos de micrófono indicados. Elige No para desactivar la repetición.
Use an installed voice to create an editable sound. Nothing is sent to the microphone.|Erstelle aus einer installierten Stimme einen bearbeitbaren Sound. Nichts wird zum Mikrofon gesendet.|Créez un son modifiable avec une voix installée. Aucun son n’est envoyé au micro.|Crea un sonido editable con una voz instalada. No se envía nada al micrófono.
Choose a generated sound to add a new pad. Use the private preview before sending.|Wähle einen erzeugten Sound für ein neues Pad. Hör ihn vor dem Senden privat an.|Choisissez un son généré pour créer un pad. Écoutez-le en privé avant la diffusion.|Elige un sonido generado para crear un pad. Escúchalo en privado antes de emitirlo.
Learn a local voice color from two 3–120 second recordings. Use your own voice as the source, plus a reference you have permission to use. Read the same phrase in both clips with no music or background effects.|Lerne eine lokale Klangfarbe aus zwei Aufnahmen von je 3–120 Sekunden. Nimm deine eigene Stimme als Quelle und eine erlaubte Referenz. Lies in beiden Aufnahmen denselben Satz ohne Musik oder Effekte.|Créez un timbre local avec deux prises de 3 à 120 secondes. Utilisez votre voix comme source et une référence autorisée. Lisez la même phrase sans musique ni effets.|Crea un timbre local a partir de dos grabaciones de 3 a 120 segundos. Usa tu voz como fuente y una referencia autorizada. Lee la misma frase sin música ni efectos.
An active profile exists. Export it first to keep a copy.|Ein aktives Profil ist vorhanden. Exportiere es vorher als Kopie.|Un profil existe déjà. Exportez-le pour en garder une copie.|Ya hay un perfil activo. Expórtalo antes para guardar una copia.
Training and import replace My timbre. The profile stores learned parameters locally. Reselect My timbre after changing it.|Training und Import ersetzen „Mein Klang“. Die gelernten Parameter bleiben lokal. Wähle „Mein Klang“ nach Änderungen erneut.|L’entraînement et l’import remplacent Mon timbre. Les paramètres appris restent locaux. Resélectionnez Mon timbre après modification.|El entrenamiento y la importación reemplazan Mi timbre. Los parámetros se guardan localmente. Vuelve a seleccionar Mi timbre después de los cambios.
Profile ready. Select My timbre in Voice studio.|Profil bereit. Wähle „Mein Klang“ im Stimmstudio.|Profil prêt. Choisissez Mon timbre dans le studio vocal.|Perfil listo. Elige Mi timbre en el estudio de voz.
Choose a running app. Recording includes its child processes. This creates a draft sound and has no path to the live mic.|Wähle eine laufende App. Die Aufnahme umfasst Unterprozesse. Sie erstellt einen Entwurf ohne Verbindung zum Live-Mikrofon.|Choisissez une appli ouverte. La capture inclut les processus enfants et crée un brouillon sans liaison au micro en direct.|Elige una aplicación abierta. La captura incluye los procesos secundarios y crea un borrador sin conexión al micrófono en directo.
Search all boards by sound, tag:radio, key:F8, board:FX, loop:true or <3s|Alle Boards nach Sound, tag:radio, key:F8, board:FX, loop:true oder <3s durchsuchen|Recherchez partout par son, tag:radio, key:F8, board:FX, loop:true ou <3s|Busca en todos los tableros por sonido, tag:radio, key:F8, board:FX, loop:true o <3s
No matches. Try a shorter search or clear the filter.|Keine Treffer. Kürze die Suche oder lösche den Filter.|Aucun résultat. Raccourcissez la recherche ou effacez le filtre.|Sin resultados. Acorta la búsqueda o borra el filtro.
Open Audio setup to connect first. Nothing has been queued.|Öffne zuerst die Audioeinstellungen. Nichts wurde vorgemerkt.|Connectez-vous dans Réglages audio. Rien n’est en attente.|Abre Ajustes de audio para conectar. No hay nada en cola.
Enable lights only on a controller that accepts note feedback. A synthesizer may play the feedback notes. Gamepad buttons still reach your game.|Aktiviere LEDs nur bei Controllern mit Notenrückmeldung. Synthesizer können die Noten abspielen. Gamepad-Tasten erreichen weiterhin das Spiel.|Activez les voyants uniquement sur un contrôleur acceptant le retour par notes. Un synthétiseur peut les jouer. Le jeu reçoit toujours les boutons.|Activa las luces solo si el controlador acepta mensajes de nota. Un sintetizador podría reproducirlos. Los botones del mando siguen llegando al juego.
Choose Learn, then press or move a control.|Lernen wählen, dann Taste drücken oder Regler bewegen.|Choisissez Détecter, puis actionnez une commande.|Elige Detectar y pulsa o mueve un control.
Waiting for one note, CC or gamepad button…|Warte auf Note, CC oder Gamepad-Taste…|En attente d’une note, d’un CC ou d’un bouton…|Esperando una nota, un CC o un botón del mando…
Right-click any pad to assign it directly. Hold actions end on release. No control can enable or unmute live output.|Rechtsklick auf ein Pad für direkte Zuweisung. Halteaktionen enden beim Loslassen. Kein Controller kann Live-Ton aktivieren oder die Stummschaltung aufheben.|Clic droit sur un pad pour l’attribuer. Les actions maintenues cessent au relâchement. Aucun contrôle ne peut activer le direct ou rétablir le son.|Haz clic derecho en un pad para asignarlo. Las acciones mantenidas terminan al soltar. Ningún control activa la salida ni quita el silencio.
Move a MIDI continuous controller to assign this action.|Bewege einen MIDI-Dreh- oder Schieberegler für diese Aktion.|Déplacez un contrôleur MIDI continu pour attribuer cette action.|Mueve un control continuo MIDI para asignar esta acción.
Drag the edges to trim. Scroll to zoom, hold Shift and scroll to pan. Left / right adjust the start, Shift adjusts the end.|Ränder zum Kürzen ziehen. Rad zoomt, Umschalt+Rad verschiebt. Pfeiltasten ändern den Start, mit Umschalt das Ende.|Faites glisser les bords pour couper. La molette zoome et Maj décale la vue. Les flèches changent le début, avec Maj la fin.|Arrastra los bordes para recortar. La rueda amplía y Mayús desplaza. Las flechas ajustan el inicio, con Mayús el fin.
Waveform selection. Arrow keys move the start. Shift with an arrow moves the end.|Wellenformauswahl. Pfeile ändern den Start, mit Umschalt das Ende.|Sélection audio. Les flèches changent le début et Maj avec une flèche change la fin.|Selección de onda. Las flechas cambian el inicio, con Mayús cambian el fin.
The source file is missing. Relink it to preview or play.|Quelldatei fehlt. Ordne sie vor dem Vorhören oder Abspielen neu zu.|Fichier source manquant. Réassociez-le avant l’écoute ou la lecture.|Falta el archivo original. Vuelve a enlazarlo para escuchar o reproducir.
Zoom in or reset. Scroll over the waveform to zoom, Shift + scroll to pan.|Vergrößern oder zurücksetzen. Rad zoomt, Umschalt+Rad verschiebt.|Zoom ou réinitialisation. La molette zoome et Maj avec la molette déplace la vue.|Amplía o restablece. La rueda amplía y Mayús con la rueda desplaza.
Drag either edge to trim. Ctrl-drag moves the whole selection. Loop modes repeat this region.|Ränder zum Kürzen ziehen. Ctrl+Ziehen verschiebt die Auswahl. Schleifen wiederholen diesen Bereich.|Glissez les bords pour couper. Ctrl et glisser déplace la sélection. Les boucles répètent cette zone.|Arrastra los bordes para recortar. Ctrl y arrastrar mueve la selección. Los bucles repiten este tramo.
Choose a voice to pair it with this sound on a live trigger. Headphone previews only audition the sound.|Wähle eine Stimme für die Live-Wiedergabe mit diesem Sound. Beim Vorhören hörst du nur den Sound.|Associez une voix au son en direct. L’écoute au casque ne joue que le son.|Asocia una voz a este sonido en directo. La escucha privada solo reproduce el sonido.
Click to record a shortcut. Backspace clears, Escape cancels.|Klicken und Kürzel drücken. Rücktaste löscht, Esc bricht ab.|Cliquez et tapez le raccourci. Retour arrière efface, Échap annule.|Haz clic y pulsa el atajo. Retroceso borra y Esc cancela.
Use Ctrl, Alt or Shift instead of the Windows key.|Nutze Ctrl, Alt oder Umschalt statt der Windows-Taste.|Utilisez Ctrl, Alt ou Maj à la place de Windows.|Usa Ctrl, Alt o Mayús en lugar de la tecla Windows.
Choose another shortcut. This key is used for navigation.|Wähle ein anderes Kürzel. Diese Taste dient der Navigation.|Choisissez un autre raccourci. Touche réservée à la navigation.|Elige otro atajo. Esta tecla sirve para navegar.";
            yield return @"Include Ctrl or Alt with a letter or number to avoid capturing typed text.|Kombiniere Buchstaben und Zahlen mit Ctrl oder Alt, damit Texteingaben frei bleiben.|Ajoutez Ctrl ou Alt à une lettre ou un chiffre pour préserver la saisie.|Combina letras o números con Ctrl o Alt para no interferir al escribir.
Global keys work outside Relay. Click a field and press your shortcut. Backspace clears it. Esc cancels. Set pad shortcuts in Edit sound.|Globale Kürzel funktionieren außerhalb von Relay. Klicke ins Feld und drücke dein Kürzel. Rücktaste löscht, Esc bricht ab. Pad-Kürzel findest du im Soundeditor.|Les raccourcis globaux fonctionnent hors de Relay. Cliquez sur un champ, puis tapez le raccourci. Retour arrière efface et Échap annule. Les pads se règlent dans Modifier le son.|Los atajos globales funcionan fuera de Relay. Pulsa un campo e introduce el atajo. Retroceso borra y Esc cancela. Los atajos de pads se configuran en Editar sonido.
Switch boards when an executable takes focus. Enter its file name, for example Game.exe. A focus change never sends audio.|Wechsle beim Fokuswechsel zu einem Board. Gib den Dateinamen ein, etwa Game.exe. Der Wechsel spielt nie Audio ab.|Changez de tableau quand une application passe au premier plan. Entrez son nom de fichier, par exemple Game.exe. Le changement ne joue aucun son.|Cambia de tablero cuando una aplicación pase a primer plano. Introduce el archivo, por ejemplo Game.exe. El cambio no reproduce audio.
Enter an executable file name ending in .exe.|Gib einen Dateinamen mit der Endung .exe ein.|Saisissez un nom de fichier se terminant par .exe.|Introduce el nombre del archivo terminado en .exe.
Mute the app's output while the engine is connected|App-Ausgang bei verbundener Audioverarbeitung stummschalten|Couper la sortie de l’appli tant que le moteur est connecté|Silenciar la salida de la aplicación mientras el motor esté conectado
Mic input L/R · Relay output above, local monitor below|Mikrofon L/R · Relay-Ausgabe oben, lokaler Monitor unten|Entrée micro G/D · sortie Relay en haut, retour local en bas|Micrófono I/D · salida de Relay arriba, monitor local abajo
Stop all sounds and previews. Keep the current voice.|Alle Sounds und Vorschauen stoppen. Stimme beibehalten.|Arrêter tous les sons et écoutes en gardant la voix active.|Parar sonidos y escuchas sin cambiar la voz.
Use headphones and turn off direct monitoring first to avoid feedback or hearing two copies. Listen locally now?|Nutze Kopfhörer und schalte direktes Mithören aus, um Rückkopplungen oder Dopplungen zu verhindern. Jetzt lokal mithören?|Utilisez un casque et coupez le retour direct pour éviter les échos ou le larsen. Écouter localement maintenant ?|Usa auriculares y desactiva la escucha directa para evitar acoples o duplicados. ¿Escuchar localmente?
Choose the microphone channel before using a voice.|Wähle vor dem Stimmeffekt einen Mikrofonkanal.|Choisissez le canal du micro avant d’utiliser une voix.|Elige el canal del micrófono antes de usar una voz.
App mute is active. For privacy, use your mixer master or hardware mute.|App stumm. Für Privatsphäre den Master am Mixer oder die Hardware stummschalten.|Appli muette. Pour la confidentialité, coupez le master ou le micro physique.|Aplicación en silencio. Para tu privacidad, silencia el máster o el micrófono físico.
Recording selected app · Finish or discard in Capture & replay.|App wird aufgenommen · Unter Aufnahme & Rückschau speichern oder verwerfen.|Capture d’appli · Terminez ou abandonnez dans Capture et rappel.|Grabando aplicación · Termina o descarta en Captura y repetición.
Recording microphone · Finish or discard in Capture & replay.|Mikrofon wird aufgenommen · Unter Aufnahme & Rückschau speichern oder verwerfen.|Capture du micro · Terminez ou abandonnez dans Capture et rappel.|Grabando micrófono · Termina o descarta en Captura y repetición.
Open Audio setup to connect. Editing and import are available offline.|Verbinde dich über Audio einrichten. Bearbeiten und Importieren funktionieren offline.|Connectez-vous via Réglages audio. L’édition et l’import restent disponibles hors ligne.|Abre Ajustes de audio para conectar. Puedes editar e importar sin conexión.
Disarm live playback and restore the original mic|Live-Wiedergabe sperren und Originalmikrofon wiederherstellen|Désactiver le direct et rétablir le micro d’origine|Desactivar la reproducción en directo y restaurar el micrófono original
Copy files in Explorer, then use Ctrl+V here.|Kopiere Dateien im Explorer und drücke hier Ctrl+V.|Copiez les fichiers dans l’Explorateur et collez ici avec Ctrl+V.|Copia archivos en el Explorador y pulsa Ctrl+V aquí.
Messages are kept locally for this session. Check them before sharing.|Meldungen bleiben in dieser Sitzung lokal. Prüfe sie vor dem Teilen.|Les messages restent locaux pendant cette session. Vérifiez-les avant de partager.|Los mensajes se guardan localmente durante esta sesión. Revísalos antes de compartirlos.
Enable Local|Lokal an|Activer local|Activar local
Local active|Lokal aktiv|Retour actif|Local activo
Mute Local|Lokal stumm|Couper local|Silencio local
Headphones only|Nur Kopfhörer|Casque seul|Solo auriculares
Artwork|Motiv|Illustration|Diseño
Print {0}|Motiv {0}|Affiche {0}|Diseño {0}
local playback|lokale Wiedergabe|écoute locale|reproducción local
Local|Lokal|Local|Local
SIMULATION|SIMULATION|SIMULATION|SIMULACIÓN
offline|offline|hors ligne|sin conexión
ready|bereit|prêt|listo
attached|verbunden|connecté|conectado
fault|Fehler|erreur|error
{0} misses|{0} Aussetzer|{0} retards|{0} fallos
Unmute before enabling {0}.|Hebe vor der Aktivierung von {0} die Stummschaltung auf.|Réactivez le son avant d’activer {0}.|Quita el silencio antes de activar {0}.
Select a mic channel and enable {0} to perform.|Wähle einen Mikrofonkanal und aktiviere {0}.|Choisissez un canal de micro et activez {0}.|Elige el canal del micrófono y activa {0}.
Enable {0} before switching voices. Nothing is queued.|Aktiviere {0} vor dem Stimmwechsel. Nichts wurde vorgemerkt.|Activez {0} avant de changer de voix. Rien en attente.|Activa {0} antes de cambiar de voz. Nada en cola.
Output muted. Unmute and enable {0} to perform.|Ausgabe stumm. Hebe die Stummschaltung auf und aktiviere {0}.|Sortie coupée. Réactivez le son et activez {0}.|Salida silenciada. Quita el silencio y activa {0}.
Enable {0} first. Nothing has been queued.|Aktiviere zuerst {0}. Nichts wurde vorgemerkt.|Activez d’abord {0}. Rien en attente.|Activa {0} primero. Nada en cola.
Pads send to B1. Use the headphones button for a private A1 preview.|Pads gehen an B1. Mit der Kopfhörertaste hörst du nur auf A1 vor.|Les pads vont vers B1. Utilisez le casque pour préécouter sur A1.|Los pads se envían a B1. Pulsa los auriculares para oírlos solo en A1.
Pads send to output. Use the headphones button for a private monitor preview.|Pads gehen an den Ausgang. Mit der Kopfhörertaste hörst du privat vor.|Les pads vont vers la sortie. Utilisez le casque pour préécouter en privé.|Los pads van a la salida. Pulsa los auriculares para escucharlos en privado.
Pads send to local playback. Use the headphones button for a private monitor preview.|Die Pads spielen nur lokal. Mit der Kopfhörertaste hörst du vor.|Les pads jouent en local. Utilisez le casque pour préécouter.|Los pads suenan en local. Pulsa los auriculares para la escucha previa.
Original mic passes through. Enable {0} to perform.|Mikrofon wird durchgeleitet. Aktiviere {0} für die Wiedergabe.|Micro d’origine transmis. Activez {0} pour diffuser.|Micrófono original activo. Activa {0} para emitir.
Relay could not start.|Relay konnte nicht starten.|Impossible de démarrer Relay.|No se pudo iniciar Relay.
Choose a test, then render. No audio plays automatically.|Wähle einen Test und rendere. Keine automatische Wiedergabe.|Choisissez un test et générez-le. Aucune lecture automatique.|Elige una prueba y procesa. No hay reproducción automática.
Install FFmpeg with libopus on PATH to add real 16, 24 and 48 kb/s Opus tests.|Installiere FFmpeg mit libopus im PATH für Opus-Tests mit 16, 24 und 48 kbit/s.|Ajoutez FFmpeg avec libopus au PATH pour tester Opus à 16, 24 et 48 kbit/s.|Añade FFmpeg con libopus al PATH para probar Opus a 16, 24 y 48 kb/s.
Clean leaves voice effects off. Other voices use the current Voice studio controls. For a mic comparison, record a short phrase first.|Klar deaktiviert Effekte. Andere Stimmen nutzen die Einstellungen des Stimmstudios. Nimm zum Mikrofonvergleich einen kurzen Satz auf.|Naturel désactive les effets. Les autres voix utilisent les réglages du studio vocal. Enregistrez une phrase pour comparer le micro.|Natural desactiva los efectos. Las demás voces usan los ajustes del estudio. Graba una frase para comparar el micrófono.
This models a mono receiver. Real chat apps can add suppression, echo control, packet loss and push-to-talk gates.|Simulation eines Mono-Empfängers. Chats können zusätzlich Rauschen und Echo unterdrücken, Pakete verlieren und Push-to-talk nutzen.|Simulation d’une réception mono. Les chats peuvent ajouter filtrage, réduction d’écho, pertes de paquets et activation par touche.|Simula un receptor mono. El chat puede añadir filtros, control de eco, pérdida de paquetes y pulsar para hablar.
The channels cancel when combined. A caller may hear a very quiet clip.|Die Kanäle löschen sich aus. Der Clip kann sehr leise ankommen.|Les canaux s’annulent. L’extrait risque de sembler très faible.|Los canales se cancelan. El clip puede oírse muy bajo.
Nearly silent. Try a lower gate threshold or check the source.|Fast lautlos. Senke die Gate-Schwelle oder prüfe die Quelle.|Son presque muet. Baissez le seuil ou vérifiez la source.|Casi en silencio. Baja el umbral o revisa la fuente.
The selected conversion exceeded one minute.|Die Umwandlung dauerte länger als eine Minute.|La conversion a dépassé une minute.|La conversión superó un minuto.
RelayNeural.exe is missing from this installation.|RelayNeural.exe fehlt in dieser Installation.|RelayNeural.exe manque dans cette installation.|Falta RelayNeural.exe en esta instalación.
Opus needs FFmpeg with libopus on PATH. Mono, Phone and Voice gate work offline without it.|Opus benötigt FFmpeg mit libopus im PATH. Mono, Telefon und Gate funktionieren auch ohne FFmpeg.|Opus exige FFmpeg avec libopus dans le PATH. Mono, Téléphone et Porte de bruit fonctionnent sans FFmpeg.|Opus necesita FFmpeg con libopus en el PATH. Mono, teléfono y puerta de voz funcionan sin él.
Connect a monitor to hear the private preview.|Verbinde zum Vorhören einen Monitor.|Connectez un retour pour l’écoute privée.|Conecta un monitor para la escucha privada.
Saved a private draft. Use headphones to review it.|Privater Entwurf gespeichert. Prüfe ihn über Kopfhörer.|Brouillon privé enregistré. Vérifiez-le au casque.|Borrador privado guardado. Revísalo con auriculares.
Choose another application in this session.|Wähle eine andere App in dieser Sitzung.|Choisissez une autre appli dans cette session.|Elige otra aplicación de esta sesión.
App capture requires Windows 11 or newer Windows 10 audio services and an accessible process.|Für App-Aufnahme sind Windows 11 oder neuere Windows-10-Audiodienste und ein zugänglicher Prozess nötig.|La capture d’appli exige Windows 11 ou les services audio récents de Windows 10 et un processus accessible.|La captura necesita Windows 11 o servicios de audio recientes de Windows 10 y un proceso accesible.
No audio was playing in the selected process.|Die gewählte App spielte keinen Ton ab.|L’appli choisie ne lisait aucun son.|El proceso elegido no reproducía audio.
Another engine mode is active. Close that Relay instance first.|Ein anderer Audiomodus ist aktiv. Schließe zuerst die andere Relay-Instanz.|Un autre mode audio est actif. Fermez d’abord l’autre instance de Relay.|Hay otro modo activo. Cierra primero la otra instancia de Relay.
Reconnected to the existing engine. Check its active route.|Audiomodul wieder verbunden. Prüfe die aktive Route.|Moteur audio reconnecté. Vérifiez le routage actif.|Motor de audio reconectado. Comprueba la ruta activa.
Incompatible Relay engine. Install matching files.|Inkompatibles Audiomodul. Installiere passende Dateien.|Moteur incompatible. Installez les fichiers correspondants.|Motor incompatible. Instala los archivos correspondientes.
Headphone mode connected · no live output device selected.|Kopfhörer verbunden · kein Sendeausgang ausgewählt.|Casque connecté · aucune diffusion choisie.|Auriculares conectados · sin salida de emisión.
Connected · pads disarmed. The headphone button previews privately.|Verbunden · Pads inaktiv. Kopfhörertaste zum privaten Vorhören.|Connecté · pads désactivés. Le casque permet l’écoute privée.|Conectado · pads inactivos. Usa los auriculares para oír en privado.
Audio devices changed. Reconnect before arming.|Geräte geändert. Vor dem Aktivieren neu verbinden.|Appareils modifiés. Reconnectez avant d’activer.|Dispositivos cambiados. Reconecta antes de activar.
Confirm the mic channel and enable live output before changing voices.|Bestätige vor dem Stimmwechsel den Mikrofonkanal und aktiviere die Ausgabe.|Confirmez le canal du micro et activez la sortie avant de changer de voix.|Confirma el canal del micrófono y activa la salida antes de cambiar de voz.
Devices changed. Reconnect to verify the new route.|Geräte geändert. Neu verbinden und Route prüfen.|Appareils modifiés. Reconnectez pour vérifier le routage.|Dispositivos cambiados. Reconecta y comprueba la ruta.
Trim pitch, speed and reverse edits to under 349 seconds.|Kürze Änderungen an Tonhöhe, Tempo oder Richtung auf unter 349 Sekunden.|Limitez les changements de hauteur, vitesse ou sens à moins de 349 secondes.|Recorta los cambios de tono, velocidad o inversión a menos de 349 segundos.
This board needs a compatible Relay version.|Dieses Board braucht eine kompatible Relay-Version.|Ce tableau exige une version compatible de Relay.|Este tablero necesita una versión compatible de Relay.
Unsafe, duplicate or oversized board content.|Unsicherer, doppelter oder zu großer Boardinhalt.|Contenu non sûr, dupliqué ou trop volumineux.|Contenido no seguro, duplicado o demasiado grande.
Incomplete board or duplicate pad identifiers.|Board unvollständig oder Pad-IDs doppelt.|Tableau incomplet ou identifiants en double.|Tablero incompleto o identificadores duplicados.
Audio must fit 128 MiB of stereo PCM, about 349 seconds.|Audio darf höchstens 128 MiB Stereo-PCM umfassen, etwa 349 Sekunden.|Maximum 128 Mio de PCM stéréo, soit environ 349 secondes.|Máximo de 128 MiB de PCM estéreo, unos 349 segundos.
Windows could not decode this file. Install FFmpeg for additional formats.|Windows kann die Datei nicht lesen. FFmpeg unterstützt weitere Formate.|Décodage Windows impossible. FFmpeg prend en charge plus de formats.|Windows no pudo decodificar el archivo. Instala FFmpeg para más formatos.";
            yield return @"Stored asset failed integrity check. Relink it.|Gespeicherte Datei beschädigt. Neu zuordnen.|Fichier endommagé. Réassociez-le.|Archivo dañado. Vuelve a enlazarlo.
Enable live output first. Nothing has been queued.|Aktiviere zuerst die Live-Ausgabe. Nichts wurde vorgemerkt.|Activez le direct. Rien en attente.|Activa la salida primero. Nada en cola.
Exit Relay? Recording will stop and any app mute will end. Voicemeeter may resume your original microphone.|Relay beenden? Die Aufnahme und die Stummschaltung enden. Voicemeeter kann das Originalmikrofon wieder übertragen.|Quitter Relay ? La capture et le mode muet s’arrêteront. Voicemeeter peut rétablir le micro d’origine.|¿Salir de Relay? Terminarán la grabación y el silencio de la aplicación. Voicemeeter puede restaurar tu micrófono original.
Control pads and voices from a browser on this PC, Stream Deck or an Android phone over USB. Live output and unmute stay on this PC.|Steuere Pads und Stimmen per Browser auf diesem PC, Stream Deck oder Android per USB. Live-Ausgabe und Tonfreigabe bleiben am PC.|Pilotez les pads et les voix depuis un navigateur sur ce PC, Stream Deck ou Android par USB. Seul ce PC peut activer le direct et rétablir le son.|Controla pads y voces desde el navegador del PC, Stream Deck o Android por USB. Solo el PC permite activar la salida o quitar el silencio.
Port 47632 is unavailable. Close the other bridge and try again.|Port 47632 ist belegt. Schließe die andere Brücke und versuche es erneut.|Port 47632 indisponible. Fermez l’autre passerelle puis réessayez.|Puerto 47632 no disponible. Cierra el otro puente y vuelve a intentarlo.
Keep this token private. Anyone with local access and the token can read pad names and trigger live sounds when armed. Stopping the bridge invalidates it.|Halte das Token geheim. Wer lokal darauf zugreifen kann, kann Pad-Namen lesen und bei aktiver Ausgabe Sounds abspielen. Beim Stoppen der Brücke verfällt das Token.|Gardez ce jeton secret. Un accès local avec le jeton permet de lire les noms des pads et de jouer des sons quand le direct est actif. Arrêter la passerelle invalide le jeton.|Mantén el token privado. Cualquiera con acceso local y el token puede leer los nombres y activar sonidos cuando la salida esté activa. Al detener el puente se invalida el token.
Token copied. Clear it from clipboard history after pairing.|Token kopiert. Lösche es nach der Kopplung aus dem Zwischenablageverlauf.|Jeton copié. Retirez-le de l’historique du presse-papiers après association.|Token copiado. Bórralo del historial del portapapeles tras vincular.
Clipboard busy. Try again or use Show / hide.|Zwischenablage belegt. Erneut versuchen oder Anzeigen wählen.|Presse-papiers occupé. Réessayez ou choisissez Afficher.|Portapapeles ocupado. Vuelve a intentarlo o elige Mostrar.
Enter the token in the browser or paste it into your Stream Deck action. The bridge stops when you quit Relay. Closing this panel keeps it running.|Gib das Token im Browser oder in der Stream-Deck-Aktion ein. Die Brücke läuft bei geschlossenem Panel weiter und stoppt beim Beenden von Relay.|Entrez le jeton dans le navigateur ou dans Stream Deck. La passerelle reste active à la fermeture du volet et s’arrête quand vous quittez Relay.|Introduce el token en el navegador o en Stream Deck. El puente sigue activo al cerrar este panel y se detiene al salir de Relay.
With an authorized Android debugging connection to this PC, run this command in a terminal.|Führe diesen Befehl im Terminal mit autorisierter Android-Debugverbindung zu diesem PC aus.|Avec une connexion de débogage Android autorisée sur ce PC, exécutez cette commande dans un terminal.|Con una conexión de depuración de Android autorizada, ejecuta este comando en la terminal.
Localhost only. No account, firewall change or Wi-Fi listener. The bridge starts off every time Relay opens.|Nur localhost. Kein Konto, keine Firewall-Änderung, kein WLAN-Zugriff. Die Brücke ist bei jedem Start aus.|Localhost uniquement. Aucun compte, changement de pare-feu ou accès Wi-Fi. La passerelle démarre toujours désactivée.|Solo localhost. Sin cuenta, cambios de cortafuegos ni acceso por wifi. El puente se inicia siempre desactivado.
This library requires a newer release of Relay.|Diese Bibliothek erfordert eine neuere Relay-Version.|Cette bibliothèque exige une version plus récente de Relay.|Esta biblioteca requiere una versión más reciente de Relay.
Layer up to four held scenes. Ordinary scenes replace the current performance. Stop restores the underlying voice.|Kombiniere bis zu vier gehaltene Szenen. Normale Szenen ersetzen die laufenden. Stopp stellt die vorige Stimme wieder her.|Superposez quatre scènes maintenues. Les scènes ordinaires remplacent celles en cours. Arrêter rétablit la voix de départ.|Combina hasta cuatro escenas mantenidas. Las normales sustituyen a las activas. Al parar vuelve la voz anterior.
Up to four held scenes can run together.|Maximal vier Szenen gleichzeitig.|Quatre scènes maintenues au maximum.|Hasta cuatro escenas mantenidas a la vez.
Create a draft from board sounds. Edit the timing and try a private rehearsal before you save.|Erstelle einen Entwurf aus Board-Sounds, passe die Zeiten an und höre ihn vor dem Speichern privat an.|Créez un brouillon avec les sons du tableau, réglez le minutage et essayez en privé avant d’enregistrer.|Crea un borrador con los sonidos del tablero. Ajusta el tiempo y ensaya en privado antes de guardar.
You can also select pads with Ctrl+click, then use Edit batch to build a scene in board order.|Du kannst auch per Ctrl+Klick Pads auswählen und mit Bearbeiten in Board-Reihenfolge verketten.|Sélectionnez aussi des pads avec Ctrl+clic puis Modifier pour les enchaîner dans l’ordre du tableau.|También puedes elegir pads con Ctrl+clic y usar Editar lote para encadenarlos en el orden del tablero.
Mint · sound   /   Violet · voice   /   Amber · stop|Mint · Sound   /   Violett · Stimme   /   Gelb · Stopp|Menthe · son   /   Violet · voix   /   Ambre · arrêt|Menta · sonido   /   Violeta · voz   /   Ámbar · parar
Releases this scene’s voice and returns to the previous voice.|Löst die Szenenstimme und kehrt zur vorigen Stimme zurück.|Libère la voix de la scène et rétablit la voix précédente.|Libera la voz de la escena y vuelve a la voz anterior.
Add a sound or voice cue above. Click the timeline to set its start.|Füge oben einen Einsatz hinzu. Klick auf die Zeitleiste setzt den Start.|Ajoutez un repère puis cliquez sur la chronologie pour définir le début.|Añade un evento arriba. Pulsa la línea de tiempo para marcar el inicio.
Use absolute times from the start. Cues run on the Windows UI clock. Scene end stops its sounds and releases temporary voices. Rehearsal plays single sounds privately and skips voices.|Zeiten gelten ab Szenenstart. Die Windows-Oberfläche steuert die Einsätze. Szenenende stoppt Sounds und temporäre Stimmen. Die Probe spielt einzelne Sounds privat ohne Stimmwechsel.|Les temps partent du début de la scène et suivent l’horloge de l’interface Windows. La fin arrête sons et voix temporaires. La répétition joue les sons seuls, en privé.|Los tiempos se cuentan desde el inicio y usan el reloj de la interfaz de Windows. Al terminar, paran sonidos y voces temporales. El ensayo reproduce sonidos individuales sin voces.
Set the scene length between 100 and 180,000 ms.|Stelle die Dauer auf 100 bis 180.000 ms.|Réglez la durée entre 100 et 180 000 ms.|Elige una duración de 100 a 180.000 ms.
Enable live output to start a scene. Nothing was queued.|Aktiviere die Live-Ausgabe für eine Szene. Nichts wurde vorgemerkt.|Activez la sortie pour lancer une scène. Rien en attente.|Activa la salida para iniciar una escena. Nada en cola.
Confirm the mic channel before starting a voice scene.|Bestätige den Mikrofonkanal vor einer Stimmszene.|Confirmez le canal du micro avant une scène vocale.|Confirma el canal de micrófono antes de iniciar una escena de voz.
Rehearsal plays sound cues only. Add a sound cue to hear it.|Die Probe spielt nur Sounds. Füge einen Sound hinzu.|La répétition ne joue que des sons. Ajoutez-en un.|El ensayo solo reproduce sonidos. Añade uno.
Scene stopped because the mic channel changed.|Szene wegen geändertem Mikrofonkanal gestoppt.|Scène arrêtée suite au changement du canal du micro.|Escena detenida porque cambió el canal del micrófono.
This batch uses the selection captured when you opened the editor. Ctrl+Z undoes a batch in one step.|Die Auswahl gilt ab Öffnen des Editors. Ctrl+Z macht alle Änderungen des Stapels gemeinsam rückgängig.|La sélection est figée à l’ouverture. Ctrl+Z annule tout le lot en une étape.|Se usa la selección al abrir el editor. Ctrl+Z deshace todo el lote.
Assign keys in visible order. Conflicts cancel the whole batch.|Kürzel in sichtbarer Reihenfolge. Konflikte brechen den ganzen Vorgang ab.|Attribution dans l’ordre affiché. Tout conflit annule le lot.|Asignación en orden visible. Un conflicto cancela el lote.
Choose 11 or fewer pads for automatic function keys.|Wähle bis zu 11 Pads für automatische Funktionstasten.|Choisissez au plus 11 pads pour les touches automatiques.|Elige hasta 11 pads para asignar teclas automáticas.
A name or tag list is too long. Use a shorter value.|Name oder Tag-Liste zu lang. Kürze die Eingabe.|Nom ou liste d’étiquettes trop longue. Raccourcissez la saisie.|Nombre o lista de etiquetas demasiado largo. Acorta el valor.
One button sends a sound. The separate headphones icon auditions it locally. Relay starts disarmed. A disconnected route never queues a send.|Das Pad sendet den Sound. Das Kopfhörersymbol spielt ihn lokal vor. Relay startet inaktiv. Ohne Verbindung werden keine Sounds vorgemerkt.|Le pad diffuse le son. Le casque le joue en privé. Relay démarre désactivé et ne met aucun son en attente hors connexion.|El pad emite el sonido y el icono de auriculares permite escucharlo localmente. Relay empieza desactivado. Sin conexión no se encola nada.
Potato users can keep Voicemeeter Out B1 selected. Connect while your mic alone feeds B1, with headphones on A1. Check the mic channel before switching voices.|In Potato bleibt Voicemeeter Out B1 ausgewählt. Verbinde nur das Mikrofon mit B1 und den Kopfhörer mit A1. Prüfe vor dem Stimmwechsel den Mikrofonkanal.|Avec Potato, gardez Voicemeeter Out B1. Seul le micro doit alimenter B1 et le casque doit être sur A1. Vérifiez le canal avant de changer de voix.|Con Potato, conserva Voicemeeter Out B1. Envía solo el micrófono a B1 y conecta los auriculares a A1. Comprueba el canal antes de cambiar de voz.
Without Potato, select Windows audio and choose a microphone and monitor. A virtual cable playback endpoint can send the mix to its paired recording endpoint in chat. Choose no output to rehearse locally.|Ohne Potato wählst du Windows-Audio, Mikrofon und Monitor. Ein virtuelles Kabel kann den Mix über den zugehörigen Aufnahmeanschluss zum Chat senden. Für eine lokale Probe wähle keine Ausgabe.|Sans Potato, sélectionnez Audio Windows, un micro et un retour. Un câble virtuel peut transmettre le mix à l’entrée associée dans le chat. Choisissez Pas de sortie pour répéter en local.|Sin Potato, elige Audio Windows, micrófono y monitor. Un cable virtual puede enviar la mezcla a su entrada de grabación en el chat. Elige Sin salida para ensayar localmente.
In Edit sound, drag a trim handle or enter seconds directly. Wheel zooms, Shift + wheel pans, Ctrl-drag moves the whole selection. Arrow keys move the start, Shift moves the end, and Ctrl uses fine adjustments.|Ziehe im Soundeditor an den Rändern oder gib Sekunden ein. Rad zoomt, Umschalt+Rad verschiebt. Ctrl+Ziehen bewegt die Auswahl. Pfeile ändern Start, mit Umschalt Ende, mit Ctrl in kleinen Schritten.|Dans l’éditeur, glissez les bords ou saisissez les secondes. La molette zoome, Maj et la molette décalent. Ctrl et glisser déplace la sélection. Les flèches changent le début, Maj la fin et Ctrl affine.|En el editor, arrastra los bordes o escribe segundos. La rueda amplía y Mayús desplaza. Ctrl con arrastre mueve la selección. Las flechas ajustan el inicio, Mayús el fin y Ctrl aumenta la precisión.
Stop sounds ends clips. Clean restores your original voice. Mute silences the app return while the engine is attached. For privacy, use a physical mute or the mixer master mute.|Alles stoppen beendet Clips. Klar stellt deine Stimme wieder her. Stumm gilt nur bei verbundenem Audiomodul. Für Privatsphäre nutze die Hardware- oder Master-Stummschaltung.|Tout arrêter coupe les extraits. Naturel rétablit votre voix. Le mode muet dépend du moteur connecté. Pour la confidentialité, coupez le micro physique ou le master.|Parar sonidos termina los clips. Natural restaura tu voz. El silencio solo funciona con el motor conectado. Para tu privacidad, silencia el micro físico o el máster.
If a listener misses a sound, check push-to-talk, input sensitivity, noise suppression and the mic selected in the receiving app. Keep monitor audio out of the microphone path.|Fehlt ein Sound, prüfe Push-to-talk, Empfindlichkeit, Rauschunterdrückung und das ausgewählte Mikrofon im Chat. Halte den Monitor vom Mikrofonweg getrennt.|Si un son manque, vérifiez l’activation par touche, la sensibilité, le filtrage et le micro du chat. Séparez le retour du micro.|Si no se oye un sonido, comprueba pulsar para hablar, sensibilidad, supresión de ruido y el micrófono del chat. Mantén el monitor separado del micrófono.
Compare the original with an offline voice-chat simulation. Playback goes to {0} only. Nothing here enables output or starts a scene.|Vergleiche das Original mit einer lokalen Anrufsimulation. Nur {0} spielt ab. Keine Ausgabe und keine Szene wird aktiviert.|Comparez l’original à une simulation d’appel locale. Seul {0} est utilisé. Aucun direct ni scène ne démarre.|Compara el original con una simulación local de llamada. Solo se usa {0}. No se activa la salida ni ninguna escena.
Hear the edited sound in a simulated voice call on {0}|Bearbeiteten Sound als Anruf auf {0} hören|Écouter le son modifié en appel simulé sur {0}|Escuchar el sonido editado en una llamada simulada en {0}
Rehearse plays one sound at a time on {0}. Voice changes and loops only run live. Live scenes need an enabled output. Global keys follow your shortcut settings.|Die Probe spielt einzelne Sounds auf {0}. Stimmwechsel und Schleifen brauchen eine aktive Live-Ausgabe. Globale Kürzel folgen deinen Einstellungen.|La répétition joue un son à la fois sur {0}. Les voix et boucles exigent une sortie active en direct. Les raccourcis suivent vos réglages.|El ensayo reproduce un sonido cada vez en {0}. Las voces y los bucles necesitan una salida activa en directo. Los atajos siguen tu configuración.
Open {0} in your browser.|Öffne {0} im Browser.|Ouvrez {0} dans votre navigateur.|Abre {0} en el navegador.
Open {0} on the phone and enter the token. To remove the forwarding, run adb reverse --remove tcp:47632.|Öffne {0} am Telefon und gib das Token ein. Weiterleitung entfernen mit adb reverse --remove tcp:47632.|Ouvrez {0} sur le téléphone et saisissez le jeton. Pour couper la redirection, lancez adb reverse --remove tcp:47632.|Abre {0} en el móvil e introduce el token. Para quitar la redirección, ejecuta adb reverse --remove tcp:47632.
Missing sound #{0}. Relink or remove this cue.|Sound #{0} fehlt. Neu zuordnen oder Einsatz entfernen.|Son nº {0} absent. Réassociez-le ou retirez le repère.|Falta el sonido n.º {0}. Enlázalo o quita el evento.
Remove {0}?|{0} entfernen?|Retirer {0} ?|¿Eliminar {0}?
{0} s selected|{0} s ausgewählt|{0} s sélectionnées|{0} s seleccionados
Ctrl+Alt+F1 through F{0}|Ctrl+Alt+F1 bis F{0}|Ctrl+Alt+F1 à F{0}|Ctrl+Alt+F1 a F{0}
Try tag:effect <3s, key:F8, loop:true or board:""Sound FX"". Right-click a sound to edit it or assign MIDI. Drag to reorder within a board. Favorite sounds have priority in compact view.|Probiere tag:effect <3s, key:F8, loop:true oder board:""Sound FX"". Rechtsklick öffnet Bearbeitung und MIDI. Ziehen sortiert Pads im Board. Markierte Sounds haben in der Kompaktansicht Vorrang.|Essayez tag:effect <3s, key:F8, loop:true ou board:""Sound FX"". Clic droit pour modifier ou associer le MIDI. Glissez pour réordonner. Les favoris sont prioritaires en vue compacte.|Prueba tag:effect <3s, key:F8, loop:true o board:""Sound FX"". Clic derecho para editar o asignar MIDI. Arrastra para ordenar. Los favoritos tienen prioridad en la vista compacta.
Compare the original with an offline voice-chat simulation. Playback goes to {0} only. Nothing here enables B1 or starts a scene.|Vergleiche das Original mit einer lokalen Anrufsimulation. Nur {0} spielt ab. Keine Ausgabe und keine Szene wird aktiviert.|Comparez l’original à une simulation d’appel locale. Seul {0} est utilisé. Aucun direct ni scène ne démarre.|Compara el original con una simulación local de llamada. Solo se usa {0}. No se activa la salida ni ninguna escena.
Compare the original with an offline voice-chat simulation. Playback goes to {0} only. Nothing here enables local playback or starts a scene.|Vergleiche das Original mit einer lokalen Anrufsimulation. Nur {0} spielt ab. Keine Ausgabe und keine Szene wird aktiviert.|Comparez l’original à une simulation d’appel locale. Seul {0} est utilisé. Aucun direct ni scène ne démarre.|Compara el original con una simulación local de llamada. Solo se usa {0}. No se activa la salida ni ninguna escena.
Voice lock · waiting for the voice. Speech is muted.|Stimmsperre · Stimme wird vorbereitet. Sprache ist stumm.|Verrouillage vocal · Voix en attente. Micro coupé.|Bloqueo de voz · Esperando la voz. Habla silenciada.
Choose a clip with audible samples to find similar sounds.|Wähle einen hörbaren Clip für die Ähnlichkeitssuche.|Choisissez un extrait audible pour chercher des sons similaires.|Elige un clip audible para buscar sonidos similares.
Select at least 50 ms of speech.|Wähle mindestens 50 ms Sprache.|Sélectionnez au moins 50 ms de parole.|Selecciona al menos 50 ms de voz.
Invalid audio.|Ungültiges Audio.|Audio invalide.|Audio no válido.
This recording is silent.|Die Aufnahme enthält nur Stille.|L’enregistrement est silencieux.|La grabación está en silencio.
Trim the original and playback duration to 90 seconds or less.|Kürze Original und Wiedergabe auf maximal 90 Sekunden.|Limitez l’original et la lecture à 90 secondes.|Recorta el original y la reproducción a 90 segundos.
Relink this clip first.|Ordne diesen Clip zuerst neu zu.|Réassociez d’abord l’extrait.|Vuelve a enlazar el clip primero.
Choose an installed Windows desktop recognizer.|Wähle eine installierte Windows-Spracherkennung.|Choisissez un moteur de reconnaissance Windows installé.|Elige un reconocedor de voz de Windows instalado.
Dictation timed out. Try a shorter recording.|Zeitlimit überschritten. Wähle eine kürzere Aufnahme.|Délai dépassé. Essayez un extrait plus court.|Tiempo agotado. Prueba una grabación más corta.
Windows could not recognize this audio.|Windows konnte die Sprache nicht erkennen.|Windows n’a pas reconnu cet enregistrement.|Windows no pudo reconocer el audio.
No words recognized. Try clear speech in the selected language.|Keine Wörter erkannt. Sprich deutlich in der gewählten Sprache.|Aucun mot reconnu. Parlez clairement dans la langue choisie.|No se reconocieron palabras. Habla con claridad en el idioma seleccionado.
Discover|Entdecken|Découvrir|Descubrir
Search by sound or turn a recorded phrase into searchable text. Analysis stays on this PC and runs only when you choose it.|Suche nach Klängen oder wandle Sprache in durchsuchbaren Text um. Die Analyse läuft nur auf Wunsch und lokal auf diesem PC.|Cherchez par son ou transcrivez une phrase pour la retrouver. L’analyse se fait sur ce PC uniquement à votre demande.|Busca por sonido o convierte una frase grabada en texto para buscarla. Solo se analiza en este PC cuando lo eliges.
Preview source|Quelle vorhören|Écouter la source|Escuchar fuente
Similar sounds|Ähnliche Sounds|Sons similaires|Sonidos similares
Compare the trimmed source with all boards by tone, timing and loudness changes. Playback effects and names are ignored.|Vergleiche den Zuschnitt mit allen Boards anhand von Klang, Zeitverlauf und Pegel. Wiedergabeeffekte und Namen bleiben außen vor.|Comparez l’extrait aux tableaux par timbre, rythme et volume. Les noms et les effets de lecture sont ignorés.|Compara el recorte con todos los tableros por timbre, ritmo y volumen. Se ignoran nombres y efectos de reproducción.
Find similar sounds|Ähnliche Sounds suchen|Chercher des sons similaires|Buscar sonidos similares
No analysis yet.|Noch keine Analyse.|Aucune analyse.|Sin análisis.
Offline transcript|Offline-Transkript|Transcription hors ligne|Transcripción local";
            yield return @"Checking installed Windows dictation languages…|Installierte Windows-Sprachen werden geprüft…|Détection des langues de dictée Windows…|Comprobando idiomas de dictado de Windows…
Transcribe|Transkribieren|Transcrire|Transcribir
Use up to 90 seconds of clear speech. Review the draft before saving.|Bis zu 90 Sekunden klare Sprache. Prüfe den Entwurf vor dem Speichern.|Utilisez jusqu’à 90 secondes de parole claire. Relisez le brouillon avant d’enregistrer.|Usa hasta 90 segundos de voz clara. Revisa el borrador antes de guardar.
Transcript draft|Transkriptentwurf|Brouillon de transcription|Borrador de transcripción
Saved text appears in search and goes with this pad in exported packs. Save replaces its current transcript.|Gespeicherter Text wird durchsuchbar und mit dem Pad exportiert. Speichern ersetzt das bisherige Transkript.|Le texte enregistré est indexé et exporté avec le pad. Il remplace la transcription actuelle.|El texto guardado aparece en búsquedas y se exporta con el pad. Guardar sustituye la transcripción actual.
Save transcript|Text speichern|Enregistrer le texte|Guardar texto
No desktop speech recognizer is installed. You can enter a transcript manually.|Keine Windows-Spracherkennung installiert. Du kannst Text manuell eingeben.|Aucune reconnaissance vocale installée. Saisissez une transcription manuellement.|No hay reconocedor de voz instalado. Escribe la transcripción a mano.
Windows desktop recognizer|Windows-Spracherkennung|Reconnaissance vocale Windows|Reconocedor de voz de Windows
Recognizer|Erkennung|Reconnaissance|Reconocedor
Dictation unavailable.|Diktat nicht verfügbar.|Dictée indisponible.|Dictado no disponible.
Cancelled.|Abgebrochen.|Annulé.|Cancelado.
Comparing audio…|Audio wird verglichen…|Comparaison audio…|Comparando audio…
No other audible sounds to compare.|Keine weiteren hörbaren Sounds zum Vergleich.|Aucun autre son audible à comparer.|No hay otros sonidos audibles para comparar.
This pad changed. Run the search again.|Pad geändert. Starte die Suche erneut.|Pad modifié. Relancez la recherche.|Pad modificado. Vuelve a buscar.
Replace the draft with recognized text? Saved text remains unchanged until you choose Save transcript.|Entwurf durch erkannten Text ersetzen? Die gespeicherte Fassung ändert sich erst beim Speichern.|Remplacer le brouillon par le texte reconnu ? Le texte actuel reste intact jusqu’à l’enregistrement.|¿Sustituir el borrador por el texto reconocido? El texto guardado no cambiará hasta guardar.
Recognizing the recording locally…|Lokale Spracherkennung läuft…|Reconnaissance locale en cours…|Reconocimiento local en curso…
The pad changed or could not be saved. Reopen Discover to check it.|Das Pad wurde geändert oder konnte nicht gespeichert werden. Öffne Entdecken erneut.|Pad modifié ou échec de l’enregistrement. Rouvrez Découvrir.|El pad cambió o no pudo guardarse. Abre Descubrir de nuevo.
Transcript updated. Search for any word to find this sound.|Transkript aktualisiert. Suche nach einem enthaltenen Wort.|Transcription actualisée. Cherchez un de ses mots pour retrouver le son.|Transcripción actualizada. Busca cualquier palabra para encontrar el sonido.
Invalid WAV length.|Ungültige WAV-Länge.|Durée WAV invalide.|Duración WAV no válida.
Compared {0} sounds…|{0} Sounds verglichen…|{0} sons comparés…|{0} sonidos comparados…
Closest {0} sounds|{0} ähnlichste Sounds|{0} sons les plus proches|{0} sonidos más similares
{0} match|{0} ähnlich|{0} de similarité|{0} de similitud
{0} recognized segments|{0} erkannte Abschnitte|{0} segments reconnus|{0} segmentos reconocidos
{0} mean confidence. Review before saving.|{0} mittlere Sicherheit. Vor dem Speichern prüfen.|{0} de confiance moyenne. Relisez avant d’enregistrer.|{0} de confianza media. Revisa antes de guardar.
Discard the unsaved transcript and edit {0}?|Entwurf verwerfen und {0} bearbeiten?|Abandonner le brouillon et modifier {0} ?|¿Descartar el borrador y editar {0}?
Similar sounds & transcript|Ähnliche Sounds und Text|Sons similaires et texte|Sonidos similares y texto
Discover similar sounds|Ähnliche Sounds finden|Trouver des sons similaires|Descubrir sonidos similares
Discover & transcribe|Entdecken und transkribieren|Découvrir et transcrire|Descubrir y transcribir
Stereo width|Stereobreite|Largeur stéréo|Anchura estéreo
Center · mono|Mitte · mono|Centre · mono|Centro · mono
Sides · mono|Seiten · mono|Côtés · mono|Lados · mono
Left · mono|Links · mono|Gauche · mono|Izquierda · mono
Right · mono|Rechts · mono|Droite · mono|Derecha · mono
Invert right|Rechts invertieren|Inverser la droite|Invertir derecha
Phrases · silence gaps|Phrasen · Pausen|Phrases · silences|Frases · silencios
Hits · transients|Schläge · Transienten|Impacts · transitoires|Golpes · transitorios
Width|Breite|Largeur|Anchura
Relink this sound first.|Ordne diesen Sound zuerst neu zu.|Réassociez ce son d’abord.|Vuelve a enlazar el sonido primero.
Slice detector|Schnitterkennung|Détection de coupes|Detector de cortes
Phrase|Phrase|Phrase|Frase
Hit|Schlag|Impact|Golpe
Audio region|Audiobereich|Zone audio|Región de audio
Select between one and 64 regions.|Wähle 1 bis 64 Bereiche.|Sélectionnez 1 à 64 zones.|Selecciona de 1 a 64 regiones.
The source changed. Reopen Discover before saving.|Quelle geändert. Öffne Entdecken vor dem Speichern erneut.|Source modifiée. Rouvrez Découvrir avant d’enregistrer.|La fuente cambió. Vuelve a abrir Descubrir antes de guardar.
Could not save edited pads.|Pads konnten nicht gespeichert werden.|Échec de l’enregistrement des pads.|No se pudieron guardar los pads.
Slice, isolate & tag|Teilen, isolieren & taggen|Découper, isoler et classer|Dividir, aislar y etiquetar
Analyzing the edited recording…|Aufnahme wird analysiert…|Analyse de l’enregistrement…|Analizando la grabación…
Preparing private preview…|Vorhören wird vorbereitet…|Préparation de l’écoute privée…|Preparando escucha privada…
Connect a headphone monitor to preview.|Verbinde zum Vorhören einen Kopfhörerausgang.|Connectez un casque pour l’écoute privée.|Conecta un monitor de auriculares para escuchar.
This output is nearly silent. Check the channel setting.|Ausgabe fast lautlos. Prüfe den Kanal.|Sortie presque muette. Vérifiez le canal.|Salida casi silenciosa. Comprueba el canal.
Saving new pads…|Neue Pads werden gespeichert…|Enregistrement des nouveaux pads…|Guardando pads nuevos…
Changes are applied only when you save.|Änderungen werden erst beim Speichern übernommen.|Les modifications s’appliquent à l’enregistrement.|Los cambios solo se aplican al guardar.
Left|Links|Gauche|Izquierda
Right|Rechts|Droite|Derecha
Correlation|Korrelation|Corrélation|Correlación
Mono change|Mono-Änderung|Écart mono|Cambio mono
The channels cancel in mono. Compare a single channel or invert the right side before saving.|Mono löscht Kanäle aus. Prüfe einen Kanal oder invertiere vor dem Speichern rechts.|Les canaux s’annulent en mono. Écoutez un seul canal ou inversez la droite avant d’enregistrer.|Los canales se cancelan en mono. Prueba uno solo o invierte la derecha antes de guardar.
Channel mix|Kanalmix|Mixage des canaux|Mezcla de canales
Center keeps shared audio. Sides keeps the difference. These mixes cannot separate every voice or instrument.|Mitte behält gemeinsames Audio, Seiten den Unterschied. Nicht alle Stimmen oder Instrumente lassen sich trennen.|Centre garde le signal commun, Côtés la différence. Ces mixages ne séparent pas chaque voix ou instrument.|Centro conserva el audio común y Lados la diferencia. No es posible aislar todas las voces o instrumentos.
Level each result|Jeden Clip einpegeln|Ajuster chaque niveau|Nivelar cada resultado
Leveling aims at −23 LUFS with up to 6 dB of boost. The mix applies to both the full selection and each cut.|Ziel sind −23 LUFS mit bis zu 6 dB Verstärkung. Der Mix gilt für die Auswahl und jeden Schnitt.|Cible de −23 LUFS avec 6 dB de gain maximum. Le mix s’applique à la sélection et à chaque coupe.|El objetivo es −23 LUFS con hasta 6 dB de ganancia. La mezcla afecta a la selección y a cada corte.
Save new pad|Neues Pad speichern|Créer un pad|Guardar otro pad
Suggested tags|Tag-Vorschläge|Étiquettes proposées|Etiquetas sugeridas
Reviewed tags|Geprüfte Tags|Étiquettes vérifiées|Etiquetas revisadas
Review or edit these signal descriptions. Only Save tags updates the original pad.|Prüfe die Beschreibungen. Nur Tags speichern verändert das Originalpad.|Vérifiez les descriptions. Seul Enregistrer les étiquettes modifie le pad d’origine.|Revisa las descripciones. Solo Guardar etiquetas cambia el pad original.";
            yield return @"Save tags|Tags speichern|Enregistrer les étiquettes|Guardar etiquetas
The source changed or the tags are too long. Reopen this panel.|Quelle geändert oder Tags zu lang. Öffne dieses Panel erneut.|Source modifiée ou étiquettes trop longues. Rouvrez le volet.|La fuente cambió o las etiquetas son largas. Reabre el panel.
Tags saved on the original pad.|Tags am Originalpad gespeichert.|Étiquettes enregistrées sur l’original.|Etiquetas guardadas en el pad original.
Split into pads|In Pads aufteilen|Diviser en pads|Dividir en pads
Choose a detector and suggest cuts.|Wähle eine Erkennung für Schnittvorschläge.|Choisissez un détecteur pour proposer des coupes.|Elige un detector para sugerir cortes.
Save selected|Auswahl speichern|Garder la sélection|Guardar selección
Choose Suggest cuts to update the list.|Aktualisiere die Liste mit Schnitte vorschlagen.|Actualisez avec Proposer des coupes.|Actualiza la lista con Sugerir cortes.
Minimum rise|Mindestanstieg|Hausse minimale|Subida mínima
Detector|Erkennung|Détecteur|Detector
Signal floor|Pegelgrenze|Seuil de signal|Umbral de señal
Minimum gap|Mindestpause|Intervalle minimal|Intervalo mínimo
Suggest cuts|Schnitte vorschlagen|Proposer des coupes|Sugerir cortes
Finding cuts…|Schnitte suchen…|Recherche de coupes…|Buscando cortes…
No audible cuts. Check the floor.|Keine hörbaren Schnitte. Prüfe die Pegelgrenze.|Aucune coupe audible. Vérifiez le seuil.|Sin cortes audibles. Revisa el umbral.
Review each cut before saving.|Prüfe vor dem Speichern jeden Schnitt.|Vérifiez chaque coupe avant d’enregistrer.|Revisa cada corte antes de guardar.
Back to Discover|Zurück zu Entdecken|Retour à Découvrir|Volver a Descubrir
Discard the unsaved transcript and open assisted editing?|Entwurf verwerfen und Bearbeitung öffnen?|Abandonner la transcription et ouvrir l’édition assistée ?|¿Descartar la transcripción sin guardar y abrir la edición asistida?
Find similar or transcribe|Ähnliche Sounds oder Transkript|Sons similaires ou transcription|Buscar similares o transcribir
VST3 effects|VST3-Effekte|Effets VST3|Efectos VST3
Use at most eight different fields.|Verwende maximal acht verschiedene Felder.|Utilisez huit champs différents au maximum.|Usa hasta ocho campos distintos.
Fill in {0}.|Fülle {0} aus.|Remplissez {0}.|Rellena {0}.
Use pauses up to 5 seconds and 30 seconds in total.|Pausen bis 5 Sekunden, insgesamt bis 30 Sekunden.|Pauses de 5 secondes maximum, 30 secondes au total.|Pausas de hasta 5 segundos, 30 segundos en total.
Choose a shorter phrase or a faster speaking rate.|Kürze den Text oder erhöhe das Sprechtempo.|Raccourcissez la phrase ou accélérez le débit.|Acorta el texto o aumenta la velocidad.
Insert field|Feld einfügen|Ajouter un champ|Insertar campo
Pause 0.5 s|Pause 0,5 s|Pause 0,5 s|Pausa 0,5 s
Preview goes to your monitor only. Create pad saves the sound and its filled text.|Vorhören ist nur auf dem Monitor hörbar. Pad erstellen speichert Sound und ausgefüllten Text.|Écoute sur le retour seul. Créer un pad sauvegarde le son et le texte complété.|La escucha solo va al monitor. Crear pad guarda el sonido y el texto rellenado.
Templates|Vorlagen|Modèles|Plantillas
Type {name} or another field in braces. A saved template keeps the voice and rate. Filled values stay out of the template.|Schreibe {name} oder ein anderes Feld in Klammern. Eine Vorlage speichert Stimme und Tempo, die Feldwerte bleiben leer.|Écrivez {name} ou un autre champ entre accolades. Le modèle garde la voix et le débit, sans les valeurs saisies.|Escribe {name} u otro campo entre llaves. La plantilla guarda voz y velocidad, pero omite los valores rellenados.
Delete template|Vorlage löschen|Supprimer|Borrar plantilla
Choose template|Vorlage wählen|Choisir un modèle|Elegir plantilla
Blank|Leer|Vide|En blanco
Welcome|Willkommen|Bienvenue|Bienvenida
Welcome, {name}!|Willkommen, {name}!|Bienvenue, {name} !|¡Hola, {name}!
Be right back|Gleich zurück|Je reviens|Ahora vuelvo
Back in {minutes} minutes.|In {minutes} Minuten zurück.|De retour dans {minutes} minutes.|Vuelvo en {minutes} minutos.
Save template|Vorlage speichern|Enregistrer|Guardar plantilla
Template name|Vorlagenname|Nom du modèle|Nombre de plantilla
Replace template “{0}”?|Vorlage „{0}“ ersetzen?|Remplacer le modèle « {0} » ?|¿Reemplazar la plantilla «{0}»?
Pronunciation|Aussprache|Prononciation|Pronunciación
Replace whole words or phrases in speech. Your saved transcript keeps the original spelling. These rules apply to all speech templates.|Ersetze ganze Wörter oder Sätze beim Sprechen. Das Transkript behält die Schreibweise. Regeln gelten für alle Vorlagen.|Remplacez des mots ou phrases à l’oral. Le texte garde son orthographe d’origine. Ces règles concernent tous les modèles.|Sustituye palabras o frases al hablar. La transcripción conserva la escritura original. Las reglas se aplican a todas las plantillas.
Written word|Schreibweise|Mot écrit|Palabra escrita
Say instead|Aussprache|Prononcer|Decir
Save pronunciation|Aussprache speichern|Enregistrer la prononciation|Guardar pronunciación
Enter both spellings without braces.|Gib beide Formen ohne Klammern ein.|Entrez les deux formes sans accolades.|Escribe ambas formas sin llaves.
Remove a rule before adding another.|Entferne vor dem Hinzufügen eine Regel.|Supprimez une règle avant d’en ajouter une.|Quita una regla antes de añadir otra.
VST3 effect|VST3-Effekt|Effet VST3|Efecto VST3
Render a new stereo pad offline. Your live microphone and original sound stay unchanged.|Erstelle offline ein neues Stereo-Pad. Live-Mikrofon und Originalsound bleiben unverändert.|Créez un pad stéréo hors ligne. Le micro en direct et le son d’origine restent intacts.|Genera un pad estéreo sin conexión. El micrófono en directo y el sonido original no cambian.
RelayVst.exe is missing. Install the offline effect worker next to Relay.|RelayVst.exe fehlt. Installiere das Effektmodul neben Relay.|RelayVst.exe absent. Installez le module d’effets à côté de Relay.|Falta RelayVst.exe. Instala el módulo de efectos junto a Relay.
Choose trusted VST3…|VST3 auswählen…|Choisir un VST3…|Elegir VST3…
Choose an installed Windows x64 stereo effect. Relay uses a separate process with your Windows permissions. Only run effects you trust.|Wähle einen installierten Windows-x64-Stereo-Effekt. Relay startet ihn separat mit deinen Windows-Rechten. Nutze nur vertrauenswürdige Effekte.|Choisissez un effet stéréo Windows x64 installé. Relay le lance séparément avec vos droits Windows. Utilisez uniquement des effets fiables.|Elige un efecto estéreo instalado para Windows x64. Relay lo ejecuta aparte con tus permisos de Windows. Usa solo efectos de confianza.
Effect|Effekt|Effet|Efecto
Cancelled. Your original pad is unchanged.|Abgebrochen. Originalpad unverändert.|Annulé. Le pad initial reste intact.|Cancelado. El pad original no cambió.
Effect mix|Effektanteil|Dosage de l’effet|Mezcla del efecto
Extra tail|Nachklang|Fin supplémentaire|Cola adicional
If a .vst3 opens as a folder, choose the module inside Contents → x86_64-win. Rendered audio including the tail must fit 128 MiB, about 349 seconds.|Öffnet sich .vst3 als Ordner, wähle das Modul in Contents → x86_64-win. Mit Nachklang maximal 128 MiB, etwa 349 Sekunden.|Si .vst3 est un dossier, choisissez le module dans Contents → x86_64-win. Sortie totale limitée à 128 Mio, environ 349 secondes.|Si .vst3 es una carpeta, elige el módulo en Contents → x86_64-win. El audio con cola debe caber en 128 MiB, unos 349 segundos.
Choose a trusted VST3 effect|Vertrauenswürdigen VST3-Effekt wählen|Choisir un effet VST3 fiable|Elegir un efecto VST3 de confianza
Checking stereo support…|Stereo wird geprüft…|Vérification stéréo…|Verificando estéreo…
Choose a mix and tail, then render. Playback starts only on request.|Wähle Anteil und Nachklang, dann rendere. Keine automatische Wiedergabe.|Réglez le mix et la fin, puis générez. Aucune lecture automatique.|Elige la mezcla y la cola y luego procesa. No hay reproducción automática.
Effect controls|Effektregler|Commandes de l’effet|Controles del efecto
Normalized values from the effect. Each render starts with fresh state.|Normierte Werte des Effekts. Jeder Durchlauf startet neu.|Valeurs normalisées de l’effet. Chaque rendu repart à zéro.|Valores normalizados del efecto. Cada proceso se inicia de cero.
Reset effect controls|Effektregler zurücksetzen|Réinitialiser les paramètres|Restablecer controles
Rendering in the effect process…|Effekt wird berechnet…|Traitement de l’effet…|Procesando el efecto…
Output reached full scale. Reduce gain or effect mix if the result sounds distorted.|Vollaussteuerung erreicht. Bei Verzerrung Pegel oder Effektanteil reduzieren.|Niveau maximal atteint. Réduisez le gain ou le dosage en cas de distorsion.|Se alcanzó el nivel máximo. Si hay distorsión, baja la ganancia o la mezcla.
The effect process could not start.|Effektprozess konnte nicht starten.|Impossible de lancer l’effet.|No se pudo iniciar el efecto.
The effect stopped responding. Relay closed the effect process.|Effekt antwortet nicht. Relay hat den Prozess beendet.|L’effet ne répond plus. Relay a fermé son processus.|El efecto dejó de responder. Relay cerró el proceso.";
            yield return @"This module could not load. Choose an installed Windows x64 VST3.|Modul konnte nicht geladen werden. Wähle ein Windows-x64-VST3.|Module non chargé. Choisissez un VST3 Windows x64.|No se pudo cargar el módulo. Elige un VST3 para Windows x64.
Choose a stereo audio effect with one input, one output and 32-bit offline processing.|Wähle einen Stereo-Effekt mit einem Eingang, einem Ausgang und 32-Bit-Offline-Verarbeitung.|Choisissez un effet stéréo à une entrée et une sortie avec traitement hors ligne 32 bits.|Elige un efecto estéreo con una entrada, una salida y procesado de 32 bits sin conexión.
The effect could not read or write the temporary audio. Check free disk space.|Fehler bei temporären Dateien. Prüfe den freien Speicherplatz.|Impossible de traiter les fichiers temporaires. Vérifiez l’espace libre.|Error con el audio temporal. Comprueba el espacio libre.
The effect rejected offline processing.|Effekt lehnt Offline-Verarbeitung ab.|L’effet refuse le traitement hors ligne.|El efecto rechazó el procesado sin conexión.
The effect produced invalid audio. No sound was saved.|Effekt lieferte ungültiges Audio. Nichts gespeichert.|Sortie invalide. Aucun son enregistré.|Audio del efecto no válido. No se guardó nada.
The effect changed its latency or requested over ten seconds of delay.|Effekt änderte die Latenz oder verlangte über zehn Sekunden Verzögerung.|L’effet a changé de latence ou demandé plus de dix secondes.|El efecto cambió su latencia o pidió más de diez segundos.
The effect process stopped unexpectedly. Your original pad is unchanged.|Effektprozess unerwartet beendet. Originalpad unverändert.|Arrêt inattendu de l’effet. Pad original intact.|El efecto se detuvo de forma inesperada. Pad original sin cambios.
Choose a local .vst3 module.|Wähle ein lokales .vst3-Modul.|Choisissez un module .vst3 local.|Elige un módulo .vst3 local.
The selected module is missing.|Ausgewähltes Modul fehlt.|Module sélectionné absent.|Falta el módulo seleccionado.
Missing or invalid effect metadata.|Effekt-Metadaten fehlen oder sind ungültig.|Métadonnées d’effet absentes ou invalides.|Metadatos del efecto ausentes o no válidos.
Invalid parameter list.|Ungültige Parameterliste.|Liste de paramètres invalide.|Lista de parámetros no válida.
Invalid effect header.|Ungültiger Effekt-Header.|En-tête d’effet invalide.|Cabecera de efecto no válida.
Invalid effect parameter.|Ungültiger Effektparameter.|Paramètre d’effet invalide.|Parámetro de efecto no válido.
The effect returned incomplete audio.|Unvollständige Audioausgabe.|Sortie audio incomplète.|Audio incompleto.
Trim the pad or reduce the tail to fit 128 MiB of stereo audio.|Kürze das Pad oder den Nachklang auf maximal 128 MiB Stereo.|Raccourcissez le pad ou la fin pour rester sous 128 Mio stéréo.|Recorta el pad o la cola para no superar los 128 MiB estéreo.
The effect parameter is out of range.|Effektparameter außerhalb des Bereichs.|Paramètre d’effet hors limites.|Parámetro de efecto fuera de rango.
The effect changed. Select and inspect it again.|Effekt geändert. Wähle und prüfe ihn erneut.|Effet modifié. Choisissez-le et vérifiez-le à nouveau.|El efecto cambió. Selecciónalo y compruébalo otra vez.
The effect produced invalid samples.|Effekt lieferte ungültige Samples.|Échantillons d’effet invalides.|Muestras de efecto no válidas.
Run this effect with your Windows permissions?|Diesen Effekt mit deinen Windows-Rechten ausführen?|Exécuter cet effet avec vos droits Windows ?|¿Ejecutar este efecto con tus permisos de Windows?
{0} samples compensated|{0} Samples kompensiert|{0} échantillons compensés|{0} muestras compensadas";
        }
    }
}
