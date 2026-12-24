using System.Globalization;
using Gmmk3.Hid;

// Gmmk3Restore - windowless autostart helper for the GMMK 3.
//
// Waits for the keyboard after a Windows start/restart and sends one profile commit (07 01)
// to re-apply the saved LED brightness, which firmware 0002 drops to 100% on USB
// reconfiguration (see docs/custom-firmware.md).
//
// Built as WinExe (no console window) so the autostart task shows nothing on screen -
// no PowerShell, no VBScript. All output goes to %LOCALAPPDATA%\Gmmk3\restore-brightness.log.
//
//   Gmmk3Restore.exe [--profile 1..3] [--layer 1..3] [--timeout seconds]
//     The keyboard switches to this profile and layer (default 1/1).

return RunRestore(args);

static int RunRestore(string[] args)
{
    int profile = 1, layer = 1, timeout = 30;
    try
    {
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--profile": profile = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                case "--layer": layer = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                case "--timeout": timeout = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                default: BrightnessRestore.AppendLog($"Unknown option {args[i]} - ignored."); break;
            }
        }
    }
    catch (Exception ex)
    {
        BrightnessRestore.AppendLog($"Argument error: {ex.Message}");
        return 2;
    }

    var opt = new BrightnessRestore.Options(Profile: profile, Layer: layer, TimeoutSeconds: timeout);
    BrightnessRestore.AppendLog($"Start (profile={profile}, layer={layer}, Timeout={timeout}s).");
    int code = BrightnessRestore.Run(opt, BrightnessRestore.AppendLog);
    BrightnessRestore.AppendLog($"End, exit code {code}.");
    return code;
}
