using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gmmk3FirmwareBuilder;

/// <summary>Content of custom-firmware.json. Names and default values must match DEFAULTS in build_firmware.py.</summary>
public sealed class FirmwareConfig
{
    public const int MinHoldMs = 300, MaxHoldMs = 10000;

    public string Version { get; set; } = "0100";
    public bool BrightnessFix { get; set; }
    public bool LightSwitchFix { get; set; }
    public bool DynamicLighting { get; set; }
    public bool FullBrightnessForWindows { get; set; }
    public int KnobHoldMs { get; set; } = 2700;
    /// <summary>true = a double press of the knob switches the profile, as in the original.</summary>
    public bool KnobDoublePress { get; set; } = true;
    /// <summary>true = Fn + Alt + arrow keys switch profile and layer, as in the original.</summary>
    public bool ProfileKeys { get; set; } = true;
    public SortedDictionary<string, string> FnKeys { get; set; } = new(StringComparer.Ordinal);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,      // "Ctrl+Tab" instead of "Ctrl\u002BTab"
    };

    /// <summary>Same patches as firmware 0003 or 0004.</summary>
    public static FirmwareConfig Like(bool dynamicLighting) => new()
    {
        BrightnessFix = true, LightSwitchFix = true, KnobHoldMs = 1500,
        DynamicLighting = dynamicLighting, FullBrightnessForWindows = dynamicLighting,
    };

    public static FirmwareConfig Load(string path)
    {
        var config = JsonSerializer.Deserialize<FirmwareConfig>(File.ReadAllText(path), Options) ?? throw new JsonException("null");
        if (config.Version == null || config.FnKeys == null) throw new JsonException("null");
        foreach (var (key, action) in config.FnKeys)
            if (!FnActions.CanChange(key) || !FnActions.IsValid(action)) throw new JsonException($"\"{key}\": \"{action}\"");
        return config;
    }

    public string ToJson() => JsonSerializer.Serialize(this, Options) + "\n";
    public void Save(string path) => File.WriteAllText(path, ToJson());

    /// <summary>4 hexadecimal digits. 0000 to 0002 belong to the original firmware.</summary>
    public static bool IsValidVersion(string version) =>
        version.Length == 4 && version.All(char.IsAsciiHexDigit) && Convert.ToInt32(version, 16) > 2;
}
