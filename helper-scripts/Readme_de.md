# Hilfsskripte

[English](README.md) | **Deutsch**

**Das sind nicht die Programme dieses Projekts.** Der Quellcode von Programmen, Treiber und Firmware-Patch liegt in [`src/`](../src).
Die Skripte hier helfen dir nur beim Bauen, Installieren und Flashen. Jedes Skript beginnt mit einem Kopf `HELPER SCRIPT`, der sagt,
was es macht und was es ändert. Die Ausgaben der Skripte sind auf Englisch.

| Skript | Was es macht | Was es ändert | Administrator |
|---|---|---|---|
| **`build/`** | | | |
| [`Build-Driver.ps1`](#build-driverps1) | baut den Treiber für Dynamic Lighting | `build/` und die erzeugte `Lamps.g.h` | nein |
| [`build_firmware.py`](#build_firmwarepy) | baut Firmware 0003 und 0004 oder deine eigene Auswahl aus deinem eigenen Original | `build/` | nein |
| [`test_firmware.py`](#test_firmwarepy) | testet die Firmware in einem Emulator | nichts | nein |
| **`firmware-update/`** | | | |
| [`Start-Gmmk3FirmwareUpdate.ps1`](#start-gmmk3firmwareupdateps1) | prüft ein Firmware-Paket | nichts | nein |
| dasselbe mit `-Update` | flasht das Paket nach einer getippten Bestätigung | **die Firmware der Tastatur** | nein |
| **`driver/`** | | | |
| [`Install-Gmmk3LampArray.ps1`](#install-gmmk3lamparrayps1) | signiert und installiert den Treiber | deinen PC: Treiber, Gerät, vertrauenswürdiges Zertifikat | **ja** |
| [`Uninstall-Gmmk3LampArray.ps1`](#uninstall-gmmk3lamparrayps1) | entfernt das alles wieder | deinen PC | **ja** |
| **`brightness-autostart/`** | | | |
| [`Install-Gmmk3BrightnessAutostart.ps1`](#install-gmmk3brightnessautostartps1) | startet Gmmk3Restore bei jeder Anmeldung | deinen PC: eine geplante Aufgabe oder Verknüpfung | nein |
| [`Uninstall-Gmmk3BrightnessAutostart.ps1`](#uninstall-gmmk3brightnessautostartps1) | entfernt das wieder | deinen PC | nein |
| **`recovery/`** | | | |
| [`Install-Wb32DfuWinUsb.ps1`](#install-wb32dfuwinusbps1) | richtet den USB-Zugriff für den Rettungsmodus ein | deinen PC: USB-Treiber, vertrauenswürdiges Zertifikat | **ja** |
| [`Uninstall-Wb32DfuWinUsb.ps1`](#uninstall-wb32dfuwinusbps1) | entfernt das wieder | deinen PC | **ja** |

## So startest du sie

Starte alle Skripte aus dem Hauptordner des Repositorys. PowerShell-Skripte (`.ps1`) laufen in Windows:

```powershell
powershell -ExecutionPolicy Bypass -File helper-scripts\build\Build-Driver.ps1
```

`-ExecutionPolicy Bypass` gilt nur für diesen einen Aufruf und ändert keine Windows-Einstellung. Braucht ein Skript einen
Administrator, öffne PowerShell vorher mit *Als Administrator ausführen*. Ohne diese Rechte bricht es sofort ab.

Python-Skripte (`.py`) laufen in WSL oder Linux:

```bash
python3 helper-scripts/build/build_firmware.py
```

Ein *Schalter* ist ein Parameter ohne Wert: Schreib ihn dazu, um ihn einzuschalten, oder lass ihn weg.

---

## build/

Was du vorher installieren musst, steht in [Selbst bauen](../docs/building_de.md).

### Build-Driver.ps1

Baut den Windows-Treiber für Dynamic Lighting. Es installiert nichts.

1. Sucht MSBuild in deiner Installation von Visual Studio 2022.
2. Baut `Gmmk3Tool` und schreibt damit die Lampentabelle `src/Gmmk3LampArray/Lamps.g.h` neu (Positionen, LED-Nummern, Tasten).
3. Baut den Treiber. Ergebnis: `Gmmk3LampArray.dll` und `.inf` in `build\driver\<Configuration>\`.

Firmware 0004 benutzt dieselbe Lampentabelle. Ändert sich die Tabelle, baue auch die Firmware neu.

| Parameter | Werte | Standard | Wirkung |
|---|---|---|---|
| `-Configuration` | `Release`, `Debug` | `Release` | `Debug` baut ohne Optimierung, für die Fehlersuche. Nimm beim Installieren denselben Wert. |

### build_firmware.py

Baut die gepatchte Firmware aus deiner eigenen Kopie des Originals 0002. Es flasht nichts.

1. Prüft den SHA-256 des Originals in `vendor/` und bricht ab, wenn es nicht die erwartete Datei ist.
2. Übersetzt `src/firmware-patch/hooks.c` mit dem ARM-Compiler, einmal für jede Variante.
3. Leitet einige Funktionsaufrufe des Originals auf den neuen Code um, ändert die Versionsnummer und hängt den neuen Code an. Jede
   Stelle wird vorher mit dem erwarteten alten Inhalt verglichen. Passt etwas nicht, bricht das Skript ab.
4. Schreibt ein Paket je Variante nach `build/firmware/<Variante>/USB/`, jeweils mit der `.bin`, einer passenden `info.ini` und `FWUpdate.exe`.
5. Schreibt `build/firmware/manifest.json` mit Größe, Prüfsummen, den gewählten Patches und jeder geänderten Stelle.

| Parameter | Werte | Standard | Wirkung |
|---|---|---|---|
| *(keiner)* | | | baut die beiden festen Varianten `bugfix` (0003) und `lamparray` (0004) |
| `--config` | Datei | keine | baut nur die Variante `custom`, mit den Patches, der Versionsnummer, den Drehregler-Einstellungen, Fn-Kombinationen und Makros aus dieser Datei. Das Format steht unter [deine eigene Auswahl](../docs/custom-firmware_de.md#deine-eigene-auswahl). Ein früherer `custom`-Build wird ersetzt, 0003 und 0004 bleiben. |

```bash
python3 helper-scripts/build/build_firmware.py --config custom-firmware.json
```

Das Fenster-Programm [Gmmk3FirmwareBuilder](../src/Gmmk3FirmwareBuilder/Readme_de.md) schreibt diese Datei und startet das Skript für dich.

Der Build ist **reproduzierbar**: Gleicher Quellcode und gleicher Compiler (arm-none-eabi-gcc 14.2.1) ergeben immer genau dieselben
Dateien. Deshalb kann das Update-Skript feste Prüfsummen prüfen. Eine andere Compiler-Version kann eine andere Datei ergeben, siehe
[`-AllowOwnBuild`](#start-gmmk3firmwareupdateps1).

### test_firmware.py

Führt das Original und deine Builds in einem ARM-Emulator aus und vergleicht sie. Eine Tastatur ist nicht nötig und wird nicht
angefasst. Baue vorher die Firmware. Am Ende steht die Zahl der bestandenen Prüfungen; der Exit-Code ist nur 0, wenn alle bestanden
sind.

| Argument | Was getestet wird |
|---|---|
| *(keins)* | alles unten nacheinander (einige Minuten) |
| `original` | die Fehler bei Helligkeit und Lichtschalter treten beim Original wirklich auf |
| `actions0`, `actions1` | jede Aktion, die du auf eine Fn-Taste legen kannst: Kommt beim PC oder in der Tastatur genau diese an? Jeweils die Hälfte davon. |
| `knob` | baut Testversionen, die jede mögliche Aktion auf den Drehregler legen, und Makros: richtige Funktion, richtige Reihenfolge, richtige Pausen, keine Taste bleibt gedrückt. Braucht den ARM-Compiler. |
| `bugfix` | 0003: Helligkeit, Lichtschalter am Drehregler, jede Taste mit und ohne Fn, alle USB-Antworten im Vergleich zum Original, der Update-Vorgang mit dem Code des Bootloaders |
| `lamparray` | dasselbe für 0004, dazu die ganze Windows-Schnittstelle für Dynamic Lighting |
| `custom` | deine eigene Auswahl: alles oben, was zu den gewählten Patches passt, und deine eigenen Fn-Kombinationen, Drehregler-Funktionen und Makros |
| `effects0` ... `effects6` | 0004: Jeder Effekt der Tastatur läuft richtig weiter, nachdem Windows die Beleuchtung freigibt |
| `compare0` ... `compare6` | 0004 verhält sich ohne Dynamic Lighting genau wie 0003: gleicher Speicher, gleiche LEDs, Helligkeit und Flash |
| `stress1`, `stress2`, ... | 0004: zufällige Tasten, Schlaf und USB-Verkehr zu zufälligen Zeitpunkten; jede Nummer ist ein anderer Zufallslauf |

Jeder Teil von `effects` und `compare` deckt einige der 19 Effekte ab. Du kannst die Teile also gleichzeitig in mehreren Fenstern
laufen lassen. Der Bootloader-Test braucht die freiwillige Datei `vendor/bootloader.bin` und wird ohne sie übersprungen.

Ein Emulator kann echtes USB-Timing, die Elektronik und das Verhalten von Windows nicht prüfen. Die unveränderten Versionen 0003 und
0004 sind zusätzlich an der Tastatur getestet.

---

## firmware-update/

### Start-Gmmk3FirmwareUpdate.ps1

Prüft ein Firmware-Paket und flasht es, aber **nur mit `-Update`**. Das Flashen selbst macht das offizielle `FWUpdate.exe`; das Skript
startet es nur, gibt den Startbefehl und zeigt den Fortschritt. Glorious CORE ist nicht nötig.

Es kennt diese drei Versionen und vergleicht jede Datei mit einer festen Prüfsumme. Dazu kommt deine eigene Auswahl, `custom`:

| `-Variant` | Version | Inhalt | Ordner | SHA-256 der `.bin` |
|---|---|---|---|---|
| `original` | 0002 | unveränderte Datei von Glorious | `vendor\` | `528500099FCD6B5E...` |
| `bugfix` | 0003 | Helligkeit und Lichtschalter behoben | `build\firmware\bugfix\USB\` | `1BA12624AC3550CC...` |
| `lamparray` | 0004 | dieselben Korrekturen + Dynamic Lighting ohne Treiber | `build\firmware\lamparray\USB\` | `F42FBD3B6CD38ABE...` |
| `custom` | deine | [deine eigene Auswahl](../docs/custom-firmware_de.md#deine-eigene-auswahl) | `build\firmware\custom\USB\` | die, die dein letzter Build in `manifest.json` eingetragen hat |

Die ersten drei sind mit diesem Skript an der Tastatur getestet, `original` auch als Rückweg. `custom` ist
[mit einer Auswahl](../docs/custom-firmware_de.md#was-an-der-tastatur-getestet-ist) getestet.

Die vollständigen Prüfsummen stehen oben im Skript. `FWUpdate.exe` und `info.ini` werden genauso geprüft.

**Ohne `-Update`** liest das Skript nur:

1. Es zeigt das Paket und prüft den SHA-256 von `.bin`, `FWUpdate.exe` und `info.ini`.
2. Es prüft die wichtigen Werte in `info.ini` (USB-IDs, kein Werksreset nach dem Update).
3. Es zeigt die angeschlossene Tastatur und ihre Firmware-Version.

**Mit `-Update`** macht es nur weiter, wenn alles davon stimmt:

- alle Prüfsummen und Werte sind richtig
- genau eine Tastatur ist angeschlossen, und sie ist nicht im Rettungsmodus
- die Tastatur hat noch nicht die Version, die du flashen willst (außer mit `-Reinstall`). Hat sie eine Version, die das Skript nicht kennt,
  etwa einen früheren eigenen Build, bekommst du eine Warnung.
- kommst du von 0001, ist das Ziel das Original 0002 (alle anderen Varianten brauchen zuerst 0002)
- für eine Firmware mit Dynamic Lighting: Der Treiber ist nicht mehr installiert
- `FWUpdate.exe`, Glorious CORE, Gmmk3Tool und Gmmk3Restore laufen nicht

Dann musst du `UPDATE` eintippen. Die Tastatur reagiert etwa eine Minute lang nicht und meldet am Ende die neue Version.
**Zieh sie in dieser Zeit nicht ab.** Geht beim Schreiben etwas schief, lässt das Skript `FWUpdate.exe` absichtlich offen, damit es
nie einen Schreibvorgang unterbricht.

| Parameter | Werte | Standard | Wirkung |
|---|---|---|---|
| `-Variant` | `original`, `bugfix`, `lamparray`, `custom` | `original` | welche Firmware geprüft oder geflasht wird |
| `-Update` | Schalter | aus | flasht wirklich. Ohne ihn wird nichts geändert. |
| `-AllowOwnBuild` | Schalter | aus | nur für `bugfix` und `lamparray`: nimmt auch eine `.bin` mit anderer Prüfsumme an, wenn dein letzter Build sie so in `manifest.json` eingetragen hat. Nötig bei einer anderen Compiler-Version oder geändertem Quellcode. So eine Datei ist **nicht** die getestete, führe also vorher `test_firmware.py` aus. Beschädigte Dateien werden weiterhin abgelehnt. |
| `-Reinstall` | Schalter | aus | flasht auch die Version, die schon auf der Tastatur ist. Nötig nach einem neuen Build mit derselben Versionsnummer. |
| `-PackageDir` | Ordner | siehe Tabelle oben | nimmt das Paket aus einem anderen Ordner. Die Prüfsummen müssen auch dort stimmen. |
| `-Port` | Zahl | `8124` | lokaler Port für die Verbindung zu `FWUpdate.exe`. Das Programm benutzt immer 8124, ändere ihn also normalerweise nicht. |

```powershell
# 0004 prüfen, ändert nichts
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant lamparray
# 0003 flashen
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant bugfix -Update
# deine eigene Auswahl flashen
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant custom -Update
# zurück zum Original 0002
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Update
```

Wird das Update unterbrochen, bleibt die Tastatur im Update-Modus (`2442:B065`). Starte das Skript dann noch einmal mit `-Update`. Lies
vor dem ersten Flashen [Eigene Firmware](../docs/custom-firmware_de.md).

---

## driver/

### Install-Gmmk3LampArray.ps1

Installiert den Treiber, den du mit `Build-Driver.ps1` gebaut hast. Starte es als Administrator. Secure Boot, Speicherintegrität und
Testmodus bleiben, wie sie sind.

1. Entfernt Zertifikate eines früheren Laufs und kopiert den Treiber nach `build\driver-package\`.
2. Erzeugt ein Zertifikat, das nur Code signieren kann, und signiert damit den Treiber.
3. Trägt den öffentlichen Teil bei den vertrauenswürdigen Stammzertifikaten und Herausgebern dieses PCs ein.
4. **Löscht den privaten Schlüssel.** Mit diesem Zertifikat kann danach nichts anderes mehr signiert werden.
5. Installiert den Treiber und legt das virtuelle Gerät `Root\Gmmk3LampArray` an.

Nach einem neuen Build kannst du es noch einmal starten, dann aktualisiert es den Treiber. Es braucht das Windows SDK und das WDK
(`signtool.exe`, `Inf2Cat.exe`).

| Parameter | Werte | Standard | Wirkung |
|---|---|---|---|
| `-Configuration` | `Release`, `Debug` | `Release` | welcher Build installiert wird: `build\driver\Release` oder `build\driver\Debug` |

### Uninstall-Gmmk3LampArray.ps1

Entfernt das virtuelle Gerät, den Treiber und die Zertifikate wieder. Starte es als Administrator, und immer bevor du eine Firmware
mit Dynamic Lighting flashst. Es hat keine Parameter. Dateien in `build/` bleiben.

---

## brightness-autostart/

Nur mit der Original-Firmware 0002 sinnvoll. Firmware 0003 und 0004 brauchen es nicht.

### Install-Gmmk3BrightnessAutostart.ps1

Startet `Gmmk3Restore.exe` bei jeder Anmeldung. Das Programm hat kein Fenster, wartet bis zu 30 Sekunden auf die Tastatur und sendet
einen Befehl, der die gespeicherte Helligkeit wieder anwendet. Baue es vorher: `dotnet build src\Gmmk3Restore -c Release`.

Das Skript legt die geplante Aufgabe `Gmmk3 Brightness Restore` für dein Benutzerkonto an, mit normalen Rechten. Startest du es noch
einmal, ersetzt es die Aufgabe. Jeder Start von `Gmmk3Restore.exe` schreibt einmal in den Einstellungsspeicher der Tastatur (drei Sektoren)
und Einträge in `%LOCALAPPDATA%\Gmmk3\restore-brightness.log`.

| Parameter | Werte | Standard | Wirkung |
|---|---|---|---|
| `-Profile` | 1 bis 3 | `1` | das Profil, das du normalerweise benutzt. **Die Tastatur wird bei jeder Anmeldung darauf umgestellt.** |
| `-Layer` | 1 bis 3 | `1` | die Ebene, die du normalerweise benutzt |
| `-DelaySeconds` | Zahl | `0` | Wartezeit nach der Anmeldung in Sekunden. Meist nicht nötig. Wirkt nicht mit `-UseStartupFolder`. |
| `-UseStartupFolder` | Schalter | aus | legt statt einer geplanten Aufgabe eine Verknüpfung im Autostart-Ordner an, für PCs, auf denen Aufgaben gesperrt sind |
| `-ExePath` | Datei | der Release-Build in `build\` | benutzt `Gmmk3Restore.exe` von einem anderen Ort |

Die Aufgabe startet das Programm aus `build\`. Willst du diesen Ordner löschen, kopiere das Programm woandershin und nimm `-ExePath`.

### Uninstall-Gmmk3BrightnessAutostart.ps1

Entfernt die geplante Aufgabe und die Verknüpfung, auch die von älteren Versionen. Es hat keine Parameter. Die Protokolldatei bleibt.

---

## recovery/

Nur nötig, wenn die Tastatur nicht mehr reagiert oder wenn du vor dem Flashen den Rückweg prüfen willst. Siehe
[Rettungsmodus](../docs/custom-firmware_de.md#rettungsmodus).

### Install-Wb32DfuWinUsb.ps1

Damit kann `Gmmk3Tool` mit der Tastatur im Rettungsmodus (`342D:DFA0`) sprechen. Es weist ihr den WinUSB-Treiber zu, der zu Windows
gehört. Starte es als Administrator. Auf der Tastatur ändert es nichts.

Es erzeugt ein Zertifikat, signiert das kleine Paket in `build\recovery-package\`, trägt den öffentlichen Teil als vertrauenswürdig ein,
löscht den privaten Schlüssel und installiert das Paket. Das läuft wie bei der Treiber-Installation oben und braucht ebenfalls Windows
SDK und WDK. Die Tastatur muss nicht angeschlossen sein. Es hat keine Parameter.

### Uninstall-Wb32DfuWinUsb.ps1

Entfernt die Treiberzuweisung und das Zertifikat. Starte es als Administrator. Es hat keine Parameter.

### Wb32DfuWinUsb.inf

Kein Skript: eine Textdatei, die Windows sagt, welcher Treiber zum Rettungsmodus gehört. `Install-Wb32DfuWinUsb.ps1` benutzt sie.
