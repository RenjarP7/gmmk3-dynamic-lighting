using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;

namespace Gmmk3.Hid;

/// <summary>One command/reply exchange with the WB32 ROM bootloader; returns the reply [?, status, data...].</summary>
public delegate byte[] Wb32Transact(byte[] command, int replyCapacity);

/// <summary>
/// Writes a GMMK 3 APP image through the WB32 ROM bootloader: the way back if a flashed firmware does not work.
/// Protocol: Westberry wb32-dfu-updater (Apache-2.0). Safety rules:
///  - only pages from 0x08007000 up can be erased or written; the Glorious bootloader below is out of reach,
///  - no chip erase, no option/info pages, no lifting of read protection, no reset/go,
///  - the first page (vector table) is erased first and written last: after an interruption the Glorious bootloader
///    finds no valid app and stays active instead of starting half a firmware.
/// </summary>
public sealed class Wb32AppWriter(Wb32Transact transact, uint flashSize)
{
    public const uint FlashBase = 0x08000000;
    public const uint AppBase = 0x08007000;
    public const uint MarkerPage = 0x08006800;
    public const uint MarkerValue = 0x78563412;      // set by the Glorious bootloader while an update is unfinished
    public const int PageSize = 256;

    private const byte CmdErase = 0x5E, CmdWritePage = 0x6A, CmdRead = 0x72;

    /// <summary>The Glorious bootloader of this keyboard (the only version known so far).</summary>
    public const int LoaderLength = 18904;
    public const string LoaderSha256 = "87DBE1E968B079D138DE9DD8922BE6CEF9A260FCE3F66F3AE66C82A149A60C20";

    private static readonly Dictionary<string, string> KnownImages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["528500099FCD6B5EA20D563DE6577F742CE3452B433264FE160F418C05D2E15C"] = "Original 0002 (Glorious package)",
        ["43FF82A7045AC4861EFD2F52209423F832673BCD91CC4F6BECAAAE5ADC8A0AFC"] = "Original 0001 (own dump)",
    };

    /// <summary>Checks the file and returns its description. Only known originals and own builds (manifest.json) are accepted.</summary>
    public static string Validate(byte[] image, string? manifestPath, uint flashSize)
    {
        if (image.Length < 0x4000 || image.Length > FlashBase + flashSize - AppBase) throw new InvalidDataException($"Implausible size: {image.Length} bytes");
        uint stack = BinaryPrimitives.ReadUInt32LittleEndian(image), reset = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(4));
        if (stack < 0x20000000 || stack > 0x20009000 || (reset & 1) == 0 || reset < AppBase || reset >= AppBase + image.Length)
            throw new InvalidDataException($"Not an app for 0x{AppBase:X8}: stack 0x{stack:X8}, reset 0x{reset:X8} (a full dump or the bootloader must not be written here)");
        if (image.AsSpan().IndexOf(new byte[] { 0x2D, 0x34, 0xD1, 0xE3 }) < 0) throw new InvalidDataException("USB ID 342D:E3D1 is missing in the image");
        string sha = Convert.ToHexString(SHA256.HashData(image));
        if (KnownImages.TryGetValue(sha, out string? name)) return name;
        if (manifestPath != null && File.Exists(manifestPath))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(manifestPath));
            foreach (var variant in json.RootElement.EnumerateObject())
                foreach (var file in variant.Value.GetProperty("sha256").EnumerateObject())
                    if (file.Name.EndsWith(".bin") && string.Equals(file.Value.GetString(), sha, StringComparison.OrdinalIgnoreCase))
                        return $"own build {variant.Name} ({variant.Value.GetProperty("version").GetString()})";
        }
        throw new InvalidDataException($"Unknown image (SHA256 {sha}): neither original 0001/0002 nor in manifest.json");
    }

    public byte[] Read(uint address, int length, Action<int>? progress = null)
    {
        var data = new byte[length];
        for (int offset = 0; offset < length; offset += PageSize)
        {
            int count = Math.Min(PageSize, length - offset);
            var command = new byte[10];
            command[0] = CmdRead;
            BinaryPrimitives.WriteUInt32LittleEndian(command.AsSpan(4), address + (uint)offset);
            BinaryPrimitives.WriteUInt16LittleEndian(command.AsSpan(8), (ushort)count);
            byte[] reply = Execute(command, "READ", address + (uint)offset);
            if (reply.Length < 2 + count) throw new IOException($"READ 0x{address + offset:X8}: answer has only {reply.Length} bytes");
            reply.AsSpan(2, count).CopyTo(data.AsSpan(offset));
            progress?.Invoke(offset + count);
        }
        return data;
    }

    public bool LoaderIsOriginal() => Convert.ToHexString(SHA256.HashData(Read(FlashBase, LoaderLength))) == LoaderSha256;

    public bool UpdateMarkerSet() => BinaryPrimitives.ReadUInt32LittleEndian(Read(MarkerPage, 4)) == MarkerValue;

    /// <summary>Writes and verifies the image. Throws on the first deviation.</summary>
    public void Write(byte[] image, Action<int, int>? progress = null)
    {
        int pages = (image.Length + PageSize - 1) / PageSize;
        var padded = new byte[pages * PageSize];
        image.CopyTo(padded, 0);
        ErasePage(AppBase);
        for (int page = pages - 1; page >= 0; page--)
        {
            uint address = AppBase + (uint)(page * PageSize);
            ErasePage(address);
            WritePage(address, padded.AsSpan(page * PageSize, PageSize));
            if (!Read(address, PageSize).AsSpan().SequenceEqual(padded.AsSpan(page * PageSize, PageSize)))
                throw new IOException($"Verification failed at 0x{address:X8}");
            progress?.Invoke(pages - page, pages);
        }
        if (!Read(AppBase, padded.Length).AsSpan().SequenceEqual(padded)) throw new IOException("Final verification failed");
    }

    private void GuardAddress(uint address)
    {
        if (address < AppBase || address % PageSize != 0 || address > FlashBase + flashSize - PageSize)
            throw new InvalidOperationException($"Address 0x{address:X8} is locked");
    }

    private void ErasePage(uint address)
    {
        GuardAddress(address);
        var command = new byte[12];
        command[0] = CmdErase;                                              // [1] = 0: erase pages (0xF0 would be chip erase)
        BinaryPrimitives.WriteUInt32LittleEndian(command.AsSpan(4), address);
        BinaryPrimitives.WriteUInt32LittleEndian(command.AsSpan(8), 1);
        Execute(command, "ERASE", address);
    }

    private void WritePage(uint address, ReadOnlySpan<byte> page)
    {
        GuardAddress(address);
        var command = new byte[12 + PageSize];
        command[0] = CmdWritePage;
        BinaryPrimitives.WriteUInt32LittleEndian(command.AsSpan(4), address);
        BinaryPrimitives.WriteUInt32LittleEndian(command.AsSpan(8), PageSize);
        page.CopyTo(command.AsSpan(12));
        Execute(command, "WRITE", address);
    }

    private byte[] Execute(byte[] command, string name, uint address)
    {
        byte[] reply = transact(command, PageSize + 64);
        if (reply.Length >= 2 && reply[1] == 0x1A) throw new Wb32ReadProtectedException();
        if (reply.Length < 2 || reply[1] != 0) throw new IOException($"{name} 0x{address:X8}: status 0x{(reply.Length >= 2 ? reply[1] : 0xFF):X2}");
        return reply;
    }
}

/// <summary>In-memory WB32 chip for offline tests of <see cref="Wb32AppWriter"/>.</summary>
public sealed class Wb32SimulatedChip(byte[] flash)
{
    public byte[] Flash { get; } = flash;
    public uint LowestChanged { get; private set; } = uint.MaxValue;
    /// <summary>Simulates pulling the cable: the n-th write command fails.</summary>
    public int FailAtWrite { get; set; } = -1;
    private readonly HashSet<uint> _erased = [];
    private int _writes;

    public byte[] Transact(byte[] c, int capacity)
    {
        uint address = BinaryPrimitives.ReadUInt32LittleEndian(c.AsSpan(4));
        int offset = (int)(address - Wb32AppWriter.FlashBase);
        switch (c[0])
        {
            case 0x72:
                int count = BinaryPrimitives.ReadUInt16LittleEndian(c.AsSpan(8));
                return [0, 0, .. Flash.AsSpan(offset, count)];
            case 0x5E when c.Length == 12 && c[1] == 0 && BinaryPrimitives.ReadUInt32LittleEndian(c.AsSpan(8)) == 1:
                LowestChanged = Math.Min(LowestChanged, address);
                Flash.AsSpan(offset, 256).Clear();                          // erased state of the WB32 is 0x00
                _erased.Add(address);
                return [0, 0];
            case 0x6A when c.Length == 268 && BinaryPrimitives.ReadUInt32LittleEndian(c.AsSpan(8)) == 256:
                if (_writes++ == FailAtWrite) throw new IOException("Simulated connection loss");
                if (!_erased.Remove(address)) return [0, 0x12];             // must be erased first
                LowestChanged = Math.Min(LowestChanged, address);
                c.AsSpan(12).CopyTo(Flash.AsSpan(offset));
                return [0, 0];
            default: return [0, 0x01];
        }
    }
}
