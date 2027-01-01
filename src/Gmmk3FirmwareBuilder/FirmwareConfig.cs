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
    // Actions for the knob, null = as in the original (volume and mute)
    public string? KnobLeft { get; set; }
    public string? KnobRight { get; set; }
    public string? KnobFnLeft { get; set; }
    public string? KnobFnRight { get; set; }
    public string? KnobPress { get; set; }
    /// <summary>true = Fn + Alt + arrow keys switch profile and layer, as in the original.</summary>
    public bool ProfileKeys { get; set; } = true;
    public SortedDictionary<string, string> FnKeys { get; set; } = new(StringComparer.Ordinal);
    public SortedDictionary<string, List<string>> Macros { get; set; } = new(StringComparer.Ordinal);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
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
        if (config.Version == null || config.FnKeys == null || config.Macros == null) throw new JsonException("null");
        foreach (var (name, steps) in config.Macros)
        {
            if (name.Length is 0 or > Gmmk3FirmwareBuilder.Macros.MaxNameLength || name.Any(char.IsControl) || steps == null || steps.Contains(null!)) throw new JsonException($"\"{name}\"");
            if (Gmmk3FirmwareBuilder.Macros.Check(steps) is { } error) throw new JsonException($"\"{name}\": {error}");
        }
        foreach (var (key, action) in config.FnKeys)
            if (!FnActions.CanChange(key) || !config.IsValid(action)) throw new JsonException($"\"{key}\": \"{action}\"");
        foreach (string? action in new[] { config.KnobLeft, config.KnobRight, config.KnobFnLeft, config.KnobFnRight, config.KnobPress })
            if (action != null && !config.IsValid(action)) throw new JsonException($"\"{action}\"");
        return config.Sorted();
    }

    private bool IsValid(string action) => action.StartsWith("macro:", StringComparison.Ordinal) ? Macros.ContainsKey(action[6..]) : FnActions.IsValid(action);

    public FirmwareConfig Clone() => JsonSerializer.Deserialize<FirmwareConfig>(ToJson(), Options)!.Sorted();

    /// <summary>The serializer creates dictionaries with the order of the current culture.</summary>
    private FirmwareConfig Sorted()
    {
        FnKeys = new(FnKeys, StringComparer.Ordinal); Macros = new(Macros, StringComparer.Ordinal);
        return this;
    }

    /// <summary>Everything that uses the macro gets its new name, or the original function (null). Returns how often it is used.</summary>
    public int ReplaceMacro(string name, string? newName, bool count = false)
    {
        string old = "macro:" + name; string? replacement = newName == null ? null : "macro:" + newName;
        int uses = 0;
        string? Replace(string? action) { if (action != old) return action; uses++; return count ? action : replacement; }
        KnobLeft = Replace(KnobLeft); KnobRight = Replace(KnobRight); KnobFnLeft = Replace(KnobFnLeft); KnobFnRight = Replace(KnobFnRight); KnobPress = Replace(KnobPress);
        foreach (string key in FnKeys.Keys.ToList())
            if (Replace(FnKeys[key]) is { } action) FnKeys[key] = action; else FnKeys.Remove(key);
        return uses;
    }

    public string ToJson() => JsonSerializer.Serialize(this, Options) + "\n";
    public void Save(string path) => File.WriteAllText(path, ToJson());

    /// <summary>4 hexadecimal digits. 0000 to 0002 belong to the original firmware.</summary>
    public static bool IsValidVersion(string version) =>
        version.Length == 4 && version.All(char.IsAsciiHexDigit) && Convert.ToInt32(version, 16) > 2;
}
