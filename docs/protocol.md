# Protocol and Gmmk3Tool

**English** | [Deutsch](protocol_de.md)

Observed on the GMMK 3 100% ISO wired with firmware 0002. Unofficial and possibly incomplete.

## Commands

All commands are HID feature reports with ID 7, 264 bytes including the ID, on interface `MI_02`
(usage page `0xFF01`, usage `0x0001`). Unused bytes are 0.

| Byte 1 | Meaning | Content (byte index) | Writes flash |
|---|---|---|---|
| `01` | activate profile and layer | 2: profile 1-3, 3: layer 1-3 | yes |
| `02` | settings of one effect (does not select it) | 2: effect, 8: 100 - speed, 9: brightness 0-20, 15-17: RGB | yes |
| `06` | colour per key | 2: profile, 3: layer, 4: `53`, 5: page 0-3, 6: `14`, from 8: 40 entries `flag, LED, R, G, B` | yes |
| `08` | standby times | 9: 1, 11-19: minutes for the 3 x 3 profiles and layers | yes |
| `10` | **direct mode** | 2: channel (1 red, 2 green, 3 blue), from 8: one value for each LED 0-146 | **no, RAM only** |
| `30` | start the bootloader | used by `FWUpdate.exe`; Gmmk3Tool never sends it | |

> [!IMPORTANT]
> Never use `06` for animations. Every frame erases flash sectors, which would wear them out quickly. Use direct mode `10`.

Direct mode shows a frame once all three channels have arrived. After about one second without a new frame, the keyboard returns
to its own effect. Zones that are switched off in the profile stay dark.

## LED numbers

LED number = matrix row x 21 + column. `Gmmk3Tool layout` prints the full table.

- `#` is 75, `<` is 85, the logo is 19
- left side lights: 126-134 from top to bottom
- right side lights: 136-144 from **bottom to top**

## Gmmk3Tool

All parameters, effects on the keyboard and examples are in the [guide for Gmmk3Tool](../src/Gmmk3Tool/README.md). Overview:

| Command | Purpose |
|---|---|
| `list`, `scan`, `layout` | show the keyboard, all HID collections, all LEDs (read only) |
| `direct --color RRGGBB \| --rainbow [--seconds n] [--interval ms] --send` | live colours, RAM only |
| `perkey --color RRGGBB [--only A,B] [--set Name=RRGGBB] [--clear] [--profile n --layer n] [--commit] --send` | store colours per key |
| `commit [--profile n --layer n] --send` | activate a profile again |
| `restore [--profile n --layer n] [--timeout s]` | wait for the keyboard, then apply the stored brightness (**sends without asking**) |
| `standby --minutes n \| --each a,b,c,d,e,f,g,h,i --send` | standby time in minutes, 1-255 (there is no "never") |
| `dfu-info --send`, `dfu-read --out file --send` | read chip information or the whole chip in recovery mode |
| `dfu-write --image file --send` | write an app image in recovery mode, see [custom firmware](custom-firmware.md#going-back) |

Colours stored with `perkey` are only visible if the profile has them switched on.
