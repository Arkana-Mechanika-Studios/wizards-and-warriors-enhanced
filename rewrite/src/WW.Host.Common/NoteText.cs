using System.Text;

namespace WW.Host.Common;

/// <summary>
/// The text of a glitch mark's note: any text the player types (capitals, accents, other scripts, punctuation), kept whole, and shown wrapped inside a box of a
/// given width and scrolled to its end when it has more lines than the box has room for.
/// </summary>
// new: not in the original; the marker's note (rewrite/public/the project's design notes)
internal sealed class NoteText(int limit)
{
    private readonly StringBuilder _text = new();

    /// <summary>The note's text as typed.</summary>
    public string Text => _text.ToString();

    /// <summary>The note has no text yet.</summary>
    public bool Empty => _text.Length == 0;

    /// <summary>Adds typed text: control characters are left out (a note is one line of text), and what does not fit within the limit is dropped.</summary>
    public void Insert(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsControl(rune) || _text.Length + rune.Utf16SequenceLength > limit)
            {
                continue;
            }
            _text.Append(rune.ToString());
        }
    }

    /// <summary>Takes the last character back (a whole character: a surrogate pair goes together); false when there is none.</summary>
    public bool Backspace()
    {
        if (_text.Length == 0)
        {
            return false;
        }
        var drop = _text.Length >= 2 && char.IsLowSurrogate(_text[^1]) && char.IsHighSurrogate(_text[^2]) ? 2 : 1;
        _text.Length -= drop;
        return true;
    }

    /// <summary>
    /// A text broken into lines no wider than <paramref name="maxWidth"/> by <paramref name="width"/>: at the last space that fits, else inside a word too long
    /// for a line (one character is always taken, so a width below a glyph's still ends). An empty text is one empty line.
    /// </summary>
    public static IReadOnlyList<string> Wrap(string text, int maxWidth, Func<string, int> width)
    {
        var lines = new List<string>();
        var line = new StringBuilder();
        foreach (var c in text)
        {
            if (line.Length > 0 && width(line.ToString() + c) > maxWidth && !char.IsLowSurrogate(c))
            {
                var space = line.ToString().LastIndexOf(' ');
                if (c != ' ' && space > 0)
                {
                    lines.Add(line.ToString(0, space));
                    line.Remove(0, space + 1);
                }
                else
                {
                    lines.Add(line.ToString());
                    line.Clear();
                }
            }
            if (!(line.Length == 0 && c == ' ' && lines.Count > 0))
            {
                line.Append(c);
            }
        }
        lines.Add(line.ToString());
        return lines;
    }

    /// <summary>
    /// The note as the box shows it: the text and a cursor, wrapped to <paramref name="maxWidth"/>, the last <paramref name="rows"/> lines of it (the box scrolls
    /// with the cursor); <paramref name="above"/> is how many lines are scrolled out above. A character the box's font cannot draw shows as <c>?</c>.
    /// </summary>
    public IReadOnlyList<string> Shown(int maxWidth, int rows, Func<string, int> width, out int above)
    {
        var drawable = string.Concat(Text.Select(c => c < 256 ? c : '?')) + "_";
        var lines = Wrap(drawable, maxWidth, width);
        above = Math.Max(0, lines.Count - rows);
        return [.. lines.Skip(above)];
    }
}
