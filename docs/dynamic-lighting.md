# Windows Dynamic Lighting driver

**English** | [Deutsch](dynamic-lighting_de.md)

Windows only controls keyboards that report a HID *LampArray*. The GMMK 3 does not. This driver adds a virtual LampArray
and passes the colours on to the keyboard:

```
Windows Dynamic Lighting -> virtual LampArray (UMDF2 driver) -> direct mode 07 10 -> LEDs
```

- 124 lamps: 105 keys, the logo and 2 x 9 side lights
- up to about 45 frames per second
- uses only the keyboard's RAM, so there is **no flash wear** and no firmware change
- when Windows lets go of the lights, the keyboard returns to its own profile after about one second

Positions are calculated from the standard ISO layout. Logo and side lights are approximate.

## Build

See [Build it yourself: driver](building.md#3-dynamic-lighting-driver).

## Install (as administrator)

```powershell
powershell -ExecutionPolicy Bypass -File helper-scripts\driver\Install-Gmmk3LampArray.ps1
```

Then open *Settings > Personalization > Dynamic Lighting*.

Secure Boot and memory integrity stay on, and test signing is not needed. Know what the script does before you run it:

1. It creates a code signing certificate on your PC and signs the driver with it.
2. It adds the public part to the machine's trusted root certificates and trusted publishers.
3. It **deletes the private key**, so nothing else can be signed with this certificate later.
4. It installs the driver and creates the virtual device.

Smart App Control may block locally signed drivers.

## Remove (as administrator)

```powershell
powershell -ExecutionPolicy Bypass -File helper-scripts\driver\Uninstall-Gmmk3LampArray.ps1
```

This removes the device, the driver and the certificate. Always do this before you flash firmware 0004, otherwise two
LampArrays control the same LEDs.

## Do not share the compiled driver

The virtual device uses the USB ID `1209:0001`. This is the [pid.codes test ID](https://pid.codes/1209/0001/): it is not
unique, is meant for private testing only and must not be used in anything you distribute. To publish a compiled driver, get your
own ID and change `VIRTUAL_VENDOR_ID` and `VIRTUAL_PRODUCT_ID` in `Driver.cpp`.

## Problems

| Problem | Reason |
|---|---|
| Logo or side lights stay dark | They are switched off in the active keyboard profile. That setting also applies here. |
| 100% in Windows is too dark, or everything stays dark | Windows cannot go above the brightness level of the keyboard. Set it to the maximum with the Fn keys. [Firmware 0004](custom-firmware.md#brightness-and-dynamic-lighting) does not have this limit. |
| All LEDs are off, no matter what Windows shows | They may be switched off with the knob. [Hold it](custom-firmware.md#light-off-and-on-with-the-knob) to switch them on. |
| LEDs go out after a while | The keyboard's own standby only counts key presses. Set a longer time with `Gmmk3Tool standby`. |
| Device missing in Settings | `Gmmk3Tool scan` must show a collection with usage page `0x0059`. |
