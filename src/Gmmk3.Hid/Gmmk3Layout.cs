namespace Gmmk3.Hid;

public enum LampKind { Key, Badge, Sidelight }

/// <summary>One addressable LED of the keyboard.</summary>
/// <param name="LedIndex">Index used in the per-key colour table (07 06) and in direct mode (07 10).</param>
/// <param name="Name">Key name in the style of KeyboardEvent.code, e.g. "KeyA" (US position names).</param>
/// <param name="XMm">Centre X in millimetres from the leftmost lamp.</param>
/// <param name="YMm">Centre Y in millimetres from the topmost lamp.</param>
public sealed record Lamp(int LedIndex, string Name, LampKind Kind, double XMm, double YMm);

/// <summary>
/// LED layout of the GMMK 3 100% Wired ISO.
/// Positions are calculated from the standard full-size ISO layout (key pitch 19.05 mm), not measured on the keyboard;
/// logo and side lights are approximate. LED index = matrix row * 21 + column.
/// </summary>
public static class Gmmk3Layout
{
    public const double KeyPitchMm = 19.05;
    public const int BadgeLed = 19;
    public const int SideLedsPerSide = 9;

    private static readonly Lazy<IReadOnlyList<Lamp>> _lamps = new(Build);

    public static IReadOnlyList<Lamp> Lamps => _lamps.Value;

    private static IReadOnlyList<Lamp> Build()
    {
        var lamps = new List<Lamp>();   // positions in key units first, origin = top left corner of the Esc key

        void Key(int led, string name, double x, double y) => lamps.Add(new Lamp(led, name, LampKind.Key, x, y));
        // Neighbouring 1-unit keys with consecutive LED indices; x = centre of the first key.
        void Run(int led, double x, double y, params string[] names)
        {
            for (int i = 0; i < names.Length; i++) Key(led + i, names[i], x + i, y);
        }

        const double fn = 0.5, digits = 1.75, top = 2.75, home = 3.75, shift = 4.75, bottom = 5.75;   // row centres

        Key(0, "Escape", 0.5, fn);
        Run(2, 2.5, fn, "F1", "F2", "F3", "F4");
        Run(6, 7, fn, "F5", "F6", "F7", "F8");
        Run(10, 11.5, fn, "F9", "F10", "F11", "F12");
        Run(14, 15.75, fn, "PrintScreen", "ScrollLock", "Pause");

        Run(21, 0.5, digits, "Backquote", "Digit1", "Digit2", "Digit3", "Digit4", "Digit5", "Digit6", "Digit7", "Digit8",
            "Digit9", "Digit0", "Minus", "Equal");
        Key(34, "Backspace", 14, digits);
        Run(35, 15.75, digits, "Insert", "Home", "PageUp");
        Run(38, 19, digits, "NumLock", "NumpadDivide", "NumpadMultiply", "NumpadSubtract");

        Key(42, "Tab", 0.75, top);
        Run(43, 2, top, "KeyQ", "KeyW", "KeyE", "KeyR", "KeyT", "KeyY", "KeyU", "KeyI", "KeyO", "KeyP", "BracketLeft", "BracketRight");
        Run(56, 15.75, top, "Delete", "End", "PageDown");
        Run(59, 19, top, "Numpad7", "Numpad8", "Numpad9");
        Key(62, "NumpadAdd", 22, (top + home) / 2);

        Key(63, "CapsLock", 0.875, home);
        Run(64, 2.25, home, "KeyA", "KeyS", "KeyD", "KeyF", "KeyG", "KeyH", "KeyJ", "KeyK", "KeyL", "Semicolon", "Quote",
            "Hashtag");                                     // ISO '#' key left of Enter
        Key(76, "Enter", 14.3, (top + home) / 2);
        Run(80, 19, home, "Numpad4", "Numpad5", "Numpad6");

        Key(84, "ShiftLeft", 0.625, shift);
        Run(85, 1.75, shift, "Backslash",                   // ISO '<>|' key left of Z
            "KeyZ", "KeyX", "KeyC", "KeyV", "KeyB", "KeyN", "KeyM", "Comma", "Period", "Slash");
        Key(97, "ShiftRight", 13.625, shift);
        Key(99, "ArrowUp", 16.75, shift);
        Run(101, 19, shift, "Numpad1", "Numpad2", "Numpad3");
        Key(104, "NumpadEnter", 22, (shift + bottom) / 2);

        Key(105, "ControlLeft", 0.625, bottom);
        Key(106, "MetaLeft", 1.875, bottom);
        Key(107, "AltLeft", 3.125, bottom);
        Key(110, "Space", 6.875, bottom);
        Key(115, "AltRight", 10.625, bottom);
        Key(116, "Fn", 11.875, bottom);
        Key(117, "Menu", 13.125, bottom);
        Key(118, "ControlRight", 14.375, bottom);
        Run(119, 15.75, bottom, "ArrowLeft", "ArrowDown", "ArrowRight");
        Key(122, "Numpad0", 19.5, bottom);
        Key(124, "NumpadDecimal", 21, bottom);

        lamps.Add(new Lamp(BadgeLed, "Badge", LampKind.Badge, 20.5, fn));   // logo above the number pad

        // Tested on the device: 9 LEDs per side, left 126..134 from top to bottom, right 136..144 from bottom to top.
        for (int n = 0; n < SideLedsPerSide; n++)
        {
            double y = fn + (bottom - fn) * (n + 0.5) / SideLedsPerSide;
            lamps.Add(new Lamp(126 + n, $"SideL{n + 1}", LampKind.Sidelight, -0.5, y));
            lamps.Add(new Lamp(144 - n, $"SideR{n + 1}", LampKind.Sidelight, 23, y));
        }

        double originX = lamps.Min(l => l.XMm), originY = lamps.Min(l => l.YMm);
        return lamps
            .Select(l => l with { XMm = Math.Round((l.XMm - originX) * KeyPitchMm, 1), YMm = Math.Round((l.YMm - originY) * KeyPitchMm, 1) })
            .OrderBy(l => l.LedIndex)
            .ToList();
    }

    public static Lamp? Find(string name) =>
        Lamps.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
}
