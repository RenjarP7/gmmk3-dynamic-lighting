# Selbst bauen

[English](building.md) | **Deutsch**

Dieses Repository enthält **nur Quellcode**: keine fertigen Programme, keinen Treiber und keine Firmware zum Herunterladen.
Du baust dir selbst, was du brauchst. Alles Gebaute landet im Ordner `build/`, den Git ignoriert. Beim Bauen wird nichts
installiert und nichts geflasht.

## Was kann ich bauen?

| Teil | Was es macht | Brauche ich das? |
|---|---|---|
| [**Gmmk3Tool**](#1-gmmk3tool) | Kommandozeilenprogramm: stellt Farben, Profile und Standby-Zeiten ein und rettet die Tastatur nach einem misslungenen Update | ja, fang hier an |
| [**Gmmk3Restore**](#2-gmmk3restore) | Kleines Programm ohne Fenster. Stellt nach dem Windows-Start deine gespeicherte Helligkeit wieder her | nur mit der Original-Firmware |
| [**Treiber**](#3-treiber-für-dynamic-lighting) | Lässt die Tastatur in *Windows Dynamic Lighting* erscheinen | nur für Dynamic Lighting ohne neue Firmware |
| [**Firmware**](#4-firmware) | Behebt die Fehler bei Helligkeit und Lichtschalter in der Tastatur selbst (0003), ergänzt Dynamic Lighting (0004) oder enthält genau die Patches, die du auswählst | freiwillig, auf eigene Gefahr |
| [**Gmmk3FirmwareBuilder**](#5-gmmk3firmwarebuilder) | Fenster zum Auswählen von Patches, Versionsnummer, Drehregler-Einstellungen, Fn-Kombinationen und Makros | nur für deine eigene Auswahl |

`src/Gmmk3.Hid` ist eine gemeinsame Bibliothek. Sie wird mit den Programmen automatisch gebaut.

Hol dir zuerst den Quellcode und führe alle Befehle im Hauptordner aus:

```powershell
git clone <Adresse dieses Repositorys>
cd gmmk3-dynamic-lighting
```

## 1. Gmmk3Tool

**Du brauchst:** Windows 11 und das [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

```powershell
dotnet build src\Gmmk3Tool -c Release
```

**Ergebnis:** `build\dotnet\bin\Gmmk3Tool\release\Gmmk3Tool.exe`

Probiere es mit diesem Befehl aus, er liest nur:

```powershell
build\dotnet\bin\Gmmk3Tool\release\Gmmk3Tool.exe list
```

Alle Befehle erklärt die [Anleitung zu Gmmk3Tool](../src/Gmmk3Tool/Readme_de.md).

## 2. Gmmk3Restore

**Du brauchst:** dasselbe wie für das Gmmk3Tool

```powershell
dotnet build src\Gmmk3Restore -c Release
```

**Ergebnis:** `build\dotnet\bin\Gmmk3Restore\release\Gmmk3Restore.exe`

Das Programm wartet auf die Tastatur, sendet einen Befehl und beendet sich, siehe
[Anleitung zu Gmmk3Restore](../src/Gmmk3Restore/Readme_de.md). Sein Protokoll steht in
`%LOCALAPPDATA%\Gmmk3\restore-brightness.log`. Wie es bei jeder Anmeldung startet, steht in
[Eigene Firmware](custom-firmware_de.md#ohne-flashen-autostart-helfer).

## 3. Treiber für Dynamic Lighting

**Du brauchst:**

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Visual Studio 2022 mit „Desktopentwicklung mit C++“ und den Bibliotheken mit Spectre-Entschärfung
- Windows 11 SDK und [WDK](https://learn.microsoft.com/windows-hardware/drivers/download-the-wdk) in Version 10.0.26100, dazu die WDK-Komponente in Visual Studio

```powershell
powershell -ExecutionPolicy Bypass -File helper-scripts\build\Build-Driver.ps1
```

**Ergebnis:** `build\driver\Release\Gmmk3LampArray.dll` und `.inf`

Der Treiber ist noch nicht signiert. Das erledigt das Installationsskript auf deinem PC, siehe
[Treiber für Dynamic Lighting](dynamic-lighting_de.md).

## 4. Firmware

**Du brauchst:**

- WSL oder Linux mit einem ARM-Compiler und für die Tests zwei Python-Pakete:

  ```bash
  sudo apt install gcc-arm-none-eabi python3-unicorn python3-capstone
  ```
- deine eigene Kopie der offiziellen Glorious-Dateien in `vendor/`, siehe [vendor/Readme_de.md](../vendor/Readme_de.md)

```bash
python3 helper-scripts/build/build_firmware.py
```

**Ergebnis:** zwei Pakete in `build/firmware/` und eine `manifest.json` mit Prüfsummen und jeder geänderten Stelle

| Paket | Version | Inhalt |
|---|---|---|
| `bugfix/USB/` | 0003 | Original 0002 + Helligkeit und Lichtschalter behoben |
| `lamparray/USB/` | 0004 | 0003 + Dynamic Lighting ohne Treiber |

**Deine eigene Auswahl:** Wähle Patches, Versionsnummer, Drehregler-Funktionen, Fn-Kombinationen und Makros im [Fenster-Programm](#5-gmmk3firmwarebuilder). Oder
schreibe eine [`custom-firmware.json`](custom-firmware_de.md#deine-eigene-auswahl) und baue sie mit

```bash
python3 helper-scripts/build/build_firmware.py --config custom-firmware.json
python3 helper-scripts/build/test_firmware.py custom
```

Das Ergebnis liegt in `build/firmware/custom/USB/`.

**Was das Skript macht:** Es prüft, ob deine Datei das unveränderte Original ist, leitet einige Funktionsaufrufe um und hängt den
übersetzten Code aus `src/firmware-patch/hooks.c` an. Der Bootloader ist nicht in der Datei enthalten und bleibt unverändert.

**Immer dieselbe Datei:** Mit arm-none-eabi-gcc 14.2.1 und unverändertem Quellcode ist das Ergebnis jedes Mal identisch. Das
Update-Skript prüft diese Prüfsumme. Mit einer anderen Compiler-Version kann die Datei abweichen, siehe
[`-AllowOwnBuild`](../helper-scripts/Readme_de.md#start-gmmk3firmwareupdateps1).

**Teste sie** vor dem Flashen im Emulator. Das dauert einige Minuten, eine Tastatur ist nicht nötig:

```bash
python3 helper-scripts/build/test_firmware.py
```

Du kannst auch einzelne Teile starten, sogar gleichzeitig: `original`, `actions0`, `actions1`, `knob`, `bugfix`, `lamparray`, `custom`, `effects0` bis `effects6`,
`compare0` bis `compare6`, `stress1`, `stress2` und so weiter. Die [Skript-Anleitung](../helper-scripts/Readme_de.md#test_firmwarepy)
erklärt jeden Teil.

**Gib die fertigen Firmware-Dateien nicht weiter.** Der größte Teil davon gehört Glorious.
Wie du sie flashst und wieder zurückkommst, steht in [Eigene Firmware](custom-firmware_de.md).

## 5. Gmmk3FirmwareBuilder

**Du brauchst:** das .NET 8 SDK wie für Gmmk3Tool und alles aus [4. Firmware](#4-firmware)

```powershell
dotnet build src\Gmmk3FirmwareBuilder -c Release
build\dotnet\bin\Gmmk3FirmwareBuilder\release\Gmmk3FirmwareBuilder.exe
```

Es öffnet sich ein Fenster, in dem du auswählst, was in deine Firmware kommt. Ein Klick baut und testet sie. Es startet auf Englisch
und lässt sich auf Deutsch umschalten. Die Tastatur flasht es nie,
siehe [Anleitung für Gmmk3FirmwareBuilder](../src/Gmmk3FirmwareBuilder/Readme_de.md).

## Von vorn anfangen

Lösche den Ordner `build/`. Deine eigene Auswahl bleibt, wenn du sie als `custom-firmware.json` im Hauptordner gespeichert hast. Nutzt du den Autostart für die Helligkeit, entferne ihn vorher, denn er startet das Programm von dort.
