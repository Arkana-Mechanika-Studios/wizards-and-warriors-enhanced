using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using WW.Workshop.Text;

namespace WW.Workshop.Tests;

/// <summary>
/// The editor's left column: each section's heading folds and unfolds it with its done/total count; on open only the current text's section is
/// unfolded, so every heading shows; a search counts what it finds in each section; Ctrl+Up/Down go on across groups, into a folded section too.
/// </summary>
// new: tests of the Workshop's foldable sections
public sealed class SidebarFoldTests : IDisposable
{
    private readonly Packs _packs = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void OnOpenOnlyTheCurrentSectionIsUnfoldedAndEveryHeadingShows() => WorkshopWindowTests.Run(() =>
    {
        var editor = new TextEditorView(Packs.Open(_packs.Make("de")), _ => { });
        var lines = editor.SidebarLines;

        var headings = lines.Where(IsHeading).ToList();
        Assert.Equal(["GAME TEXTS", "NPCS", "GUILDMASTERS", "NAMES", "OUR WORDS", "SCREENS"], headings.Select(Name));
        Assert.Equal(["▾ GAME TEXTS"], headings.Where(h => h.StartsWith('▾')).Select(h => h[..(2 + Name(h).Length)]));
        Assert.Matches(@"^▾ GAME TEXTS \d+/\d+$", headings[0]);
        Assert.Equal("▸ NPCS 0/3", headings[1]);
        Assert.Equal(["The string table", "The narration", "Members' lines 2", "The lexicon"], lines.Where(l => !IsHeading(l)));
    });

    [Fact]
    public void AHeadingFoldsAndUnfoldsItsSection() => WorkshopWindowTests.Run(() =>
    {
        var editor = new TextEditorView(Packs.Open(_packs.Make("de")), _ => { });

        editor.Toggle(TextGroups.Npcs);
        Assert.Contains("▾ NPCS 0/3", editor.SidebarLines);
        Assert.Contains(editor.SidebarLines, l => l.StartsWith("NPC 5 · ", StringComparison.Ordinal));

        editor.Toggle(TextGroups.GameTexts);
        Assert.DoesNotContain("The string table", editor.SidebarLines);
        Assert.Equal("str:10", editor.Current?.Key);

        editor.Toggle(TextGroups.Npcs);
        Assert.DoesNotContain(editor.SidebarLines, l => l.StartsWith("NPC 5 · ", StringComparison.Ordinal));
        Assert.Equal(6, editor.SidebarLines.Count);
    });

    [Fact]
    public void ASearchCountsWhatItFindsInAFoldedSection() => WorkshopWindowTests.Run(() =>
    {
        var editor = new TextEditorView(Packs.Open(_packs.Make("de")), _ => { });
        var search = editor.View.GetLogicalDescendants().OfType<TextBox>().First(t => (t.Watermark as string ?? "").StartsWith("Search", StringComparison.Ordinal));

        search.Text = "tower";

        Assert.Contains("▸ NPCS 3 found · 0/3", editor.SidebarLines);
        Assert.Contains(editor.SidebarLines, l => l.StartsWith("▾ GAME TEXTS 0 found · ", StringComparison.Ordinal));
    });

    [Fact]
    public void CtrlUpAndDownGoOnAcrossGroupsIntoAFoldedSection() => WorkshopWindowTests.Run(() =>
    {
        var editor = new TextEditorView(Packs.Open(_packs.Make("de")), _ => { });
        Assert.Equal("str:10", editor.Current?.Key);

        Press(editor, Key.Down);
        Assert.Equal("str:11", editor.Current?.Key);
        Press(editor, Key.Down);
        Assert.Equal("msg:3", editor.Current?.Key);
        Assert.Equal("The narration", editor.Group?.Title);
        Press(editor, Key.Up);
        Assert.Equal("str:11", editor.Current?.Key);

        // from the last game text into the NPCs, folded until then
        editor.Select(editor.Project.FindKey("lex:4")!);
        Press(editor, Key.Down);
        Assert.Equal("npc:5/0", editor.Current?.Key);
        Assert.Contains("▾ NPCS 0/3", editor.SidebarLines);
        Assert.Contains("▾ GAME TEXTS", editor.SidebarLines.First(IsHeading), StringComparison.Ordinal);
    });

    // Ctrl and a key on the editor
    private static void Press(TextEditorView editor, Key key) =>
        editor.View.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = KeyModifiers.Control, Source = editor.View });

    private static bool IsHeading(string line) => line.StartsWith('▾') || line.StartsWith('▸');

    // a heading's section name (its words before the count)
    private static string Name(string heading) => string.Concat(heading[2..].TakeWhile(c => !char.IsDigit(c))).Trim();
}
