# GMMK 3 Dynamic Lighting

[English](README.md) | **Deutsch**

Inoffizielle Werkzeuge für die **Glorious GMMK 3 100 % ISO wired** (`342D:E3D1`):

- **Windows Dynamic Lighting**, als Treiber oder direkt in der Firmware
- **Fehlerbehebung für die Helligkeit** in Firmware 0002: Die LEDs springen nach Standby oder Neustart des PCs nicht mehr auf 100 %
- **Gmmk3Tool**, ein Kommandozeilenprogramm für Farben, Profile und Standby-Zeiten
- **Firmware-Updates ohne Glorious CORE**
- **Deine eigene Firmware**: Patches, Versionsnummer, Funktionen des Drehreglers, neue Fn-Kombinationen und Makros in einem Fenster auswählen

> [!WARNING]
> Dieses Projekt gehört nicht zu Glorious. Firmware flashen geschieht **auf eigene Gefahr**: Die Tastatur kann danach unbrauchbar
> sein, und die Garantie kann erlöschen. Alles hier ist nur für das Modell 100 % **ISO wired** mit Firmware **0002** gemacht.

**Nur Quellcode:** Fertige Programme, Treiber oder Firmware-Dateien gibt es hier nicht. [Selbst bauen](docs/building_de.md) erklärt
jeden Teil und wie du ihn baust. Das Firmware-Skript verändert **deine eigene Kopie** der offiziellen Datei. Gib das Ergebnis bitte
nicht weiter, denn der größte Teil davon gehört Glorious.

## Was funktioniert

| Teil | Stand |
|---|---|
| Gmmk3Tool | funktioniert an der Tastatur |
| Treiber für Dynamic Lighting | funktioniert an der Tastatur, mit Tasten, Logo und Seitenlichtern |
| Firmware 0003: Helligkeit und Lichtschalter behoben | an der Tastatur getestet: Die Helligkeit bleibt nach einem USB-Neustart erhalten |
| Firmware 0004: dieselben Korrekturen + Dynamic Lighting | an der Tastatur getestet: Windows erkennt sie ohne Treiber und kann die volle Helligkeit nutzen |
| Eigene Auswahl an Patches, Haltezeit des Drehreglers und Fn-Kombinationen | mit einer Auswahl an der Tastatur getestet |
| Eigene Funktionen für Drehen und Drücken des Reglers und Makros | nur im Emulator getestet |
| Rückweg zum Original 0002 mit dem Update-Skript | an der Tastatur getestet |
| Notfall-Wiederherstellung mit `dfu-write`, nur falls die Tastatur nicht mehr reagiert | Auslesen (`dfu-read`) funktioniert an der Tastatur, das Schreiben ist nur an einem simulierten Chip getestet |

## Welcher Weg passt zu mir?

| Du möchtest | Nimm |
|---|---|
| Dynamic Lighting, ohne die Firmware zu ändern | [den Treiber](docs/dynamic-lighting_de.md) |
| die richtige Helligkeit, ohne die Firmware zu ändern | den [Autostart-Helfer](docs/custom-firmware_de.md#ohne-flashen-autostart-helfer) |
| die richtige Helligkeit, direkt an der Ursache behoben | [Firmware 0003](docs/custom-firmware_de.md) |
| alles ohne Treiber und Helfer | [Firmware 0004](docs/custom-firmware_de.md) |
| nur bestimmte Patches, andere Drehregler-Funktionen, Makros oder eigene Fn-Kombinationen | [deine eigene Auswahl](docs/custom-firmware_de.md#deine-eigene-auswahl) |

## Tipp: Licht mit dem Drehregler ausschalten

Halte den Drehregler oben rechts etwa 3 Sekunden gedrückt, um alle LEDs aus- oder einzuschalten. Das geht mit jeder Firmware und ist von
Glorious nicht dokumentiert. Firmware 0003 und 0004 verkürzen das auf 1,5 Sekunden und beheben einen Fehler:
[mehr dazu](docs/custom-firmware_de.md#licht-aus-und-an-mit-dem-drehregler).

## Schnellstart

Du brauchst Windows 11 und das [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet build src\Gmmk3Tool -c Release
$tool = "build\dotnet\bin\Gmmk3Tool\release\Gmmk3Tool.exe"

& $tool list                                   # Tastatur suchen (nur lesen)
& $tool layout                                 # Tabelle aller LEDs
& $tool direct --rainbow --seconds 10 --send   # 10 Sekunden Regenbogen, nichts wird gespeichert
```

Befehle, die etwas ändern, zeigen zunächst nur an, was sie tun würden. Erst mit `--send` senden sie wirklich, die meisten
fragen vorher noch nach einer getippten Bestätigung. Einzige Ausnahme ist `restore`, das sofort sendet.

## Notfall: Die Tastatur reagiert nicht mehr

Halte **Leertaste + B** gedrückt und stecke dabei die Tastatur an. Das startet ihren Rettungsmodus. Danach kannst du
[die Original-Firmware zurückschreiben](docs/custom-firmware_de.md#original-firmware-schreiben).

## Dokumentation

- **[Selbst bauen](docs/building_de.md)**: was jeder Teil macht, was du brauchst, alle Baubefehle
- [Gmmk3Tool](src/Gmmk3Tool/Readme_de.md) und [Gmmk3Restore](src/Gmmk3Restore/Readme_de.md): jeder Befehl, jeder Parameter und seine Wirkung
- [Gmmk3FirmwareBuilder](src/Gmmk3FirmwareBuilder/Readme_de.md): deine eigene Firmware zusammenstellen
- [Treiber für Dynamic Lighting](docs/dynamic-lighting_de.md): installieren, entfernen
- [Eigene Firmware](docs/custom-firmware_de.md): der Fehler, deine eigene Auswahl, Fn-Kombinationen, QMK oder nicht, flashen, zurück zum Original
- [Protokoll und Gmmk3Tool](docs/protocol_de.md): Befehle, LED-Nummern, Flash-Abnutzung
- [Hilfsskripte](helper-scripts/Readme_de.md): was jedes Skript macht und verändert, alle Parameter
- [Benötigte Dateien von Glorious](vendor/Readme_de.md)

## Ordner

| Ordner | Inhalt |
|---|---|
| **`src/`** | **der Quellcode** |
| `src/Gmmk3Tool/` | Kommandozeilenprogramm |
| `src/Gmmk3Restore/` | stellt die Helligkeit nach dem Windows-Start wieder her |
| `src/Gmmk3FirmwareBuilder/` | Fenster-Programm für deine eigene Firmware |
| `src/Gmmk3.Hid/` | Bibliothek für die Programme |
| `src/Gmmk3LampArray/` | Treiber für Dynamic Lighting (UMDF2) |
| `src/firmware-patch/` | Code, der an die Firmware angehängt wird |
| **`helper-scripts/`** | **Hilfsskripte** zum Bauen, Installieren und Flashen, keine eigenständigen Programme |
| `docs/` | Anleitungen |
| `vendor/` | Platz für deine eigene Kopie der Glorious-Dateien (von Git ignoriert) |
| `build/` | entsteht beim Bauen (von Git ignoriert) |

## Lizenz

[MIT](LICENSE) für den Code in diesem Repository. Alles andere steht in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
