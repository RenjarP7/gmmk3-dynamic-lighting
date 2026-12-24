# Gmmk3Restore

[English](README.md) | **Deutsch**

Kleines Programm **ohne Fenster**, das nach dem Windows-Start die gespeicherte Helligkeit der Tastatur wieder anwendet.

## Brauche ich das?

| Firmware | Nötig? |
|---|---|
| 0002 (Original) | ja, wenn dich der Sprung der Helligkeit auf 100 % stört |
| 0003, 0004 | nein, sie behalten die Helligkeit von selbst |

Es stellt die Helligkeit einmal bei der Anmeldung richtig. Wacht der PC später aus dem Standby auf, können die LEDs von Firmware 0002
wieder auf 100 % springen. Die [Ursache](../../docs/custom-firmware_de.md#der-helligkeitsfehler) beheben nur Firmware 0003 und 0004.

## Was es macht

1. Es wartet bis zu 30 Sekunden, bis die Tastatur (`342D:E3D1`) angeschlossen ist.
2. Es wartet 2 weitere Sekunden, damit die Tastatur bereit ist.
3. Es aktiviert das angegebene Profil und die Ebene. Die Tastatur lädt dabei ihre gespeicherten Einstellungen neu, auch die Helligkeit.
   Klappt das nicht, versucht es das insgesamt dreimal, mit 2 Sekunden Pause.
4. Es schreibt das Ergebnis ins Protokoll und beendet sich. Es läuft nicht im Hintergrund weiter.

**Auswirkungen auf die Tastatur:**

- **Sie wechselt zum angegebenen Profil und zur angegebenen Ebene.** Benutzt du normalerweise Profil 2, musst du das angeben, sonst
  landest du in Profil 1.
- Jeder Lauf löscht drei Sektoren im Einstellungsspeicher. Einmal pro Anmeldung ist das unbedenklich, aber starte es nicht in einer
  Schleife.
- Farben, Effekte und die Helligkeitsstufe selbst werden nicht verändert.

## Bauen

Du brauchst das [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet build src\Gmmk3Restore -c Release
```

Ergebnis: `build\dotnet\bin\Gmmk3Restore\release\Gmmk3Restore.exe`

## Automatisch starten

Das [Installationsskript](../../helper-scripts/Readme_de.md#install-gmmk3brightnessautostartps1) legt eine geplante Aufgabe an.
Administratorrechte sind nicht nötig. Nimm die Nummer deines eigenen Profils:

```powershell
powershell -ExecutionPolicy Bypass -File helper-scripts\brightness-autostart\Install-Gmmk3BrightnessAutostart.ps1 -Profile 1
```

## Von Hand starten

> [!NOTE]
> Das Programm **sendet sofort**, ohne Rückfrage und ohne Dry run. Willst du die Schritte auf dem Bildschirm sehen, nimm
> [`Gmmk3Tool restore`](../Gmmk3Tool/Readme_de.md#restore) mit denselben Parametern.

```powershell
build\dotnet\bin\Gmmk3Restore\release\Gmmk3Restore.exe --profile 2 --layer 1
```

| Parameter | Werte | Standard | Wirkung |
|---|---|---|---|
| `--profile` | 1 bis 3 | `1` | Profil, das aktiviert wird. **Die Tastatur wechselt dorthin.** Kleinere oder größere Zahlen werden zu 1 oder 3. |
| `--layer` | 1 bis 3 | `1` | Ebene, die aktiviert wird, wie `--profile` |
| `--timeout` | Sekunden | `30` | wie lange es auf die Tastatur wartet. Mit `0` sieht es nur einmal nach. |

Ein unbekannter Parameter wird im Protokoll vermerkt und sonst nicht beachtet.

## Protokoll und Exit-Codes

Das Programm zeigt nichts an. Sieh stattdessen ins Protokoll (auf Englisch):

```powershell
Get-Content "$env:LOCALAPPDATA\Gmmk3\restore-brightness.log" -Tail 10
```

Bei Erfolg steht dort `profile commit 1/1 sent (ok)`. Jeder Lauf ergänzt ein paar Zeilen. Die Datei kannst du jederzeit löschen.

| Exit-Code | Bedeutung |
|---|---|
| 0 | gesendet |
| 1 | Tastatur nicht rechtzeitig gefunden, nichts gesendet |
| 2 | Senden dreimal fehlgeschlagen, oder ein Parameter hat einen falschen Wert |

Die geplante Aufgabe zeigt diesen Code in der Aufgabenplanung als *Ergebnis der letzten Ausführung*.
