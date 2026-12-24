# Protokoll und Gmmk3Tool

[English](protocol.md) | **Deutsch**

Beobachtet an der GMMK 3 100 % ISO wired mit Firmware 0002. Inoffiziell und möglicherweise unvollständig.

## Befehle

Alle Befehle sind HID-Feature-Reports mit der ID 7. Sie sind mit ID 264 Bytes lang und gehen an die Schnittstelle `MI_02`
(Usage Page `0xFF01`, Usage `0x0001`). Nicht benutzte Bytes sind 0.

| Byte 1 | Bedeutung | Inhalt (Byte-Index) | Schreibt in den Flash |
|---|---|---|---|
| `01` | Profil und Ebene aktivieren | 2: Profil 1-3, 3: Ebene 1-3 | ja |
| `02` | Einstellungen eines Effekts (wählt ihn nicht aus) | 2: Effekt, 8: 100 - Tempo, 9: Helligkeit 0-20, 15-17: RGB | ja |
| `06` | Farbe pro Taste | 2: Profil, 3: Ebene, 4: `53`, 5: Seite 0-3, 6: `14`, ab 8: 40 Einträge `Flag, LED, R, G, B` | ja |
| `08` | Standby-Zeiten | 9: 1, 11-19: Minuten für die 3 x 3 Profile und Ebenen | ja |
| `10` | **Direktmodus** | 2: Kanal (1 Rot, 2 Grün, 3 Blau), ab 8: ein Wert für jede LED 0-146 | **nein, nur RAM** |
| `30` | Bootloader starten | nutzt `FWUpdate.exe`; Gmmk3Tool sendet ihn nie | |

> [!IMPORTANT]
> Nutze `06` niemals für Animationen. Jedes Bild löscht Flash-Sektoren, die sich dadurch schnell abnutzen würden. Nimm den
> Direktmodus `10`.

Der Direktmodus zeigt ein Bild, sobald alle drei Kanäle angekommen sind. Nach etwa einer Sekunde ohne neues Bild kehrt die Tastatur
zu ihrem eigenen Effekt zurück. Zonen, die im Profil ausgeschaltet sind, bleiben dunkel.

## LED-Nummern

LED-Nummer = Matrixzeile x 21 + Spalte. `Gmmk3Tool layout` zeigt die ganze Tabelle.

- `#` ist 75, `<` ist 85, das Logo ist 19
- linke Seitenlichter: 126-134 von oben nach unten
- rechte Seitenlichter: 136-144 von **unten nach oben**

## Gmmk3Tool

Alle Parameter, Auswirkungen auf die Tastatur und Beispiele stehen in der [Anleitung zu Gmmk3Tool](../src/Gmmk3Tool/Readme_de.md). Überblick:

| Befehl | Zweck |
|---|---|
| `list`, `scan`, `layout` | zeigt die Tastatur, alle HID-Collections, alle LEDs (nur lesen) |
| `direct --color RRGGBB \| --rainbow [--seconds n] [--interval ms] --send` | Farben live setzen, nur im RAM |
| `perkey --color RRGGBB [--only A,B] [--set Name=RRGGBB] [--clear] [--profile n --layer n] [--commit] --send` | Farben pro Taste speichern |
| `commit [--profile n --layer n] --send` | ein Profil neu aktivieren |
| `restore [--profile n --layer n] [--timeout s]` | auf die Tastatur warten, dann die gespeicherte Helligkeit anwenden (**sendet ohne Rückfrage**) |
| `standby --minutes n \| --each a,b,c,d,e,f,g,h,i --send` | Standby-Zeit in Minuten, 1-255 („nie“ gibt es nicht) |
| `dfu-info --send`, `dfu-read --out Datei --send` | im Rettungsmodus Chip-Daten oder den ganzen Chip auslesen |
| `dfu-write --image Datei --send` | im Rettungsmodus eine Firmware schreiben, siehe [Eigene Firmware](custom-firmware_de.md#zurück-zum-original) |

Mit `perkey` gespeicherte Farben sind nur sichtbar, wenn sie im Profil eingeschaltet sind.
