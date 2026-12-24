# Third-party notices

This repository contains only its own source code. The MIT license covers that code, **not** the following.

## Glorious firmware and tools (not included)

The original firmware, `FWUpdate.exe` and Glorious CORE belong to Glorious, LLC. They are not part of this repository and
may not be redistributed. Firmware images built with `build_firmware.py` consist mostly of Glorious code:
**use them only on your own keyboard and do not share them.**

"Glorious" and "GMMK" are trademarks of their owner. They are used here only to name the compatible keyboard.

## Westberry wb32-dfu-updater

The USB protocol of the WB32 ROM bootloader (`src/Gmmk3.Hid/Wb32Dfu.cs`, `Wb32AppWriter.cs`) was implemented from
Westberry Technology's [wb32-dfu-updater](https://github.com/WestberryTech/wb32-dfu-updater) (Apache License 2.0).
The C# code was written for this project.

## References

No code was copied from these projects, but they were helpful:

- Microsoft [vhidmini2 sample](https://github.com/microsoft/Windows-driver-samples/tree/main/hid/vhidmini2) (MS-PL): UMDF HID drivers
- Microsoft [ArduinoHidForWindows](https://github.com/microsoft/ArduinoHidForWindows) (MIT): LampArray behaviour
- [LegionDynamicLighting](https://github.com/hemiipatu/LegionDynamicLighting) (GPL-3.0): same approach for another keyboard
