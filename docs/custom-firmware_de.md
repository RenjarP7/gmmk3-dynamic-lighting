# Eigene Firmware

[English](custom-firmware.md) | **Deutsch**

> [!CAUTION]
> Flashen geschieht auf eigene Gefahr. Nur für die GMMK 3 100 % **ISO wired** (`342D:E3D1`). ANSI- und Funk-Modelle haben eine
> andere Firmware.

| Variante | Version | Inhalt | Getestet |
|---|---|---|---|
| `bugfix` | 0003 | Original 0002 + Helligkeit und Lichtschalter behoben | ja, im Emulator und an der Tastatur |
| `lamparray` | 0004 | 0003 + Windows Dynamic Lighting ohne Treiber | ja, im Emulator und an der Tastatur |
| `custom` | wählst du | [deine eigene Auswahl](#deine-eigene-auswahl) an Patches, Drehregler-Funktionen, Fn-Kombinationen und Makros | jeder Build im Emulator, [teilweise an der Tastatur](#was-an-der-tastatur-getestet-ist) |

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
- Kurzes Drücken (Ton aus) und doppeltes Drücken (nächstes Profil) funktionieren wie vorher. Haltezeit und doppeltes Drücken kannst du
  [selbst festlegen](#deine-eigene-auswahl).

Der Patch korrigiert noch eine Kleinigkeit: Nach einem kurzen Druck zählt das Original das nächste Halten bis zu einer halben Sekunde zu
kurz.

## Helligkeit und Dynamic Lighting

Die Helligkeitsstufe, die du mit den Fn-Tasten einstellst, begrenzt die Leistung der LEDs. Windows kann nur unterhalb dieser Grenze
dimmen. Mit dem Treiber erreicht der Windows-Regler bei 100 % deshalb nur die Stufe der Tastatur, und bei Stufe 0 bleiben alle Lampen
dunkel.

Firmware 0004 gibt Windows den vollen Bereich, solange Dynamic Lighting aktiv ist. Deine eigene Stufe bleibt erhalten und gilt wieder,
sobald Windows die Beleuchtung freigibt. In dieser Zeit ändern die Fn-Helligkeitstasten nur die gespeicherte Stufe, die du danach
siehst. Licht, das du [mit dem Drehregler](#licht-aus-und-an-mit-dem-drehregler) ausgeschaltet hast, bleibt aus.

## Deine eigene Auswahl

Mit der Variante `custom` bestimmst du selbst, was in die Firmware kommt. Am einfachsten geht das mit dem Fenster-Programm
[Gmmk3FirmwareBuilder](../src/Gmmk3FirmwareBuilder/Readme_de.md). Es schreibt die hier beschriebene Datei und baut und testet die Firmware.

Ohne das Fenster: Speichere das als `custom-firmware.json` im Hauptordner, ändere es und [baue die Firmware](building_de.md#4-firmware) mit
`--config custom-firmware.json`.

```json
{
  "version": "0100",
  "brightnessFix": true,
  "lightSwitchFix": true,
  "dynamicLighting": true,
  "fullBrightnessForWindows": true,
  "knobHoldMs": 800,
  "knobDoublePress": false,
  "knobLeft": "keyboard:BrightnessDown",
  "knobRight": "keyboard:BrightnessUp",
  "profileKeys": true,
  "fnKeys": {
    "KeyB": "keyboard:LightOnOff",
    "KeyN": "key:F13",
    "KeyM": "macro:Gruß"
  },
  "macros": {
    "Gruß": ["key:Shift+KeyH", "key:KeyI", "wait:200", "key:Enter"]
  }
}
```

| Einstellung | Werte | Wenn sie fehlt | Wirkung |
|---|---|---|---|
| `version` | 4 Stellen, `0`-`9` und `A`-`F` | **Pflicht** | die Versionsnummer, die die Tastatur meldet. `0000` bis `0002` sind für das Original reserviert. Nimm für jeden Build eine neue Nummer, dann siehst du, welcher auf der Tastatur ist. |
| `brightnessFix` | `true`, `false` | `false` | behebt [den Helligkeitsfehler](#der-helligkeitsfehler) |
| `lightSwitchFix` | `true`, `false` | `false` | die Tastatur [merkt sich richtig](#licht-aus-und-an-mit-dem-drehregler), dass das Licht nach dem Schlaf wieder an ist |
| `dynamicLighting` | `true`, `false` | `false` | Windows Dynamic Lighting ohne Treiber |
| `fullBrightnessForWindows` | `true`, `false` | `false` | Windows bekommt den [ganzen Helligkeitsbereich](#helligkeit-und-dynamic-lighting). Nur zusammen mit `dynamicLighting`. |
| `knobHoldMs` | 300 bis 10000 | 2700 | wie lange du den Drehregler hältst, um das Licht aus- oder einzuschalten, in Millisekunden |
| `knobDoublePress` | `true`, `false` | `true` | `true`: Doppeltes Drücken wechselt das Profil. `false`: Jeder Druck zählt einzeln und wirkt sofort. Das Original wartet nach jedem Druck eine halbe Sekunde auf einen zweiten, mit `false` reagiert „Ton aus“ also schneller. |
| `knobLeft`, `knobRight` | eine [Aktion](#aktionen) | Lautstärke | was eine Raste nach links oder rechts macht |
| `knobFnLeft`, `knobFnRight` | eine Aktion | Lautstärke | dasselbe bei gedrückter Fn-Taste |
| `knobPress` | eine Aktion | Ton aus | was kurzes Drücken macht. Fn + Drücken ist der Eintrag `Knob` in `fnKeys`. |
| `profileKeys` | `true`, `false` | `true` | `false`: Fn + Alt + Pfeiltasten wechseln Profil und Ebene nicht mehr |
| `fnKeys` | Taste und Aktion | keine | deine eigenen [Fn-Kombinationen](#fn-kombinationen) |
| `macros` | Name und Schritte | keine | deine eigenen [Makros](#makros) |

Was du weglässt, verhält sich wie im Original 0002. Bei einem Tippfehler bricht der Build mit einer Meldung ab.

Soll der Drehregler nur „Ton aus“ und „Licht an / aus“ können, setze `knobDoublePress` auf `false`. Um einen versehentlichen
Profilwechsel ganz auszuschließen, setze auch `profileKeys` auf `false`.

### Was an der Tastatur getestet ist

Eine Auswahl wurde geflasht und funktioniert. Alles andere ist bisher nur im Emulator getestet.

| Einstellung | An der Tastatur |
|---|---|
| alle vier Patches zusammen | ja |
| `knobHoldMs` | ja, mit 700 |
| `knobDoublePress` und `profileKeys` auf `false` | ja |
| `fnKeys` | ja, mit `keyboard:LightOnOff` und der Tastenkombination `key:Win+KeyL` |
| `knobLeft`, `knobRight`, `knobFnLeft`, `knobFnRight`, `knobPress` | noch nicht |
| `macros` | noch nicht |

### Aktionen

Eine Aktion kannst du auf eine Fn-Kombination und auf jede Funktion des Drehreglers legen.

| Aktion | Werte | Beispiel |
|---|---|---|
| `keyboard:` eine Funktion der Tastatur | `LightOnOff`, `BrightnessUp`, `BrightnessDown`, `EffectNext`, `EffectPrevious`, `EffectFaster`, `EffectSlower`, `ColorNext`, `ZonesNext`, `ProfileNext`, `ProfilePrevious`, `LayerNext`, `LayerPrevious`, `WinLock` | `keyboard:LightOnOff` |
| `media:` Medientasten und Programme | `PlayPause`, `Stop`, `PreviousTrack`, `NextTrack`, `Mute`, `VolumeUp`, `VolumeDown`, `MediaPlayer`, `Calculator`, `Explorer`, `Mail`, `BrowserHome`, `BrowserSearch`, `BrowserBack`, `BrowserForward`, `BrowserRefresh`, `BrowserStop`, `BrowserFavorites` | `media:PlayPause` |
| `key:` eine Taste, auch mit `Ctrl`, `Shift`, `Alt` und `Win` | jede Taste der Tastatur und `F13` bis `F24` | `key:Ctrl+Shift+Escape` |
| `mouse:` Maustasten und Mausrad | `Left`, `Right`, `Middle`, `Back`, `Forward`, `WheelUp`, `WheelDown` | `mouse:Back` |
| `macro:` eines deiner [Makros](#makros) | der Name des Makros | `macro:Gruß` |
| `none` | | keine Funktion |

- **Namen der Tasten:** Eine Buchstabentaste heißt `KeyA`, eine Zifferntaste `Digit1`, dazu kommen `F1`, `Space`, `ArrowUp`, `Numpad5`, `Knob` und
  so weiter. Die vollständige Liste steht in [`fn-actions.json`](../src/firmware-patch/fn-actions.json).
- **Die Namen meinen die Position auf einer US-Tastatur.** Auf einer deutschen Tastatur ist `KeyZ` die Taste mit dem Y und `Semicolon` das Ö.
  Das Fenster-Programm zeigt die Beschriftung deines eigenen Layouts.
- **`F13` bis `F24`** bewirken in Windows von allein nichts. Sie sind praktisch als freie Tastenkürzel in anderen Programmen. Mit Strg,
  Umschalt, Alt oder Win lassen sie sich nicht kombinieren, außer in Makros.
- **Nicht änderbar:** Fn, Strg, Umschalt, Alt und Esc. Fn + Esc leitet den Werksreset der Tastatur ein.
- `LightOnOff` schaltet das Licht genauso wie das Halten des Drehreglers. Dabei wird nichts gespeichert.

### Drehregler

- **Jede Raste ist eine Aktion.** Auch bei schnellem Drehen geht keine verloren.
- **Helligkeit und Effekt-Tempo** reagieren sofort. Gespeichert werden sie aber erst, wenn der Regler eine Sekunde stillsteht. Das schont
  den Flash-Chip. Ist das Licht aus, ändert Drehen die Helligkeit nicht.
- **Effekt, Farbe, Zonen, Profil und Ebene** werden bei jeder Raste gespeichert, wie bei den Fn-Tasten. Auf dem Drehregler geht das auch,
  ständiges Drehen nutzt den Flash-Chip aber schneller ab. Siehe [Flash-Abnutzung](protocol_de.md).
- **Solange Windows die Beleuchtung steuert**, siehst du eine geänderte Helligkeit erst, wenn Windows sie wieder freigibt, siehe
  [Helligkeit und Dynamic Lighting](#helligkeit-und-dynamic-lighting).
- Drehen weckt den PC wie bisher aus dem Schlaf, führt die Aktion dabei aber nicht aus.

### Makros

Ein Makro drückt mehrere Tasten nacheinander. Es läuft **in der Tastatur selbst** und braucht kein Programm am PC. Das Fenster-Programm
kann Makros [aufnehmen](../src/Gmmk3FirmwareBuilder/Readme_de.md#makros). In der Datei ist ein Makro eine Liste von Schritten:

| Schritt | Wirkung |
|---|---|
| `key:KeyA`, `key:Ctrl+KeyC` | tippt eine Taste oder Kombination. Sie wird 20 ms gehalten. |
| `down:KeyA` | drückt eine Taste und hält sie |
| `up:KeyA` | lässt sie wieder los |
| `wait:200` | wartet, 1 bis 60000 ms |
| `media:Mute`, `mouse:Left` | jede Aktion für Medien und Maus |

- **Eine Pause beginnt, wenn der PC den Schritt davor bekommen hat.** Sie ist auf wenige Millisekunden genau.
- **Drücke dieselbe Kombination noch einmal, um** ein laufendes Makro **zu stoppen.** Jede andere Kombination, die ein Makro startet, stoppt es
  ebenfalls. Alle seine Tasten werden losgelassen. Das passiert auch, wenn der PC schlafen geht.
- **Es läuft immer nur ein Makro.** Drehen am Regler startet dann kein weiteres und stoppt es auch nicht.
- Tasten, die am Ende noch gedrückt sind, werden automatisch losgelassen.
- Möglich sind bis zu 64 Makros mit zusammen 3000 einzelnen Ereignissen. Eine Taste tippen sind zwei Ereignisse.
- Makros enthalten **Tasten, keine Buchstaben**. Was erscheint, hängt vom Tastaturlayout des PCs ab.
- **Schreibe keine Passwörter in Makros.** Sie stehen lesbar in der Datei und in der Firmware.

Makros, die du in Glorious CORE angelegt hast, sind etwas anderes: Die tippt CORE selbst am PC, sie brauchen also CORE.

### Fn-Kombinationen

Jeder Eintrag in `fnKeys` sagt, was Fn + eine Taste macht. Alles, was du nicht aufführst, bleibt wie im Original:

| Fn + | Funktion |
|---|---|
| F1, F2, F3, F4 | Datei-Explorer, Startseite im Browser, Rechner, Medienplayer |
| F5, F6, F7, F8 | voriger Titel, nächster Titel, Wiedergabe / Pause, Stopp |
| F9, F10, F11, F12 | Ton aus, leiser, lauter, Druck |
| Pfeil hoch, runter | heller, dunkler |
| Pfeil links, rechts | voriger Effekt, nächster Effekt |
| Alt + Pfeil hoch, runter | Ebene wechseln |
| Alt + Pfeil links, rechts | Profil wechseln |
| `KeyZ`, `KeyX` | Lichtzonen (Tasten, Logo, Seiten), nächste Farbe |
| `KeyC`, `KeyV` | Effekt langsamer, Effekt schneller |
| Win | Windows-Taste sperren |

### Originalfirmware oder QMK / VIA?

| Du möchtest | Bessere Wahl |
|---|---|
| einige Fn-Kombinationen, einfache Makros, eigene Funktionen für den Drehregler, Dynamic Lighting, und die Profile und Effekte von Glorious CORE behalten | die Originalfirmware mit diesen Patches |
| mehrere eigene Ebenen, andere Funktionen für die normalen Tasten, verschiedene Funktionen für Tippen und Halten einer Taste, oder Änderungen ohne neues Flashen | QMK mit VIA |

Diese Patches füllen Tabellen, die das Original schon hat, und ergänzen ein kleines Stück Code für Drehregler und Makros. Das lässt sich gut
prüfen. Alles darüber hinaus, etwa zusätzliche Ebenen, hieße, fremden Maschinencode Stück für Stück umzubauen. QMK ist quelloffen und
genau dafür gemacht.

Das solltest du vor einem Wechsel zu QMK wissen (Stand Januar 2027):

- Der QMK-Quellcode von Glorious enthält diese Tastatur (`gmmk/gmmk3/p100/iso`, auch für VIA). Im offiziellen QMK-Projekt fehlt die GMMK 3.
- Windows Dynamic Lighting gehört noch nicht zu QMK, es gibt nur einen [offenen Entwurf](https://github.com/qmk/qmk_firmware/pull/22296).
- Es ersetzt die ganze Firmware, also auch die Effekte und Profile und die Verbindung zu Glorious CORE.
- **QMK hat in diesem Projekt noch niemand auf dieser Tastatur ausprobiert.** Prüfe zuerst, ob der [Rettungsmodus](#rettungsmodus) funktioniert.

## Bauen

Siehe [Selbst bauen: Firmware](building_de.md#4-firmware). Mit derselben Compiler-Version und unverändertem Quellcode
bekommst du genau die Dateien, die an der Tastatur getestet sind. Weicht etwas ab, führe zuerst die Emulator-Tests aus. Echtes USB-Timing, die Elektronik
und das Verhalten von Windows können sie nicht prüfen.

## Flashen

1. **Prüfe zuerst den Rückweg:** Starte den [Rettungsmodus](#rettungsmodus) und führe `Gmmk3Tool dfu-info --send` aus. Das liest nur.
   Wird der Chip nicht gefunden, flashe nicht.
2. Beende Glorious CORE und halte eine zweite Tastatur bereit.
3. Für jede Firmware mit Dynamic Lighting: [Entferne den Treiber](dynamic-lighting_de.md#entfernen-als-administrator).
4. Erst prüfen, dann flashen. Zieh die Tastatur während des Updates nicht ab.

```powershell
# prüft nur, ändert nichts
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant bugfix
# flasht wirklich, nach einer getippten Bestätigung
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant bugfix -Update
```

Für 0004 nimmst du `-Variant lamparray`, für deine eigene Auswahl `-Variant custom`. Das Skript prüft den SHA-256 jeder Datei und bricht bei einer Abweichung ab. Alle Parameter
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
