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

Das Programm muss im Ordner des Repositorys bleiben, denn es benutzt die Skripte dort. Es startet auf Englisch. Mit dem letzten Knopf in
der oberen Leiste (**Deutsch**) schaltest du auf Deutsch um und wieder zurück. Diese Anleitung nennt die deutschen Beschriftungen.

## Von der Auswahl auf die Tastatur

1. Wähle aus, was du möchtest. Beim ersten Start sind alle Patches von Firmware 0004 ausgewählt, mit der Versionsnummer `0100`.
2. **Speichere** deine Auswahl, damit du sie später ändern kannst.
3. Klicke auf **Bauen und testen**. Das dauert auf den meisten PCs weniger als eine Minute. Solange es läuft, heißt der Knopf **Abbrechen**.
4. Sind alle Tests bestanden, erscheint unten der Befehl zum Flashen. Klicke auf **Flash-Befehl kopieren**. Der Befehl gehört zu genau
   diesen Einstellungen: Änderst du etwas, verschwindet er, bis du neu baust.
5. Lies vor dem ersten Mal, [wie du flashst](../../docs/custom-firmware_de.md#flashen). Führe den Befehl dann in PowerShell im Hauptordner des
   Repositorys aus. Er fragt nach einer getippten Bestätigung.

Das Ergebnis liegt in `build\firmware\custom\USB\`. Jeder Build ersetzt den vorigen.

## Das Fenster

| Bereich | Was du dort machst |
|---|---|
| **Öffnen, Speichern, Speichern unter** | Die Auswahl ist eine kleine Textdatei, normalerweise `custom-firmware.json` im Hauptordner. Sie wird beim nächsten Start automatisch geöffnet. Git ignoriert sie. Ein `*` im Titel heißt, dass es ungespeicherte Änderungen gibt. |
| **Patches wie 0003 / 0004** | Stellt alle Patches und den Drehregler wie in diesen Versionen ein. Versionsnummer, Fn-Kombinationen und Makros bleiben. |
| **Makros** | öffnet das [Makro-Fenster](#makros) |
| **Versionsnummer** | Die Nummer, die die Tastatur später meldet. Nimm für jeden Build eine neue. Das Feld wird rot, wenn die Nummer nicht geht: 4 Stellen, `0`-`9` und `A`-`F`, höher als `0002`. |
| **Patches** | Schaltet jeden [Patch](#patches) ein oder aus. Zeige mit der Maus darauf, um zu sehen, was er macht. |
| **Drehregler** | Klicke auf einen Knopf und [wähle, was er macht](#eine-aktion-auswählen): nach links und rechts drehen, mit und ohne Fn, und kurz drücken. Außerdem stellst du hier die Haltezeit für Licht an / aus ein (0,3 bis 10 Sekunden) und was doppeltes Drücken macht. |
| **Fn-Kombinationen** | Klicke auf eine Taste und [wähle](#eine-aktion-auswählen), was Fn + diese Taste macht. Die Taste **Regler** oben rechts ist Fn + kurzes Drücken des Drehreglers. Die Beschriftung folgt deinem Tastaturlayout in Windows. Zeige auf eine Taste, um zu sehen, was sie gerade macht. |
| **Liste unten links** | Deine eigenen Kombinationen. Ein Doppelklick ändert eine, Entf entfernt sie. |
| **Feld unten rechts** | Meldungen vom Bauen und Testen |
| **Bauen und testen** | Baut die Firmware und führt sie im Emulator aus. Ungespeicherte Änderungen sind dabei, werden aber nicht gespeichert. |
| **Flash-Befehl kopieren** | Kopiert den Befehl zum Flashen. Geht nur nach bestandenem Test. |

Farben der Tasten und Drehregler-Knöpfe:

| Farbe | Bedeutung |
|---|---|
| dunkelblau | deine eigene Kombination |
| hellblau | Die Originalfirmware hat hier schon eine Funktion. Du kannst sie ersetzen. |
| weiß | frei, Fn ändert hier nichts |
| grau | nicht änderbar: Fn, Strg, Umschalt und Alt sowie Esc, das den Werksreset einleitet |

### Patches

| Im Fenster | In der Datei |
|---|---|
| Helligkeit korrigieren | `brightnessFix` |
| Lichtschalter korrigieren | `lightSwitchFix` |
| Windows Dynamic Lighting ohne Treiber | `dynamicLighting` |
| Voller Helligkeitsbereich für Windows | `fullBrightnessForWindows` |
| Fn + Alt + Pfeiltasten wechseln Profil und Ebene | `profileKeys`. Das ist kein Patch, sondern das Verhalten des Originals: Nimm den Haken heraus, um es abzuschalten. |

### Eine Aktion auswählen

Ein Klick auf eine Taste oder einen Drehregler-Knopf öffnet ein kleines Fenster:

| Was sie tut | Wirkung |
|---|---|
| Wie im Original | entfernt deine eigene Einstellung. Die Originalfunktion steht daneben. |
| Funktion der Tastatur | Licht an / aus, Helligkeit, Effekte, Farbe, Profil, Ebene, Windows-Taste sperren |
| Medien und Programme | Wiedergabe, nächster Titel, Ton aus, Lautstärke, Rechner, Browser und so weiter |
| Taste oder Tastenkombination | eine Taste, auf Wunsch zusammen mit Strg, Umschalt, Alt und Win. Auch `F13` bis `F24` gehen, aber nur einzeln. |
| Maus | Maustasten und Mausrad |
| Makro | eines deiner [Makros](#makros). **Makros bearbeiten...** öffnet von hier aus das Makro-Fenster. |
| Keine Funktion | die Taste oder der Drehregler macht nichts |

Alle Einstellungen, jede mögliche Aktion und das Format der Datei stehen in
[Eigene Firmware: deine eigene Auswahl](../../docs/custom-firmware_de.md#deine-eigene-auswahl).

## Makros

1. Klicke auf **Makros...** und dann auf **Neu**, und gib dem Makro einen Namen.
2. Klicke auf **Aufnehmen**, tippe, und klicke mit der Maus auf **Stopp**. Oder stelle die Schritte mit **Hinzufügen...** zusammen.
3. Ändere einzelne Schritte per Doppelklick oder setze alle Pausen auf dieselbe Länge.
4. Klicke auf OK. Klicke dann auf eine Taste oder einen Drehregler-Knopf, wähle **Makro** und suche es aus. Ein Makro macht erst
   etwas, wenn es auf einer Taste oder dem Drehregler liegt.

**Links** stehen alle Makros. **Löschen** entfernt ein Makro nach einer Rückfrage auch von den Tasten, die es benutzen. Benennst du ein
Makro um, behalten die Tasten es.

**In der Mitte** stehen die Schritte des ausgewählten Makros:

| Knopf | Wirkung |
|---|---|
| Hinzufügen... | fügt einen Schritt hinter dem ausgewählten ein, sonst am Ende: Taste oder Kombination tippen, Taste drücken und halten, loslassen, Pause, Medien, Maus |
| Ändern... | ändert den ausgewählten Schritt, wie ein Doppelklick |
| Entfernen | entfernt die ausgewählten Schritte, wie Entf |
| Nach oben, Nach unten | verschiebt den ausgewählten Schritt |

Unter der Liste siehst du die Zahl der Schritte und wie lange das Makro dauert. Ein Fehler, etwa das Loslassen einer nicht gedrückten Taste,
erscheint dort in Rot. Er muss behoben sein, bevor du auf OK klicken kannst.

**Die Aufnahme** hängt die neuen Schritte hinten an das Makro an:

| Einstellung | Wirkung |
|---|---|
| Pausen wie getippt | behält genau bei, wie lange du jede Taste gedrückt und gewartet hast |
| feste Pause zwischen den Tasten | ignoriert dein Tempo und setzt diese Pause vor jede Taste. 0 = so schnell wie möglich. |
| Alle Pausen dieses Makros auf diesen Wert setzen | ändert die Pausen, die schon im Makro stehen. 0 entfernt sie. |

Während der Aufnahme kommen die Tasten nicht bei Windows an. So kannst du auch Alt + Tab oder die Windows-Taste aufnehmen. Die Aufnahme
läuft nur, solange dieses Fenster vorne ist, und endet, sobald du zu einem anderen wechselst. Medientasten lassen sich nicht aufnehmen, du
kannst sie aber als Schritt hinzufügen.

**Nimm keine Passwörter auf.** Makros stehen lesbar in der Datei und in der Firmware.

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
| Diese Datei ist nicht verwendbar | Die Datei hat einen Fehler, zum Beispiel eine unbekannte Einstellung oder eine unmögliche Aktion. Die Meldung sagt, wo. |
| Der Ordner des Repositorys wurde nicht gefunden | Starte das Programm von seinem Platz in `build\` oder aus dem Hauptordner |
| `dotnet build` kann die `.exe` nicht schreiben | Schließe zuerst das Programm |
| Das Update-Skript meldet, dass die Tastatur diese Version schon hat | Nimm eine neue Versionsnummer und baue neu, oder hänge `-Reinstall` an den Befehl an |
