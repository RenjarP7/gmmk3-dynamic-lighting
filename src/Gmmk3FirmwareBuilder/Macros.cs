namespace Gmmk3FirmwareBuilder;

/// <summary>Steps of a macro: "key:Ctrl+KeyC", "down:KeyA", "up:KeyA", "wait:100", "media:Mute", "mouse:Left". Same rules as macro_steps in build_firmware.py.</summary>
public static class Macros
{
    public const int MaxWaitMs = 60000, TapMs = 20, MaxNameLength = 40, MaxCount = 64;

    public static (string Kind, string Value) Split(string step)
    {
        string[] parts = step.Split(':', 2);
        return (parts[0], parts.Length == 2 ? parts[1] : "");
    }

    /// <summary>Error text, or null if the macro can be built.</summary>
    public static string? Check(IReadOnlyList<string> steps)
    {
        if (steps.Count == 0) return Texts.Pick("The macro has no steps.", "Das Makro hat keine Schritte.");
        var held = new HashSet<string>();
        for (int i = 0; i < steps.Count; i++)
        {
            var (kind, value) = Split(steps[i]);
            string? error = kind switch
            {
                "wait" => int.TryParse(value, out int ms) && ms is >= 1 and <= MaxWaitMs ? null : Texts.Pick("invalid pause", "ungültige Pause"),
                "down" => !FnActions.Names("key").Contains(value) ? "?" : held.Add(value) ? null : Texts.Pick("the key is already held", "die Taste ist schon gedrückt"),
                "up" => held.Remove(value) ? null : Texts.Pick("the key is not held", "die Taste ist nicht gedrückt"),
                "key" => CheckTap(steps[i], held),
                "media" or "mouse" => FnActions.Names(kind).Contains(value) ? null : "?",
                _ => "?",
            };
            if (error != null) return Texts.Pick($"Step {i + 1}: ", $"Schritt {i + 1}: ") + error;
        }
        return null;
    }

    private static string? CheckTap(string step, HashSet<string> held)
    {
        if (!FnActions.TryParse(step, out _, out var modifiers, out string name) || !FnActions.Names("key").Contains(name) || modifiers.Any(m => !FnActions.Modifiers.Contains(m))) return "?";
        var keys = modifiers.Select(m => m switch { "Ctrl" => "ControlLeft", "Shift" => "ShiftLeft", "Alt" => "AltLeft", _ => "MetaLeft" }).Append(name).ToList();
        return keys.Distinct().Count() < keys.Count || keys.Any(held.Contains) ? Texts.Pick("a key is already held", "eine Taste ist schon gedrückt") : null;
    }

    public static string Describe(string step)
    {
        var (kind, value) = Split(step);
        return kind switch
        {
            "wait" => Texts.Pick($"Pause {value} ms", $"Pause {value} ms"),
            "down" => Texts.Pick("Press ", "Drücken: ") + KeyboardLayout.Label(value),
            "up" => Texts.Pick("Release ", "Loslassen: ") + KeyboardLayout.Label(value),
            "key" => Texts.Pick("Tap ", "Tippen: ") + FnActions.Describe(step),
            _ => FnActions.Describe(step),
        };
    }

    public static int DurationMs(IEnumerable<string> steps) => steps.Sum(s => Split(s) switch
    {
        ("wait", var v) => int.TryParse(v, out int ms) ? ms : 0,
        ("down" or "up", _) => 0,
        _ => TapMs,
    });
}

/// <summary>Turns recorded key events into macro steps.</summary>
public sealed class Recording
{
    private readonly List<(string Key, bool Down, long Ms)> _events = new();
    private readonly List<string> _held = new();

    public int Count => _events.Count;
    public bool IsHeld(string key) => _held.Contains(key);

    /// <summary>False if the event does not belong to the recording: key repeat, or a key that was already held before.</summary>
    public bool Add(string key, bool down, long ms)
    {
        if (down == _held.Contains(key)) return false;
        if (down) _held.Add(key); else _held.Remove(key);
        _events.Add((key, down, ms));
        return true;
    }

    /// <param name="fixedPause">null = the real pauses, otherwise this many ms before every key except the first</param>
    public List<string> Finish(int? fixedPause)
    {
        long last = _events.Count > 0 ? _events[^1].Ms : 0;
        foreach (string key in _held.AsEnumerable().Reverse().ToList()) Add(key, false, last);
        var steps = new List<string>();
        for (int i = 0; i < _events.Count; i++)
        {
            var (key, down, ms) = _events[i];
            long pause = i == 0 ? 0 : fixedPause == null ? ms - _events[i - 1].Ms : down ? fixedPause.Value : 0;
            if (pause > 0) steps.Add($"wait:{Math.Min(pause, Macros.MaxWaitMs)}");
            if (!down && steps.Count > 0 && steps[^1] == "down:" + key) steps[^1] = "key:" + key;
            else steps.Add((down ? "down:" : "up:") + key);
        }
        return steps;
    }
}
