# GMMK 3 Dynamic Lighting

**English** | [Deutsch](Readme_de.md)

Unofficial tools for the **Glorious GMMK 3 100% ISO wired** (`342D:E3D1`):

- **Windows Dynamic Lighting**, as a driver or built into the firmware
- **Brightness bug fix** for firmware 0002: the LEDs no longer jump to 100% after the PC sleeps or restarts
- **Gmmk3Tool**, a command line tool for colours, profiles and standby times
- **Firmware updates without Glorious CORE**
- **Your own firmware**: choose the patches, version number, functions of the knob, new Fn combinations and macros in a window

> [!WARNING]
> This project is not affiliated with Glorious. Flashing firmware is **at your own risk**: it can make the keyboard unusable
> and may void your warranty. It is only made for the 100% **ISO wired** model with firmware **0002**.

**Source code only:** there are no finished programs, drivers or firmware files here. [Build it yourself](docs/building.md)
describes each part and how to build it. The firmware script patches **your own copy** of the official file. Please do not share
the result, because most of it belongs to Glorious.

## What works

| Part | Status |
|---|---|
| Gmmk3Tool | works on the keyboard |
| Dynamic Lighting driver | works on the keyboard, keys, logo and side lights |
| Firmware 0003: fixes for brightness and light switch | tested on the keyboard: the brightness survives a USB restart |
| Firmware 0004: the same fixes + Dynamic Lighting | tested on the keyboard: Windows finds it without a driver and can use the full brightness |
| Your own selection of patches, hold time of the knob and Fn combinations | tested on the keyboard with one selection |
| Your own functions for turning and pressing the knob, and macros | tested in the emulator only |
| Way back to the original 0002 with the update script | tested on the keyboard |
| Emergency recovery with `dfu-write`, only if the keyboard does not respond any more | reading (`dfu-read`) works on the keyboard, writing is only tested against a simulated chip |

## Which way should I choose?

| You want | Use |
|---|---|
| Dynamic Lighting without changing the firmware | [the driver](docs/dynamic-lighting.md) |
| Correct brightness without changing the firmware | the [autostart helper](docs/custom-firmware.md#without-flashing-autostart-helper) |
| Correct brightness, fixed at the source | [firmware 0003](docs/custom-firmware.md) |
| Everything without driver and helper | [firmware 0004](docs/custom-firmware.md) |
| Only certain patches, other knob functions, macros or your own Fn combinations | [your own selection](docs/custom-firmware.md#your-own-selection) |

## Tip: switch the light off with the knob

Hold the knob at the top right for about 3 seconds to switch all LEDs off or on. This works with every firmware and is not documented by
Glorious. Firmware 0003 and 0004 shorten it to 1.5 seconds and fix a bug: [more about it](docs/custom-firmware.md#light-off-and-on-with-the-knob).

## Quick start

You need Windows 11 and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet build src\Gmmk3Tool -c Release
$tool = "build\dotnet\bin\Gmmk3Tool\release\Gmmk3Tool.exe"

& $tool list                                   # find the keyboard (read only)
& $tool layout                                 # table of all LEDs
& $tool direct --rainbow --seconds 10 --send   # rainbow for 10 seconds, nothing is stored
```

Commands that change something only print what they would do. They need `--send` to really send it, and most also ask for a
typed confirmation. The one exception is `restore`, which sends right away.

## Emergency: the keyboard does not respond

Hold **Space + B** while plugging in the keyboard. This starts its recovery mode. Then
[write the original firmware](docs/custom-firmware.md#write-the-original-firmware).

## Documentation

- **[Build it yourself](docs/building.md)**: what each part does, what you need, all build commands
- [Gmmk3Tool](src/Gmmk3Tool/README.md) and [Gmmk3Restore](src/Gmmk3Restore/README.md): every command, parameter and its effect
- [Gmmk3FirmwareBuilder](src/Gmmk3FirmwareBuilder/README.md): put together your own firmware
- [Dynamic Lighting driver](docs/dynamic-lighting.md): install, remove
- [Custom firmware](docs/custom-firmware.md): the bug, your own selection, Fn combinations, QMK or not, flash, go back
- [Protocol and Gmmk3Tool](docs/protocol.md): commands, LED numbers, flash wear
- [Helper scripts](helper-scripts/README.md): what each script does and changes, all parameters
- [Glorious files you need](vendor/README.md)

## Folders

| Folder | Content |
|---|---|
| **`src/`** | **the source code** |
| `src/Gmmk3Tool/` | command line tool |
| `src/Gmmk3Restore/` | restores the brightness after Windows starts |
| `src/Gmmk3FirmwareBuilder/` | window program for your own firmware |
| `src/Gmmk3.Hid/` | library used by the programs |
| `src/Gmmk3LampArray/` | Dynamic Lighting driver (UMDF2) |
| `src/firmware-patch/` | code that is added to the firmware |
| **`helper-scripts/`** | **helper scripts** for building, installing and flashing, not programs of their own |
| `docs/` | instructions |
| `vendor/` | place for your own copy of the Glorious files (ignored by Git) |
| `build/` | appears when you build something (ignored by Git) |

## License

[MIT](LICENSE) for the code in this repository. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for everything else.
