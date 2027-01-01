# Gmmk3Tool

**English** | [Deutsch](Readme_de.md)

Command line tool for the **GMMK 3 100% ISO wired** (`342D:E3D1`). It talks to the keyboard directly, without Glorious CORE. You can

- look at the keyboard, its LEDs and its interfaces
- show live colours or store a colour for every key
- activate a profile, restore the brightness and set the standby times
- save and rescue the firmware when the keyboard does not start any more

**Contents:** [Start](#start) | [Safety](#safety-and-flash-wear) | [`list`](#list) | [`scan`](#scan) | [`layout`](#layout) |
[`direct`](#direct) | [`perkey`](#perkey) | [`commit`](#commit) | [`restore`](#restore) | [`standby`](#standby) |
[`dfu-info`](#dfu-info) | [`dfu-read`](#dfu-read) | [`dfu-write`](#dfu-write) | [for developers](#for-developers) |
[Exit codes](#exit-codes)

## Start

You need Windows 11 and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). Administrator rights are not needed.
Run this in the main folder of the repository:

```powershell
dotnet build src\Gmmk3Tool -c Release
$tool = "build\dotnet\bin\Gmmk3Tool\release\Gmmk3Tool.exe"
& $tool list
```

The examples below use `$tool`. Set it again in every new PowerShell window. Close Glorious CORE before you send something, and
connect only one GMMK 3.

Without a command, or with an unknown one, the tool prints the list of commands.

## Safety and flash wear

- **Nothing is sent without `--send`.** Commands that change something first show what they would send (*dry run*). The only
  exception is `restore`, which sends at once.
- **Most commands ask again** and only continue if you type `SEND`, `READ` or `WRITE`. `commit --send` and `restore` do not ask.
- The tool never sends the command that starts the Glorious bootloader.

The keyboard stores its settings in a flash chip. Every erase wears it a little. This is no problem for settings you change now and
then, but never run the storing commands in a loop. For animations there is `direct`.

| Command | Changes on the keyboard | Flash sectors erased each time |
|---|---|---|
| `list`, `scan`, `layout` | nothing | 0 |
| `direct` | colours, only until it ends | **0**, RAM only |
| `perkey` | stored colours of one profile and layer | 2 (with `--effect` 3, with `--commit` 3 more) |
| `commit`, `restore` | active profile and layer | 3 |
| `standby` | standby times | 1 |
| `dfu-info`, `dfu-read` | nothing | 0 |
| `dfu-write` | **the firmware** | the firmware area of the main chip |

The numbers for the flash chip were measured with the firmware in the emulator.

## Commands

### list

```powershell
& $tool list
```

Shows every interface (HID collection) of the connected GMMK 3 with USB ID, firmware version (`rev`) and report lengths. It also finds
a keyboard in the update mode (`2442:B065`). It only reads and has no parameters.

### scan

```powershell
& $tool scan
```

Shows the HID collections of **all** devices on the PC and marks each LampArray, which is what Windows Dynamic Lighting needs. For every
LampArray it asks for the number of lamps, the size and the data of the first lamp. It changes no colours and has no parameters.

Use it if Windows does not show the keyboard under Dynamic Lighting. With the driver or firmware 0004 there must be a LampArray with
124 lamps.

### layout

```powershell
& $tool layout
```

Prints all 124 lamps with LED number, **name**, kind and position in millimetres. You need the names for `--only` and `--set`. No
keyboard is necessary. No parameters.

Names follow the *position* on a US keyboard, not the printed letter: on a German keyboard `KeyY` is the Z key, `KeyZ` is the Y key,
`Hashtag` is `#` and `Backslash` is `<`. The logo is `Badge`, the side lights are `SideL1` to `SideL9` and `SideR1` to `SideR9` from top
to bottom. Upper and lower case do not matter.

### direct

Shows colours **live, without storing anything**. After the last frame, the keyboard returns to its own effect within about one second.

```powershell
& $tool direct --rainbow --seconds 10 --send
& $tool direct --color 000000 --set "KeyW=FF0000,KeyA=FF0000,KeyS=FF0000,KeyD=FF0000" --send
```

| Parameter | Values | Default | Effect |
|---|---|---|---|
| `--color` | `RRGGBB` | `FF0000` (red) | colour of all lamps |
| `--set` | `"Name=RRGGBB,..."` | none | other colours for single lamps, on top of `--color`. Instead of a name you can write `#` and an LED number from 0 to 146, such as `#19=0000FF`. |
| `--rainbow` | switch | off | moving rainbow from left to right. Ignores `--color` and `--set`. |
| `--seconds` | number, such as `2.5` | `5` | how long the colours are shown |
| `--interval` | milliseconds | `200` | pause between two frames. Smaller is smoother, for a smooth rainbow use `20`. Above about 1000 the keyboard returns to its own effect between the frames. |
| `--send` | switch | off | really sends, after you type `SEND` |

The colours cannot get brighter than the brightness level of the keyboard. Zones that are switched off in the active profile stay dark.
At the end the tool prints frames per second and errors.

### perkey

**Stores** a colour for each key in one profile and layer of the keyboard.

```powershell
# all lamps green, first only look at the data
& $tool perkey --color 00FF00
# only WASD in red, store in profile 2 and activate it
& $tool perkey --only "KeyW,KeyA,KeyS,KeyD" --color FF0000 --profile 2 --commit --send
# remove all stored colours from profile 1, layer 1
& $tool perkey --clear --commit --send
```

| Parameter | Values | Default | Effect |
|---|---|---|---|
| `--color` | `RRGGBB` | `00FF00` (green) | colour for all lamps, or for those in `--only` |
| `--only` | `"Name,Name,..."` | all lamps | gives a colour only to these lamps |
| `--set` | `"Name=RRGGBB,..."` | none | single colours, on top of the other options. `#` and an LED number (0 to 159) also works. |
| `--clear` | switch | off | starts with an empty table: nothing gets a colour except the lamps in `--set`. `--color` and `--only` are ignored. |
| `--profile` | 1 to 3 | `1` | profile in which the colours are stored |
| `--layer` | 1 to 3 | `1` | layer in which the colours are stored |
| `--commit` | switch | off | then activates this profile and layer, so that the keyboard loads the new colours. **The keyboard switches to it.** |
| `--effect` | name, see below | none | first stores settings for this effect in the *active* profile: colour from `--color`, medium speed. It does **not** select the effect. |
| `--send` | switch | off | really sends, after you type `SEND` |

Important:

- **The whole table is replaced.** Lamps without a colour lose their stored colour and show the normal effect again.
- The colours are only visible if per-key colours are switched on in the profile. This tool cannot switch them on, Glorious CORE can.
- Without `--commit`, you see the new colours only when the profile is loaded the next time.
- After `--effect` **without** `--commit`, the lights stay off until a profile is loaded. So use both together, or run `commit --send`.

Effect names: `Off`, `GloriousMode`, `Wave1`, `Wave2`, `SpiralingWave`, `AcidMode`, `Breathing`, `NormallyOn`, `RippleGraff`,
`PassWithoutTrace`, `FastRunWithoutTrace`, `Matrix2`, `Matrix3`, `Rainbow`, `HeartbeatSensor`, `DigitalTimes`, `Kamehameha`, `Pingpong`,
`Surmount`.

### commit

Activates a profile and layer. The keyboard loads its stored settings again, **including the brightness**. This repairs the brightness
jump of firmware 0002 until the next USB restart.

```powershell
& $tool commit --profile 1 --send
```

| Parameter | Values | Default | Effect |
|---|---|---|---|
| `--profile` | 1 to 3 | `1` | profile to activate. **The keyboard switches to it.** |
| `--layer` | 1 to 3 | `1` | layer to activate |
| `--send` | switch | off | sends **at once**, without asking again |

### restore

Does the same as `commit`, but waits for the keyboard first. It is made for automatic starts and therefore **sends at once, without
`--send` and without asking**. [Gmmk3Restore](../Gmmk3Restore/README.md) does the same without a window.

```powershell
& $tool restore --profile 1
```

| Parameter | Values | Default | Effect |
|---|---|---|---|
| `--profile` | 1 to 3 | `1` | profile to activate. **The keyboard switches to it.** Smaller or larger numbers become 1 or 3. |
| `--layer` | 1 to 3 | `1` | layer to activate, like `--profile` |
| `--timeout` | seconds | `30` | how long it waits for the keyboard |

It writes every step to the screen and to `%LOCALAPPDATA%\Gmmk3\restore-brightness.log`. If sending fails, it tries three times.
Only useful with firmware 0002. Versions 0003 and 0004 keep the brightness on their own.

### standby

Sets after how many minutes without a key press the lights go off. There are nine times, one for each profile and layer.

```powershell
& $tool standby --minutes 30 --send
& $tool standby --each 10,10,10,30,30,30,255,255,255 --send
```

| Parameter | Values | Default | Effect |
|---|---|---|---|
| `--minutes` | 1 to 255 | `255` | the same time for all nine |
| `--each` | nine numbers from 1 to 255 | none | one time each, in this order: profile 1 layer 1, 2, 3, then profile 2, then profile 3 |
| `--send` | switch | off | really sends, after you type `SEND` |

**All nine times are always replaced.** 255 minutes (4 h 15 min) is the longest time, there is no "never". If you use both parameters,
the last one counts. Works with firmware 0002 and everything built from it, but not with 0001, which stores the times differently.

## Recovery commands

These commands work only in the **recovery mode**: unplug the keyboard, hold **Space + B** and plug it in again. The keyboard does not
type in this mode, so you need a second one. Once before that, install the USB access as administrator with
[`Install-Wb32DfuWinUsb.ps1`](../../helper-scripts/README.md#install-wb32dfuwinusbps1). To leave the mode, plug the keyboard in again
without holding any keys.

You do **not** need them to go back to firmware 0002 while the keyboard still works. The
[update script](../../helper-scripts/README.md#start-gmmk3firmwareupdateps1) does that.

### dfu-info

```powershell
& $tool dfu-info --send
```

Reads the bootloader version, chip ID and memory sizes. It changes nothing. Use it to check that the way back works before you flash.
The only parameter is `--send`. It then asks for `READ`.

### dfu-read

Saves the content of the chip to a file. It reads everything twice and saves only if both passes are the same. It changes nothing.

```powershell
& $tool dfu-read --out my-keyboard.bin --send
```

| Parameter | Values | Default | Effect |
|---|---|---|---|
| `--out` | file | **required** | where the content is saved. **An existing file is overwritten.** |
| `--size` | bytes, such as `18904` or `0x49D8` | the whole chip (256 KB) | reads only this many bytes from the start |
| `--send` | switch | off | really reads, after you type `READ` |

The file contains Glorious firmware, so do not share it. If the chip is read protected, the tool stops. It cannot remove the protection.

### dfu-write

Replaces the firmware in the chip. It is meant for the case that the keyboard does not start any more.

> [!CAUTION]
> **Writing has never been tested on a real keyboard**, only against a simulated chip. Use it only if the update script cannot reach the
> keyboard any more.

```powershell
# original 0002, first only check the file
& $tool dfu-write --image vendor\Gmmk3_Ditto_UK_Wired_104_V0002_20240726.bin
# really write it
& $tool dfu-write --image vendor\Gmmk3_Ditto_UK_Wired_104_V0002_20240726.bin --send
# your own build 0003
& $tool dfu-write --image build\firmware\bugfix\USB\Gmmk3_ISO_Wired_0003_bugfix.bin --manifest build\firmware\manifest.json --send
```

| Parameter | Values | Default | Effect |
|---|---|---|---|
| `--image` | file | **required** | the firmware. Only the originals 0001 and 0002 and your own builds are accepted, checked by SHA-256. |
| `--manifest` | file | none | `build\firmware\manifest.json`. **Required for your own builds** (0003, 0004 and `custom`), because their checksums are in there. |
| `--backup` | file | `gmmk3_flash_backup_<date>_<time>.bin` in the current folder | where the whole chip is saved first. An existing file is not overwritten, the tool stops instead. |
| `--simulate` | full dump of 256 KB | none | tries everything with a copy of this dump in memory. The keyboard and the file are not touched. Cannot be combined with `--send`. |
| `--send` | switch | off | really writes |

What happens with `--send`:

1. It checks the file, the chip and the Glorious bootloader in the chip. If one is not as expected, it stops.
2. It saves the whole chip to the backup file.
3. It asks for `WRITE`. **Up to here nothing has been changed.**
4. It writes the firmware page by page and reads every page back. The start of the firmware is written last. After an interruption the
   chip therefore never starts a half-written firmware, and you can run the command again in the recovery mode.
5. It checks everything once more. Then plug the keyboard in again without holding any keys.

The area of the Glorious bootloader is locked in the program and is never written. Profiles, colours and brightness are in another chip
and stay as they are.

## For developers

| Command | Purpose |
|---|---|
| `gen-lamps <file>` | writes the lamp table `Lamps.g.h` for the driver and firmware 0004. **Overwrites the file at once.** `Build-Driver.ps1` calls it for you. |
| `dfu-selftest <full dump> <manifest.json> <image>...` | tests `dfu-write` against a simulated chip, including an interruption at every page. No keyboard needed, changes nothing. |

## Exit codes

| Code | Meaning |
|---|---|
| 0 | done, or dry run finished |
| 1 | no or unknown command, cancelled, or keyboard not found (`list`, `restore`) |
| 2 | error, for example a wrong parameter or an unexpected device. The message says what is wrong. |
| 3 | `dfu-read`: the chip is read protected. `dfu-write`: unknown bootloader in the chip, nothing changed. |
| 4 | `dfu-read`: the two passes differ, nothing saved. `dfu-write`: the bootloader has changed. |

The raw commands and LED numbers are described in [Protocol](../../docs/protocol.md).
