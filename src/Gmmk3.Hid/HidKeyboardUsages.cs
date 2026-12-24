namespace Gmmk3.Hid;

/// <summary>Maps key names (KeyboardEvent.code style) to HID Keyboard/Keypad page (0x07) usages.</summary>
public static class HidKeyboardUsages
{
    private static readonly Dictionary<string, byte> Map = Build();

    private static Dictionary<string, byte> Build()
    {
        var m = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < 26; i++) m[$"Key{(char)('A' + i)}"] = (byte)(0x04 + i);
        for (int i = 1; i <= 9; i++) m[$"Digit{i}"] = (byte)(0x1D + i);
        m["Digit0"] = 0x27;
        for (int i = 1; i <= 12; i++) m[$"F{i}"] = (byte)(0x39 + i);
        for (int i = 1; i <= 9; i++) m[$"Numpad{i}"] = (byte)(0x58 + i);
        m["Numpad0"] = 0x62;
        (string, byte)[] rest =
        {
            ("Enter", 0x28), ("Escape", 0x29), ("Backspace", 0x2A), ("Tab", 0x2B), ("Space", 0x2C),
            ("Minus", 0x2D), ("Equal", 0x2E), ("BracketLeft", 0x2F), ("BracketRight", 0x30),
            ("Hashtag", 0x32),      // ISO '#' = Keyboard Non-US # and ~
            ("Semicolon", 0x33), ("Quote", 0x34), ("Backquote", 0x35), ("Comma", 0x36), ("Period", 0x37), ("Slash", 0x38),
            ("CapsLock", 0x39), ("PrintScreen", 0x46), ("ScrollLock", 0x47), ("Pause", 0x48),
            ("Insert", 0x49), ("Home", 0x4A), ("PageUp", 0x4B), ("Delete", 0x4C), ("End", 0x4D), ("PageDown", 0x4E),
            ("ArrowRight", 0x4F), ("ArrowLeft", 0x50), ("ArrowDown", 0x51), ("ArrowUp", 0x52),
            ("NumLock", 0x53), ("NumpadDivide", 0x54), ("NumpadMultiply", 0x55), ("NumpadSubtract", 0x56),
            ("NumpadAdd", 0x57), ("NumpadEnter", 0x58), ("NumpadDecimal", 0x63),
            ("Backslash", 0x64),    // on ISO keyboards "Backslash" is the '<>|' key = Keyboard Non-US \ and |
            ("Menu", 0x65),
            ("ControlLeft", 0xE0), ("ShiftLeft", 0xE1), ("AltLeft", 0xE2), ("MetaLeft", 0xE3),
            ("ControlRight", 0xE4), ("ShiftRight", 0xE5), ("AltRight", 0xE6), ("MetaRight", 0xE7),
        };
        foreach (var (n, u) in rest) m[n] = u;
        return m;
    }

    /// <summary>HID usage or 0 when the key has none (e.g. Fn).</summary>
    public static byte For(string name) => Map.TryGetValue(name, out byte u) ? u : (byte)0;
}
