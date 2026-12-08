using WW.Recording.Marks;

namespace WW.Host.Common;

/// <summary>What a key typed in the marker did to the mark being made.</summary>
// new: not in the original; the marker's outcome of a key
internal enum MarkOutcome
{
    /// <summary>The marker goes on.</summary>
    Going,

    /// <summary>Enter: the mark is complete (it has a spot or a note) and is added.</summary>
    Added,

    /// <summary>Escape: the mark is dropped and the game goes on where it stopped.</summary>
    Dropped,
}

/// <summary>One point clicked in a mark being made.</summary>
// new: not in the original; a spot of a mark being made
internal readonly record struct DraftSpot(int WindowX, int WindowY, int ScreenX, int ScreenY, PointFacts Facts);

/// <summary>
/// A glitch mark being made (Ctrl-F11): where the game stood and the picture it showed, the spots clicked so far and the note typed. It takes the player's input
/// (keys, text, clicks) and says what the box over the picture shows; the host adds it to the pending marks or drops it.
/// </summary>
// new: not in the original; a glitch mark being made (Inspect 1; rewrite/public/the project's design notes)
internal sealed class MarkDraft((int Walk, long Frame, ulong Hash) at, (int Width, int Height, byte[] Rgba)? picture, string camera, string screen, string renderer,
    (int Width, int Height) window, IMarkSurface surface)
{
    /// <summary>The longest note, in characters.</summary>
    public const int NoteLimit = 600;

    /// <summary>The widest the box is, in the screen's pixels (the picture behind it stays in view); its text wraps at this width.</summary>
    public const int BoxWidth = 440;

    /// <summary>How many lines of the note the box shows; a longer note scrolls with its cursor.</summary>
    public const int NoteRows = 4;

    // a right click within this many pixels of the screen (the cross's arm is 6) removes a spot
    private const int CrossReach = 8;

    /// <summary>Where the game stood: the walk, the frame and the hash of its outputs.</summary>
    public (int Walk, long Frame, ulong Hash) At => at;

    /// <summary>The picture the game showed (RGBA), or null where there was none.</summary>
    public (int Width, int Height, byte[] Rgba)? Picture => picture;

    /// <summary>The camera's line.</summary>
    public string Camera => camera;

    /// <summary>The screen's name.</summary>
    public string Screen => screen;

    /// <summary>The renderer that drew the picture.</summary>
    public string Renderer => renderer;

    /// <summary>The window's size in pixels when the mark was begun.</summary>
    public (int Width, int Height) Window => window;

    /// <summary>The picture the marker works on.</summary>
    public IMarkSurface Surface => surface;

    /// <summary>The spots clicked, oldest first.</summary>
    public List<DraftSpot> Spots { get; } = [];

    /// <summary>The note.</summary>
    public NoteText Note { get; } = new(NoteLimit);

    /// <summary>
    /// A key of the game's code typed in the marker: Escape drops the mark, Enter adds it (with a spot or a note), Backspace takes the note's last character back
    /// and, in an empty note, the last spot. The note's own characters come through <see cref="Type"/>, not here.
    /// </summary>
    public MarkOutcome Key(char key)
    {
        switch (key)
        {
            case (char)27:
                return MarkOutcome.Dropped;
            case (char)13 when Spots.Count > 0 || !Note.Empty:
                return MarkOutcome.Added;
            case (char)8:
                BackSpace();
                break;
        }
        return MarkOutcome.Going;
    }

    // Backspace takes a character of the note back; with the note empty it takes the last spot back
    private void BackSpace()
    {
        if (Note.Backspace() || Spots.Count == 0)
        {
            return;
        }
        Spots.RemoveAt(Spots.Count - 1);
        Console.WriteLine($"mark: the last spot is removed ({Spots.Count} left)");
    }

    /// <summary>Text typed in the marker (what the keyboard and the input method made of the keys): any text joins the note.</summary>
    public void Type(string text) => Note.Insert(text);

    /// <summary>A left click: what is under the point (<paramref name="pick"/>, as the picture drawn for the cursor gave it) joins the spots.</summary>
    public void AddSpot((int X, int Y) cursor, int pick)
    {
        var point = surface.ScreenPoint(cursor);
        Spots.Add(new DraftSpot(cursor.X, cursor.Y, point.X, point.Y, surface.FactsAt(point, pick)));
        Console.WriteLine($"mark: spot {Spots.Count} at {point.X},{point.Y}: {string.Join(" | ", Spots[^1].Facts.Lines().Take(3))}");
    }

    /// <summary>A right click: the spot whose cross is under the point (the newest of two) is removed; false when none is.</summary>
    public bool RemoveSpotAt((int X, int Y) cursor)
    {
        var point = surface.ScreenPoint(cursor);
        var near = Spots.Select((s, i) => (Index: i, Distance: Math.Max(Math.Abs(s.ScreenX - point.X), Math.Abs(s.ScreenY - point.Y)))).Where(s => s.Distance <= CrossReach)
            .OrderBy(s => s.Distance).ThenByDescending(s => s.Index).Select(s => (int?)s.Index).FirstOrDefault();
        if (near is not { } found)
        {
            return false;
        }
        Spots.RemoveAt(found);
        Console.WriteLine($"mark: spot {found + 1} is removed ({Spots.Count} left)");
        return true;
    }

    /// <summary>
    /// The lines of the box over the picture: what the marker does, the keys, and the note with its cursor. Every line is broken to <see cref="BoxWidth"/> by
    /// <paramref name="width"/> (the font's own measure), so that no text leaves the box; a note of more than <see cref="NoteRows"/> lines shows its last ones.
    /// </summary>
    public IReadOnlyList<string> BoxLines(Func<string, int> width)
    {
        var lines = new List<string>();
        foreach (var hint in new[]
        {
            "Marking a glitch (the game waits)", "Click the spot; click again to add spots", "Right click a cross removes that spot; Backspace in an empty note removes the last spot",
            $"Enter adds the mark ({Spots.Count} spot(s)), Escape drops it",
        })
        {
            lines.AddRange(NoteText.Wrap(hint, BoxWidth, width));
        }
        var shown = Note.Shown(BoxWidth, NoteRows, width, out var above);
        lines.Add(above > 0 ? $"Type what is wrong ({above} line(s) above):" : "Type what is wrong:");
        lines.AddRange(shown);
        lines.AddRange(Enumerable.Repeat("", Math.Max(0, NoteRows - shown.Count)));     // the box as tall from the first letter to the last: it does not grow as one types
        return lines;
    }
}
