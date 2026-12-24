# Custom firmware

**English** | [Deutsch](custom-firmware_de.md)

> [!CAUTION]
> Flashing is at your own risk. Only for the GMMK 3 100% **ISO wired** (`342D:E3D1`). ANSI and wireless models have a different
> firmware.

| Variant | Version | Content | Tested |
|---|---|---|---|
| `bugfix` | 0003 | original 0002 + fixes for brightness and light switch | yes, in the emulator and on the keyboard |
| `lamparray` | 0004 | 0003 + Windows Dynamic Lighting without a driver | yes, in the emulator and on the keyboard |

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
- Pressing the knob shortly or twice works as before.

The patch corrects one more detail: after a short press, the original counts the next hold up to half a second too short.

## Brightness and Dynamic Lighting

The brightness level you set with the Fn keys limits the power of the LEDs. Windows can only dim below that limit. With the driver,
the Windows slider at 100% therefore only reaches the level of the keyboard, and with level 0 all lamps stay dark.

Firmware 0004 gives Windows the full range while Dynamic Lighting is active. Your own level is kept and applies again as soon as
Windows lets go of the lights. During that time the Fn brightness keys only change the stored level, which you see afterwards. Lights
that you switched off [with the knob](#light-off-and-on-with-the-knob) stay off.

## Build

See [Build it yourself: firmware](building.md#4-firmware). With the same compiler version and
unchanged source code you get exactly the files that were tested on the keyboard. If something differs, run the emulator tests first. They cannot check real
USB timing, the electronics or how Windows reacts.

## Flash

1. **Check the way back first:** start the [recovery mode](#recovery-mode) and run `Gmmk3Tool dfu-info --send`. This only reads. If it
   cannot find the chip, do not flash.
2. Close Glorious CORE and keep a second keyboard ready.
3. For 0004: [remove the driver](dynamic-lighting.md#remove-as-administrator).
4. Check, then flash. Do not unplug the keyboard during the update.

```powershell
# only checks, changes nothing
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant bugfix
# really flashes, after a typed confirmation
powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant bugfix -Update
```

For 0004, use `-Variant lamparray`. The script checks the SHA-256 of every file and stops if one is different. All parameters are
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
