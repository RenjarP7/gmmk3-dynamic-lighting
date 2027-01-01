using System.Runtime.InteropServices;
using Gmmk3.Hid;

namespace Gmmk3FirmwareBuilder;

/// <summary>Position, size and label of every key. Labels follow the keyboard layout that is active in Windows.</summary>
public static class KeyboardLayout
{
    /// <summary>In key units (1 = a normal key), from the top left corner of the Esc key.</summary>
    public sealed record Key(string Name, double X, double Y, double Width, double Height);

    private static readonly Dictionary<string, (double Width, double Height)> Sizes = new()
    {
        ["Backspace"] = (2, 1), ["Tab"] = (1.5, 1), ["CapsLock"] = (1.75, 1), ["Enter"] = (1.25, 2), ["ShiftLeft"] = (1.25, 1), ["ShiftRight"] = (2.75, 1),
        ["ControlLeft"] = (1.25, 1), ["MetaLeft"] = (1.25, 1), ["AltLeft"] = (1.25, 1), ["Space"] = (6.25, 1), ["AltRight"] = (1.25, 1),
        ["Fn"] = (1.25, 1), ["Menu"] = (1.25, 1), ["ControlRight"] = (1.25, 1), ["NumpadAdd"] = (1, 2), ["NumpadEnter"] = (1, 2), ["Numpad0"] = (2, 1),
    };

    public static readonly IReadOnlyList<Key> Keys = Build();
    public static readonly IReadOnlySet<string> Names = Keys.Select(k => k.Name).ToHashSet();
    public const double Width = 22.5, Height = 6.25;

    private static List<Key> Build()
    {
        var keys = new List<Key>();
        foreach (Lamp lamp in Gmmk3Layout.Lamps.Where(l => l.Kind == LampKind.Key))
        {
            var (w, h) = Sizes.GetValueOrDefault(lamp.Name, (1, 1));
            double x = lamp.XMm / Gmmk3Layout.KeyPitchMm - 0.5, y = lamp.YMm / Gmmk3Layout.KeyPitchMm + 0.5;     // the side lights are half a key further left
            if (lamp.Name == "Enter") x = 14.375;
            keys.Add(new Key(lamp.Name, x - w / 2, y - h / 2, w, h));
        }
        keys.Add(new Key("Knob", 21.5, 0, 1, 1));
        return keys;
    }

    // scan codes (set 1) of the keys whose label depends on the layout
    private static readonly Dictionary<string, uint> ScanCodes = BuildScanCodes();

    private static Dictionary<string, uint> BuildScanCodes()
    {
        var codes = new Dictionary<string, uint>();
        void Row(uint first, params string[] names) { foreach (string n in names) codes[n] = first++; }
        Row(0x02, "Digit1", "Digit2", "Digit3", "Digit4", "Digit5", "Digit6", "Digit7", "Digit8", "Digit9", "Digit0", "Minus", "Equal");
        Row(0x10, "KeyQ", "KeyW", "KeyE", "KeyR", "KeyT", "KeyY", "KeyU", "KeyI", "KeyO", "KeyP", "BracketLeft", "BracketRight");
        Row(0x1E, "KeyA", "KeyS", "KeyD", "KeyF", "KeyG", "KeyH", "KeyJ", "KeyK", "KeyL", "Semicolon", "Quote", "Backquote");
        Row(0x2B, "Hashtag", "KeyZ", "KeyX", "KeyC", "KeyV", "KeyB", "KeyN", "KeyM", "Comma", "Period", "Slash");
        Row(0x56, "Backslash");
        return codes;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint MapVirtualKeyW(uint code, uint mapType);

    public static string Label(string name)
    {
        if (ScanCodes.TryGetValue(name, out uint scan))
        {
            uint character = MapVirtualKeyW(MapVirtualKeyW(scan, 3 /* scan code -> key */), 2 /* key -> character */) & 0xFFFF;
            if (character > ' ') return char.ToUpperInvariant((char)character).ToString();
        }
        return Texts.Key(name);
    }

    public static string ModifierLabel(string modifier) => modifier switch
    {
        "Ctrl" => Texts.Pick("Ctrl", "Strg"),
        "Shift" => Texts.Pick("Shift", "Umschalt"),
        _ => modifier,
    };
}
