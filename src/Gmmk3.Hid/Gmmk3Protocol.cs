namespace Gmmk3.Hid;

/// <summary>
/// Vendor protocol of the GMMK 3 (wired) (unofficial, observed).
/// All commands are HID feature reports with report ID 7 on the collection
/// UsagePage 0xFF01 / Usage 0x0001 (USB interface MI_02, feature length 264 incl. report ID).
/// See docs/protocol.md for details.
/// </summary>
public static class Gmmk3Protocol
{
    public const ushort VendorId = 0x342D;
    public const ushort ProductId = 0xE3D1;
    public const ushort BootloaderVendorId = 0x2442;
    public const ushort BootloaderProductId = 0xB065; // from info.ini
    public const ushort CommandUsagePage = 0xFF01;
    public const ushort CommandUsage = 0x0001;
    public const ushort EventUsagePage = 0xFF00;   // MI_01 COL01: input report 4 = device events
    public const ushort EventUsage = 0xFF00;
    public const byte ReportId = 0x07;
    public const int FeatureLength = 264;

    public const byte CmdProfileCommit = 0x01;  // 07 01 profile layer
    public const byte CmdEffect = 0x02;         // 07 02 effect .. speed brightness .. r g b
    public const byte CmdKeyAssignment = 0x03;
    public const byte CmdPerKeyColors = 0x06;   // 07 06 profile layer 0x53 page 0x14 00 + 200 data bytes
    public const byte CmdProperties = 0x07;     // 07 07 profile layer effect 0 1 sidelight brightness . latency sleep
    public const byte CmdPollingRate = 0x08;
    /// <summary>
    /// Direct mode (firmware 0002): 07 10 channel(1=R,2=G,3=B) .. ..,
    /// bytes 8..154 = value for LED index 0..146. RAM only, no flash write. After all three channels have arrived the
    /// firmware switches to effect 0x13 and draws the frame once. If no 07 10 arrives for more than 1000 timer ticks
    /// (probably 1 ms each) it returns to the saved effect by itself.
    /// </summary>
    public const byte CmdDirectFrame = 0x10;
    public const int DirectLedCount = 147;
    public const int DirectDataOffset = 8;
    public const byte CmdEnterBootloader = 0x30; // DO NOT SEND - reboots into the bootloader (used by FWUpdate.exe)

    public const int PerKeyPageCount = 4;        // GMMK 3 wired: 4 pages x 40 LEDs
    public const int PerKeyEntriesPerPage = 40;
    public const int PerKeyEntrySize = 5;        // flag, ledIndex, R, G, B
    public const int MaxLedIndex = PerKeyPageCount * PerKeyEntriesPerPage - 1;

    /// <summary>Per-key entry flag: 0xFF = static colour, 0xFE = breathing.</summary>
    public const byte FlagStatic = 0xFF;
    public const byte FlagBreathing = 0xFE;

    /// <summary>Effect numbers for CmdEffect/CmdProperties.</summary>
    public enum Effect : byte
    {
        Off = 0, GloriousMode = 1, Wave1 = 2, Wave2 = 3, SpiralingWave = 4, AcidMode = 5, Breathing = 6,
        NormallyOn = 7, RippleGraff = 8, PassWithoutTrace = 9, FastRunWithoutTrace = 10, Matrix2 = 11,
        Matrix3 = 12, Rainbow = 13, HeartbeatSensor = 14, DigitalTimes = 15, Kamehameha = 16, Pingpong = 17,
        Surmount = 18,
    }

    /// <summary>Builds the 1000-byte per-key colour table.</summary>
    public static byte[] BuildPerKeyTable(IReadOnlyDictionary<int, (byte R, byte G, byte B)> colors, bool breathing = false)
    {
        var table = new byte[PerKeyPageCount * PerKeyEntriesPerPage * PerKeyEntrySize + 200]; // 1000 bytes
        foreach (var (led, c) in colors)
        {
            if (led < 0 || led > MaxLedIndex) throw new ArgumentOutOfRangeException(nameof(colors), $"LED index {led}");
            int o = led * PerKeyEntrySize;
            table[o] = breathing ? FlagBreathing : FlagStatic;
            table[o + 1] = (byte)led;
            table[o + 2] = c.R;
            table[o + 3] = c.G;
            table[o + 4] = c.B;
        }
        return table;
    }

    /// <summary>07 06 profile layer 0x53 page 0x14 00 [200 bytes of the table].</summary>
    public static byte[] BuildPerKeyPage(byte[] table, int profile, int layer, int page)
    {
        ValidateProfileLayer(profile, layer);
        if (page < 0 || page >= PerKeyPageCount) throw new ArgumentOutOfRangeException(nameof(page));
        var r = new byte[FeatureLength];
        r[0] = ReportId;
        r[1] = CmdPerKeyColors;
        r[2] = (byte)profile;
        r[3] = (byte)layer;
        r[4] = 0x53; // constant
        r[5] = (byte)page;
        r[6] = 0x14; // constant
        Array.Copy(table, 200 * page, r, 8, 200);
        return r;
    }

    /// <summary>07 01 profile layer - send this after the per-key pages ("profile update").</summary>
    /// <summary>Three reports (R, G, B) for one direct-mode frame. Missing LEDs are black.</summary>
    public static byte[][] BuildDirectFrame(IReadOnlyDictionary<int, (byte R, byte G, byte B)> colors)
    {
        var reports = new byte[3][];
        for (int ch = 0; ch < 3; ch++)
        {
            var r = new byte[FeatureLength];
            r[0] = ReportId; r[1] = CmdDirectFrame; r[2] = (byte)(ch + 1);
            foreach (var (index, c) in colors)
            {
                if (index < 0 || index >= DirectLedCount) throw new ArgumentOutOfRangeException(nameof(colors), $"LED index {index}");
                r[DirectDataOffset + index] = ch switch { 0 => c.R, 1 => c.G, _ => c.B };
            }
            reports[ch] = r;
        }
        return reports;
    }

    /// <summary>
    /// Firmware 0002 only: 07 08 with the 9 standby timers (minutes, index (profile-1)*3 + (layer-1)) in bytes 11..19.
    /// 0002 ignores bytes 8..10 (polling rate is not applied); they are filled with fixed values (8 = 0, 9 = 1).
    /// Value 0 is turned into 7 by the firmware; 255 is the longest (4 h 15 min) - there is no "never".
    /// The firmware stores the values once in SPI-flash sector 0 (one erase + one page write).
    /// </summary>
    public static byte[] BuildStandbyTimers(IReadOnlyList<byte> minutes)
    {
        if (minutes.Count != 9) throw new ArgumentException("Expected 9 values (P1L1..P3L3)");
        var r = new byte[FeatureLength];
        r[0] = ReportId;
        r[1] = CmdPollingRate;
        r[8] = 0;
        r[9] = 1;
        for (int i = 0; i < 9; i++)
        {
            if (minutes[i] == 0) throw new ArgumentException("0 minutes is not allowed (1..255)");
            r[11 + i] = minutes[i];
        }
        return r;
    }

    public static byte[] BuildProfileCommit(int profile, int layer)
    {
        ValidateProfileLayer(profile, layer);
        var r = new byte[FeatureLength];
        r[0] = ReportId;
        r[1] = CmdProfileCommit;
        r[2] = (byte)profile;
        r[3] = (byte)layer;
        return r;
    }

    /// <summary>07 02 effect frame. speed/brightness in percent 0..100.</summary>
    public static byte[] BuildEffect(Effect effect, int speedPercent, int brightnessPercent, (byte R, byte G, byte B) color, bool multicolor = false)
    {
        var r = new byte[FeatureLength];
        r[0] = ReportId;
        r[1] = CmdEffect;
        r[2] = (byte)effect;
        r[8] = (byte)(100 - Math.Clamp(speedPercent, 0, 100));
        r[9] = (byte)(Math.Clamp(brightnessPercent, 0, 100) * 20 / 100);
        if (multicolor) { r[10] = 1; r[12] = 1; }
        r[15] = color.R;
        r[16] = color.G;
        r[17] = color.B;
        return r;
    }

    private static void ValidateProfileLayer(int profile, int layer)
    {
        if (profile is < 1 or > 3) throw new ArgumentOutOfRangeException(nameof(profile), "1..3");
        if (layer is < 1 or > 3) throw new ArgumentOutOfRangeException(nameof(layer), "1..3");
    }

    public static string ToHex(ReadOnlySpan<byte> data, int maxBytes = int.MaxValue)
    {
        int n = Math.Min(data.Length, maxBytes);
        var sb = new System.Text.StringBuilder(n * 3);
        for (int i = 0; i < n; i++)
        {
            if (i > 0) sb.Append(i % 16 == 0 ? '\n' : ' ');
            sb.Append(data[i].ToString("X2"));
        }
        return sb.ToString();
    }
}
