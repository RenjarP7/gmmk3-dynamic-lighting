# Build it yourself

**English** | [Deutsch](building_de.md)

This repository contains **source code only**: no programs, no driver and no firmware to download. You build what you need.
Everything you build goes to the folder `build/`, which Git ignores. Building does not install or flash anything.

## What can I build?

| Part | What it does | Do I need it? |
|---|---|---|
| [**Gmmk3Tool**](#1-gmmk3tool) | Command line tool: sets colours, profiles and standby times, and rescues the keyboard after a failed update | yes, start here |
| [**Gmmk3Restore**](#2-gmmk3restore) | Small program without a window. Applies your stored brightness again after Windows starts | only with the original firmware |
| [**Driver**](#3-dynamic-lighting-driver) | Makes the keyboard appear in *Windows Dynamic Lighting* | only for Dynamic Lighting without new firmware |
| [**Firmware**](#4-firmware) | Fixes the bugs with brightness and light switch in the keyboard itself (0003), adds Dynamic Lighting (0004), or contains exactly the patches you choose | optional, at your own risk |
| [**Gmmk3FirmwareBuilder**](#5-gmmk3firmwarebuilder) | Window for choosing patches, version number, knob settings, Fn combinations and macros | only if you want your own selection |

`src/Gmmk3.Hid` is a shared library. It is built automatically together with the programs.

First get the source code, and run all commands in its main folder:

```powershell
git clone <address of this repository>
cd gmmk3-dynamic-lighting
```

## 1. Gmmk3Tool

**You need:** Windows 11 and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

```powershell
dotnet build src\Gmmk3Tool -c Release
```

**Result:** `build\dotnet\bin\Gmmk3Tool\release\Gmmk3Tool.exe`

Test it with this command, which only reads:

```powershell
build\dotnet\bin\Gmmk3Tool\release\Gmmk3Tool.exe list
```

All commands are explained in the [guide for Gmmk3Tool](../src/Gmmk3Tool/README.md).

## 2. Gmmk3Restore

**You need:** the same as for Gmmk3Tool

```powershell
dotnet build src\Gmmk3Restore -c Release
```

**Result:** `build\dotnet\bin\Gmmk3Restore\release\Gmmk3Restore.exe`

It waits for the keyboard, sends one command and exits, see the [guide for Gmmk3Restore](../src/Gmmk3Restore/README.md). Its log is `%LOCALAPPDATA%\Gmmk3\restore-brightness.log`.
To run it at every sign-in, see [custom-firmware.md](custom-firmware.md#without-flashing-autostart-helper).

## 3. Dynamic Lighting driver

**You need:**

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Visual Studio 2022 with "Desktop development with C++" and the Spectre-mitigated libraries
- Windows 11 SDK and [WDK](https://learn.microsoft.com/windows-hardware/drivers/download-the-wdk), version 10.0.26100, with the WDK component in Visual Studio

```powershell
powershell -ExecutionPolicy Bypass -File helper-scripts\build\Build-Driver.ps1
```

**Result:** `build\driver\Release\Gmmk3LampArray.dll` and `.inf`

The driver is not signed yet. The install script does that on your PC, see [dynamic-lighting.md](dynamic-lighting.md).

## 4. Firmware

**You need:**

- WSL or Linux with an ARM compiler and, for the tests, two Python packages:

  ```bash
  sudo apt install gcc-arm-none-eabi python3-unicorn python3-capstone
  ```
- your own copy of the official Glorious files in `vendor/`, see [vendor/README.md](../vendor/README.md)

```bash
python3 helper-scripts/build/build_firmware.py
```

**Result:** two packages in `build/firmware/`, and `manifest.json` with checksums and a list of every changed place

| Package | Version | Content |
|---|---|---|
| `bugfix/USB/` | 0003 | original 0002 + fixes for brightness and light switch |
| `lamparray/USB/` | 0004 | 0003 + Dynamic Lighting without a driver |

**Your own selection:** choose the patches, the version number, knob functions, Fn combinations and macros in the
[window program](#5-gmmk3firmwarebuilder), or write a [`custom-firmware.json`](custom-firmware.md#your-own-selection) and build it with

```bash
python3 helper-scripts/build/build_firmware.py --config custom-firmware.json
python3 helper-scripts/build/test_firmware.py custom
```

The result is in `build/firmware/custom/USB/`.

**What the script does:** it checks that your file is the unchanged original, redirects a few function calls and appends the
compiled code from `src/firmware-patch/hooks.c`. The bootloader is not part of the file and is not changed.

**Always the same file:** with arm-none-eabi-gcc 14.2.1 and unchanged source code, the result is identical every time. The update
script checks this checksum. With another compiler version the file can differ, see
[`-AllowOwnBuild`](../helper-scripts/README.md#start-gmmk3firmwareupdateps1).

**Test it** in an emulator before you flash. This takes several minutes, and no keyboard is needed:

```bash
python3 helper-scripts/build/test_firmware.py
```

You can also run single parts, even at the same time: `original`, `actions0`, `actions1`, `knob`, `bugfix`, `lamparray`, `custom`, `effects0` to `effects6`, `compare0` to
`compare6`, `stress1`, `stress2` and so on. The [script guide](../helper-scripts/README.md#test_firmwarepy) explains each part.

**Do not share the finished firmware files.** Most of their content belongs to Glorious.
How to flash them and how to go back is described in [custom-firmware.md](custom-firmware.md).

## 5. Gmmk3FirmwareBuilder

**You need:** the .NET 8 SDK as for Gmmk3Tool, and everything from [4. Firmware](#4-firmware)

```powershell
dotnet build src\Gmmk3FirmwareBuilder -c Release
build\dotnet\bin\Gmmk3FirmwareBuilder\release\Gmmk3FirmwareBuilder.exe
```

A window opens in which you choose what goes into your firmware. One click builds and tests it. It starts in English and can be switched to
German. It never flashes the keyboard, see the
[guide for Gmmk3FirmwareBuilder](../src/Gmmk3FirmwareBuilder/README.md).

## Start over

Delete the folder `build/`. Your own selection stays, if you saved it as `custom-firmware.json` in the main folder. If you use the brightness autostart, remove that first, because it starts the program from there.
