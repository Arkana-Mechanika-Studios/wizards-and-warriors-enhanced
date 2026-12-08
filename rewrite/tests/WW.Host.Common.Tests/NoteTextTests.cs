using WW.HostApi;
using WW.Recording.Marks;

namespace WW.Host.Common.Tests;

/// <summary>The glitch marker's note (rewrite/public/the project's design notes): any text, wrapped inside the box and scrolled with its cursor.</summary>
// new: tests of the marker's note, its box, its spots and the marks kept on disk
public sealed class NoteTextTests
{
    // a font of 7 pixels a character, as the box measures with the stand-in font plus a little
    private static int Width(string text) => text.Length * 7;

    /// <summary>The note takes capitals, accents, other scripts, emoji and punctuation as typed, leaves out control characters and stops at its limit.</summary>
    [Fact]
    public void TheNoteTakesAnyText()
    {
        var note = new NoteText(200);
        note.Insert("The Door's \"left\" panel: Ünïcode ß é, 日本語 😀!\u0001\t\r");
        Assert.Equal("The Door's \"left\" panel: Ünïcode ß é, 日本語 😀!", note.Text.Replace("\u0009", ""));
        var limited = new NoteText(5);
        limited.Insert("abcdefgh");
        Assert.Equal("abcde", limited.Text);
        limited.Insert("z");
        Assert.Equal("abcde", limited.Text);
    }

    /// <summary>A character goes back whole: a pair of surrogates (an emoji) together; an empty note has nothing to take back.</summary>
    [Fact]
    public void BackspaceTakesAWholeCharacterBack()
    {
        var note = new NoteText(20);
        note.Insert("a😀");
        Assert.True(note.Backspace());
        Assert.Equal("a", note.Text);
        Assert.True(note.Backspace());
        Assert.False(note.Backspace());
        Assert.True(note.Empty);
    }

    /// <summary>A long note wraps at spaces inside the width, a word longer than a line is broken, and no line is wider than the box.</summary>
    [Fact]
    public void ALongNoteWrapsInsideTheBox()
    {
        var text = "the door has no texture and the wall beside it flickers when I walk past AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA end";
        var lines = NoteText.Wrap(text, 200, Width);
        Assert.All(lines, line => Assert.True(Width(line) <= 200, line));
        Assert.Equal(text.Replace(" ", ""), string.Concat(lines).Replace(" ", ""));
        Assert.Equal("the door has no", lines[0][..15]);
        Assert.Single(NoteText.Wrap("", 200, Width));
    }

    /// <summary>A note of more lines than the box has rows shows its last rows with the cursor and says how many are above; a short note shows whole.</summary>
    [Fact]
    public void ANoteLongerThanTheBoxScrollsWithItsCursor()
    {
        var note = new NoteText(600);
        note.Insert("one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen");
        var shown = note.Shown(150, 3, Width, out var above);
        Assert.Equal(3, shown.Count);
        Assert.True(above > 0);
        Assert.EndsWith("eighteen_", shown[^1]);
        Assert.All(shown, line => Assert.True(Width(line) <= 150));
        var short_ = new NoteText(600);
        short_.Insert("short");
        Assert.Equal(["short_"], short_.Shown(150, 3, Width, out above));
        Assert.Equal(0, above);
    }

    /// <summary>A character the font cannot draw (past Latin-1) shows as a question mark, so that what is measured is what is drawn.</summary>
    [Fact]
    public void ACharacterTheFontCannotDrawShowsAsAQuestionMark()
    {
        var note = new NoteText(20);
        note.Insert("é日");
        Assert.Equal(["é?_"], note.Shown(150, 3, Width, out _));
    }

    private sealed class FlatSurface : IMarkSurface
    {
        public IWalkDrawing Drawing => throw new NotSupportedException();
        public bool Inspecting { get; set; }
        public string ScreenName => "flat";
        public string RendererName => "none";
        public int LastPick => 0;
        public string CameraLine() => "";
        public (int Width, int Height, byte[] Rgba)? Screenshot() => null;
        public (int X, int Y) ScreenPoint((int X, int Y) windowPixel) => (windowPixel.X / 2, windowPixel.Y / 2);
        public PointFacts FactsAt((int X, int Y) screenPoint, int pick) => PointFacts.Nothing;
        public int DrawAgain((int X, int Y) cursor, Action<ICanvas>? over) => 0;
        public Action<ICanvas>? InspectOver((int X, int Y) windowPixel) => null;
    }

    private static MarkDraft Draft() => new((1, 10, 0), null, "", "flat", "none", (1280, 960), new FlatSurface());

    /// <summary>Escape drops the mark, whatever it holds; Enter adds it only when it has a spot or a note.</summary>
    [Fact]
    public void EscapeDropsTheMarkAndEnterAddsOnlyAMarkWithContent()
    {
        var draft = Draft();
        Assert.Equal(MarkOutcome.Going, draft.Key((char)13));
        draft.Type("Wall");
        Assert.Equal(MarkOutcome.Added, draft.Key((char)13));
        draft.AddSpot((100, 100), 0);
        Assert.Equal(MarkOutcome.Dropped, draft.Key((char)27));
    }

    /// <summary>A right click on a cross removes that spot (the newest of two on one place); a right click away from the crosses removes none.</summary>
    [Fact]
    public void ARightClickRemovesTheSpotItIsOn()
    {
        var draft = Draft();
        draft.AddSpot((100, 100), 0);
        draft.AddSpot((300, 300), 0);
        draft.AddSpot((100, 100), 0);
        Assert.False(draft.RemoveSpotAt((600, 600)));
        Assert.True(draft.RemoveSpotAt((104, 102)));
        Assert.Equal([(100, 100), (300, 300)], draft.Spots.Select(s => (s.WindowX, s.WindowY)));
        Assert.True(draft.RemoveSpotAt((300, 300)));
        Assert.Single(draft.Spots);
    }

    /// <summary>Backspace takes the note's characters back first; in an empty note it removes the last spot.</summary>
    [Fact]
    public void BackspaceInAnEmptyNoteRemovesTheLastSpot()
    {
        var draft = Draft();
        draft.AddSpot((10, 10), 0);
        draft.AddSpot((50, 50), 0);
        draft.Type("ab");
        draft.Key((char)8);
        draft.Key((char)8);
        Assert.Equal(2, draft.Spots.Count);
        Assert.True(draft.Note.Empty);
        draft.Key((char)8);
        Assert.Equal([(10, 10)], draft.Spots.Select(s => (s.WindowX, s.WindowY)));
        draft.Key((char)8);
        draft.Key((char)8);
        Assert.Empty(draft.Spots);
    }

    /// <summary>The box's lines are all within the box's width, however long the note is, and its hints say how to remove a spot.</summary>
    [Fact]
    public void TheBoxKeepsItsTextInsideItsWidthAndSaysHowToRemoveASpot()
    {
        var draft = Draft();
        draft.Type(string.Join(' ', Enumerable.Repeat("a very long note about the wall and its light", 12)) + new string('W', 80));
        var lines = draft.BoxLines(Width);
        Assert.All(lines, line => Assert.True(Width(line) <= MarkDraft.BoxWidth, line));
        Assert.Contains(lines, l => l.Contains("Right click a cross removes that spot", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("Backspace in an empty note removes the last spot", StringComparison.Ordinal) || l.Contains("Backspace in an empty", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("Type what is wrong (", StringComparison.Ordinal));
        Assert.True(lines.Count <= 4 + 3 + 1 + MarkDraft.NoteRows);
    }
}
