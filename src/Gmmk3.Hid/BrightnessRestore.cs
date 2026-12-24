using System.Globalization;

namespace Gmmk3.Hid;

/// <summary>
/// Re-applies the saved LED brightness of the GMMK 3 after a USB reconfiguration
/// (Windows start/restart, soft-off cold boot). Firmware 0002 forces the per-channel
/// current back to 100% on re-enumeration without re-applying the stored level; a profile
/// commit (07 01) re-applies it. See docs/custom-firmware.md.
///
/// This logic is shared by the <c>Gmmk3Tool restore</c> command (console) and the windowless
/// <c>Gmmk3Restore.exe</c> autostart helper. It only sends 07 01 to the
/// command interface. The keyboard switches to the given profile and layer; the firmware offers no way to read the
/// active one. The commit writes three flash sectors once (last used profile and its settings) - harmless once per boot.
/// </summary>
public static class BrightnessRestore
{
    public sealed record Options(
        int Profile = 1,
        int Layer = 1,
        int TimeoutSeconds = 30,
        int WaitAfterPresentMs = 2000,
        int Retries = 3,
        int RetryDelayMs = 2000);

    /// <summary>Exit codes returned by <see cref="Run"/>.</summary>
    public const int Ok = 0;
    public const int KeyboardNotFound = 1;
    public const int SendFailed = 2;

    /// <summary>Default log file: %LOCALAPPDATA%\Gmmk3\restore-brightness.log</summary>
    public static string DefaultLogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Gmmk3", "restore-brightness.log");

    /// <summary>Appends a timestamped line to <see cref="DefaultLogPath"/>, creating the folder if needed.</summary>
    public static void AppendLog(string message)
    {
        try
        {
            string path = DefaultLogPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string line = string.Format(CultureInfo.InvariantCulture, "{0:yyyy-MM-dd HH:mm:ss}  {1}", DateTime.Now, message);
            File.AppendAllText(path, line + Environment.NewLine);
        }
        catch { /* logging must never throw */ }
    }

    /// <summary>
    /// Waits up to <see cref="Options.TimeoutSeconds"/> for the keyboard's command interface,
    /// then sends a profile commit to re-apply the saved brightness. Every step is reported via
    /// <paramref name="log"/>. Returns <see cref="Ok"/>, <see cref="KeyboardNotFound"/> or
    /// <see cref="SendFailed"/>. Never throws for the expected failure cases.
    /// </summary>
    public static int Run(Options opt, Action<string>? log = null)
    {
        log ??= static _ => { };

        HidDeviceInfo? target = null;
        DateTime deadline = DateTime.UtcNow.AddSeconds(Math.Max(0, opt.TimeoutSeconds));
        while (true)
        {
            try { target = FindCommandInterface(); } catch { target = null; }
            if (target is not null) break;
            if (DateTime.UtcNow >= deadline) break;
            Thread.Sleep(500);
        }

        if (target is null)
        {
            log($"Keyboard (VID {Gmmk3Protocol.VendorId:X4}/PID {Gmmk3Protocol.ProductId:X4}) not found after {opt.TimeoutSeconds} s - nothing sent.");
            return KeyboardNotFound;
        }

        // Give the HID collections a moment to settle after enumeration.
        if (opt.WaitAfterPresentMs > 0) Thread.Sleep(opt.WaitAfterPresentMs);

        int profile = Clamp(opt.Profile), layer = Clamp(opt.Layer);

        byte[] packet = Gmmk3Protocol.BuildProfileCommit(profile, layer);
        int retries = Math.Max(1, opt.Retries);
        for (int attempt = 1; attempt <= retries; attempt++)
        {
            try
            {
                // Re-find the interface each attempt: it can be briefly busy right after enumeration.
                HidDeviceInfo t = FindCommandInterface() ?? target;
                using var dev = HidFeatureDevice.Open(t);
                dev.SetFeature(packet);
                log($"Attempt {attempt}: profile commit {profile}/{layer} sent (ok).");
                return Ok;
            }
            catch (Exception ex)
            {
                log($"Attempt {attempt}: error {ex.Message}");
                if (attempt < retries) Thread.Sleep(opt.RetryDelayMs);
            }
        }
        return SendFailed;
    }

    /// <summary>The single command interface of the keyboard, or null if not present.</summary>
    public static HidDeviceInfo? FindCommandInterface() =>
        HidEnumerator.Enumerate(Gmmk3Protocol.VendorId, Gmmk3Protocol.ProductId)
            .FirstOrDefault(d => d.UsagePage == Gmmk3Protocol.CommandUsagePage
                              && d.Usage == Gmmk3Protocol.CommandUsage
                              && d.FeatureReportLength == Gmmk3Protocol.FeatureLength);

    private static int Clamp(int v) => v < 1 ? 1 : v > 3 ? 3 : v;
}
