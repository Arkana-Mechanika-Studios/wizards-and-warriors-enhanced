using System.Globalization;

namespace WW.Runner.Menus;

/// <summary>
/// Every key's name as the Keys page shows it, translatable: the names SDL gives the keys of a
/// keyboard (letters, digits, the F-keys, punctuation, the keypad, the named keys) each under a key of <see cref="MenuTexts"/> (<c>keys.key.SDLNAME</c>, as
/// a <c>translation.json</c> gives them; in a language pack <c>ww:keys.key.ID</c>, <see cref="Id"/>), and the modifiers of a chord (<c>Ctrl+</c>,
/// <c>Alt+</c>). A key SDL names otherwise is shown by its own name. The settings file keeps SDL's names whatever the language.
/// </summary>
// new: not in the original (its options book names keys in capitals, OptionsScreen.OriginalKeyName); SDL3's key names (SDL_GetKeyName)
public static class KeyNames
{
    // the punctuation keys' names in a key's id (a pack's Fluent id holds letters, digits and hyphens only)
    private static readonly IReadOnlyDictionary<char, string> Signs = new Dictionary<char, string>
    {
        ['`'] = "grave", ['-'] = "minus", ['='] = "equals", ['['] = "left-bracket", [']'] = "right-bracket", ['\\'] = "backslash", [';'] = "semicolon",
        ['\''] = "apostrophe", [','] = "comma", ['.'] = "period", ['/'] = "slash", ['*'] = "star", ['+'] = "plus", ['<'] = "less", ['>'] = "greater",
        ['#'] = "hash", ['&'] = "ampersand", ['('] = "left-parenthesis", [')'] = "right-parenthesis", ['%'] = "percent", ['$'] = "dollar", ['!'] = "exclamation",
        ['"'] = "quote", [':'] = "colon", ['?'] = "question", ['@'] = "at", ['^'] = "caret", ['_'] = "underscore", ['{'] = "left-brace", ['|'] = "bar",
        ['}'] = "right-brace", ['~'] = "tilde",
    };

    /// <summary>
    /// The names of the keys a keyboard has, as SDL names them: the letters, the digits, the F-keys, the punctuation, the named keys, the keypad's and the
    /// modifiers.
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
    [
        .. Enumerable.Range('A', 26).Select(c => ((char)c).ToString()),
        .. Enumerable.Range(0, 10).Select(d => d.ToString(CultureInfo.InvariantCulture)),
        .. Enumerable.Range(1, 24).Select(f => "F" + f.ToString(CultureInfo.InvariantCulture)),
        "`", "-", "=", "[", "]", "\\", ";", "'", ",", ".", "/", "<", "#",
        "Up", "Down", "Left", "Right", "PageUp", "PageDown", "Home", "End", "Insert", "Delete", "Backspace", "Tab", "Return", "Escape", "Space",
        "CapsLock", "PrintScreen", "ScrollLock", "Pause", "Numlock", "Menu", "Application", "Help", "Select", "Stop", "Again", "Undo", "Cut", "Copy",
        "Paste", "Find", "Mute", "VolumeUp", "VolumeDown",
        "Left Shift", "Right Shift", "Left Ctrl", "Right Ctrl", "Left Alt", "Right Alt", "Left GUI", "Right GUI", "AltGr",
        .. Enumerable.Range(0, 10).Select(d => "Keypad " + d.ToString(CultureInfo.InvariantCulture)),
        "Keypad -", "Keypad +", "Keypad *", "Keypad /", "Keypad .", "Keypad ,", "Keypad =", "Keypad Enter",
    ];

    /// <summary>The modifiers of a chord (<see cref="KeySettings.Chord"/>), by their keys' ends (<c>keys.modifier.ctrl</c>), with their English.</summary>
    public static IReadOnlyList<(string Id, string English)> Modifiers { get; } = [("ctrl", "Ctrl"), ("alt", "Alt")];

    /// <summary>
    /// A key name's id in a language pack's key (<c>ww:keys.key.ID</c>): lower case, a space a hyphen, a sign its word ("Left Shift" left-shift, "Keypad +"
    /// keypad-plus, ";" semicolon, "F1" f1).
    /// </summary>
    public static string Id(string name) => string.Join('-', name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Part));

    // one word of a name: its letters and digits in lower case; a sign alone its word
    private static string Part(string word) =>
        word.Length == 1 && Signs.TryGetValue(word[0], out var sign) ? sign : word.ToLowerInvariant();

    /// <summary>The texts of <see cref="MenuTexts"/> the key names give: each name's and each modifier's key, with its English.</summary>
    internal static IEnumerable<(string Key, string English)> Texts() =>
        All.Select(n => ($"keys.key.{n}", n)).Concat(Modifiers.Select(m => ($"keys.modifier.{m.Id}", m.English)));

    /// <summary>A key name (a chord's too: <c>Alt+T</c>) in a translation's words: each modifier's word and the key's (SDL's own name where none is given).</summary>
    public static string Shown(string name, MenuTexts texts)
    {
        var (ctrl, alt, key) = KeySettings.Split(name);
        var shown = texts.Has("keys.key." + key) ? texts["keys.key." + key] : key;
        return (ctrl ? texts["keys.modifier.ctrl"] + "+" : "") + (alt ? texts["keys.modifier.alt"] + "+" : "") + shown;
    }
}
