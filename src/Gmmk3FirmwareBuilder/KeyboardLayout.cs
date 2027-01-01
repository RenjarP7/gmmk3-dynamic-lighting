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

    /// <summary>Windows reports this scan code for the left Ctrl key that it adds to AltGr.</summary>
    public const uint FakeControl = 0x21D;

    private static readonly Dictionary<(uint Code, bool Extended), string> FromScan = BuildFromScan();

    private static Dictionary<(uint, bool), string> BuildFromScan()
    {
        var keys = ScanCodes.ToDictionary(p => (p.Value, false), p => p.Key);
        void Row(uint first, bool extended, params string[] names) { foreach (string n in names) { if (n != "") keys[(first, extended)] = n; first++; } }
        Row(0x01, false, "Escape"); Row(0x0E, false, "Backspace", "Tab"); Row(0x1C, false, "Enter", "ControlLeft"); Row(0x2A, false, "ShiftLeft");
        Row(0x36, false, "ShiftRight", "NumpadMultiply", "AltLeft", "Space", "CapsLock", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "Pause", "ScrollLock",
            "Numpad7", "Numpad8", "Numpad9", "NumpadSubtract", "Numpad4", "Numpad5", "Numpad6", "NumpadAdd", "Numpad1", "Numpad2", "Numpad3", "Numpad0", "NumpadDecimal", "PrintScreen");
        Row(0x57, false, "F11", "F12"); Row(0x64, false, "F13", "F14", "F15", "F16", "F17", "F18", "F19", "F20", "F21", "F22", "F23"); Row(0x76, false, "F24");
        Row(0x1C, true, "NumpadEnter", "ControlRight"); Row(0x35, true, "NumpadDivide", "ShiftRight", "PrintScreen", "AltRight"); Row(0x45, true, "NumLock");
        Row(0x47, true, "Home", "ArrowUp", "PageUp", "", "ArrowLeft", "", "ArrowRight", "", "End", "ArrowDown", "PageDown", "Insert", "Delete");
        Row(0x5B, true, "MetaLeft", "MetaRight", "Menu");
        return keys;
    }

    /// <summary>Key name for the scan code of a Windows key event, or null for keys that a macro cannot use.</summary>
    public static string? FromScanCode(uint code, bool extended) => FromScan.GetValueOrDefault((code, extended));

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
