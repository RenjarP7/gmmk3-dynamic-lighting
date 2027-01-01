# Custom firmware

**English** | [Deutsch](custom-firmware_de.md)

> [!CAUTION]
> Flashing is at your own risk. Only for the GMMK 3 100% **ISO wired** (`342D:E3D1`). ANSI and wireless models have a different
> firmware.

| Variant | Version | Content | Tested |
|---|---|---|---|
| `bugfix` | 0003 | original 0002 + fixes for brightness and light switch | yes, in the emulator and on the keyboard |
| `lamparray` | 0004 | 0003 + Windows Dynamic Lighting without a driver | yes, in the emulator and on the keyboard |
| `custom` | you choose | [your own selection](#your-own-selection) of patches, knob functions, Fn combinations and macros | every build in the emulator, [partly on the keyboard](#what-is-tested-on-the-keyboard) |

The way back to the original 0002 with the update script is tested on the keyboard too.

## The brightness bug

When the PC wakes the keyboard from USB sleep, or when you switch the light off and on, firmware 0002 sets the LED drivers to full
power and forgets to apply the stored brightness. The patch adds this missing step. It does not touch the bootloader, your profiles
or the settings.

### Reproduce it

This restarts the USB connection of the keyboard, which has the same effect as a restart of the PC. Nothing is stored on the keyboard.

1. Set a low brightness with the Fn keys.
2. Run this in PowerShell **as administrator**. The keyboard does not react for a moment.

```powershell
$id = (Get-PnpDevice -PresentOnly -Class USB | Where-Object InstanceId -like 'USB\VID_342D&PID_E3D1\*').InstanceId; pnputil /restart-device "$id"
```

| Firmware | Result |
|---|---|
| 0002 | the LEDs jump to 100% |
| 0003 | the brightness stays as you set it |
| 0004 | the same. If Windows Dynamic Lighting is active, the keyboard shows its own effect at your brightness for a moment, then Windows takes over again with the brightness chosen there. |

### Without flashing: autostart helper

The helper sends one command after you sign in, which applies the stored brightness again. No administrator rights are needed. Use the number of the profile you normally use, because the keyboard is switched to it.

```powershell
dotnet build src\Gmmk3Restore -c Release
powershell -ExecutionPolicy Bypass -File helper-scripts\brightness-autostart\Install-Gmmk3BrightnessAutostart.ps1 -Profile 1
```

Remove it with `helper-scripts\brightness-autostart\Uninstall-Gmmk3BrightnessAutostart.ps1`. Firmware 0003 and 0004 do not need it.

## Light off and on with the knob

**Hold the knob at the top right** to switch all LEDs off, and hold it again to switch them on. Glorious does not document this. It works
with every firmware version and with Dynamic Lighting, but you have to hold it for different times:

| | Original 0002 | 0003 and 0004 |
|---|---|---|
| Hold time | 2.7 seconds | **1.5 seconds** |
| Brightness after switching on | jumps to 100% | your own level |
| After USB sleep or a restart of the PC | light is on, but the keyboard still remembers "off". The next hold only makes the LEDs flicker, and you need a second one. | light is on, and one hold switches it off again |

- **This is the gentle way to switch the light off.** It stores nothing. The Fn brightness keys write to the flash chip at every step.
- "Off" lasts until you switch it on again, or until the keyboard or the PC wakes up from sleep. Then the light is on again.
- Pressing the knob shortly (mute) or twice (next profile) works as before. You can [change both the hold time and the double
  press](#your-own-selection).

The patch corrects one more detail: after a short press, the original counts the next hold up to half a second too short.

## Brightness and Dynamic Lighting

The brightness level you set with the Fn keys limits the power of the LEDs. Windows can only dim below that limit. With the driver,
the Windows slider at 100% therefore only reaches the level of the keyboard, and with level 0 all lamps stay dark.

Firmware 0004 gives Windows the full range while Dynamic Lighting is active. Your own level is kept and applies again as soon as
Windows lets go of the lights. During that time the Fn brightness keys only change the stored level, which you see afterwards. Lights
that you switched off [with the knob](#light-off-and-on-with-the-knob) stay off.

## Your own selection

With the variant `custom` you decide yourself what goes into the firmware. The easiest way is the window program
[Gmmk3FirmwareBuilder](../src/Gmmk3FirmwareBuilder/README.md). It writes the file described here and builds and tests the firmware.

Without the window: save this as `custom-firmware.json` in the main folder, change it and [build it](building.md#4-firmware) with
`--config custom-firmware.json`.

```json
{
  "version": "0100",
  "brightnessFix": true,
  "lightSwitchFix": true,
  "dynamicLighting": true,
  "fullBrightnessForWindows": true,
  "knobHoldMs": 800,
  "knobDoublePress": false,
  "knobLeft": "keyboard:BrightnessDown",
  "knobRight": "keyboard:BrightnessUp",
  "profileKeys": true,
  "fnKeys": {
    "KeyB": "keyboard:LightOnOff",
    "KeyN": "key:F13",
    "KeyM": "macro:Greeting"
  },
  "macros": {
    "Greeting": ["key:Shift+KeyH", "key:KeyI", "wait:200", "key:Enter"]
  }
}
```

| Setting | Values | If left out | Effect |
|---|---|---|---|
| `version` | 4 digits, `0`-`9` and `A`-`F` | **required** | the version number that the keyboard reports. `0000` to `0002` are reserved for the original. Use a new number for every build, then you can see which one is on the keyboard. |
| `brightnessFix` | `true`, `false` | `false` | fixes [the brightness bug](#the-brightness-bug) |
| `lightSwitchFix` | `true`, `false` | `false` | the keyboard [remembers correctly](#light-off-and-on-with-the-knob) that the light is on again after sleep |
| `dynamicLighting` | `true`, `false` | `false` | Windows Dynamic Lighting without a driver |
| `fullBrightnessForWindows` | `true`, `false` | `false` | Windows gets the [whole brightness range](#brightness-and-dynamic-lighting). Only together with `dynamicLighting`. |
| `knobHoldMs` | 300 to 10000 | 2700 | how long you hold the knob to switch the light off or on, in milliseconds |
| `knobDoublePress` | `true`, `false` | `true` | `true`: a double press switches the profile. `false`: every press counts on its own and works at once. The original waits half a second after each press for a second one, so mute reacts faster with `false`. |
| `knobLeft`, `knobRight` | an [action](#actions) | volume | what one notch to the left or right does |
| `knobFnLeft`, `knobFnRight` | an action | volume | the same while Fn is held |
| `knobPress` | an action | mute | what a short press does. Fn + press is the entry `Knob` in `fnKeys`. |
| `profileKeys` | `true`, `false` | `true` | `false`: Fn + Alt + arrow keys no longer switch the profile and layer |
| `fnKeys` | key and action | none | your own [Fn combinations](#fn-combinations) |
| `macros` | name and steps | none | your own [macros](#macros) |

If you leave something out, the keyboard behaves there like the original 0002. A spelling mistake stops the build with a message.

To be able to do only "mute" and "light on / off" with the knob, set `knobDoublePress` to `false`. To rule out an accidental profile
change completely, also set `profileKeys` to `false`.

### What is tested on the keyboard

One selection was flashed and works. Everything else has only been tested in the emulator.

| Setting | On the keyboard |
|---|---|
| all four patches together | yes |
| `knobHoldMs` | yes, with 700 |
| `knobDoublePress` and `profileKeys` set to `false` | yes |
| `fnKeys` | yes, with `keyboard:LightOnOff` and the shortcut `key:Win+KeyL` |
| `knobLeft`, `knobRight`, `knobFnLeft`, `knobFnRight`, `knobPress` | not yet |
| `macros` | not yet |

### Actions

An action can be put on a Fn combination and on every function of the knob.

| Action | Values | Example |
|---|---|---|
| `keyboard:` a function of the keyboard | `LightOnOff`, `BrightnessUp`, `BrightnessDown`, `EffectNext`, `EffectPrevious`, `EffectFaster`, `EffectSlower`, `ColorNext`, `ZonesNext`, `ProfileNext`, `ProfilePrevious`, `LayerNext`, `LayerPrevious`, `WinLock` | `keyboard:LightOnOff` |
| `media:` media keys and programs | `PlayPause`, `Stop`, `PreviousTrack`, `NextTrack`, `Mute`, `VolumeUp`, `VolumeDown`, `MediaPlayer`, `Calculator`, `Explorer`, `Mail`, `BrowserHome`, `BrowserSearch`, `BrowserBack`, `BrowserForward`, `BrowserRefresh`, `BrowserStop`, `BrowserFavorites` | `media:PlayPause` |
| `key:` a key, also with `Ctrl`, `Shift`, `Alt` and `Win` | every key of the keyboard and `F13` to `F24` | `key:Ctrl+Shift+Escape` |
| `mouse:` mouse buttons and wheel | `Left`, `Right`, `Middle`, `Back`, `Forward`, `WheelUp`, `WheelDown` | `mouse:Back` |
| `macro:` one of your [macros](#macros) | the name of the macro | `macro:Greeting` |
| `none` | | no function |

- **Names of the keys:** a letter key is called `KeyA`, a number key `Digit1`, then there are `F1`, `Space`, `ArrowUp`, `Numpad5`, `Knob` and so
  on. The complete list is in [`fn-actions.json`](../src/firmware-patch/fn-actions.json).
- **The names mean the position on a US keyboard.** On a German keyboard, `KeyZ` is the key labelled Y, and `Semicolon` is Ö. The window
  program shows the labels of your own layout.
- **`F13` to `F24`** do nothing in Windows by themselves. They are useful as free shortcuts in other programs. They cannot be combined with
  Ctrl, Shift, Alt or Win, except in macros.
- **Cannot be changed:** Fn, Ctrl, Shift, Alt and Esc. Fn + Esc starts the factory reset of the keyboard.
- `LightOnOff` switches the light like holding the knob does. It stores nothing.

### Knob

- **Every notch is one action.** Quick turning does not lose any.
- **Brightness and effect speed** react at once, but the keyboard stores them only when the knob has been still for a second. This
  protects the flash chip. If the light is off, turning does not change the brightness.
- **Effect, colour, zones, profile and layer** are stored at every notch, like with the Fn keys. Putting them on the knob works, but
  constant turning wears out the flash chip faster. See [flash wear](protocol.md).
- **While Windows controls the lights**, you only see a change of the brightness after Windows lets go of them, see
  [Brightness and Dynamic Lighting](#brightness-and-dynamic-lighting).
- Turning while the PC sleeps wakes it up like before, but does not do the action.

### Macros

A macro presses several keys one after the other. It runs **in the keyboard itself**, so it needs no program on the PC. The window
program can [record](../src/Gmmk3FirmwareBuilder/README.md#macros) macros. In the file, a macro is a list of steps:

| Step | Effect |
|---|---|
| `key:KeyA`, `key:Ctrl+KeyC` | taps a key or a combination. It is held for 20 ms. |
| `down:KeyA` | presses a key and holds it |
| `up:KeyA` | releases it again |
| `wait:200` | waits, 1 to 60000 ms |
| `media:Mute`, `mouse:Left` | every action for media and mouse |

- **Pauses start when the PC has received the step before.** They are exact to a few milliseconds.
- **Press the same combination again to stop** a running macro. Any other combination that starts a macro stops it too. All its keys are
  released. They are also released if the PC goes to sleep.
- **Only one macro runs at a time.** Turning the knob neither starts another one nor stops it.
- Keys that are still held at the end are released automatically.
- Up to 64 macros with 3000 single events in total are possible. Tapping a key is two events.
- Macros contain **keys, not letters**. What appears depends on the keyboard layout of the PC.
- **Do not put passwords into macros.** They can be read in the file and in the firmware.

Macros that you created in Glorious CORE are something different: CORE itself types them on the PC, so they need CORE.

### Fn combinations

Each entry in `fnKeys` says what Fn + one key does. Everything you do not list stays as in the original:

| Fn + | Function |
|---|---|
| F1, F2, F3, F4 | File Explorer, browser home page, calculator, media player |
| F5, F6, F7, F8 | previous track, next track, play / pause, stop |
| F9, F10, F11, F12 | mute, quieter, louder, Print |
| arrow up, down | brighter, darker |
| arrow left, right | previous effect, next effect |
| Alt + arrow up, down | switch the layer |
| Alt + arrow left, right | switch the profile |
| `KeyZ`, `KeyX` | lighting zones (keys, logo, sides), next colour |
| `KeyC`, `KeyV` | effect slower, effect faster |
| Win | lock the Windows key |

### Original firmware or QMK / VIA?

| You want | Better choice |
|---|---|
| Some Fn combinations, simple macros, your own functions for the knob, Dynamic Lighting, and keep the profiles and effects of Glorious CORE | the original firmware with these patches |
| Several layers of your own, other functions for the normal keys, different functions for tapping and holding a key, or changes without flashing again | QMK with VIA |

These patches fill in tables that the original already has, and add a small piece of code for the knob and the macros. That is easy to
check. Anything beyond that, such as additional layers, would mean rebuilding foreign machine code piece by piece. QMK is open source and
made for exactly this.

What to know about QMK before you switch (as of January 2027):

- The QMK source code of Glorious contains this keyboard (`gmmk/gmmk3/p100/iso`, also for VIA). The official QMK project does not contain the GMMK 3.
- Windows Dynamic Lighting is not part of QMK yet, there is only an [open draft](https://github.com/qmk/qmk_firmware/pull/22296).
- It replaces the whole firmware, including the effects and profiles and the connection to Glorious CORE.
- **Nobody has tried QMK on this keyboard in this project.** Check first that the [recovery mode](#recovery-mode) works.

## Build

See [Build it yourself: firmware](building.md#4-firmware). With the same compiler version and
unchanged source code you get exactly the files that were tested on the keyboard. If something differs, run the emulator tests first. They cannot check real
USB timing, the electronics or how Windows reacts.

## Flash

1. **Check the way back first:** start the [recovery mode](#recovery-mode) and run `Gmmk3Tool dfu-info --send`. This only reads. If it
   cannot find the chip, do not flash.
2. Close Glorious CORE and keep a second keyboard ready.
3. For every firmware with Dynamic Lighting: [remove the driver](dynamic-lighting.md#remove-as-administrator).
4. Check, then flash. Do not unplug the keyboard during the update.

```powershell
# only checks, changes nothing
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant bugfix
# really flashes, after a typed confirmation
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant bugfix -Update
```

For 0004, use `-Variant lamparray`, for your own selection `-Variant custom`. The script checks the SHA-256 of every file and stops if one is different. All parameters are
explained in the [script guide](../helper-scripts/README.md#start-gmmk3firmwareupdateps1).

The script uses the official `FWUpdate.exe`. Without `-Variant` it installs the original 0002, also as a normal update from 0001.

**After an update from 0001**, the LEDs may switch off immediately, because 0001 stored a standby time of 0. This fixes it:

```powershell
build\dotnet\bin\Gmmk3Tool\release\Gmmk3Tool.exe standby --minutes 255 --send
```

## Going back

**The keyboard still works:** run the update script with `-Update` and without `-Variant`. This installs the original 0002 and is
tested on the keyboard.

```powershell
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Update
```

**The update was interrupted** (the keyboard shows up as `2442:B065`): unplug it, plug it in again and start the script again.

**The keyboard does not respond:** use the recovery mode.

### Recovery mode

The chip has its own bootloader for emergencies. To start it:

1. Unplug the keyboard.
2. Hold **Space + B** and plug the keyboard in again.
3. Windows now shows "WB Device in DFU Mode" (`342D:DFA0`). The keyboard does not type in this mode, so you need a second one.

Many keyboards also have a small button on the circuit board that does the same. This has not been checked for this model.
To leave the mode, unplug the keyboard and plug it in again without holding any keys.

### Write the original firmware

1. Install the USB driver for this mode once, as administrator: `helper-scripts\recovery\Install-Wb32DfuWinUsb.ps1`. Like the lighting
   driver, it creates and trusts a local certificate. `Uninstall-Wb32DfuWinUsb.ps1` removes both.
2. Start the recovery mode (Space + B) and check the connection: `Gmmk3Tool dfu-info --send`
3. Write the original:

```powershell
build\dotnet\bin\Gmmk3Tool\release\Gmmk3Tool.exe dfu-write --image vendor\Gmmk3_Ditto_UK_Wired_104_V0002_20240726.bin --send
```

`dfu-write` first saves the whole chip to a file. It never writes to the bootloader area and only accepts known images.
Reading the chip is tested on the keyboard. **Writing with `dfu-write` has only been tested against a simulated chip so far**, because it is
needed only in an emergency.
