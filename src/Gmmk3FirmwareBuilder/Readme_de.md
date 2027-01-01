# Gmmk3FirmwareBuilder

[English](README.md) | **Deutsch**

Fenster-Programm, mit dem du dir deine eigene Firmware zusammenstellst: Patches, Versionsnummer, Funktionen des Drehreglers,
Fn-Kombinationen und Makros auswählen, dann mit einem Klick bauen und testen.

**Die Tastatur fasst es nie an.** Nach bestandenem Test zeigt es nur den Befehl zum Flashen.

## Starten

Du brauchst das [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) und zum Bauen der Firmware WSL mit den Paketen und
Glorious-Dateien aus [Selbst bauen: Firmware](../../docs/building_de.md#4-firmware).

```powershell
dotnet build src\Gmmk3FirmwareBuilder -c Release
build\dotnet\bin\Gmmk3FirmwareBuilder\release\Gmmk3FirmwareBuilder.exe
```

Das Programm muss im Ordner des Repositorys bleiben, denn es benutzt die Skripte dort. Es startet in der Sprache von Windows (Deutsch oder
Englisch). Der letzte Knopf in der oberen Leiste schaltet um.

## Das Fenster

| Bereich | Was du dort machst |
|---|---|
| **Öffnen, Speichern, Speichern unter** | Die Auswahl ist eine kleine Textdatei, normalerweise `custom-firmware.json` im Hauptordner. Sie wird beim nächsten Start automatisch geöffnet. Git ignoriert sie. |
| **Patches wie 0003 / 0004** | Stellt alle Patches und den Drehregler wie in diesen Versionen ein. Versionsnummer, Fn-Kombinationen und Makros bleiben. |
| **Makros** | öffnet das [Makro-Fenster](#makros) |
| **Versionsnummer** | die Nummer, die die Tastatur später meldet |
| **Patches** | Schaltet jeden Patch ein oder aus. Zeige mit der Maus darauf, um zu sehen, was er macht. |
| **Drehregler** | Klicke auf einen Knopf und wähle, was Drehen nach links oder rechts macht, mit und ohne Fn, und was kurzes Drücken macht. Darunter: die Haltezeit für Licht an / aus und was doppeltes Drücken macht. |
| **Fn-Kombinationen** | Klicke auf eine Taste und wähle, was Fn + diese Taste macht. Die Beschriftung folgt deinem Tastaturlayout in Windows. |
| **Liste unten links** | Deine eigenen Kombinationen. Ein Doppelklick ändert eine, Entf entfernt sie. |
| **Bauen und testen** | Baut die Firmware und führt sie im Emulator aus, meist in weniger als einer Minute. Meldungen erscheinen unten rechts. |

Farben der Tasten und Drehregler-Knöpfe:

| Farbe | Bedeutung |
|---|---|
| dunkelblau | deine eigene Kombination |
| hellblau | Die Originalfirmware hat hier schon eine Funktion. Du kannst sie ersetzen. |
| weiß | frei, Fn ändert hier nichts |
| grau | nicht änderbar: Fn, Strg, Umschalt und Alt sowie Esc, das den Werksreset einleitet |

Alle Einstellungen, jede mögliche Aktion und das Format der Datei stehen in
[Eigene Firmware: deine eigene Auswahl](../../docs/custom-firmware_de.md#deine-eigene-auswahl).

## Makros

1. Klicke auf **Makros...** und dann auf **Neu**, und gib dem Makro einen Namen.
2. Klicke auf **Aufnehmen**, tippe, und klicke mit der Maus auf **Stopp**. Oder stelle die Schritte mit **Hinzufügen** zusammen.
3. Ändere einzelne Schritte per Doppelklick oder setze alle Pausen auf dieselbe Länge.
4. Klicke auf OK. Klicke dann auf eine Taste oder einen Drehregler-Knopf, wähle **Makro** und suche es aus.

| Einstellung | Wirkung |
|---|---|
| Pausen wie getippt | nimmt genau auf, wie lange du jede Taste gedrückt und gewartet hast |
| feste Pause | ignoriert dein Tempo und setzt diese Pause vor jede Taste. 0 = so schnell wie möglich. |
| Alle Pausen setzen | ändert nachträglich die Pausen eines fertigen Makros |

Während der Aufnahme kommen die Tasten nicht bei Windows an. So kannst du auch Alt + Tab oder die Windows-Taste aufnehmen. Die Aufnahme
läuft nur, solange dieses Fenster vorne ist, und endet, sobald du zu einem anderen wechselst. Medientasten lassen sich nicht aufnehmen, du
kannst sie aber als Schritt hinzufügen.

Was Makros können und wie du sie stoppst, steht in [Eigene Firmware: Makros](../../docs/custom-firmware_de.md#makros).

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
