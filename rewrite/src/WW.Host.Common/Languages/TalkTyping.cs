using System.Text;
using WW.Localization;

namespace WW.Host.Common.Languages;

/// <summary>
/// A keyword typed in a language pack's words: while the talk's input is open the host takes the
/// system's text (any script, through the input method) into its own line, shown on the info bar in the game's place; Enter gives the game the keyword's
/// English (<see cref="TypedWords"/>: the pack's word, or a typed word it lists, Unicode-folded) and Enter, as if typed. So the game's matching, its
/// recordings and replays keep the English bytes; a word the pack does not know goes as typed (an English word still works), its letters beyond Latin-1
/// as '?', which no keyword holds, and the overlay keeps it as typed where the game says it back (<paramref name="typedWord"/>).
/// </summary>
// new: not in the original; Darklands Restoration's typed-word map, at this game's talk input (InputKeyStr_ reads the keys as before)
internal sealed class TalkTyping(TypedWords words, Action<string>? typedWord = null)
{
    private const char Enter = '\r', Backspace = '\b', Escape = '\u001b';
    private readonly StringBuilder _line = new();
    private string _pending = "";     // the English keys still to give (a frame takes at most TypedKeys.Most)

    /// <summary>The line typed so far while the talk's input is open, else null.</summary>
    public string? Line { get; private set; }

    /// <summary>
    /// The frame's keys for the game: <paramref name="typed"/> (the window's key codes) while the talk is closed; while it is open the window's text goes
    /// to <see cref="Line"/> and the keys given are Escape, Enter's English word and the selected keyword's Enter.
    /// </summary>
    public string Keys(IHostWindow window, string typed, bool open)
    {
        if (!open)
        {
            if (Line is not null)
            {
                window.TextInput(false);
                (Line, _pending) = (null, "");
                _line.Clear();
            }
            return typed;
        }
        if (Line is null)
        {
            window.TextInput(true);
            _ = window.TakeText();
        }
        _line.Append(string.Concat(window.TakeText().Where(c => !char.IsControl(c))));
        var keys = new StringBuilder(_pending);
        foreach (var key in typed)
        {
            switch (key)
            {
                case Backspace when _line.Length > 0:
                    _line.Length -= char.IsLowSurrogate(_line[^1]) && _line.Length > 1 ? 2 : 1;
                    break;
                case Enter when _line.Length > 0:
                    keys.Append(words.English(_line.ToString()) ?? Typed(_line.ToString())).Append(Enter);
                    _line.Clear();
                    break;
                case Enter or Escape or Backspace:
                    keys.Append(key);                 // the picked keyword said, the talk ended, the pick taken back
                    break;
            }
        }
        Line = _line.ToString();
        var all = keys.ToString();
        _pending = all.Length > WW.HostApi.TypedKeys.Most ? all[WW.HostApi.TypedKeys.Most..] : "";
        return all.Length > WW.HostApi.TypedKeys.Most ? all[..WW.HostApi.TypedKeys.Most] : all;
    }

    // a typed word no keyword holds: given as typed (letters past Latin-1 as '?'), and said back as typed (typedWord)
    private string Typed(string line)
    {
        var given = string.Concat(line.Select(c => c is > '\u001f' and <= '\u00ff' ? c : '?'));
        typedWord?.Invoke(given);
        return given;
    }

    /// <summary>The world's overlay with the typed line in the talk's input (the game holds no keys while it is typed); as it is while none is typed.</summary>
    public WW.Runner.Walk.WalkOverlay Over(WW.Runner.Walk.WalkOverlay overlay) =>
        Line is null || overlay.Values.Text(WW.Runner.Screens.WorldValues.TalkInput) is not { Length: > 0 } input ? overlay
        : overlay with
        {
            Values = overlay.Values with
            {
                Texts = new Dictionary<string, string>(overlay.Values.Texts) { [WW.Runner.Screens.WorldValues.TalkInput] = Shown(input) },
            },
        };

    /// <summary>The talk's input line ("NAME: said" and the cursor) with the typed line in place of the game's.</summary>
    public string Shown(string input) => input.IndexOf(": ", StringComparison.Ordinal) is var colon && (Line is null || colon < 0) ? input
        : input[..(colon + 2)] + Line + (input.EndsWith('\u007f') ? "\u007f" : "");
}
