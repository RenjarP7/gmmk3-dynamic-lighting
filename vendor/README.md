# Put your own copy of the Glorious files here

**English** | [Deutsch](Readme_de.md)

These files belong to Glorious and are **not** part of this repository. Git ignores everything in this folder except these texts.

| File | Needed for | Source |
|---|---|---|
| `Gmmk3_Ditto_UK_Wired_104_V0002_20240726.bin` | building, updating, going back | official package, folder `USB` |
| `FWUpdate.exe` | updating | official package, folder `USB` |
| `info.ini` | updating | official package, folder `USB` |
| `bootloader.bin` | optional, one of the emulator tests | dump of your own keyboard |

**Official package** (GMMK 3 100% ISO wired, firmware 0002), the same download Glorious CORE uses:
<https://nyc3.digitaloceanspaces.com/gloriouscore/Glorious_Core/1.0.4_v0002_20240726_GMMK3_ISO_wired_100.zip>

**If the link no longer works**, look it up in the official list of all Glorious firmware versions:
<https://gloriouscore.nyc3.digitaloceanspaces.com/CORE2/versions-manifest.prod.json>

Search for `GMMK3100WiredISO`. The address next to `downloadPath` is the download. This project needs version `0002`
(`version_device`). If the list shows a newer version, its files do not fit and the scripts reject them.

The scripts check the SHA-256 of every file and stop if one is different:

```
528500099fcd6b5ea20d563de6577f742ce3452b433264fe160f418c05d2e15c  Gmmk3_Ditto_UK_Wired_104_V0002_20240726.bin
c06c9289720a7664843ccf16f5eaf9ef846e044410b66b745de7b0fce5ac897b  FWUpdate.exe
4c8c6d17f707e9b4ff3858bc9ecdc952cb2e9a554d84055208c541665eb40ef9  info.ini
```

`bootloader.bin` is the first 18,904 bytes of a full dump made with `Gmmk3Tool dfu-read`.
Without it, the test skips the bootloader part.
