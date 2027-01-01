# Relay einrichten

Mit Relay kannst du Sounds über dein Mikrofon abspielen und deine Stimme verändern. Zum Ausprobieren reichen Kopfhörer. Für den Sprachchat brauchst du Voicemeeter Potato oder ein virtuelles Audiokabel.

[Download für Windows 11 x64](https://github.com/Slulisee/Relay/releases/tag/v0.11.0) · [Handbuch auf Englisch](Handbook.md) · [Zurück zur Übersicht](../README.md)

## Installation

1. Lade unter **Assets** die Datei **RelaySetup.exe** und die Prüfsummen **SHA256SUMS.txt** herunter. Diese Vorabversion ist unsigniert. Öffne PowerShell im Downloadordner und vergleiche die Ausgabe von `Get-FileHash .\RelaySetup.exe` mit der Zeile für den Installer.
2. Öffne die EXE und wähle **Relay installieren**. Alternativ kannst du **Relay-Windows-x64.zip** vollständig entpacken und **Relay.exe** starten. Beide Varianten speichern deine Bibliothek unter `%LOCALAPPDATA%\Relay`.
3. Über das Reglersymbol oben rechts gelangst du zu **Preferences → Appearance & language → Language → Deutsch**. Unter **Einstellungen → Design & Sprache** kannst du auch Farben, Pad-Größe und Bewegungen anpassen. Standardmäßig zeichnet Relay die Oberfläche ohne GPU, um Arbeitsspeicher zu sparen. Mit **GPU nach Neustart** kannst du die Hardwarebeschleunigung einschalten. Beende Relay dafür über das Symbol im Infobereich und öffne es erneut.

## Kurze Sounds präzise starten

Unter **Szenen → Neue Szene → Audiotakt** steuert die Audio-Engine die Einsätze, Blenden und Stopps. Klicke auf eine Marke zum Bearbeiten. Im Zeitfeld verschieben ↑ und ↓ den Start um 1 ms, mit Umschalt um 10 ms. Für lange Dateien, Stimmwechsel und Sounds mit Wartezeit bleibt der Audiotakt aus. [Beispiel mit Bild](Scenes.md#keep-short-cues-in-time)

## Erst mal nur auf dem Kopfhörer

Öffne **Audio einrichten → Windows-Audio**. Wähle dein Mikrofon und bei **Monitor · A1** den Kopfhörer. Lass **Sendeausgang · B1** auf **Keine Ausgabe · nur lokal**. Klicke unten auf **Verbinden**. Das Kopfhörersymbol auf „Glass ping“ spielt den Ton lokal ab. Mit **Lokal an** kannst du die Pads direkt spielen.

## Im Sprachchat

| Dein Aufbau | In Relay | In Discord, OBS oder im Spiel |
|---|---|---|
| Voicemeeter Potato | Hardware-Eingang 1 ist das einzige Signal auf B1. A1 führt zum Kopfhörer. Wähle Potato und **Verbinden**. | Mikrofon **Voicemeeter Out B1** |
| Ohne Voicemeeter | Installiere bei Bedarf [VB-CABLE](https://vb-audio.com/Cable/) separat. Wähle Windows-Audio, dein echtes Mikrofon, den Kopfhörer und **CABLE Input** als Sendeausgang. | Mikrofon **CABLE Output** |

Beende zuerst Anrufe und Streams. Lass die Live-Ausgabe aus und wähle **Mikrofon prüfen**. Schließe die Prüfung vor dem Aktivieren der Ausgabe ab. Bleib zwei Sekunden still und sprich dann vier Sekunden lang. Wähle je nach Pegel **Mikro links** oder **Mikro rechts** und bestätige mit **Route anwenden**. Wenn du allein testest, klicke auf **B1 aktivieren** oder **Senden**. Probiere im **Stimmstudio** den Effekt **Funk**. **Klar** stellt die Originalstimme wieder her.

Zeigen beide Kanäle dasselbe Mikrofonsignal, wähle **Mikro links**. Bei einer Warnung vor Gegenphase verwende nur einen Eingang. Nach einem Mikrofonwechsel prüfst du den Kanal erneut. Unter **B1 prüfen** siehst du auch den Windows-Eingangspegel.

**Alles stoppen** beendet die Sounds. Das Mikrofon kann weiterhin zu hören sein. Für eine sichere Stummschaltung nutze den Schalter am Mikrofon oder den B1-Master in Potato. Eine Aufnahme des Desktops kann auch die Vorschau erfassen.

## Tastatur in Relay 0.11.0

Drücke **Strg+K**, tippe einen Suchbegriff ein und drücke **↓**. Mit **Pos1** und **Ende** erreichst du das erste und letzte Pad. **Bild ↑** und **Bild ↓** blättern seitenweise. Wenn du auf der Kopfhörertaste startest, bleibst du beim Vorhören. Ist die Taste ganz aus dem Blick gerollt, holt der erste Druck auf die Eingabe- oder Leertaste sie lautlos zurück.

In niedrigen Fenstern findest du **Speichern** am Ende des Editors und das **Stimmstudio** über **…** neben dem Boardnamen. Schlägt das Speichern fehl, bleibt die zuletzt gespeicherte Version deiner Szene, Setliste oder Stimme erhalten.

Ist die Bibliothek gesperrt, warte kurz und speichere erneut. Schlägt das Speichern einer Aussprache fehl, bleiben beide Eingaben im geöffneten Fenster erhalten. Ein fehlgeschlagener Versuch, die Ordnerüberwachung zu beenden, ändert die Überwachung auch beim nächsten Speichern nicht.

## Schnellwahl auf dem Handy

Tippe nach dem Koppeln auf **Schnellwahl**. Wähle bis zu sechs Sounds aus und tippe auf **Fertig**. Die Auswahl ist lautlos und funktioniert auch bei inaktiver Ausgabe. Mit dem Stift kannst du einzelne Plätze neu belegen. **Alle Sounds** öffnet die Bibliothek. Beim Trennen oder Neuladen wird die Schnellwahl gelöscht.

## Relay 0.9.9

Öffne das **Stimmlabor**, wähle eine Aufnahme und ändere die Tonhöhe. Der erste Vergleich verwendet den Live-Effekt. Bei der bearbeiteten Stimme hörst du auch das für andere Stimmen aktivierte Rack. Für einen gespeicherten Clip ohne Rack kannst du **Präzise Tonhöhe** einschalten und erneut rendern.

## Eine Setliste per Handy steuern

Starte die Setliste am PC. Auf dem Handy siehst du den aktuellen und den nächsten Titel. **Weiter** überspringt einen Titel. **Ausklang** wechselt zum Outro oder beendet die Liste, wenn es kein Outro gibt. **Set stoppen** beendet nur die Setliste. Bei **Nur Kopfhörer** hörst nur du die Wiedergabe. Überprüfe vor dem Senden, ob **B1 aktiv** angezeigt wird.

## Relay 0.9.8

Unter **Audio einrichten → Signalprüfung → Pad-Reaktion** siehst du die Zeit vom Auslösen am PC bis zum ersten berechneten Audioblock. Nach 20 direkten Starts erscheint p95. Die letzten 100 Starts zählen. Mit **Pad-Zeiten zurücksetzen** beginnt eine neue Messung. Kopfhörer-Vorschau, Funkstrecke, Gerät und Chat zählen nicht mit. Wenn du ein noch ladendes Pad ersetzt, drücke es erneut, um die neue Version zu starten.

## Relay 0.9.7

Öffne nach einem Fehler **Import prüfen**. Der Ordner unter dem Dateinamen hilft dir bei gleichnamigen Sounds. Der runde Pfeil versucht es mit einer Datei erneut. Über die Lupe wählst du eine andere Datei. **Erneut versuchen** lädt nur die fehlgeschlagenen Einträge. Bereits importierte Pads bleiben erhalten.

## Relay 0.9.6

Ziehe WAV, AIFF, MP3, FLAC, Ogg Vorbis oder Opus direkt auf dein Board. Für diese Formate und die Opus-Vorschau brauchst du kein FFmpeg. Für Videos kann es weiterhin helfen. Startet ein älteres MP3-Pad zu spät, importiere die Originaldatei erneut und vergleiche beide Pads über Kopfhörer. Die gespeicherten Pads bleiben unverändert.

## Relay 0.9.5

Mit **Abbrechen** oder **Esc** kannst du das Installationsfenster vor dem Start schließen. Vor einem Wechsel des Bibliotheksformats legt Relay eine Kopie der Datenbank im Ordner `Backups` an. Sichere Audiodateien separat.

## Relay 0.9.4 · Stimme neu starten

**Sprache stumm** bedeutet, dass Relay die Sprache zurückhält. Pads können weiterhin zu hören sein. Warte kurz. Bleibt die Stimme stumm, wähle im Sprachstudio **Stimme neu starten** oder auf dem Handy erneut die gewünschte Stimme. Wähle **Clean** nur, wenn du deine normale Stimme senden willst.

## Relay 0.9.3 · Soundcheck

Öffne nach dem Verbinden **F1 → Soundcheck**. Verlasse Anrufe, lass die Ausgabe aus und stelle den Kopfhörer leiser. **Hörtest starten** spielt drei leise Töne nur im Kopfhörermix ab, von links über die Mitte nach rechts. Potato kann das Mikrofon weiterhin direkt an B1 senden.

Wähle **Mikrofon prüfen**. Bleib zwei Sekunden still und sprich vier Sekunden lang. Passt der Vorschlag, klicke auf **Linkes Mikro wählen** oder **Rechtes Mikro wählen**. Die Ausgabe bleibt aus. Bei unklaren Werten oder nach einem Gerätewechsel prüfst du erneut. Relay speichert dabei keine Sprache.

## Relay 0.9.2 · Meine Klangfarben

1. Lass die Live-Ausgabe ausgeschaltet und öffne **Stimmstudio → Meine Klangfarben**. Oben siehst du das aktive Profil für **Mein Klang**. Möchtest du ein ungespeichertes Profil behalten, wähle **Kopie speichern**, gib einen Namen ein und klicke auf **Speichern**.
2. Wähle **Mein Klang trainieren**. Nutze zwei verschiedene Aufnahmen desselben Satzes von jeweils 3–120 Sekunden, deine eigene Stimme und eine Referenz, die du verwenden darfst. Klicke auf **Lokal trainieren**. Eine vorhandene Datei mit der Endung `.rvcprofile` lädst du über **Profil importieren**. Beides ersetzt das aktive Profil. Speichere das Ergebnis als benannte Kopie.
3. Verbinde den Kopfhörer als Monitor. Markiere eine gespeicherte Klangfarbe und wähle **Vorhören**. Suche ein Sprach-Pad von 0,4 bis 60 Sekunden nach Name oder `#ID`. Wähle das Pad und klicke auf **Vorhören**. Mit **Vorhören beenden** stoppst du die Wiedergabe. Das aktive Profil bleibt unverändert.
4. **Aktivieren** legt das Profil für **Mein Klang** fest. Die Ausgabe bleibt aus. Ist die Ausgabe bereits aktiv, ändert **Live nutzen** nach deiner Bestätigung die Stimme, die andere hören. Prüfe nach einem Wechsel die aktuelle Stimme. **Exportieren** sichert die markierte Kopie. **Entfernen** löscht nach Bestätigung nur die gespeicherte Kopie.

[Bilder und Anleitung auf Englisch](Handbook.md#my-timbres)

## Handy-Steuerung

Die Steuerung ist beim Start aus. Nutze sie nur in einem vertrauenswürdigen privaten Netz. Handy und PC müssen im selben IPv4-Subnetz sein. Das Handy verbindet sich per WLAN, der PC per WLAN oder Netzwerkkabel. Die Tests liefen mit einer Simulation. Echte Android- und iOS-Geräte wurden noch nicht geprüft.

1. Lass die Ausgabe aus. Öffne am PC **Einstellungen → Fernsteuerung → Handy koppeln** oder das Handysymbol oben. Wähle die passende PC-Adresse und **Kopplung starten**. Relay nutzt für diese Sitzung lokal HTTPS auf TCP-Port **47633**. Die Firewall bleibt unverändert. Richte keine Portfreigabe ins Internet ein.
2. Scanne den QR-Code am eigenen PC oder gib die HTTPS-Adresse im Handy-Browser ein. Relay erstellt für jede Sitzung ein selbstsigniertes TLS-Zertifikat. Öffne im Browser die Zertifikatsdetails und vergleiche **alle 64 Zeichen des SHA-256-Fingerabdrucks** mit den beiden Zeilen auf dem PC. **Kannst du die Angaben nicht prüfen, blockiert der Browser die Verbindung oder weicht ein Zeichen ab, wähle Kopplung abbrechen.** Installiere kein Stammzertifikat und schalte keine Schutzfunktion aus.
3. Stimmen alle Zeichen überein, wähle am PC **Code anzeigen**. Gib die acht Ziffern auf dem Handy ein und tippe auf **Verbinden**. Nach zwei Minuten oder fünf Fehlversuchen musst du neu koppeln. Halte den Code aus Streams und Bildschirmfreigaben heraus.
4. Das Handy kann Pad-Namen lesen und suchen. Bei aktiver Ausgabe kannst du Sounds starten und mit bestätigtem Mikrofonkanal die Stimme wechseln. Im Modus „Nur Pads“ ist der Stimmwechsel gesperrt. **Stoppen** beendet Sounds, **Stumm** schaltet die Relay-Ausgabe stumm. Nur der PC kann die Ausgabe aktivieren oder die Stummschaltung aufheben.

Pro Sitzung hat ein Handy Zugriff. Zum Beenden wähle am PC **Zugriff widerrufen**. Das Schließen des Bereichs lässt die Verbindung bestehen. Sie endet nach zwei Minuten ohne Kontakt, spätestens nach acht Stunden oder beim Beenden von Relay.

Für den PC-Browser, Stream Deck oder Android über USB bleibt **Fernsteuerung → Dieser PC und USB → Brücke starten** separat verfügbar. Die lokale Brücke verwendet Port **47632** und ein eigenes Sitzungstoken. **Brücke stoppen** beendet den WLAN-Zugriff nicht. [Kopplung mit Bildern](Handbook.md#phone-remote) · [USB-Anleitung auf Englisch](Remote.md)

## Nach einem Absturz

**Schalte zuerst das Mikrofon direkt am Gerät stumm.** Beende Anrufe und Streams. Wenn auch die Audio-Engine ausfällt oder Potato neu startet, kann dein Mikrofon wieder ungefiltert auf B1 zu hören sein.

War in Potato die Ausgabe auf B1 aktiv, waren nur Pads freigeschaltet oder war **App stumm** eingeschaltet, hält die weiterlaufende Audio-Engine B1 stumm, solange Potato gültige Audiodaten liefert.

1. Öffne dieselbe Relay-Installation erneut. Wähle **Audio einrichten → Stumm wiederherstellen**. Bei einem Fehler prüfe das bisherige Mikrofon auf Kanal 1, die B1-Zuweisung und den Kopfhörer auf A1. Lass das Mikrofon am Gerät stumm und versuche es erneut.
2. Willst du die Verbindung stattdessen lösen, wähle **Audio einrichten → Trennen** und bestätige. Das geht auch bei fehlerhafter Route. Das Originalmikrofon kann sofort wieder hörbar sein.
3. Nach erfolgreicher Wiederherstellung bleibt **App stumm** aktiv. Mit **Ton an** kann deine Stimme wieder auf B1 gelangen. Prüfe den Kanal ohne Zuhörer. Erst **B1 aktivieren** schaltet die Pads und Effekte wieder frei.

War die B1-Ausgabe in Relay deaktiviert und **App stumm** aus, trennt Relay die Verbindung. Bei **Windows-Audio** schließt Relay die Audiostreams. Prüfe die Geräte und wähle **Verbinden**. [Ausführliche Anleitung auf Englisch](Handbook.md#recover-after-a-desktop-crash)

## Relay 0.9.0 · Die letzten Sekunden einer App aufnehmen

1. Verbinde Relay mit **Windows-Audio** oder **Voicemeeter Potato**. Die Live-Ausgabe kann aus bleiben. Wähle **Aufnahme → Mikro → Sofortrückschau → Aus**.
2. Öffne **App-Rückblick → App auswählen…**. Prüfe den Namen und die Prozessnummer (PID). Die Aufnahme erfasst auch Unterprozesse, im Browser also eventuell mehrere Tabs.
3. Wähle **5 s**, **15 s** oder **30 s** und klicke auf **App-Rückblick starten**. Relay behält die letzten Sekunden im Arbeitsspeicher. Auch bei geschlossenem Bedienfeld läuft die Aufnahme weiter.
4. Klicke auf das rote Aufnahmesymbol oder mit der rechten Maustaste auf das Relay-Symbol im Infobereich. **Stoppen & prüfen** öffnet den Ausschnitt. Erst **Auswahl speichern** legt ein Pad an. **Stoppen & löschen** verwirft die Aufnahme.

Bei aktivem **App-Rückblick** beendet das Kürzel **Letzte Sekunden sichern** die Aufnahme und öffnet die Prüfung. Für die Sofortrückschau des Mikrofons gilt die Einstellung **Vor dem Speichern prüfen**.

Für eine einzelne Aufnahme wähle **App → App aufnehmen**. Der Rückblick startet bei einem erneuten Öffnen von Relay nie von selbst.

## Relay 0.8.9 · Nur den Ausschnitt teilen

1. Wähle im Menü des Boards oder eines einzelnen Pads **Paket exportieren…**. Für mehrere Pads markiere sie mit Strg+Klick und wähle **Bearbeiten → Paket exportieren…**.
2. **Kopie teilen** ist vorausgewählt. Jeder bearbeitete Ausschnitt kommt einmal ins Paket, ohne Transkripte, Tags oder verknüpfte Aktionen. Die Pads heißen `Sound 001`, `Sound 002` usw. Mit **Pad-Namen behalten** übernimmst du ihre bisherigen Namen.
3. Hör die Ausschnitte über das Kopfhörersymbol an und wähle **Kopie speichern…**.

**Bearbeitbar** enthält die vollständigen Aufnahmen samt weggeschnittenen Teilen, Originalnamen, Transkripten und Tags. Auch Pakete aus 0.8.8 enthalten die vollständigen Aufnahmen.

Bei sehr feinen Schnitten konnte 0.8.8 im WAV einen früheren Ausschnitt oder die ganze Aufnahme speichern. 0.8.9 verwendet die aktuellen Schnittgrenzen und lehnt leere Ausschnitte ab. Exportiere ältere WAV-Dateien vor dem Teilen erneut und hör sie durch.

## Relay 0.8.8 · Pads bei stummem Mikrofon in Potato

1. **Nur vorhören.** Schalte in Potato nur den Mikrofonkanal 1 stumm. Lass die Zuordnung zu B1 bestehen und die Master A1 und B1 eingeschaltet. Warte in Relay auf **Mikrofonkanal stumm**. Über das Kopfhörersymbol am Pad hörst du den Sound auf A1. Die Vorschau geht nicht an B1.
2. **Pads für B1 freigeben.** Klicke beim ersten Mal auf **Nur Vorhören**. Damit öffnest du **Audio einrichten**. Aktiviere unter **Voicemeeter Potato** die Option **Pads bei stummem Kanal 1** und bestätige. Damit sendest du noch nichts.
3. **Sounds senden.** Klicke im Hauptfenster auf **Pads aktivieren**. Sobald **B1 · Nur Pads** erscheint, drücke das gewünschte Pad. Frühere Sounds starten nicht erneut. Stimmwechsel und Szenen bleiben gesperrt.
4. **Zum Mikrofon zurückkehren.** Klicke auf **Pads deaktivieren** und warte auf **App stumm**. Wenn du wieder sprechen möchtest, schalte Kanal 1 in Potato ein und wähle in Relay **Ton an**. Das unveränderte Mikrofon kann jetzt schon auf B1 zu hören sein. Für Pads und Stimmeffekte wählst du erneut **B1 aktivieren**.

Relay erkennt Änderungen erst bei der nächsten Abfrage. Fällt die Audioverbindung aus, kann dein Mikrofon wieder auf B1 zu hören sein. Schalte für vertrauliche Gespräche das Mikrofon direkt am Gerät stumm. Der B1-Master in Potato schaltet auch die Pads stumm.

## Stoppen und stummschalten

Aktiviere bei Bedarf unter **Hotkeys** die globalen Kürzel. **Strg+Umschalt+F10** stoppt Sounds und behält die gewählte Stimme bei. **Strg+Umschalt+F11** schaltet die Ausgabe stumm. Warte vor dem nächsten Tastendruck auf die Bestätigung. Nach dem Entstummen bleiben die Pads deaktiviert. Diese beiden globalen Tastaturkürzel reagieren auch, wenn der Editor beschäftigt ist.

Gelöschte Pads behalten ihre Nummer für alte Verweise. Prüfe nach einem Update fehlende Szenensounds und externe Tasten, besonders am Stream Deck.

## Beim Spielen

- Mit **Strg+K** suchen, mit den Pfeiltasten auswählen, mit der **Leertaste** vorhören und mit **Eingabe** senden.
- **F2** öffnet den Editor. **Strg+M** schaltet die kompakte Ansicht ein oder aus.
- Bei doppelter Stimme deaktiviere **Mithören** oder das direkte Monitoring am Interface. Bei `0x8889000A` kann ein anderes Programm den Kopfhörer exklusiv belegen.
- Vor einem Update Relay im Infobereich beenden und die Bibliothek sichern. Die Deinstallation über Windows lässt die persönlichen Dateien erhalten.


## Relay 0.3

Unter **F1 → Handbuch durchsuchen** findest du die Anleitungen auch offline. **Strg+J** öffnet die Wiedergabe. Über das Pad-Menü schneidest du in [Clip Studio](ClipStudio.md) eine Kopie. Im [Stimmrack](Rack.md) kannst du zwei Varianten vergleichen. In den Hotkeys lassen sich Maustaste 4 und 5 belegen. Windows reserviert F12. Verwende nach einem Update für die unveränderte Stimme etwa **Strg+Umschalt+F9**.

## Relay 0.2

**B1 prüfen** zeigt aktive Aufnahmesitzungen ohne Testton. Unter **Bibliothek** kannst du Suchanfragen speichern, lokale Ordner überwachen und eine private ZIP-Sicherung anlegen. Mit **Stimmlabor** vergleichst du eine Aufnahme vor dem Senden.

**Sprachreferenz** misst den Mikrofonpegel zehn Sekunden lang. Nach dem Speichern kannst du den Pegel einzelner Pads daran ausrichten. Teste in einer privaten Sitzung.

## Relay 0.4

Unter **Signalprüfung** in den Audioeinstellungen kannst du Pegel und die Verarbeitungszeit prüfen. Lass die Live-Ausgabe beim Test aus. Über das Menü eines Sounds kannst du **Spuren trennen**. Für Töne und Percussion brauchst du kein zusätzliches Modell. Im Sprachstudio gibt es einen **Hörtest** für eigene Aufnahmen.

## Relay 0.5

Öffne **Audio einrichten → Mix prüfen**. Mit **Relay-Mix** nimmst du Stimme und Sounds vor dem Ausgangsregler auf. Der **B1-Empfang** prüft bei Potato zusätzlich das Signal in Windows. Verlasse zuerst alle Anrufe. Deaktiviere die Ausgabe vor dem Anhören. Die Prüfung erstellt keinen neuen Sound.

## Relay 0.6

Wähle mehrere Sounds aus und öffne **Bearbeiten → Pegel angleichen**. Lass die Live-Ausgabe aus und wähle **Sounds messen**. Vergleiche A und B über Kopfhörer. Entferne das Häkchen neben Änderungen, die du nicht möchtest. Mit **Pegel übernehmen** speicherst du die Auswahl. Strg+Z macht den gesamten Schritt rückgängig.

## Stimme, Aufnahme und Sicherung

- Beende zuerst alle Anrufe. Verbinde die Kopfhörer, wähle den Mikrofonkanal und lass die Ausgabe aus. Unter **Stimmstudio → Stimme ausprobieren** kannst du **3 Sekunden aufnehmen** und denselben Satz mit verschiedenen Stimmen hören. Beim Schließen wird er verworfen. Potato kann das unveränderte Mikrofon weiterhin an B1 senden.
- Aktiviere unter **Aufnahme → Mikro** oder **Aufnahme → App** die Option **Vor dem Speichern prüfen**. Wähle den gewünschten Bereich und drücke **Auswahl speichern**.
- Fehlen Sounds, öffne **Bibliothek → Audio wiederherstellen**. Wähle eine Sicherung oder ein Board-Paket. Relay ergänzt nur passende fehlende Dateien und behält deine aktuellen Einstellungen.

## Ansagen in Szenen

Starte mit **Sound abspielen** einen Loop. Wähle **Pegel ändern**, denselben Sound, 50 % und 350 ms. Mit **Sound abspielen → Sprachvorlage nutzen** kannst du eine Ansage ausfüllen und **Vorhören** wählen. **Ansage einfügen** speichert auch ein Pad mit dem ausgefüllten Text. Speichere die Szene separat. Eine zweite Pegeländerung auf 100 % stellt die ursprüngliche Lautstärke wieder her.

## Kurz sprechen und Sounds vorbereiten

- Aktiviere im **Stimmstudio** die Option **Stimmtasten halten**. Halte eine Stimme mit der Maus, der Leertaste oder der Eingabetaste. Beim Loslassen kehrst du zur vorherigen Stimme zurück.
- Wenn im Chat der Anfang fehlt, öffne **Einstellungen → Sprechtaste**. Probiere 150 ms **Pad-Verzögerung**. Übe bei deaktivierter Ausgabe mit der Leertaste. Drücke im Spiel deine eigene Sprechtaste.
- Wähle **Sounds prüfen** bei einer gespeicherten Szene oder Setliste. Mit **Bereithalten** fügst du alle Varianten und den Abschlusston zur Liste hinzu.

## Sounds bereithalten

Öffne am Pad **… → Bereithalten**. Unter **Einstellungen → Bibliothek → Startbereite Sounds** siehst du, was geladen ist. Ein ausgefüllter Punkt bedeutet, dass der Anfang im Speicher liegt. Bei langen Sounds liest Relay den Rest während der Wiedergabe. Mit × entfernst du den Eintrag aus der Liste. Der Sound bleibt erhalten.

## Neu in Relay 0.8

- Speichere eine Szene und nimm unter **Stimme ausprobieren** einen Satz auf. Lass die Ausgabe aus. Öffne **Szenenmix** und wähle **Szene anhören**. Bei einer gehaltenen Szene stellst du mit **Loslassen bei** ein, wann der Abschlusston erklingt.
- **Zufallsauswahl** wählt einen von zwei bis zwölf Sounds. **Hinweis anzeigen** blendet zur gewünschten Zeit eine kurze Zeile in Relay ein.
- Aktiviere in der **Signalprüfung** die Option **Spitzen 1 s halten**, um kurze Sounds zu erkennen.

## Neu in Relay 0.7

- Öffne mit F2 einen Sound. Vergleiche das Original mit **B · Bearbeitet** bei gleicher Lautheit über Kopfhörer.
- Unter **Signalprüfung → Mixerpegel** siehst du Mikrofon, Pads, Mix und Kopfhörer getrennt.
- Aktiviere in einer Szene **Gedrückt halten** und wähle **Ton beim Loslassen**. Stopp und Stummschalten unterdrücken den Abschlusston.
- Weise unter **Kürzel** einem Spiel ein Board zu. **Bei App-Profilen pausieren** verschiebt Hintergrundaufgaben, solange das Spiel im Vordergrund ist.
