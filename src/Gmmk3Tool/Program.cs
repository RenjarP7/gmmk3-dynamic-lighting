using System.Globalization;
using Gmmk3.Hid;

// Gmmk3Tool - analysis and one-shot test tool for the GMMK 3 vendor protocol.
//
//   Gmmk3Tool list                         read-only: list the keyboard's HID collections
//   Gmmk3Tool layout                       print the LED table (index, name, position in mm)
//   Gmmk3Tool perkey [options]             build per-key colour packets (dry run: only prints them)
//       --color RRGGBB                     colour for all LEDs (default 00FF00)
//       --only Name[,Name...]              only these lamps (e.g. KeyW,KeyA,KeyS,KeyD), others stay unset
//       --profile 1..3 --layer 1..3        target slot (default 1/1)
//       --effect NormallyOn                additionally send an effect frame first (07 02)
//       --set Name=RRGGBB[,Name=RRGGBB...] individual colours (applied on top of --color/--only/--clear)
//       --clear                            send an empty table (all flags 0 = effect visible again)
//       --commit                           also send 07 01 (reloads/activates profile+layer from flash)
//       --send                             really send (asks for a typed confirmation first)
//
// Nothing is ever sent without --send. The bootloader command (07 30) is never sent by this tool.

return Run(args);

static int Run(string[] args)
{
    if (args.Length == 0) { PrintUsage(); return 1; }
    try
    {
        return args[0].ToLowerInvariant() switch
        {
            "list" => List(),
            "scan" => Scan(),
            "layout" => PrintLayout(),
            "perkey" => PerKey(args[1..]),
            "commit" => Commit(args[1..]),
            "restore" => Restore(args[1..]),
            "standby" => Standby(args[1..]),
            "direct" => Direct(args[1..]),
            "gen-lamps" => GenLamps(args[1..]),
            "dfu-info" => DfuInfo(args[1..]),
            "dfu-read" => DfuRead(args[1..]),
            "dfu-write" => DfuWrite(args[1..]),
            "dfu-selftest" => DfuSelfTest(args[1..]),
            _ => Usage(),
        };
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Error: {ex.Message}");
        return 2;
    }

    static int Usage() { PrintUsage(); return 1; }
}

static void PrintUsage() =>
    Console.WriteLine("Gmmk3Tool list | scan | layout | direct | perkey | commit | restore | standby | gen-lamps | dfu-info | dfu-read | dfu-write | dfu-selftest\n" +
                      "Options: see docs/protocol.md");

static int Scan()
{
    // Diagnosis: list all HID collections, highlight LampArrays (usage page 0x59) and read report 1.
    var all = HidEnumerator.Enumerate();
    Console.WriteLine($"{all.Count} HID collections:");
    foreach (var d in all)
    {
        string mark = d.UsagePage == 0x59 ? "  <== LampArray" : "";
        Console.WriteLine($"  VID {d.VendorId:X4} PID {d.ProductId:X4} rev {d.VersionNumber:X4}  " +
            $"UP 0x{d.UsagePage:X4} U 0x{d.Usage:X4}  In {d.InputReportLength} Out {d.OutputReportLength} Feat {d.FeatureReportLength}  '{d.Product}'{mark}");
    }
    foreach (var d in all.Where(x => x.UsagePage == 0x59))
    {
        Console.WriteLine($"\nLampArray {d.VendorId:X4}:{d.ProductId:X4}  {d.Path}");
        try
        {
            using var dev = HidFeatureDevice.Open(d);
            byte[] r = dev.GetFeature(1);
            Console.WriteLine("  Report 1 (Attributes): " + Gmmk3Protocol.ToHex(r, 23));
            ushort lampCount = BitConverter.ToUInt16(r, 1);
            uint w = BitConverter.ToUInt32(r, 3), h = BitConverter.ToUInt32(r, 7), kind = BitConverter.ToUInt32(r, 15);
            Console.WriteLine($"  -> LampCount={lampCount} BoundingBox={w}x{h}um Kind={kind}");
            byte[] req = new byte[d.FeatureReportLength]; req[0] = 2; req[1] = 0; req[2] = 0;
            try { dev.SetFeature(req); Console.WriteLine("  SetFeature(2) ok"); }
            catch (System.ComponentModel.Win32Exception wx) { Console.WriteLine($"  SetFeature(2) FAILED code={wx.NativeErrorCode}: {wx.Message}"); }
            byte[] resp = dev.GetFeature(3);
            Console.WriteLine("  Report 3 (Lamp0 Attributes): " + Gmmk3Protocol.ToHex(resp, 29));
            ushort lampId = BitConverter.ToUInt16(resp, 1);
            uint px = BitConverter.ToUInt32(resp, 3), py = BitConverter.ToUInt32(resp, 7);
            Console.WriteLine($"  -> LampId={lampId} Pos=({px},{py})um purposes={BitConverter.ToUInt32(resp, 19)} binding=0x{resp[28]:X2}");
        }
        catch (Exception ex) { Console.WriteLine($"  ERROR: {ex.Message}"); }
    }
    return 0;
}

static int List()
{
    var all = HidEnumerator.Enumerate(Gmmk3Protocol.VendorId, Gmmk3Protocol.ProductId)
        .Concat(HidEnumerator.Enumerate(Gmmk3Protocol.BootloaderVendorId, Gmmk3Protocol.BootloaderProductId))
        .ToList();
    if (all.Count == 0) { Console.WriteLine("No GMMK 3 found."); return 1; }
    foreach (var d in all)
    {
        string role = (d.UsagePage, d.Usage) switch
        {
            (Gmmk3Protocol.CommandUsagePage, Gmmk3Protocol.CommandUsage) => "  <= command interface (feature report 7)",
            (Gmmk3Protocol.EventUsagePage, Gmmk3Protocol.EventUsage) => "  <= event interface (input report 4)",
            _ => "",
        };
        Console.WriteLine(d + role);
    }
    return 0;
}

static int PrintLayout()
{
    Console.WriteLine("LED  Name                 Kind       X[mm]   Y[mm]");
    foreach (var l in Gmmk3Layout.Lamps)
        Console.WriteLine($"{l.LedIndex,3}  {l.Name,-20} {l.Kind,-10} {l.XMm,6:F1}  {l.YMm,6:F1}");
    Console.WriteLine($"{Gmmk3Layout.Lamps.Count} lamps");
    return 0;
}

static int PerKey(string[] args)
{
    var color = ((byte)0x00, (byte)0xFF, (byte)0x00);
    int profile = 1, layer = 1;
    string[]? only = null;
    Gmmk3Protocol.Effect? effect = null;
    bool send = false, clear = false, commit = false;
    var overrides = new List<(string Name, (byte, byte, byte) Color)>();

    for (int i = 0; i < args.Length; i++)
    {
        string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Value missing after {args[i]}");
        switch (args[i])
        {
            case "--color": color = ParseColor(Next()); break;
            case "--only": only = Next().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries); break;
            case "--profile": profile = int.Parse(Next(), CultureInfo.InvariantCulture); break;
            case "--layer": layer = int.Parse(Next(), CultureInfo.InvariantCulture); break;
            case "--effect": effect = Enum.Parse<Gmmk3Protocol.Effect>(Next(), ignoreCase: true); break;
            case "--send": send = true; break;
            case "--clear": clear = true; break;
            case "--set":
                foreach (string kv in Next().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    string[] parts = kv.Split('=');
                    overrides.Add((parts[0], ParseColor(parts[1])));
                }
                break;
            case "--commit": commit = true; break;
            default: throw new ArgumentException($"Unknown option {args[i]}");
        }
    }

    IEnumerable<Lamp> lamps = Gmmk3Layout.Lamps;
    if (only is not null)
    {
        var missing = only.Where(n => Gmmk3Layout.Find(n) is null).ToList();
        if (missing.Count > 0) throw new ArgumentException($"Unknown lamps: {string.Join(", ", missing)}");
        lamps = only.Select(n => Gmmk3Layout.Find(n)!);
    }
    var colors = clear ? new Dictionary<int, (byte, byte, byte)>() : lamps.ToDictionary(l => l.LedIndex, _ => color);
    foreach (var (name, c) in overrides)
        colors[name.StartsWith('#') ? int.Parse(name[1..], CultureInfo.InvariantCulture)
            : (Gmmk3Layout.Find(name) ?? throw new ArgumentException($"Unknown lamp {name}")).LedIndex] = c;
    byte[] table = Gmmk3Protocol.BuildPerKeyTable(colors);

    var packets = new List<(string Name, byte[] Data)>();
    if (effect is { } e)
        packets.Add(($"Effect {e}", Gmmk3Protocol.BuildEffect(e, 50, 100, color)));
    for (int page = 0; page < Gmmk3Protocol.PerKeyPageCount; page++)
        packets.Add(($"Per-key page {page}", Gmmk3Protocol.BuildPerKeyPage(table, profile, layer, page)));
    if (commit) packets.Add(("Profile commit", Gmmk3Protocol.BuildProfileCommit(profile, layer)));

    foreach (var (name, data) in packets)
    {
        Console.WriteLine($"--- {name} ({data.Length} bytes, first 48) ---");
        Console.WriteLine(Gmmk3Protocol.ToHex(data, 48));
    }

    if (!send)
    {
        Console.WriteLine("\nDry run: nothing sent. Add --send to send.");
        return 0;
    }

    var targets = HidEnumerator.Enumerate(Gmmk3Protocol.VendorId, Gmmk3Protocol.ProductId)
        .Where(d => d.UsagePage == Gmmk3Protocol.CommandUsagePage && d.Usage == Gmmk3Protocol.CommandUsage)
        .ToList();
    if (targets.Count != 1) throw new InvalidOperationException($"Expected exactly 1 command interface, found: {targets.Count}");
    var target = targets[0];
    if (target.FeatureReportLength != Gmmk3Protocol.FeatureLength)
        throw new InvalidOperationException($"Unexpected feature length {target.FeatureReportLength} (expected {Gmmk3Protocol.FeatureLength}).");

    Console.WriteLine($"\nTarget: {target.Path}");
    Console.WriteLine($"{packets.Count} feature reports will be sent (per-key colours for profile {profile}/layer {layer}; the firmware stores them in its SPI flash).");
    Console.Write("Type 'SEND' to send: ");
    if (Console.ReadLine() != "SEND") { Console.WriteLine("Cancelled."); return 1; }

    using var dev = HidFeatureDevice.Open(target);
    foreach (var (name, data) in packets)
    {
        if (data[1] == Gmmk3Protocol.CmdEnterBootloader) throw new InvalidOperationException("Bootloader command blocked.");
        dev.SetFeature(data);
        Console.WriteLine($"sent: {name}");
        Thread.Sleep(100); // give the firmware time to store the page
    }
    return 0;
}

static int Direct(string[] args)
{
    // Gmmk3Tool direct [--color RRGGBB] [--set Name=RRGGBB,#idx=RRGGBB] [--seconds n] [--interval ms] [--send]
    // RAM-only direct mode (07 10). Repeats the frame every --interval ms for --seconds, then stops;
    // the keyboard falls back to its own effect about 1 s later.
    var color = ((byte)0xFF, (byte)0, (byte)0);
    double seconds = 5; int interval = 200; bool send = false, rainbow = false;
    var overrides = new List<(string Name, (byte, byte, byte) Color)>();
    for (int i = 0; i < args.Length; i++)
    {
        string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Value missing after {args[i]}");
        switch (args[i])
        {
            case "--color": color = ParseColor(Next()); break;
            case "--seconds": seconds = double.Parse(Next(), CultureInfo.InvariantCulture); break;
            case "--interval": interval = int.Parse(Next(), CultureInfo.InvariantCulture); break;
            case "--rainbow": rainbow = true; break;
            case "--send": send = true; break;
            case "--set":
                foreach (string kv in Next().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    string[] parts = kv.Split('=');
                    overrides.Add((parts[0], ParseColor(parts[1])));
                }
                break;
            default: throw new ArgumentException($"Unknown option {args[i]}");
        }
    }
    var colors = Gmmk3Layout.Lamps.ToDictionary(l => l.LedIndex, _ => color);
    foreach (var (name, c) in overrides)
        colors[name.StartsWith('#') ? int.Parse(name[1..], CultureInfo.InvariantCulture)
            : (Gmmk3Layout.Find(name) ?? throw new ArgumentException($"Unknown lamp {name}")).LedIndex] = c;
    byte[][] frame = Gmmk3Protocol.BuildDirectFrame(colors);
    foreach (var r in frame) Console.WriteLine(Gmmk3Protocol.ToHex(r, 40) + " ...");
    if (!send) { Console.WriteLine("Dry run: nothing sent."); return 0; }

    var target = HidEnumerator.Enumerate(Gmmk3Protocol.VendorId, Gmmk3Protocol.ProductId)
        .Single(d => d.UsagePage == Gmmk3Protocol.CommandUsagePage && d.Usage == Gmmk3Protocol.CommandUsage
                     && d.FeatureReportLength == Gmmk3Protocol.FeatureLength);
    Console.WriteLine($"Target: {target.Path}");
    Console.WriteLine($"Direct mode (RAM only): one frame (3 reports) every {interval} ms for {seconds} s.");
    Console.Write("Type 'SEND' to send: ");
    if (Console.ReadLine() != "SEND") { Console.WriteLine("Cancelled."); return 1; }
    using var dev = HidFeatureDevice.Open(target);
    var sw = System.Diagnostics.Stopwatch.StartNew();
    int frames = 0, failures = 0;
    double maxReportMs = 0, sumReportMs = 0;
    double minX = Gmmk3Layout.Lamps.Min(l => l.XMm), width = Gmmk3Layout.Lamps.Max(l => l.XMm) - minX;
    while (sw.Elapsed.TotalSeconds < seconds)
    {
        if (rainbow)
        {
            // hue wanders from left to right, one full cycle per 2 s
            double t = sw.Elapsed.TotalSeconds;
            frame = Gmmk3Protocol.BuildDirectFrame(Gmmk3Layout.Lamps.ToDictionary(l => l.LedIndex,
                l => Hsv(((l.XMm - minX) / width + t / 2) % 1.0)));
        }
        foreach (var r in frame)
        {
            long t0 = sw.ElapsedTicks;
            try { dev.SetFeature(r); } catch (Exception ex) { failures++; if (failures <= 3) Console.WriteLine($"Error: {ex.Message}"); }
            double ms = (sw.ElapsedTicks - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            sumReportMs += ms; maxReportMs = Math.Max(maxReportMs, ms);
        }
        frames++;
        if (interval > 0) Thread.Sleep(interval);
    }
    double secs = sw.Elapsed.TotalSeconds;
    Console.WriteLine($"done: {frames} frames, {failures} errors, {secs:F1} s = {frames / secs:F1} frames/s; " +
                      $"average report time {sumReportMs / (frames * 3):F2} ms, max {maxReportMs:F2} ms");
    return failures == 0 ? 0 : 2;
}

static int GenLamps(string[] args)
{
    // Gmmk3Tool gen-lamps <out.h> : C table of all lamps for the UMDF LampArray driver
    if (args.Length != 1) throw new ArgumentException("Output file missing");
    const double margin = 5.0; // mm around the outermost lamp centres
    var lamps = Gmmk3Layout.Lamps
        .OrderBy(l => l.Kind == LampKind.Key ? 0 : l.Kind == LampKind.Badge ? 1 : 2)
        .ThenBy(l => l.YMm).ThenBy(l => l.XMm).ToList(); // keys row by row, then logo, then side lights
    double w = lamps.Max(l => l.XMm) + 2 * margin, h = lamps.Max(l => l.YMm) + 2 * margin;
    var sb = new System.Text.StringBuilder();
    sb.AppendLine("// GENERATED by `Gmmk3Tool gen-lamps` - do not edit.");
    sb.AppendLine("#pragma once");
    sb.AppendLine($"#define GMMK3_LAMP_COUNT {lamps.Count}");
    sb.AppendLine($"#define GMMK3_BOX_WIDTH_UM {(int)Math.Round(w * 1000)}");
    sb.AppendLine($"#define GMMK3_BOX_HEIGHT_UM {(int)Math.Round(h * 1000)}");
    sb.AppendLine("#define GMMK3_BOX_DEPTH_UM 20000");
    sb.AppendLine("typedef struct { unsigned char led; int xUm; int yUm; unsigned int purposes; unsigned char inputBinding; } GMMK3_LAMP;");
    sb.AppendLine("// purposes: 1 Control, 2 Accent, 4 Branding");
    sb.AppendLine("static const GMMK3_LAMP g_Gmmk3Lamps[GMMK3_LAMP_COUNT] = {");
    foreach (var l in lamps)
    {
        uint purpose = l.Kind switch { LampKind.Key => 1u, LampKind.Badge => 4u, _ => 2u };
        byte usage = l.Kind == LampKind.Key ? HidKeyboardUsages.For(l.Name) : (byte)0;
        if (l.Kind == LampKind.Key && usage == 0 && l.Name != "Fn") Console.WriteLine($"Warning: no HID usage for {l.Name}");
        sb.AppendLine($"    {{ {l.LedIndex,3}, {(int)Math.Round((l.XMm + margin) * 1000),6}, {(int)Math.Round((l.YMm + margin) * 1000),6}, {purpose}, 0x{usage:X2} }}, // {l.Name}");
    }
    sb.AppendLine("};");
    File.WriteAllText(args[0], sb.ToString());
    Console.WriteLine($"{lamps.Count} lamps -> {args[0]}");
    return 0;
}

// ---- WB32 ROM bootloader (keyboard in "WB Device in DFU Mode", 342D:DFA0); only dfu-write changes anything ----

static Wb32DfuDevice OpenDfu()
{
    var paths = Wb32DfuDevice.FindPaths();
    if (paths.Count == 0)
        throw new InvalidOperationException("No WB32 DFU device with WinUSB found (recovery mode started, so Space + B held while plugging in? helper-scripts\\recovery\\Install-Wb32DfuWinUsb.ps1 run?)");
    if (paths.Count > 1) throw new InvalidOperationException($"{paths.Count} DFU devices found - please connect only one");
    var dev = Wb32DfuDevice.Open(paths[0]);
    Console.WriteLine($"Device: {dev.Manufacturer} / {dev.Product}");
    return dev;
}

static bool ConfirmRead(string what)
{
    Console.WriteLine($"This only reads ({what}). Commands: 0x01 GET_INFO, 0x72 READ. No erasing, writing or unlocking.");
    Console.Write("Type 'READ' to start: ");
    if (Console.ReadLine() == "READ") return true;
    Console.WriteLine("Cancelled.");
    return false;
}

static int DfuInfo(string[] args)
{
    // Gmmk3Tool dfu-info [--send]
    bool send = args.Contains("--send");
    Console.WriteLine("Packet: 01 00 (GET_INFO, id 0)");
    if (!send) { Console.WriteLine("Dry run: nothing sent."); return 0; }
    using var dev = OpenDfu();
    if (!ConfirmRead("chip information")) return 1;
    var info = dev.GetInfo();
    Console.WriteLine($"Bootloader version {info.BootloaderVersion >> 4}.{info.BootloaderVersion & 0xF}, chip ID 0x{info.ChipId:X8} ({(info.IsWb32 ? "WB32" : "UNEXPECTED")}), " +
                      $"Flash {info.FlashSize / 1024} KB, SRAM {info.SramSize / 1024} KB");
    return 0;
}

static int DfuRead(string[] args)
{
    // Gmmk3Tool dfu-read --out <file> [--size <bytes>] [--send]
    string? output = null; uint? size = null; bool send = false;
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--out": output = args[++i]; break;
            case "--size": size = Convert.ToUInt32(args[++i], args[i].StartsWith("0x") ? 16 : 10); break;
            case "--send": send = true; break;
            default: throw new ArgumentException($"Unknown option {args[i]}");
        }
    }
    if (output is null) throw new ArgumentException("--out <file> is missing");
    Console.WriteLine($"Plan: GET_INFO, then READ from 0x{Wb32DfuDevice.FlashBase:X8} in steps of {Wb32DfuDevice.MaxReadChunk} bytes, twice (to compare).");
    if (!send) { Console.WriteLine("Dry run: nothing sent."); return 0; }

    using var dev = OpenDfu();
    if (!ConfirmRead("read the firmware")) return 1;
    var info = dev.GetInfo();
    Console.WriteLine($"Chip ID 0x{info.ChipId:X8}, Flash {info.FlashSize / 1024} KB");
    if (!info.IsWb32) { Console.WriteLine("Unexpected chip ID - stopped."); return 2; }
    uint total = size ?? info.FlashSize;
    if (total == 0 || total > info.FlashSize) { Console.WriteLine($"Invalid size {total}"); return 2; }

    byte[] ReadAll(string pass)
    {
        var image = new byte[total];
        for (uint offset = 0; offset < total; offset += Wb32DfuDevice.MaxReadChunk)
        {
            int count = (int)Math.Min(Wb32DfuDevice.MaxReadChunk, total - offset);
            dev.Read(Wb32DfuDevice.FlashBase + offset, count).CopyTo(image, offset);
            if (offset % 0x4000 == 0) Console.Write($"\r{pass}: {offset / 1024,4} / {total / 1024} KB");
        }
        Console.WriteLine($"\r{pass}: {total / 1024,4} / {total / 1024} KB");
        return image;
    }

    byte[] first, second;
    try
    {
        first = ReadAll("Pass 1");
        second = ReadAll("Pass 2");
    }
    catch (Wb32ReadProtectedException)
    {
        Console.WriteLine();
        Console.WriteLine("The chip is READ PROTECTED. Stopped - nothing was changed.");
        Console.WriteLine("(Removing the protection would write to the chip; this tool cannot do that on purpose.)");
        return 3;
    }
    if (!first.AsSpan().SequenceEqual(second)) { Console.WriteLine("The two passes differ - nothing saved."); return 4; }

    File.WriteAllBytes(output, first);
    string sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(first));
    Console.WriteLine($"saved: {output} ({first.Length} bytes), SHA256 {sha}");
    int lastUsed = Array.FindLastIndex(first, b => b != 0xFF);
    Console.WriteLine($"last byte != FF at offset 0x{lastUsed:X} (address 0x{Wb32DfuDevice.FlashBase + lastUsed:X8})");
    return 0;
}

static int DfuWrite(string[] args)
{
    // Gmmk3Tool dfu-write --image <app.bin> [--manifest <manifest.json>] [--backup <file>] [--send | --simulate <256-KB-dump>]
    // Way back if a flashed firmware does not work: writes an app image to 0x08007000 through the ROM bootloader.
    string? imagePath = null, manifest = null, backup = null, simulate = null; bool send = false;
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--image": imagePath = args[++i]; break;
            case "--manifest": manifest = args[++i]; break;
            case "--backup": backup = args[++i]; break;
            case "--simulate": simulate = args[++i]; break;
            case "--send": send = true; break;
            default: throw new ArgumentException($"Unknown option {args[i]}");
        }
    }
    if (imagePath is null) throw new ArgumentException("--image <app.bin> is missing");
    if (send && simulate != null) throw new ArgumentException("--send and --simulate cannot be combined");
    const uint expectedFlash = 256 * 1024;
    byte[] image = File.ReadAllBytes(imagePath);
    string name = Wb32AppWriter.Validate(image, manifest, expectedFlash);
    Console.WriteLine($"Image : {Path.GetFileName(imagePath)}, {image.Length} bytes = {name}");
    Console.WriteLine($"Target: 0x{Wb32AppWriter.AppBase:X8}-0x{Wb32AppWriter.AppBase + image.Length - 1:X8}. Everything below (bootloader) is locked.");

    if (simulate != null)
    {
        var chip = new Wb32SimulatedChip(File.ReadAllBytes(simulate));
        return WriteApp(new Wb32AppWriter(chip.Transact, expectedFlash), image, null, () => true);
    }
    if (!send) { Console.WriteLine("Dry run: nothing sent. Use --simulate <full dump> to test, --send to really write."); return 0; }

    using var dev = OpenDfu();
    var info = dev.GetInfo();
    Console.WriteLine($"Chip  : 0x{info.ChipId:X8}, Flash {info.FlashSize / 1024} KB, SRAM {info.SramSize / 1024} KB");
    if (!info.IsWb32 || info.FlashSize != expectedFlash) { Console.WriteLine("Unexpected chip - stopped, nothing changed."); return 2; }
    backup ??= $"gmmk3_flash_backup_{DateTime.Now:yyyyMMdd_HHmmss}.bin";
    if (File.Exists(backup)) throw new IOException($"Backup already exists: {backup}");
    return WriteApp(dev.CreateAppWriter(info.FlashSize), image, backup, () =>
    {
        Console.WriteLine("WARNING: The firmware in the chip will be replaced now. Do not unplug the cable.");
        Console.Write("Type 'WRITE' to start: ");
        return Console.ReadLine() == "WRITE";
    });
}

static int DfuSelfTest(string[] args)
{
    // Gmmk3Tool dfu-selftest <256-KB-dump> <manifest.json> <app.bin>...   offline: tests dfu-write against a simulated chip
    byte[] dump = File.ReadAllBytes(args[0]);
    string manifest = args[1];
    int failed = 0;
    void Check(string what, bool ok) { Console.WriteLine($"  [{(ok ? "OK" : "FAILED")}] {what}"); if (!ok) failed++; }
    bool Rejected(byte[] data) { try { Wb32AppWriter.Validate(data, manifest, 256 * 1024); return false; } catch (InvalidDataException) { return true; } }
    const int app = (int)(Wb32AppWriter.AppBase - Wb32AppWriter.FlashBase);

    foreach (string path in args[2..])
    {
        byte[] image = File.ReadAllBytes(path);
        Console.WriteLine($"{Path.GetFileName(path)}: {Wb32AppWriter.Validate(image, manifest, 256 * 1024)}");
        var chip = new Wb32SimulatedChip((byte[])dump.Clone());
        new Wb32AppWriter(chip.Transact, 256 * 1024).Write(image);
        Check("image is completely in the chip", chip.Flash.AsSpan(app, image.Length).SequenceEqual(image));
        Check($"nothing below 0x08007000 touched (lowest address 0x{chip.LowestChanged:X8})",
            chip.LowestChanged == Wb32AppWriter.AppBase && chip.Flash.AsSpan(0, app).SequenceEqual(dump.AsSpan(0, app)));
        int pages = (image.Length + 255) / 256; bool safe = true;
        for (int n = 0; n < pages; n++)
        {
            chip = new Wb32SimulatedChip((byte[])dump.Clone()) { FailAtWrite = n };
            try { new Wb32AppWriter(chip.Transact, 256 * 1024).Write(image); safe = false; } catch (IOException) { }
            safe &= chip.Flash.AsSpan(app, 256).IndexOfAnyExcept((byte)0) < 0 && chip.Flash.AsSpan(0, app).SequenceEqual(dump.AsSpan(0, app));
        }
        Check($"interrupted at each of the {pages} pages: start vector empty, bootloader intact", safe);
        byte[] damaged = (byte[])image.Clone(); damaged[0x5000] ^= 1;
        Check("image with 1 changed bit is rejected", Rejected(damaged));
    }
    Check("full dump is rejected", Rejected(dump));
    Check("bootloader as image is rejected", Rejected(dump[..Wb32AppWriter.LoaderLength]));
    Check("known bootloader is recognised", new Wb32AppWriter(new Wb32SimulatedChip(dump).Transact, 256 * 1024).LoaderIsOriginal());
    byte[] other = (byte[])dump.Clone(); other[0x1000] ^= 1;
    Check("unknown bootloader is recognised", !new Wb32AppWriter(new Wb32SimulatedChip(other).Transact, 256 * 1024).LoaderIsOriginal());
    Console.WriteLine(failed == 0 ? "Self-test passed." : $"{failed} checks failed.");
    return failed == 0 ? 0 : 1;
}

static int WriteApp(Wb32AppWriter writer, byte[] image, string? backup, Func<bool> confirm)
{
    if (!writer.LoaderIsOriginal()) { Console.WriteLine("The Glorious bootloader in the chip differs from the known one - stopped, nothing changed."); return 3; }
    Console.WriteLine("Glorious bootloader in the chip: unchanged");
    if (backup != null)
    {
        byte[] full = writer.Read(Wb32AppWriter.FlashBase, 256 * 1024, n => { if (n % 0x4000 == 0) Console.Write($"\rBackup: {n / 1024,3} / 256 KB"); });
        File.WriteAllBytes(backup, full);
        Console.WriteLine($" -> {Path.GetFullPath(backup)}");
    }
    if (!confirm()) { Console.WriteLine("Cancelled, nothing changed."); return 1; }
    writer.Write(image, (done, total) => { if (done % 16 == 0 || done == total) Console.Write($"\rWriting and checking: {done,3} / {total} pages"); });
    Console.WriteLine();
    if (!writer.LoaderIsOriginal()) { Console.WriteLine("ERROR: bootloader changed!"); return 4; }
    Console.WriteLine("Done and checked. Unplug the keyboard and plug it in again WITHOUT holding any keys.");
    if (writer.UpdateMarkerSet())
        Console.WriteLine("Note: the chip still has an unfinished update marked. The keyboard will then show up as 2442:B065; run the normal update script afterwards.");
    return 0;
}

static (byte, byte, byte) Hsv(double h)
{
    double r = Math.Clamp(Math.Abs(h * 6 - 3) - 1, 0, 1), g = Math.Clamp(2 - Math.Abs(h * 6 - 2), 0, 1), b = Math.Clamp(2 - Math.Abs(h * 6 - 4), 0, 1);
    return ((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
}

static int Commit(string[] args)
{
    // Gmmk3Tool commit [--profile n] [--layer n] [--send]
    //   07 01 (activates profile/layer and reloads it from flash -> re-applies the saved brightness).
    int profile = 1, layer = 1; bool send = false;
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--profile": profile = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
            case "--layer": layer = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
            case "--send": send = true; break;
            default: throw new ArgumentException($"Unknown option {args[i]}");
        }
    }

    byte[] packet = Gmmk3Protocol.BuildProfileCommit(profile, layer);
    Console.WriteLine(Gmmk3Protocol.ToHex(packet, 16));
    if (!send) { Console.WriteLine("Dry run: nothing sent."); return 0; }
    var target = HidEnumerator.Enumerate(Gmmk3Protocol.VendorId, Gmmk3Protocol.ProductId)
        .Single(d => d.UsagePage == Gmmk3Protocol.CommandUsagePage && d.Usage == Gmmk3Protocol.CommandUsage);
    using var dev = HidFeatureDevice.Open(target);
    dev.SetFeature(packet);
    Console.WriteLine($"sent: profile commit {profile}/{layer}");
    return 0;
}

static int Restore(string[] args)
{
    // Gmmk3Tool restore [--profile n] [--layer n] [--timeout s]
    //   Waits for the keyboard, then sends 07 01 to re-apply the saved brightness after a
    //   Windows start/restart (see docs/custom-firmware.md). This is the command the autostart helper runs.
    //   Unlike 'commit' it has no dry run: typing 'restore' is the intent to send.
    //   Logs to %LOCALAPPDATA%\Gmmk3\restore-brightness.log (same as Gmmk3Restore.exe).
    int profile = 1, layer = 1, timeout = 30;
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--profile": profile = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
            case "--layer": layer = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
            case "--timeout": timeout = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
            default: throw new ArgumentException($"Unknown option {args[i]}");
        }
    }
    var opt = new BrightnessRestore.Options(Profile: profile, Layer: layer, TimeoutSeconds: timeout);
    return BrightnessRestore.Run(opt, msg => { Console.WriteLine(msg); BrightnessRestore.AppendLog(msg); });
}

static int Standby(string[] args)
{
    // Gmmk3Tool standby --minutes n | --each a,b,c,d,e,f,g,h,i  [--send]   (firmware 0002 and later)
    byte[] minutes = Enumerable.Repeat((byte)255, 9).ToArray(); bool send = false;
    for (int i = 0; i < args.Length; i++)
    {
        switch (args[i])
        {
            case "--minutes": Array.Fill(minutes, byte.Parse(args[++i], CultureInfo.InvariantCulture)); break;
            case "--each":
                var parts = args[++i].Split(',');
                if (parts.Length != 9) throw new ArgumentException("--each needs 9 values (P1L1..P1L3,P2L1..,P3L3)");
                minutes = parts.Select(x => byte.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                break;
            case "--send": send = true; break;
            default: throw new ArgumentException($"Unknown option {args[i]}");
        }
    }
    byte[] packet = Gmmk3Protocol.BuildStandbyTimers(minutes);
    Console.WriteLine(Gmmk3Protocol.ToHex(packet, 24));
    for (int p = 0; p < 3; p++)
        Console.WriteLine($"  Profile {p + 1}: layer 1/2/3 = {minutes[p * 3]} / {minutes[p * 3 + 1]} / {minutes[p * 3 + 2]} min" +
                          (minutes.Skip(p * 3).Take(3).Any(m => m == 255) ? "  (255 = longest value, 4 h 15 min)" : ""));
    if (!send) { Console.WriteLine("Dry run: nothing sent."); return 0; }
    var target = HidEnumerator.Enumerate(Gmmk3Protocol.VendorId, Gmmk3Protocol.ProductId)
        .Single(d => d.UsagePage == Gmmk3Protocol.CommandUsagePage && d.Usage == Gmmk3Protocol.CommandUsage);
    if (target.VersionNumber < 0x0002)
    {
        Console.WriteLine($"Firmware {target.VersionNumber:X4} - this command is only meant for firmware 0002 and newer. Stopped.");
        return 2;
    }
    if (target.VersionNumber > 0x0004)   // 0003, 0004 and own builds with other numbers are patched builds of 0002
        Console.WriteLine($"Firmware {target.VersionNumber:X4} is not known. Only continue if you built it yourself from 0002.");
    Console.WriteLine("This writes flash sector 0 of the keyboard once (saves the times).");
    Console.Write("Type 'SEND' to send: ");
    if (Console.ReadLine() != "SEND") { Console.WriteLine("Cancelled."); return 1; }
    using var dev = HidFeatureDevice.Open(target);
    dev.SetFeature(packet);
    Console.WriteLine("sent: standby times");
    return 0;
}

static (byte, byte, byte) ParseColor(string s)
{
    s = s.TrimStart('#');
    if (s.Length != 6) throw new ArgumentException("Give the colour as RRGGBB");
    uint v = uint.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    return ((byte)(v >> 16), (byte)(v >> 8), (byte)v);
}
