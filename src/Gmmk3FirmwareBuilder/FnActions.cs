using System.Text.Json;

namespace Gmmk3FirmwareBuilder;

/// <summary>What a Fn combination can do, read from src/firmware-patch/fn-actions.json. An action is a text such as "media:Mute".</summary>
public static class FnActions
{
    public const string None = "none";
    public static readonly string[] Kinds = { "keyboard", "media", "key", "mouse" };
    public static readonly string[] Modifiers = { "Ctrl", "Shift", "Alt", "Win" };

    private static readonly JsonElement Root = Read();
    private static readonly HashSet<string> Fixed = Root.GetProperty("fixedKeys").EnumerateArray().Select(e => e.GetString()!).ToHashSet();
    private static readonly Dictionary<string, string> Defaults = Root.GetProperty("defaults").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);

    private static JsonElement Read()
    {
        using var stream = typeof(FnActions).Assembly.GetManifestResourceStream("fn-actions.json")!;
        return JsonDocument.Parse(stream).RootElement.Clone();
    }

    public static bool CanChange(string key) => !Fixed.Contains(key) && KeyboardLayout.Names.Contains(key);
    public static IReadOnlyList<string> Names(string kind) => Root.GetProperty(kind).EnumerateObject().Select(p => p.Name).ToList();

    /// <summary>What the original firmware does, or null if Fn changes nothing there.</summary>
    public static string? Original(string key) => Defaults.GetValueOrDefault(key);

    /// <summary>F13 to F24 are not part of the report that the keyboard uses for shortcuts.</summary>
    public static bool CanCombine(string key) => Root.GetProperty("key").GetProperty(key).GetInt32() is <= 0x67 or >= 0xE0;

    public static bool IsValid(string action)
    {
        if (action == None) return true;
        if (!TryParse(action, out string kind, out var modifiers, out string name)) return false;
        return kind != "macro" && Names(kind).Contains(name) && modifiers.All(m => Modifiers.Contains(m)) && modifiers.Distinct().Count() == modifiers.Count
               && (modifiers.Count == 0 || CanCombine(name));
    }

    public static bool TryParse(string action, out string kind, out IReadOnlyList<string> modifiers, out string name)
    {
        string[] parts = action.Split(':', 2);
        kind = parts[0]; name = ""; modifiers = Array.Empty<string>();
        if (parts.Length != 2 || !Kinds.Contains(kind) && kind != "macro") return false;
        string[] keys = kind == "key" ? parts[1].Split('+') : new[] { parts[1] };
        name = keys[^1]; modifiers = keys[..^1];
        return true;
    }

    public static string Describe(string action)
    {
        if (action == None) return Texts.Pick("does nothing", "ohne Funktion");
        if (!TryParse(action, out string kind, out var modifiers, out string name)) return action;
        if (kind == "macro") return Texts.Pick("Macro: ", "Makro: ") + name;
        return kind == "key" ? string.Join(" + ", modifiers.Select(KeyboardLayout.ModifierLabel).Append(KeyboardLayout.Label(name))) : Texts.Action(kind, name);
    }
}
