# Helper scripts

**English** | [Deutsch](Readme_de.md)

**These are not the programs of this project.** The source code of the programs, driver and firmware patch is in [`src/`](../src).
The scripts here only help you to build, install or flash them. Every script starts with a `HELPER SCRIPT` header that says what it
does and what it changes.

| Script | What it does | What it changes | Administrator |
|---|---|---|---|
| **`build/`** | | | |
| [`Build-Driver.ps1`](#build-driverps1) | builds the Dynamic Lighting driver | `build/` and the generated `Lamps.g.h` | no |
| [`build_firmware.py`](#build_firmwarepy) | builds firmware 0003 and 0004, or your own selection, from your own original | `build/` | no |
| [`test_firmware.py`](#test_firmwarepy) | tests the firmware in an emulator | nothing | no |
| **`firmware-update/`** | | | |
| [`Start-Gmmk3FirmwareUpdate.ps1`](#start-gmmk3firmwareupdateps1) | checks a firmware package | nothing | no |
| the same with `-Update` | flashes the package after a typed confirmation | **the keyboard's firmware** | no |
| **`driver/`** | | | |
| [`Install-Gmmk3LampArray.ps1`](#install-gmmk3lamparrayps1) | signs and installs the driver | your PC: driver, device, trusted certificate | **yes** |
| [`Uninstall-Gmmk3LampArray.ps1`](#uninstall-gmmk3lamparrayps1) | removes all of that | your PC | **yes** |
| **`brightness-autostart/`** | | | |
| [`Install-Gmmk3BrightnessAutostart.ps1`](#install-gmmk3brightnessautostartps1) | starts Gmmk3Restore at every sign-in | your PC: a scheduled task or shortcut | no |
| [`Uninstall-Gmmk3BrightnessAutostart.ps1`](#uninstall-gmmk3brightnessautostartps1) | removes it | your PC | no |
| **`recovery/`** | | | |
| [`Install-Wb32DfuWinUsb.ps1`](#install-wb32dfuwinusbps1) | sets up USB access for the recovery mode | your PC: USB driver, trusted certificate | **yes** |
| [`Uninstall-Wb32DfuWinUsb.ps1`](#uninstall-wb32dfuwinusbps1) | removes it | your PC | **yes** |

## How to run them

Run all scripts from the main folder of the repository. PowerShell scripts (`.ps1`) run in Windows:

```powershell
powershell -ExecutionPolicy Bypass -File helper-scripts\build\Build-Driver.ps1
```

`-ExecutionPolicy Bypass` applies only to this one call and does not change a Windows setting. For scripts that need an
administrator, first open PowerShell with *Run as administrator*. They stop at once if the rights are missing.

Python scripts (`.py`) run in WSL or Linux:

```bash
python3 helper-scripts/build/build_firmware.py
```

A *switch* is a parameter without a value: write it to turn it on, leave it out to keep it off.

---

## build/

What you need to install first is described in [Build it yourself](../docs/building.md).

### Build-Driver.ps1

Builds the Windows driver for Dynamic Lighting. It installs nothing.

1. Finds MSBuild of your Visual Studio 2022 installation.
2. Builds `Gmmk3Tool` and uses it to write the lamp table `src/Gmmk3LampArray/Lamps.g.h` again (positions, LED numbers, keys).
3. Builds the driver. Result: `Gmmk3LampArray.dll` and `.inf` in `build\driver\<Configuration>\`.

Firmware 0004 uses the same lamp table. If the table changes, build the firmware again too.

| Parameter | Values | Default | Effect |
|---|---|---|---|
| `-Configuration` | `Release`, `Debug` | `Release` | `Debug` builds without optimisation, for finding errors. Use the same value for the install script. |

### build_firmware.py

Builds the patched firmware from your own copy of the original 0002. It flashes nothing.

1. Checks the SHA-256 of the original in `vendor/` and stops if the file is not the expected one.
2. Compiles `src/firmware-patch/hooks.c` with the ARM compiler, once for each variant.
3. Redirects a few function calls of the original to the new code, changes the version number and appends the new code. Every place
   is compared with the expected old content first. If something is different, the script stops.
4. Writes one package per variant to `build/firmware/<variant>/USB/`, each with the `.bin`, a matching `info.ini` and `FWUpdate.exe`.
5. Writes `build/firmware/manifest.json` with size, checksums, the chosen patches and every changed place.

| Parameter | Values | Default | Effect |
|---|---|---|---|
| *(none)* | | | builds the two fixed variants `bugfix` (0003) and `lamparray` (0004) |
| `--config` | file | none | builds only the variant `custom`, with the patches, version number, knob settings, Fn combinations and macros of this file. The format is explained in [your own selection](../docs/custom-firmware.md#your-own-selection). An earlier `custom` build is replaced, 0003 and 0004 stay. |

```bash
python3 helper-scripts/build/build_firmware.py --config custom-firmware.json
```

The window program [Gmmk3FirmwareBuilder](../src/Gmmk3FirmwareBuilder/README.md) writes this file and starts the script for you.

The build is **reproducible**: the same source code and the same compiler (arm-none-eabi-gcc 14.2.1) always give exactly the same
files. That is why the update script can check fixed checksums. Another compiler version can give a different file, see
[`-AllowOwnBuild`](#start-gmmk3firmwareupdateps1).

### test_firmware.py

Runs the original and your builds in an ARM emulator and compares them. No keyboard is needed or touched. Build the firmware
first. The script ends with the number of passed checks; its exit code is 0 only if all of them passed.

| Argument | What it tests |
|---|---|
| *(none)* | everything below, one after the other (several minutes) |
| `original` | the bugs with brightness and light switch really appear with the original |
| `actions0`, `actions1` | every action that you can put on a Fn key: does the PC, or the keyboard, get exactly this? Half of them each. |
| `knob` | builds test versions that put every possible action on the knob, and macros: right function, right order, right pauses, no key stays pressed. Needs the ARM compiler. |
| `bugfix` | 0003: brightness, light switch of the knob, every key with and without Fn, all USB answers compared with the original, the update process with the bootloader code |
| `lamparray` | the same for 0004, plus the whole Windows Dynamic Lighting interface |
| `custom` | your own selection: everything above that fits the chosen patches, and your own Fn combinations, knob functions and macros |
| `effects0` ... `effects6` | 0004: every keyboard effect continues correctly after Windows lets go of the lights |
| `compare0` ... `compare6` | 0004 without Dynamic Lighting behaves exactly like 0003: same memory, LEDs, brightness and flash |
| `stress1`, `stress2`, ... | 0004: random keys, sleep and USB traffic at random moments; every number is a different random run |

Each part of `effects` and `compare` covers some of the 19 effects, so you can run the parts at the same time in several windows.
The bootloader test needs the optional `vendor/bootloader.bin` and is skipped without it.

An emulator cannot check real USB timing, the electronics or how Windows reacts. The unchanged versions 0003 and 0004 are also tested on
the keyboard.

---

## firmware-update/

### Start-Gmmk3FirmwareUpdate.ps1

Checks a firmware package and, **only with `-Update`**, flashes it. The flashing itself is done by the official `FWUpdate.exe`; the
script only starts it, gives the start command and shows the progress. Glorious CORE is not needed.

It knows these three versions and compares every file with a fixed checksum. In addition there is your own selection, `custom`:

| `-Variant` | Version | Content | Folder | SHA-256 of the `.bin` |
|---|---|---|---|---|
| `original` | 0002 | unchanged file from Glorious | `vendor\` | `528500099FCD6B5E...` |
| `bugfix` | 0003 | fixes for brightness and light switch | `build\firmware\bugfix\USB\` | `1BA12624AC3550CC...` |
| `lamparray` | 0004 | the same fixes + Dynamic Lighting without a driver | `build\firmware\lamparray\USB\` | `F42FBD3B6CD38ABE...` |
| `custom` | yours | [your own selection](../docs/custom-firmware.md#your-own-selection) | `build\firmware\custom\USB\` | the one your last build wrote to `manifest.json` |

The first three are tested on the keyboard with this script, `original` also as the way back. `custom` is tested
[with one selection](../docs/custom-firmware.md#what-is-tested-on-the-keyboard).

The full checksums are at the top of the script. `FWUpdate.exe` and `info.ini` are checked in the same way.

**Without `-Update`** the script only reads:

1. It shows the package and checks the SHA-256 of `.bin`, `FWUpdate.exe` and `info.ini`.
2. It checks the important values in `info.ini` (USB IDs, no factory reset after the update).
3. It shows the connected keyboard and its firmware version.

**With `-Update`** it continues only if all of this is true:

- all checksums and values are correct
- exactly one keyboard is connected, and it is not in the recovery mode
- the keyboard does not have the version you want to flash already (except with `-Reinstall`). If it has a version the script does not know,
  such as an earlier build of your own, you get a warning.
- coming from 0001, the target is the original 0002 (all other variants need 0002 first)
- for a firmware with Dynamic Lighting, the driver is not installed any more
- `FWUpdate.exe`, Glorious CORE, Gmmk3Tool and Gmmk3Restore are not running

Then you have to type `UPDATE`. The keyboard does not react for about a minute and reports the new version at the end.
**Do not unplug it during this time.** If something goes wrong while writing, the script leaves `FWUpdate.exe` open on purpose, so
that it never interrupts a write.

| Parameter | Values | Default | Effect |
|---|---|---|---|
| `-Variant` | `original`, `bugfix`, `lamparray`, `custom` | `original` | which firmware is checked or flashed |
| `-Update` | switch | off | really flashes. Without it, nothing is changed. |
| `-AllowOwnBuild` | switch | off | only for `bugfix` and `lamparray`: also accepts a `.bin` with a different checksum if it is the one your last build wrote to `manifest.json`. Needed with another compiler version or changed source code. Such a file is **not** the tested one, so run `test_firmware.py` first. Damaged files are still rejected. |
| `-Reinstall` | switch | off | also flashes the version that the keyboard already has. Needed after a new build with the same version number. |
| `-PackageDir` | folder | see table above | takes the package from another folder. The checksums must be correct there too. |
| `-Port` | number | `8124` | local port for talking to `FWUpdate.exe`. The program always uses 8124, so do not change it for normal use. |

```powershell
# check 0004, changes nothing
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant lamparray
# flash 0003
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant bugfix -Update
# flash your own selection
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant custom -Update
# back to the original 0002
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Update
```

If the update is interrupted, the keyboard stays in the update mode (`2442:B065`). Start the script again with `-Update`. Read
[Custom firmware](../docs/custom-firmware.md) before you flash for the first time.

---

## driver/

### Install-Gmmk3LampArray.ps1

Installs the driver you built with `Build-Driver.ps1`. Run it as administrator. Secure Boot, memory integrity and test signing stay
as they are.

1. Removes certificates of an earlier run and copies the driver to `build\driver-package\`.
2. Creates a certificate that can only sign code, and signs the driver with it.
3. Adds the public part to the trusted root certificates and trusted publishers of this PC.
4. **Deletes the private key.** Nothing else can be signed with this certificate later.
5. Installs the driver and creates the virtual device `Root\Gmmk3LampArray`.

You can run it again after a new build; it then updates the driver. Needs the Windows SDK and WDK (`signtool.exe`, `Inf2Cat.exe`).

| Parameter | Values | Default | Effect |
|---|---|---|---|
| `-Configuration` | `Release`, `Debug` | `Release` | which build is installed: `build\driver\Release` or `build\driver\Debug` |

### Uninstall-Gmmk3LampArray.ps1

Removes the virtual device, the driver and the certificates again. Run it as administrator, and always before you flash a firmware with Dynamic Lighting.
It has no parameters. Files in `build/` stay.

---

## brightness-autostart/

Only useful with the original firmware 0002. Firmware 0003 and 0004 do not need it.

### Install-Gmmk3BrightnessAutostart.ps1

Starts `Gmmk3Restore.exe` at every sign-in. This program has no window, waits up to 30 seconds for the keyboard and sends one command
that applies the stored brightness again. Build it first: `dotnet build src\Gmmk3Restore -c Release`.

The script creates the scheduled task `Gmmk3 Brightness Restore` for your user account, with normal rights. Running it again replaces
the task. Every start of `Gmmk3Restore.exe` writes the keyboard's settings memory once (three sectors) and some lines to
`%LOCALAPPDATA%\Gmmk3\restore-brightness.log`.

| Parameter | Values | Default | Effect |
|---|---|---|---|
| `-Profile` | 1 to 3 | `1` | the profile you normally use. **The keyboard is switched to it at every sign-in.** |
| `-Layer` | 1 to 3 | `1` | the layer you normally use |
| `-DelaySeconds` | number | `0` | seconds to wait after sign-in. Usually not needed. Has no effect with `-UseStartupFolder`. |
| `-UseStartupFolder` | switch | off | creates a shortcut in your startup folder instead of a scheduled task, for PCs where tasks are blocked |
| `-ExePath` | file | the release build in `build\` | uses `Gmmk3Restore.exe` from another place |

The task starts the program from `build\`. If you want to delete that folder, copy the program elsewhere and use `-ExePath`.

### Uninstall-Gmmk3BrightnessAutostart.ps1

Removes the scheduled task and the shortcut, including those of older versions. It has no parameters. The log file stays.

---

## recovery/

Only needed if the keyboard does not respond any more, or to check the way back before you flash. See
[Recovery mode](../docs/custom-firmware.md#recovery-mode).

### Install-Wb32DfuWinUsb.ps1

Lets `Gmmk3Tool` talk to the keyboard in its recovery mode (`342D:DFA0`). It assigns the WinUSB driver that is part of Windows. Run it
as administrator. It changes nothing on the keyboard.

It creates a certificate, signs the small package in `build\recovery-package\`, trusts the public part, deletes the private key and
installs the package. This works like the driver installation above and also needs the Windows SDK and WDK. The keyboard does not have
to be connected. It has no parameters.

### Uninstall-Wb32DfuWinUsb.ps1

Removes the driver assignment and the certificate. Run it as administrator. It has no parameters.

### Wb32DfuWinUsb.inf

Not a script: a text file that tells Windows which driver belongs to the recovery mode. `Install-Wb32DfuWinUsb.ps1` uses it.
