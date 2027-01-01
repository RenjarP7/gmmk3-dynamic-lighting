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

The program has to stay inside the repository folder, because it uses the scripts there. It starts in the language of Windows (English or
German). The last button of the toolbar switches it.

## The window

| Part | What you can do there |
|---|---|
| **Open, Save, Save as** | The selection is a small text file, normally `custom-firmware.json` in the main folder. That file is opened automatically at the next start. Git ignores it. |
| **Patches like 0003 / 0004** | Sets all patches and the knob as in these versions. Your version number, Fn combinations and macros stay. |
| **Macros** | opens the [macro window](#macros) |
| **Version number** | the number the keyboard will report |
| **Patches** | Turns every patch on or off. Point at one with the mouse to see what it does. |
| **Knob** | Click a button to choose what turning left or right does, with and without Fn, and what a short press does. Below: how long to hold it for light on / off, and what a double press does. |
| **Fn combinations** | Click a key to choose what Fn + this key does. The labels follow your Windows keyboard layout. |
| **List at the bottom left** | Your own combinations. Double-click changes one, Del removes it. |
| **Build and test** | Builds the firmware and runs it in the emulator, usually in less than a minute. Messages appear at the bottom right. |

Colours of the keys and knob buttons:

| Colour | Meaning |
|---|---|
| dark blue | your own combination |
| light blue | the original firmware already has a function here. You can replace it. |
| white | free, Fn changes nothing here |
| grey | cannot be changed: Fn, Ctrl, Shift and Alt, and Esc, which starts the factory reset |

All settings, every possible action and the format of the file are described in
[Custom firmware: your own selection](../../docs/custom-firmware.md#your-own-selection).

## Macros

1. Click **Macros...** and then **New**, and give the macro a name.
2. Click **Record**, type, and click **Stop** with the mouse. Or put the steps together with **Add**.
3. Change single steps with a double-click, or set all pauses to the same length.
4. Click OK. Then click a key or a knob button, choose **Macro** and select it.

| Setting | Effect |
|---|---|
| pauses as typed | records exactly how long you pressed each key and waited |
| fixed pause | ignores your speed and puts this pause before every key. 0 = as fast as possible. |
| Set all pauses | changes the pauses of a finished macro afterwards |

While a recording runs, the keys do not reach Windows. That way you can record Alt + Tab or the Windows key. The recording only works while
this window is in front and ends as soon as you switch to another one. Media keys cannot be recorded, but you can add them as a step.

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
