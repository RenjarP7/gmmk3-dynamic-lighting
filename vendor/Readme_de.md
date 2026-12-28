# Hier kommt deine eigene Kopie der Glorious-Dateien hin

[English](README.md) | **Deutsch**

Diese Dateien gehören Glorious und sind **nicht** Teil dieses Repositorys. Git ignoriert alles in diesem Ordner außer diesen Texten.

| Datei | Wofür | Quelle |
|---|---|---|
| `Gmmk3_Ditto_UK_Wired_104_V0002_20240726.bin` | bauen, Update, Rückweg | offizielles Paket, Ordner `USB` |
| `FWUpdate.exe` | Update | offizielles Paket, Ordner `USB` |
| `info.ini` | Update | offizielles Paket, Ordner `USB` |
| `bootloader.bin` | freiwillig, für einen der Emulator-Tests | Auszug aus deiner eigenen Tastatur |

**Offizielles Paket** (GMMK 3 100 % ISO wired, Firmware 0002), derselbe Download, den Glorious CORE benutzt:
<https://nyc3.digitaloceanspaces.com/gloriouscore/Glorious_Core/1.0.4_v0002_20240726_GMMK3_ISO_wired_100.zip>

**Falls der Link nicht mehr funktioniert**, findest du ihn in der offiziellen Liste aller Firmware-Versionen von Glorious:
<https://gloriouscore.nyc3.digitaloceanspaces.com/CORE2/versions-manifest.prod.json>

Suche dort nach `GMMK3100WiredISO`. Die Adresse bei `downloadPath` ist der Download. Dieses Projekt braucht die Version `0002`
(`version_device`). Steht dort eine neuere Version, passen ihre Dateien nicht und die Skripte lehnen sie ab.

Die Skripte prüfen den SHA-256 jeder Datei und brechen bei einer Abweichung ab:

```
528500099fcd6b5ea20d563de6577f742ce3452b433264fe160f418c05d2e15c  Gmmk3_Ditto_UK_Wired_104_V0002_20240726.bin
c06c9289720a7664843ccf16f5eaf9ef846e044410b66b745de7b0fce5ac897b  FWUpdate.exe
4c8c6d17f707e9b4ff3858bc9ecdc952cb2e9a554d84055208c541665eb40ef9  info.ini
```

`bootloader.bin` sind die ersten 18.904 Bytes eines vollständigen Auszugs, den du mit `Gmmk3Tool dfu-read` machst.
Ohne diese Datei überspringt der Test den Bootloader-Teil.
