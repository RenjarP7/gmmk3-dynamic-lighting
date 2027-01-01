# Gmmk3FirmwareBuilder

**English** | [Deutsch](Readme_de.md)

Window program for putting together your own firmware: choose the patches, the version number, the functions of the knob, Fn combinations
and macros, then build and test with one click.

**It never touches the keyboard.** After a successful test it only shows the command for flashing.

## Start

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), and for building the firmware WSL with the packages and
Glorious files described in [Build it yourself: firmware](../../docs/building.md#4-firmware).

```powershell
dotnet build src\Gmmk3FirmwareBuilder -c Release
build\dotnet\bin\Gmmk3FirmwareBuilder\release\Gmmk3FirmwareBuilder.exe
```

The program has to stay inside the repository folder, because it uses the scripts there. It starts in English. The last button of the
toolbar switches to German and back.

## From the selection to the keyboard

1. Choose what you want. At the first start, all patches of firmware 0004 are selected, with version number `0100`.
2. **Save** your selection, so that you can change it later.
3. Click **Build and test**. This takes less than a minute on most PCs. While it runs, the button becomes **Cancel**.
4. If all tests are passed, the command for flashing appears at the bottom. Click **Copy flash command**. The command belongs to exactly
   these settings: if you change something, it disappears until you build again.
5. Read [how to flash](../../docs/custom-firmware.md#flash) before the first time. Then run the command in PowerShell in the main folder of
   the repository. It asks for a typed confirmation.

The result is in `build\firmware\custom\USB\`. Every build replaces the one before.

## The window

| Part | What you can do there |
|---|---|
| **Open, Save, Save as** | The selection is a small text file, normally `custom-firmware.json` in the main folder. That file is opened automatically at the next start. Git ignores it. A `*` in the title means that there are unsaved changes. |
| **Patches like 0003 / 0004** | Sets all patches and the knob as in these versions. Your version number, Fn combinations and macros stay. |
| **Macros** | opens the [macro window](#macros) |
| **Version number** | The number the keyboard will report. Use a new one for every build. The field turns red if the number is not possible: 4 digits, `0`-`9` and `A`-`F`, higher than `0002`. |
| **Patches** | Turns every [patch](#patches) on or off. Point at one with the mouse to see what it does. |
| **Knob** | Click a button to [choose what it does](#choose-an-action): turning left and right, with and without Fn, and a short press. You can also set how long to hold the knob for light on / off (0.3 to 10 seconds), and what a double press does. |
| **Fn combinations** | Click a key to [choose what](#choose-an-action) Fn + this key does. The key **Knob** at the top right is Fn + a short press of the knob. The labels follow your Windows keyboard layout. Point at a key to see what it does now. |
| **List at the bottom left** | Your own combinations. Double-click changes one, Del removes it. |
| **Field at the bottom right** | Messages of the build and the test |
| **Build and test** | Builds the firmware and runs it in the emulator. Unsaved changes are included, but not saved. |
| **Copy flash command** | Copies the command for flashing. Only possible after a successful test. |

Colours of the keys and knob buttons:

| Colour | Meaning |
|---|---|
| dark blue | your own combination |
| light blue | the original firmware already has a function here. You can replace it. |
| white | free, Fn changes nothing here |
| grey | cannot be changed: Fn, Ctrl, Shift and Alt, and Esc, which starts the factory reset |

### Patches

| In the window | In the file |
|---|---|
| Fix the brightness | `brightnessFix` |
| Fix the light switch | `lightSwitchFix` |
| Windows Dynamic Lighting without a driver | `dynamicLighting` |
| Full brightness range for Windows | `fullBrightnessForWindows` |
| Fn + Alt + arrow keys switch profile and layer | `profileKeys`. This is not a patch but the original behaviour: untick it to switch it off. |

### Choose an action

A click on a key or a knob button opens a small window:

| What it does | Effect |
|---|---|
| As in the original | removes your own setting. The original function is shown there. |
| Function of the keyboard | light on / off, brightness, effects, colour, profile, layer, lock the Windows key |
| Media and programs | play, next track, mute, volume, calculator, browser and so on |
| Key or shortcut | one key, if you like together with Ctrl, Shift, Alt and Win. `F13` to `F24` are possible too, but only on their own. |
| Mouse | buttons and wheel |
| Macro | one of your [macros](#macros). **Edit macros...** opens the macro window from here. |
| No function | the key or the knob does nothing |

All settings, every possible action and the format of the file are described in
[Custom firmware: your own selection](../../docs/custom-firmware.md#your-own-selection).

## Macros

1. Click **Macros...** and then **New**, and give the macro a name.
2. Click **Record**, type, and click **Stop** with the mouse. Or put the steps together with **Add...**.
3. Change single steps with a double-click, or set all pauses to the same length.
4. Click OK. Then click a key or a knob button, choose **Macro** and select it. A macro does nothing until it is on a key or the knob.

**On the left** you see all macros. **Delete** also removes a macro from the keys that use it, after a question. If you rename a macro, the
keys keep it.

**In the middle** are the steps of the selected macro:

| Button | Effect |
|---|---|
| Add... | inserts a step after the selected one, or at the end: tap a key or shortcut, press a key and hold it, release it, pause, media, mouse |
| Change... | changes the selected step, same as a double-click |
| Remove | removes the selected steps, same as Del |
| Up, Down | moves the selected step |

Below the list you see the number of steps and how long the macro takes. A mistake, such as releasing a key that is not held, appears
there in red. It has to be corrected before you can click OK.

**Recording** adds the new steps at the end of the macro:

| Setting | Effect |
|---|---|
| pauses as typed | keeps exactly how long you pressed each key and waited |
| fixed pause between the keys | ignores your speed and puts this pause before every key. 0 = as fast as possible. |
| Set all pauses of this macro to this value | changes the pauses that are already in the macro. 0 removes them. |

While a recording runs, the keys do not reach Windows. That way you can record Alt + Tab or the Windows key. The recording only works while
this window is in front and ends as soon as you switch to another one. Media keys cannot be recorded, but you can add them as a step.

**Do not record passwords.** Macros can be read in the file and in the firmware.

What macros can do and how to stop them is described in [Custom firmware: macros](../../docs/custom-firmware.md#macros).

## Command line

| Argument | Effect |
|---|---|
| *(none)* | opens `custom-firmware.json` in the main folder, if it exists |
| a file | opens this file |

If you do not want to use the window, write the file by hand and run `build_firmware.py --config`, see the
[script guide](../../helper-scripts/README.md#build_firmwarepy).

## Problems

| Message | Solution |
|---|---|
| `vendor/... is missing` | copy the Glorious files there, see [vendor/README.md](../../vendor/README.md) |
| `arm-none-eabi-gcc` or a Python module is not found | install the packages in WSL, see [Build it yourself](../../docs/building.md#4-firmware) |
| **TEST NOT PASSED** | do not flash this version. The lines with `FAILED` say what is wrong. |
| This file cannot be used | The file has a mistake, for example an unknown setting or an impossible action. The message says where. |
| The folder of the repository was not found | start the program from its place in `build\`, or from the main folder |
| `dotnet build` cannot write the `.exe` | close the program first |
| The update script says that the keyboard already has this version | choose a new version number and build again, or add `-Reinstall` to the command |
