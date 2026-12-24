# Eigene Firmware

[English](custom-firmware.md) | **Deutsch**

> [!CAUTION]
> Flashen geschieht auf eigene Gefahr. Nur für die GMMK 3 100 % **ISO wired** (`342D:E3D1`). ANSI- und Funk-Modelle haben eine
> andere Firmware.

| Variante | Version | Inhalt | Getestet |
|---|---|---|---|
| `bugfix` | 0003 | Original 0002 + Helligkeit und Lichtschalter behoben | ja, im Emulator und an der Tastatur |
| `lamparray` | 0004 | 0003 + Windows Dynamic Lighting ohne Treiber | ja, im Emulator und an der Tastatur |

Auch der Rückweg zum Original 0002 mit dem Update-Skript ist an der Tastatur getestet.

## Der Helligkeitsfehler

Weckt der PC die Tastatur aus dem USB-Schlaf oder schaltest du das Licht aus und wieder an, stellt Firmware 0002 die LED-Treiber auf
volle Leistung und vergisst, die gespeicherte Helligkeit anzuwenden. Der Patch ergänzt diesen fehlenden Schritt. Bootloader, Profile
und Einstellungen bleiben unberührt.

### Selbst nachstellen

Das startet die USB-Verbindung der Tastatur neu und wirkt wie ein Neustart des PCs. Auf der Tastatur wird nichts gespeichert.

1. Stelle mit den Fn-Tasten eine niedrige Helligkeit ein.
2. Führe das in PowerShell **als Administrator** aus. Die Tastatur reagiert kurz nicht.

```powershell
$id = (Get-PnpDevice -PresentOnly -Class USB | Where-Object InstanceId -like 'USB\VID_342D&PID_E3D1\*').InstanceId; pnputil /restart-device "$id"
```

| Firmware | Ergebnis |
|---|---|
| 0002 | die LEDs springen auf 100 % |
| 0003 | die Helligkeit bleibt, wie du sie eingestellt hast |
| 0004 | ebenso. Ist Windows Dynamic Lighting aktiv, zeigt die Tastatur kurz ihren eigenen Effekt in deiner Helligkeit. Dann übernimmt Windows wieder, mit der dort gewählten Helligkeit. |

### Ohne Flashen: Autostart-Helfer

Der Helfer sendet nach der Anmeldung einen Befehl, der die gespeicherte Helligkeit wieder anwendet. Administratorrechte sind nicht
nötig. Gib das Profil an, das du normalerweise benutzt, denn die Tastatur wird darauf umgestellt.

```powershell
dotnet build src\Gmmk3Restore -c Release
powershell -ExecutionPolicy Bypass -File helper-scripts\brightness-autostart\Install-Gmmk3BrightnessAutostart.ps1 -Profile 1
```

Entfernen kannst du ihn mit `helper-scripts\brightness-autostart\Uninstall-Gmmk3BrightnessAutostart.ps1`. Firmware 0003 und 0004
brauchen ihn nicht.

## Licht aus und an mit dem Drehregler

**Halte den Drehregler oben rechts gedrückt**, um alle LEDs auszuschalten, und halte ihn noch einmal, um sie wieder einzuschalten.
Glorious dokumentiert das nicht. Es geht mit jeder Firmware-Version und auch mit Dynamic Lighting, nur die Haltezeit ist verschieden:

| | Original 0002 | 0003 und 0004 |
|---|---|---|
| Haltezeit | 2,7 Sekunden | **1,5 Sekunden** |
| Helligkeit nach dem Einschalten | springt auf 100 % | deine eigene Stufe |
| Nach USB-Schlaf oder Neustart des PCs | Das Licht ist an, die Tastatur merkt sich aber noch „aus“. Das nächste Halten lässt die LEDs nur flackern, du brauchst ein zweites. | Das Licht ist an, und einmal Halten schaltet es wieder aus |

- **So schaltest du das Licht schonend aus.** Dabei wird nichts gespeichert. Die Fn-Helligkeitstasten schreiben bei jeder Stufe in den
  Flash-Chip.
- „Aus“ gilt, bis du das Licht wieder einschaltest oder bis Tastatur oder PC aus dem Schlaf aufwachen. Danach ist es wieder an.
- Kurzes und doppeltes Drücken des Drehreglers funktioniert wie vorher.

Der Patch korrigiert noch eine Kleinigkeit: Nach einem kurzen Druck zählt das Original das nächste Halten bis zu einer halben Sekunde zu
kurz.

## Helligkeit und Dynamic Lighting

Die Helligkeitsstufe, die du mit den Fn-Tasten einstellst, begrenzt die Leistung der LEDs. Windows kann nur unterhalb dieser Grenze
dimmen. Mit dem Treiber erreicht der Windows-Regler bei 100 % deshalb nur die Stufe der Tastatur, und bei Stufe 0 bleiben alle Lampen
dunkel.

Firmware 0004 gibt Windows den vollen Bereich, solange Dynamic Lighting aktiv ist. Deine eigene Stufe bleibt erhalten und gilt wieder,
sobald Windows die Beleuchtung freigibt. In dieser Zeit ändern die Fn-Helligkeitstasten nur die gespeicherte Stufe, die du danach
siehst. Licht, das du [mit dem Drehregler](#licht-aus-und-an-mit-dem-drehregler) ausgeschaltet hast, bleibt aus.

## Bauen

Siehe [Selbst bauen: Firmware](building_de.md#4-firmware). Mit derselben Compiler-Version und unverändertem Quellcode
bekommst du genau die Dateien, die an der Tastatur getestet sind. Weicht etwas ab, führe zuerst die Emulator-Tests aus. Echtes USB-Timing, die Elektronik
und das Verhalten von Windows können sie nicht prüfen.

## Flashen

1. **Prüfe zuerst den Rückweg:** Starte den [Rettungsmodus](#rettungsmodus) und führe `Gmmk3Tool dfu-info --send` aus. Das liest nur.
   Wird der Chip nicht gefunden, flashe nicht.
2. Beende Glorious CORE und halte eine zweite Tastatur bereit.
3. Für 0004: [Entferne den Treiber](dynamic-lighting_de.md#entfernen-als-administrator).
4. Erst prüfen, dann flashen. Zieh die Tastatur während des Updates nicht ab.

```powershell
# prüft nur, ändert nichts
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant bugfix
# flasht wirklich, nach einer getippten Bestätigung
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant bugfix -Update
```

Für 0004 nimmst du `-Variant lamparray`. Das Skript prüft den SHA-256 jeder Datei und bricht bei einer Abweichung ab. Alle Parameter
erklärt die [Skript-Anleitung](../helper-scripts/Readme_de.md#start-gmmk3firmwareupdateps1).

Das Skript benutzt das offizielle `FWUpdate.exe`. Ohne `-Variant` installiert es das Original 0002, auch als normales Update von 0001.

**Nach einem Update von 0001** können die LEDs sofort ausgehen, weil 0001 eine Standby-Zeit von 0 gespeichert hat. Das behebt es:

```powershell
build\dotnet\bin\Gmmk3Tool\release\Gmmk3Tool.exe standby --minutes 255 --send
```

## Zurück zum Original

**Die Tastatur funktioniert noch:** Starte das Update-Skript mit `-Update` und ohne `-Variant`. Das installiert das Original 0002 und
ist an der Tastatur getestet.

```powershell
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Update
```

**Das Update wurde unterbrochen** (die Tastatur meldet sich als `2442:B065`): Zieh sie ab, steck sie wieder ein und starte das Skript
noch einmal.

**Die Tastatur reagiert nicht:** Nimm den Rettungsmodus.

### Rettungsmodus

Der Chip hat für Notfälle einen eigenen Bootloader. So startest du ihn:

1. Zieh die Tastatur ab.
2. Halte **Leertaste + B** gedrückt und steck die Tastatur wieder ein.
3. Windows zeigt jetzt „WB Device in DFU Mode“ (`342D:DFA0`). In diesem Modus tippt die Tastatur nicht, du brauchst also eine zweite.

Viele Tastaturen haben auch einen kleinen Knopf auf der Platine, der dasselbe macht. Bei diesem Modell ist das nicht geprüft.
Zum Verlassen ziehst du die Tastatur ab und steckst sie ohne gedrückte Tasten wieder ein.

### Original-Firmware schreiben

1. Installiere einmal als Administrator den USB-Treiber für diesen Modus: `helper-scripts\recovery\Install-Wb32DfuWinUsb.ps1`. Wie beim
   Lichttreiber wird dabei ein lokales Zertifikat erzeugt und als vertrauenswürdig eingetragen. `Uninstall-Wb32DfuWinUsb.ps1` entfernt
   beides.
2. Starte den Rettungsmodus (Leertaste + B) und prüfe die Verbindung: `Gmmk3Tool dfu-info --send`
3. Schreibe das Original:

```powershell
build\dotnet\bin\Gmmk3Tool\release\Gmmk3Tool.exe dfu-write --image vendor\Gmmk3_Ditto_UK_Wired_104_V0002_20240726.bin --send
```

`dfu-write` sichert zuerst den ganzen Chip in eine Datei. Es schreibt nie in den Bereich des Bootloaders und nimmt nur bekannte
Dateien an. Das Auslesen ist an der Tastatur getestet. **Das Schreiben mit `dfu-write` ist bisher nur an einem simulierten Chip
getestet**, weil es nur im Notfall gebraucht wird.
