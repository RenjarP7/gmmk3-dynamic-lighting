using System.Globalization;

namespace Gmmk3FirmwareBuilder;

/// <summary>English and German texts.</summary>
public static class Texts
{
    public static bool German { get; set; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de";
    public static string Pick(string english, string german) => German ? german : english;

    private static readonly Dictionary<string, (string En, string De)> Actions = new()
    {
        ["keyboard:LightOnOff"] = ("Light on / off", "Licht an / aus"),
        ["keyboard:BrightnessUp"] = ("Brighter", "Heller"),
        ["keyboard:BrightnessDown"] = ("Darker", "Dunkler"),
        ["keyboard:EffectNext"] = ("Next effect", "Nächster Effekt"),
        ["keyboard:EffectPrevious"] = ("Previous effect", "Voriger Effekt"),
        ["keyboard:EffectFaster"] = ("Effect faster", "Effekt schneller"),
        ["keyboard:EffectSlower"] = ("Effect slower", "Effekt langsamer"),
        ["keyboard:ColorNext"] = ("Next colour", "Nächste Farbe"),
        ["keyboard:ZonesNext"] = ("Lighting zones (keys, logo, sides)", "Lichtzonen (Tasten, Logo, Seiten)"),
        ["keyboard:ProfileNext"] = ("Next profile", "Nächstes Profil"),
        ["keyboard:ProfilePrevious"] = ("Previous profile", "Voriges Profil"),
        ["keyboard:LayerNext"] = ("Next layer", "Nächste Ebene"),
        ["keyboard:LayerPrevious"] = ("Previous layer", "Vorige Ebene"),
        ["keyboard:WinLock"] = ("Lock Windows key", "Windows-Taste sperren"),
        ["media:PlayPause"] = ("Play / pause", "Wiedergabe / Pause"),
        ["media:Stop"] = ("Stop", "Stopp"),
        ["media:PreviousTrack"] = ("Previous track", "Voriger Titel"),
        ["media:NextTrack"] = ("Next track", "Nächster Titel"),
        ["media:Mute"] = ("Mute", "Ton aus"),
        ["media:VolumeUp"] = ("Louder", "Lauter"),
        ["media:VolumeDown"] = ("Quieter", "Leiser"),
        ["media:MediaPlayer"] = ("Media player", "Medienplayer"),
        ["media:Calculator"] = ("Calculator", "Rechner"),
        ["media:Explorer"] = ("File Explorer", "Datei-Explorer"),
        ["media:Mail"] = ("E-mail", "E-Mail"),
        ["media:BrowserHome"] = ("Browser: home page", "Browser: Startseite"),
        ["media:BrowserSearch"] = ("Browser: search", "Browser: Suche"),
        ["media:BrowserBack"] = ("Browser: back", "Browser: Zurück"),
        ["media:BrowserForward"] = ("Browser: forward", "Browser: Vorwärts"),
        ["media:BrowserRefresh"] = ("Browser: reload", "Browser: Neu laden"),
        ["media:BrowserStop"] = ("Browser: stop", "Browser: Abbrechen"),
        ["media:BrowserFavorites"] = ("Browser: favourites", "Browser: Favoriten"),
        ["mouse:Left"] = ("Left button", "Linke Maustaste"),
        ["mouse:Right"] = ("Right button", "Rechte Maustaste"),
        ["mouse:Middle"] = ("Middle button", "Mittlere Maustaste"),
        ["mouse:Back"] = ("Back button", "Zurück-Taste der Maus"),
        ["mouse:Forward"] = ("Forward button", "Vorwärts-Taste der Maus"),
        ["mouse:WheelUp"] = ("Wheel up", "Mausrad hoch"),
        ["mouse:WheelDown"] = ("Wheel down", "Mausrad runter"),
    };

    private static readonly Dictionary<string, (string En, string De)> KeyNames = new()
    {
        ["Escape"] = ("Esc", "Esc"), ["Backspace"] = ("Backspace", "Rücktaste"), ["Enter"] = ("Enter", "Enter"), ["Space"] = ("Space", "Leertaste"),
        ["CapsLock"] = ("Caps", "Feststell"), ["ShiftLeft"] = ("Shift", "Umsch."), ["ShiftRight"] = ("Shift (right)", "Umsch. (rechts)"),
        ["ControlLeft"] = ("Ctrl", "Strg"), ["ControlRight"] = ("Ctrl (right)", "Strg (rechts)"), ["MetaLeft"] = ("Win", "Win"),
        ["MetaRight"] = ("Win (right)", "Win (rechts)"), ["AltLeft"] = ("Alt", "Alt"), ["AltRight"] = ("AltGr", "AltGr"), ["Menu"] = ("Menu", "Menü"),
        ["PrintScreen"] = ("Print", "Druck"), ["ScrollLock"] = ("Scroll", "Rollen"), ["Pause"] = ("Pause", "Pause"), ["Insert"] = ("Ins", "Einfg"),
        ["Home"] = ("Home", "Pos1"), ["PageUp"] = ("PgUp", "Bild↑"), ["Delete"] = ("Del", "Entf"), ["End"] = ("End", "Ende"), ["PageDown"] = ("PgDn", "Bild↓"),
        ["ArrowUp"] = ("↑", "↑"), ["ArrowDown"] = ("↓", "↓"), ["ArrowLeft"] = ("←", "←"), ["ArrowRight"] = ("→", "→"), ["NumLock"] = ("Num", "Num"),
        ["NumpadDivide"] = ("Num /", "Num /"), ["NumpadMultiply"] = ("Num *", "Num *"), ["NumpadSubtract"] = ("Num -", "Num -"), ["NumpadAdd"] = ("Num +", "Num +"),
        ["NumpadEnter"] = ("Num Enter", "Num Enter"), ["NumpadDecimal"] = ("Num .", "Num ,"), ["Knob"] = ("Knob", "Regler"),
    };

    public static string Action(string kind, string name) => Actions.TryGetValue($"{kind}:{name}", out var t) ? Pick(t.En, t.De) : name;
    public static string Key(string name) =>
        KeyNames.TryGetValue(name, out var t) ? Pick(t.En, t.De) : name.StartsWith("Numpad", StringComparison.Ordinal) ? "Num " + name[6..] : name;

    public static string Kind(string kind) => kind switch
    {
        "keyboard" => Pick("Function of the keyboard", "Funktion der Tastatur"),
        "media" => Pick("Media and programs", "Medien und Programme"),
        "key" => Pick("Key or shortcut", "Taste oder Tastenkombination"),
        "mouse" => Pick("Mouse", "Maus"),
        "macro" => Pick("Macro", "Makro"),
        _ => kind,
    };
}
