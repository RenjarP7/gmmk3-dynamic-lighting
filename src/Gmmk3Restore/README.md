# Gmmk3Restore

**English** | [Deutsch](Readme_de.md)

Small program **without a window** that applies the stored brightness of the keyboard again after Windows starts.

## Do I need it?

| Firmware | Needed? |
|---|---|
| 0002 (original) | yes, if the brightness jumping to 100% bothers you |
| 0003, 0004 | no, they keep the brightness on their own |

It repairs the brightness once at sign-in. If the PC wakes up from sleep later, the LEDs of firmware 0002 can jump to 100% again. Only
firmware 0003 and 0004 fix the [cause](../../docs/custom-firmware.md#the-brightness-bug).

## What it does

1. It waits until the keyboard (`342D:E3D1`) is connected, up to 30 seconds.
2. It waits 2 more seconds, so that the keyboard is ready.
3. It activates the given profile and layer. The keyboard loads its stored settings again, including the brightness. If this fails,
   it tries three times in total, with 2 seconds in between.
4. It writes the result to the log and ends. It does not keep running in the background.

**Effects on the keyboard:**

- **It switches to the given profile and layer.** If you normally use profile 2, you have to say so, otherwise you end up in profile 1.
- Each run erases three sectors of the settings memory. This is harmless once per sign-in, but do not run it in a loop.
- Colours, effects and the brightness level themselves are not changed.

## Build

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
dotnet build src\Gmmk3Restore -c Release
```

Result: `build\dotnet\bin\Gmmk3Restore\release\Gmmk3Restore.exe`

## Run automatically

The [install script](../../helper-scripts/README.md#install-gmmk3brightnessautostartps1) creates a scheduled task. Administrator rights are
not needed. Use your own profile number:

```powershell
powershell -ExecutionPolicy Bypass -File helper-scripts\brightness-autostart\Install-Gmmk3BrightnessAutostart.ps1 -Profile 1
```

## Run by hand

> [!NOTE]
> The program **sends at once**, without asking and without a dry run. To see the steps on the screen, use
> [`Gmmk3Tool restore`](../Gmmk3Tool/README.md#restore) with the same parameters.

```powershell
build\dotnet\bin\Gmmk3Restore\release\Gmmk3Restore.exe --profile 2 --layer 1
```

| Parameter | Values | Default | Effect |
|---|---|---|---|
| `--profile` | 1 to 3 | `1` | profile to activate. **The keyboard switches to it.** Smaller or larger numbers become 1 or 3. |
| `--layer` | 1 to 3 | `1` | layer to activate, like `--profile` |
| `--timeout` | seconds | `30` | how long it waits for the keyboard. With `0` it looks only once. |

An unknown parameter is written to the log and ignored.

## Log and exit codes

The program shows nothing. Look at the log instead:

```powershell
Get-Content "$env:LOCALAPPDATA\Gmmk3\restore-brightness.log" -Tail 10
```

After a successful run it contains `profile commit 1/1 sent (ok)`. Every run adds a few lines. You can delete the file at any time.

| Exit code | Meaning |
|---|---|
| 0 | sent |
| 1 | keyboard not found in time, nothing sent |
| 2 | sending failed three times, or a parameter has a wrong value |

The scheduled task shows this code in the Task Scheduler as *Last Run Result*.
