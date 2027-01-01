# Gmmk3Tool

[English](README.md) | **Deutsch**

Kommandozeilenprogramm für die **GMMK 3 100 % ISO wired** (`342D:E3D1`). Es spricht direkt mit der Tastatur, ohne Glorious CORE. Du
kannst damit

- die Tastatur, ihre LEDs und ihre Schnittstellen ansehen
- Farben live anzeigen oder für jede Taste eine Farbe speichern
- ein Profil aktivieren, die Helligkeit wiederherstellen und die Standby-Zeiten einstellen
- die Firmware sichern und retten, wenn die Tastatur nicht mehr startet

**Inhalt:** [Start](#start) | [Sicherheit](#sicherheit-und-flash-abnutzung) | [`list`](#list) | [`scan`](#scan) | [`layout`](#layout) |
[`direct`](#direct) | [`perkey`](#perkey) | [`commit`](#commit) | [`restore`](#restore) | [`standby`](#standby) |
[`dfu-info`](#dfu-info) | [`dfu-read`](#dfu-read) | [`dfu-write`](#dfu-write) | [für Entwickler](#für-entwickler) |
[Exit-Codes](#exit-codes)

## Start

Du brauchst Windows 11 und das [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). Administratorrechte sind nicht nötig.
Führe das im Hauptordner des Repositorys aus:

```powershell
dotnet build src\Gmmk3Tool -c Release
$tool = "build\dotnet\bin\Gmmk3Tool\release\Gmmk3Tool.exe"
& $tool list
```

Die Beispiele unten benutzen `$tool`. Setze es in jedem neuen PowerShell-Fenster noch einmal. Beende Glorious CORE, bevor du etwas
sendest, und schließe nur eine GMMK 3 an.

Ohne Befehl oder mit einem unbekannten zeigt das Programm die Liste der Befehle. Seine Ausgaben sind auf Englisch.

## Sicherheit und Flash-Abnutzung

- **Ohne `--send` wird nichts gesendet.** Befehle, die etwas ändern, zeigen zuerst nur, was sie senden würden (*Dry run*). Einzige
  Ausnahme ist `restore`, das sofort sendet.
- **Die meisten Befehle fragen noch einmal nach** und machen nur weiter, wenn du `SEND`, `READ` oder `WRITE` eintippst.
  `commit --send` und `restore` fragen nicht.
- Den Befehl, der den Glorious-Bootloader startet, sendet das Programm nie.

Die Tastatur speichert ihre Einstellungen in einem Flash-Chip. Jedes Löschen nutzt ihn ein wenig ab. Für Einstellungen, die du ab und
zu änderst, ist das kein Problem. Rufe die speichernden Befehle aber nie in einer Schleife auf. Für Animationen gibt es `direct`.

| Befehl | Ändert an der Tastatur | Gelöschte Flash-Sektoren pro Aufruf |
|---|---|---|
| `list`, `scan`, `layout` | nichts | 0 |
| `direct` | Farben, nur bis es endet | **0**, nur RAM |
| `perkey` | gespeicherte Farben eines Profils und einer Ebene | 2 (mit `--effect` 3, mit `--commit` noch 3 mehr) |
| `commit`, `restore` | aktives Profil und aktive Ebene | 3 |
| `standby` | Standby-Zeiten | 1 |
| `dfu-info`, `dfu-read` | nichts | 0 |
| `dfu-write` | **die Firmware** | der Firmware-Bereich im Hauptchip |

Die Zahlen für den Flash-Chip sind mit der Firmware im Emulator gemessen.

## Befehle

### list

```powershell
& $tool list
```

Zeigt jede Schnittstelle (HID-Collection) der angeschlossenen GMMK 3 mit USB-ID, Firmware-Version (`rev`) und Report-Längen. Es findet
auch eine Tastatur im Update-Modus (`2442:B065`). Es liest nur und hat keine Parameter.

### scan

```powershell
& $tool scan
```

Zeigt die HID-Collections **aller** Geräte am PC und markiert jedes LampArray. Das braucht Windows Dynamic Lighting. Jedes LampArray
fragt es nach der Zahl der Lampen, der Größe und den Daten der ersten Lampe. Es ändert keine Farben und hat keine Parameter.

Nimm es, wenn Windows die Tastatur nicht unter Dynamische Beleuchtung zeigt. Mit dem Treiber oder Firmware 0004 muss ein LampArray mit
124 Lampen erscheinen.

### layout

```powershell
& $tool layout
```

Zeigt alle 124 Lampen mit LED-Nummer, **Name**, Art und Position in Millimetern. Die Namen brauchst du für `--only` und `--set`. Eine
Tastatur ist nicht nötig. Keine Parameter.

Die Namen richten sich nach der *Position* auf einer US-Tastatur, nicht nach dem aufgedruckten Buchstaben: Auf einer deutschen Tastatur
ist `KeyY` die Taste Z, `KeyZ` die Taste Y, `Hashtag` ist `#` und `Backslash` ist `<`. Das Logo heißt `Badge`, die Seitenlichter heißen
von oben nach unten `SideL1` bis `SideL9` und `SideR1` bis `SideR9`. Groß- und Kleinschreibung ist egal.

### direct

Zeigt Farben **live, ohne etwas zu speichern**. Nach dem letzten Bild kehrt die Tastatur innerhalb von etwa einer Sekunde zu ihrem
eigenen Effekt zurück.

```powershell
& $tool direct --rainbow --seconds 10 --send
& $tool direct --color 000000 --set "KeyW=FF0000,KeyA=FF0000,KeyS=FF0000,KeyD=FF0000" --send
```

| Parameter | Werte | Standard | Wirkung |
|---|---|---|---|
| `--color` | `RRGGBB` | `FF0000` (Rot) | Farbe aller Lampen |
| `--set` | `"Name=RRGGBB,..."` | keine | andere Farben für einzelne Lampen, zusätzlich zu `--color`. Statt eines Namens geht auch `#` mit einer LED-Nummer von 0 bis 146, zum Beispiel `#19=0000FF`. |
| `--rainbow` | Schalter | aus | Regenbogen, der von links nach rechts läuft. Beachtet `--color` und `--set` nicht. |
| `--seconds` | Zahl, zum Beispiel `2.5` | `5` | wie lange die Farben zu sehen sind |
| `--interval` | Millisekunden | `200` | Pause zwischen zwei Bildern. Kleiner ist flüssiger, für einen weichen Regenbogen nimm `20`. Über etwa 1000 kehrt die Tastatur zwischen den Bildern zu ihrem eigenen Effekt zurück. |
| `--send` | Schalter | aus | sendet wirklich, nachdem du `SEND` eingetippt hast |

Die Farben werden nicht heller als die Helligkeitsstufe der Tastatur. Zonen, die im aktiven Profil ausgeschaltet sind, bleiben dunkel.
Am Ende zeigt das Programm die Bilder pro Sekunde und Fehler.

### perkey

**Speichert** für jede Taste eine Farbe in einem Profil und einer Ebene der Tastatur.

```powershell
# alle Lampen grün, erst einmal nur die Daten ansehen
& $tool perkey --color 00FF00
# nur WASD in Rot, in Profil 2 speichern und es aktivieren
& $tool perkey --only "KeyW,KeyA,KeyS,KeyD" --color FF0000 --profile 2 --commit --send
# alle gespeicherten Farben aus Profil 1, Ebene 1 entfernen
& $tool perkey --clear --commit --send
```

| Parameter | Werte | Standard | Wirkung |
|---|---|---|---|
| `--color` | `RRGGBB` | `00FF00` (Grün) | Farbe für alle Lampen oder für die in `--only` |
| `--only` | `"Name,Name,..."` | alle Lampen | gibt nur diesen Lampen eine Farbe |
| `--set` | `"Name=RRGGBB,..."` | keine | einzelne Farben, zusätzlich zu den anderen Angaben. Auch `#` mit einer LED-Nummer (0 bis 159) geht. |
| `--clear` | Schalter | aus | beginnt mit einer leeren Tabelle: Nur die Lampen in `--set` bekommen eine Farbe. `--color` und `--only` werden nicht beachtet. |
| `--profile` | 1 bis 3 | `1` | Profil, in dem die Farben gespeichert werden |
| `--layer` | 1 bis 3 | `1` | Ebene, in der die Farben gespeichert werden |
| `--commit` | Schalter | aus | aktiviert danach dieses Profil und diese Ebene, damit die Tastatur die neuen Farben lädt. **Die Tastatur wechselt dorthin.** |
| `--effect` | Name, siehe unten | keiner | speichert zuerst Einstellungen für diesen Effekt im *aktiven* Profil: Farbe aus `--color`, mittleres Tempo. Den Effekt **wählt es nicht aus**. |
| `--send` | Schalter | aus | sendet wirklich, nachdem du `SEND` eingetippt hast |

Wichtig:

- **Die ganze Tabelle wird ersetzt.** Lampen ohne Farbe verlieren ihre gespeicherte Farbe und zeigen wieder den normalen Effekt.
- Die Farben sind nur sichtbar, wenn Farben pro Taste im Profil eingeschaltet sind. Dieses Programm kann das nicht einschalten, Glorious
  CORE kann es.
- Ohne `--commit` siehst du die neuen Farben erst, wenn das Profil das nächste Mal geladen wird.
- Nach `--effect` **ohne** `--commit` bleibt das Licht aus, bis ein Profil geladen wird. Nimm also beide zusammen oder führe danach
  `commit --send` aus.

Namen der Effekte: `Off`, `GloriousMode`, `Wave1`, `Wave2`, `SpiralingWave`, `AcidMode`, `Breathing`, `NormallyOn`, `RippleGraff`,
`PassWithoutTrace`, `FastRunWithoutTrace`, `Matrix2`, `Matrix3`, `Rainbow`, `HeartbeatSensor`, `DigitalTimes`, `Kamehameha`, `Pingpong`,
`Surmount`.

### commit

Aktiviert ein Profil und eine Ebene. Die Tastatur lädt dabei ihre gespeicherten Einstellungen neu, **auch die Helligkeit**. Das behebt
den Helligkeitssprung von Firmware 0002 bis zum nächsten USB-Neustart.

```powershell
& $tool commit --profile 1 --send
```

| Parameter | Werte | Standard | Wirkung |
|---|---|---|---|
| `--profile` | 1 bis 3 | `1` | Profil, das aktiviert wird. **Die Tastatur wechselt dorthin.** |
| `--layer` | 1 bis 3 | `1` | Ebene, die aktiviert wird |
| `--send` | Schalter | aus | sendet **sofort**, ohne noch einmal zu fragen |

### restore

Macht dasselbe wie `commit`, wartet aber zuerst auf die Tastatur. Es ist für automatische Starts gedacht und **sendet deshalb sofort,
ohne `--send` und ohne Rückfrage**. [Gmmk3Restore](../Gmmk3Restore/Readme_de.md) macht dasselbe ohne Fenster.

```powershell
& $tool restore --profile 1
```

| Parameter | Werte | Standard | Wirkung |
|---|---|---|---|
| `--profile` | 1 bis 3 | `1` | Profil, das aktiviert wird. **Die Tastatur wechselt dorthin.** Kleinere oder größere Zahlen werden zu 1 oder 3. |
| `--layer` | 1 bis 3 | `1` | Ebene, die aktiviert wird, wie `--profile` |
| `--timeout` | Sekunden | `30` | wie lange es auf die Tastatur wartet |

Es schreibt jeden Schritt auf den Bildschirm und nach `%LOCALAPPDATA%\Gmmk3\restore-brightness.log`. Klappt das Senden nicht, versucht
es das dreimal. Nur mit Firmware 0002 sinnvoll. Version 0003 und 0004 behalten die Helligkeit von selbst.

### standby

Stellt ein, nach wie vielen Minuten ohne Tastendruck das Licht ausgeht. Es gibt neun Zeiten, eine für jedes Profil und jede Ebene.

```powershell
& $tool standby --minutes 30 --send
& $tool standby --each 10,10,10,30,30,30,255,255,255 --send
```

| Parameter | Werte | Standard | Wirkung |
|---|---|---|---|
| `--minutes` | 1 bis 255 | `255` | dieselbe Zeit für alle neun |
| `--each` | neun Zahlen von 1 bis 255 | keine | je eine Zeit in dieser Reihenfolge: Profil 1 Ebene 1, 2, 3, dann Profil 2, dann Profil 3 |
| `--send` | Schalter | aus | sendet wirklich, nachdem du `SEND` eingetippt hast |

**Es werden immer alle neun Zeiten ersetzt.** 255 Minuten (4 h 15 min) ist die längste Zeit, „nie“ gibt es nicht. Gibst du beide
Parameter an, gilt der letzte. Das geht mit Firmware 0002 und allem, was daraus gebaut ist, aber nicht mit 0001, denn 0001 speichert die Zeiten anders.

## Rettungsbefehle

Diese Befehle gehen nur im **Rettungsmodus**: Zieh die Tastatur ab, halte **Leertaste + B** gedrückt und steck sie wieder ein. In diesem
Modus tippt die Tastatur nicht, du brauchst also eine zweite. Installiere vorher einmal als Administrator den USB-Zugriff mit
[`Install-Wb32DfuWinUsb.ps1`](../../helper-scripts/Readme_de.md#install-wb32dfuwinusbps1). Zum Verlassen steckst du die Tastatur ohne
gedrückte Tasten neu ein.

Solange die Tastatur noch funktioniert, brauchst du diese Befehle **nicht**, um zu Firmware 0002 zurückzukehren. Das macht das
[Update-Skript](../../helper-scripts/Readme_de.md#start-gmmk3firmwareupdateps1).

### dfu-info

```powershell
& $tool dfu-info --send
```

Liest Bootloader-Version, Chip-ID und Speichergrößen. Es ändert nichts. Prüfe damit vor dem Flashen, ob der Rückweg funktioniert.
Der einzige Parameter ist `--send`. Danach fragt es nach `READ`.

### dfu-read

Speichert den Inhalt des Chips in einer Datei. Es liest alles zweimal und speichert nur, wenn beide Durchgänge gleich sind. Es ändert
nichts.

```powershell
& $tool dfu-read --out meine-tastatur.bin --send
```

| Parameter | Werte | Standard | Wirkung |
|---|---|---|---|
| `--out` | Datei | **Pflicht** | wohin der Inhalt gespeichert wird. **Eine vorhandene Datei wird überschrieben.** |
| `--size` | Bytes, zum Beispiel `18904` oder `0x49D8` | der ganze Chip (256 KB) | liest nur so viele Bytes vom Anfang |
| `--send` | Schalter | aus | liest wirklich, nachdem du `READ` eingetippt hast |

Die Datei enthält Firmware von Glorious, gib sie also nicht weiter. Ist der Chip gegen Auslesen geschützt, bricht das Programm ab. Den
Schutz kann es nicht aufheben.

### dfu-write

Ersetzt die Firmware im Chip. Es ist für den Fall gedacht, dass die Tastatur nicht mehr startet.

> [!CAUTION]
> **Das Schreiben ist noch nie an einer echten Tastatur getestet worden**, nur an einem simulierten Chip. Nimm es nur, wenn das
> Update-Skript die Tastatur nicht mehr erreicht.

```powershell
# Original 0002, erst nur die Datei prüfen
& $tool dfu-write --image vendor\Gmmk3_Ditto_UK_Wired_104_V0002_20240726.bin
# wirklich schreiben
& $tool dfu-write --image vendor\Gmmk3_Ditto_UK_Wired_104_V0002_20240726.bin --send
# dein eigener Build 0003
& $tool dfu-write --image build\firmware\bugfix\USB\Gmmk3_ISO_Wired_0003_bugfix.bin --manifest build\firmware\manifest.json --send
```

| Parameter | Werte | Standard | Wirkung |
|---|---|---|---|
| `--image` | Datei | **Pflicht** | die Firmware. Es nimmt nur die Originale 0001 und 0002 und deine eigenen Builds an, geprüft per SHA-256. |
| `--manifest` | Datei | keine | `build\firmware\manifest.json`. **Pflicht für deine eigenen Builds** (0003, 0004 und `custom`), denn dort stehen ihre Prüfsummen. |
| `--backup` | Datei | `gmmk3_flash_backup_<Datum>_<Zeit>.bin` im aktuellen Ordner | wohin vorher der ganze Chip gesichert wird. Eine vorhandene Datei wird nicht überschrieben, das Programm bricht dann ab. |
| `--simulate` | vollständiger Auszug mit 256 KB | keiner | probiert alles an einer Kopie dieses Auszugs im Speicher aus. Tastatur und Datei bleiben unberührt. Geht nicht zusammen mit `--send`. |
| `--send` | Schalter | aus | schreibt wirklich |

Das passiert mit `--send`:

1. Es prüft die Datei, den Chip und den Glorious-Bootloader im Chip. Ist etwas nicht wie erwartet, bricht es ab.
2. Es sichert den ganzen Chip in die Backup-Datei.
3. Es fragt nach `WRITE`. **Bis hierher ist nichts verändert.**
4. Es schreibt die Firmware Seite für Seite und liest jede Seite zurück. Der Anfang der Firmware kommt zuletzt. Nach einer Unterbrechung
   startet der Chip deshalb nie eine halb geschriebene Firmware, und du kannst den Befehl im Rettungsmodus noch einmal ausführen.
5. Es prüft alles noch einmal. Danach steckst du die Tastatur ohne gedrückte Tasten neu ein.

Der Bereich des Glorious-Bootloaders ist im Programm gesperrt und wird nie beschrieben. Profile, Farben und Helligkeit liegen in einem
anderen Chip und bleiben, wie sie sind.

## Für Entwickler

| Befehl | Zweck |
|---|---|
| `gen-lamps <Datei>` | schreibt die Lampentabelle `Lamps.g.h` für den Treiber und Firmware 0004. **Überschreibt die Datei sofort.** `Build-Driver.ps1` ruft das für dich auf. |
| `dfu-selftest <vollständiger Auszug> <manifest.json> <Image>...` | testet `dfu-write` an einem simulierten Chip, auch mit einer Unterbrechung an jeder Seite. Braucht keine Tastatur, ändert nichts. |

## Exit-Codes

| Code | Bedeutung |
|---|---|
| 0 | fertig, oder Dry run beendet |
| 1 | kein oder unbekannter Befehl, abgebrochen, oder Tastatur nicht gefunden (`list`, `restore`) |
| 2 | Fehler, zum Beispiel ein falscher Parameter oder ein unerwartetes Gerät. Die Meldung sagt, was nicht stimmt. |
| 3 | `dfu-read`: Der Chip ist gegen Auslesen geschützt. `dfu-write`: unbekannter Bootloader im Chip, nichts verändert. |
| 4 | `dfu-read`: Die zwei Durchgänge unterscheiden sich, nichts gespeichert. `dfu-write`: Der Bootloader hat sich verändert. |

Die Rohbefehle und LED-Nummern beschreibt [Protokoll](../../docs/protocol_de.md).
