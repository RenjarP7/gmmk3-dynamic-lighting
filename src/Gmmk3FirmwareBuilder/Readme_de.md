# Gmmk3FirmwareBuilder

[English](README.md) | **Deutsch**

Fenster-Programm, mit dem du dir deine eigene Firmware zusammenstellst: Patches, Versionsnummer, Drehregler und eigene Fn-Kombinationen
auswählen, dann mit einem Klick bauen und testen.

**Die Tastatur fasst es nie an.** Nach bestandenem Test zeigt es nur den Befehl zum Flashen.

## Starten

Du brauchst das [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) und zum Bauen der Firmware WSL mit den Paketen und
Glorious-Dateien aus [Selbst bauen: Firmware](../../docs/building_de.md#4-firmware).

```powershell
dotnet build src\Gmmk3FirmwareBuilder -c Release
build\dotnet\bin\Gmmk3FirmwareBuilder\release\Gmmk3FirmwareBuilder.exe
```

Das Programm muss im Ordner des Repositorys bleiben, denn es benutzt die Skripte dort. Es startet in der Sprache von Windows (Deutsch oder
Englisch). Der Knopf ganz rechts in der oberen Leiste schaltet um.

## Das Fenster

| Bereich | Was du dort machst |
|---|---|
| **Öffnen, Speichern, Speichern unter** | Die Auswahl ist eine kleine Textdatei, normalerweise `custom-firmware.json` im Hauptordner. Sie wird beim nächsten Start automatisch geöffnet. Git ignoriert sie. |
| **Patches wie 0003 / 0004** | Stellt alle Patches und den Drehregler wie in diesen Versionen ein. Versionsnummer und Fn-Kombinationen bleiben. |
| **Patches** | Schaltet jeden Patch ein oder aus. Zeige mit der Maus darauf, um zu sehen, was er macht. |
| **Drehregler und Version** | Versionsnummer, Haltezeit des Drehreglers und was doppeltes Drücken macht |
| **Fn-Kombinationen** | Klicke auf eine Taste und wähle, was Fn + diese Taste macht. Die Beschriftung folgt deinem Tastaturlayout in Windows. |
| **Liste unten links** | Deine eigenen Kombinationen. Ein Doppelklick ändert eine, Entf entfernt sie. |
| **Bauen und testen** | Baut die Firmware und führt sie im Emulator aus, meist in weniger als einer Minute. Meldungen erscheinen unten rechts. |

Farben der Tasten:

| Farbe | Bedeutung |
|---|---|
| dunkelblau | deine eigene Kombination |
| hellblau | Die Originalfirmware hat hier schon eine Funktion. Du kannst sie ersetzen. |
| weiß | frei, Fn ändert hier nichts |
| grau | nicht änderbar: Fn, Strg, Umschalt und Alt sowie Esc, das den Werksreset einleitet |

Alle Einstellungen, jede mögliche Aktion und das Format der Datei stehen in
[Eigene Firmware: deine eigene Auswahl](../../docs/custom-firmware_de.md#deine-eigene-auswahl).

## Kommandozeile

| Argument | Wirkung |
|---|---|
| *(keins)* | öffnet `custom-firmware.json` im Hauptordner, falls vorhanden |
| eine Datei | öffnet diese Datei |

Möchtest du das Fenster nicht benutzen, schreibe die Datei von Hand und starte `build_firmware.py --config`, siehe
[Skript-Anleitung](../../helper-scripts/Readme_de.md#build_firmwarepy).

## Probleme

| Meldung | Lösung |
|---|---|
| `vendor/... is missing` | Kopiere die Glorious-Dateien dorthin, siehe [vendor/Readme_de.md](../../vendor/Readme_de.md) |
| `arm-none-eabi-gcc` oder ein Python-Modul wird nicht gefunden | Installiere die Pakete in WSL, siehe [Selbst bauen](../../docs/building_de.md#4-firmware) |
| **TEST NICHT BESTANDEN** | Flashe diese Version nicht. Die Zeilen mit `FAILED` sagen, was nicht stimmt. |
