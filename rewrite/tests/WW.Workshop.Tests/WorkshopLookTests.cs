using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using AvaloniaEdit.Document;
using WW.Workshop.Text;

namespace WW.Workshop.Tests;

/// <summary>
/// The Workshop's look: the translation box's chips (the pack's text kept exactly; a chip one piece the cursor and typing never
/// break), the import summary (its counts, Use and Undo), and the start page's packs table (progress "N of M", the filter, Enter opens the last pack) with
/// the window's keys.
/// </summary>
// new: tests of the Workshop's translation box, import summary and start page, after Darklands Restoration's TranslationBox and StartPage tests
public sealed class WorkshopLookTests : IDisposable
{
    private const string Chips = "Hallo { $arg0 },<br>du hast {\"{\"}{ $arg1 }{\"}\"} Münzen.<page>";

    private readonly Packs _packs = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void TheTranslationBoxHoldsThePacksTextExactly() => WorkshopWindowTests.Run(() =>
    {
        var box = new TranslationBox();
        string[] texts = [Chips, "{ $n ->\n    [one] eine Münze\n   *[other] { $n } Münzen\n}", "", "Zeile 1\nZeile 2 { -hero }<br>", "{ $arg0 }"];
        foreach (var text in texts)
        {
            box.Text = text;
            Assert.Equal(text, box.Text);
        }
        var shown = new Window { Content = box };
        shown.Show();
        box.Text = Chips;
        Assert.Equal(Chips, box.Text);
        shown.Close();
    });

    [Fact]
    public void EveryCodeOfOneLineIsAChipButAChoiceKeepsItsWords()
    {
        Assert.Equal(["{ $arg0 }", "<br>", "{\"{\"}", "{ $arg1 }", "{\"}\"}", "<page>"], TranslationBox.ChipsOf(Chips).Select(c => c.Token.Text));
        Assert.All(TranslationBox.ChipsOf(Chips), c => Assert.Equal(c.Token.Text, Chips.Substring(c.Start, c.Length)));

        // a choice is coloured, not one piece (its forms are the translator's words); an argument on its own line inside it is a chip
        var choice = "{ $n ->\n    [one] eine Münze\n   *[other] { $n } Münzen\n}";
        Assert.Empty(TranslationBox.ChipsOf(choice));
        Assert.Equal(["{ $n }"], TranslationBox.ChipsOf("   *[other] { $n } Münzen").Select(c => c.Token.Text));

        Assert.Equal("$arg0", TranslationBox.LabelOf(new TextToken(TokenKind.Placeable, "{ $arg0 }")));
        Assert.Equal("-hero", TranslationBox.LabelOf(new TextToken(TokenKind.Placeable, "{ -hero }")));
        Assert.Equal("<br>", TranslationBox.LabelOf(new TextToken(TokenKind.Tag, "<br>")));
        Assert.Equal(WorkshopTheme.ChipName, TranslationBox.ColourOf(new TextToken(TokenKind.Placeable, "{ $arg0 }")));
        Assert.Equal(WorkshopTheme.ChipOption, TranslationBox.ColourOf(new TextToken(TokenKind.Placeable, "{ -hero }")));
        Assert.Equal(WorkshopTheme.ChipLiteral, TranslationBox.ColourOf(new TextToken(TokenKind.Placeable, "{\"{\"}")));
        Assert.Equal(WorkshopTheme.ChipBreak, TranslationBox.ColourOf(new TextToken(TokenKind.Tag, "<br>")));
    }

    [Fact]
    public void AChipIsNeverBrokenByTheCursorTypingOrADeletion() => WorkshopWindowTests.Run(() =>
    {
        var box = new TranslationBox { Text = "A { $arg0 } b" };

        // the cursor put inside the chip goes to its nearer edge
        box.CaretIndex = 4;
        Assert.Equal(2, box.CaretIndex);
        box.CaretIndex = 9;
        Assert.Equal(11, box.CaretIndex);

        // nothing is typed inside it; a deletion that cuts it leaves it whole, one that holds it takes it all
        Assert.False(box.Guard.CanInsert(5));
        Assert.True(box.Guard.CanInsert(2));
        Assert.True(box.Guard.CanInsert(11));
        Assert.Equal([(1, 2)], Deletable(box, 1, 5));
        Assert.Equal([(11, 12)], Deletable(box, 6, 12));
        Assert.Equal([(1, 12)], Deletable(box, 1, 12));
        Assert.Empty(Deletable(box, 3, 8));

        // a chip inserted at the cursor, the cursor after it
        box.Text = "Hallo  !";
        box.CaretIndex = 6;
        box.Insert("{ $arg0 }");
        Assert.Equal("Hallo { $arg0 } !", box.Text);
        Assert.Equal(15, box.CaretIndex);
    });

    [Fact]
    public void TheImportSummaryCountsWhatWasSetKeptAndRefusedAndUseAndUndoAct() => WorkshopWindowTests.Run(() =>
    {
        var project = Packs.Open(_packs.Make("fr", ("strings.ftl", "str-11 = Guilde des guerriers\n")));
        var marks = ReviewMarks.Load(project.Folder);
        var result = TextImport.Apply(project, marks,
        [
            new ImportedText("str:10", "Bonjour"),                                          // its arguments left out
            new ImportedText("msg:3", "La porte s'ouvre.<br>Un vent froid souffle.<page>"),
            new ImportedText("str:11", "Guilde des combattants"),                          // reviewed: kept
            new ImportedText("no:such.key", "x"),                                          // refused
        ]);
        var opened = new List<string>();
        var window = new ImportSummaryWindow(project, marks, result, "fr-texts.json", e => opened.Add(e.Key));
        window.Show();

        Assert.Equal(["✓ 2 set", "✕ 1 with codes to fix", "↷ 1 kept (reviewed)", "– 1 refused"], window.Counts);
        Assert.Contains(window.Lines, l => l.Contains("✕ · str:10 · Left out: { $arg0 } { $arg1 }", StringComparison.Ordinal));
        Assert.Contains(window.Lines, l => l.Contains("no:such.key", StringComparison.Ordinal));

        Click(window, "Open");
        Assert.Equal(["str:10"], opened);
        Click(window, "Use");
        Assert.Equal("Guilde des combattants", project.FindKey("str:11")!.Translation);
        Assert.Equal(["✓ 3 set", "✕ 1 with codes to fix", "↷ 0 kept (reviewed)", "– 1 refused"], window.Counts);

        Click(window, "Undo import");
        Assert.Null(project.FindKey("str:10")!.Translation);
        Assert.Equal("Guilde des guerriers", project.FindKey("str:11")!.Translation);
        Assert.False(marks.Has("msg:3"));
    });

    [Fact]
    public void TheStartPageListsThePacksWithTheirProgressAndEnterOpensTheLastOne() => WorkshopWindowTests.Run(() =>
    {
        var (places, settings) = _packs.Workshop();
        File.WriteAllText(places.GameProgram, "");
        var pack = _packs.Make("fr", ("ww.ftl", "ww-menus-main-quit = Quitter\n"));
        settings.Opened(Path.GetFullPath(pack));
        var window = new WorkshopWindow(places, settings, []);
        window.Show();

        var total = TextProject.TextCount(new Packs.NoGame());
        Assert.Equal([Path.GetFullPath(pack)], window.Start!.Packs.Select(p => Path.GetFullPath(p.Folder)));
        var words = Words(window.Page!);
        Assert.Contains($"1 of {total.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)}", words);
        Assert.Contains("last opened", words);
        Assert.Contains("Wizards & Warriors", words);
        Assert.Contains("Deep7 Workshop", window.Title, StringComparison.Ordinal);
        Assert.Contains(StartPage.Versions(), words);
        Assert.StartsWith("1 pack · looking in", window.Start.Searched, StringComparison.Ordinal);

        // the filter: no pack matches, then all again
        var filter = window.Page!.GetLogicalDescendants().OfType<TextBox>().Single(t => t.Watermark as string == "Filter packs");
        filter.Text = "zz";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Contains("No pack matches the filter", Words(window.Page!));
        filter.Text = "";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        // Enter: the last pack in the editor; Ctrl+S saves it
        Press(window, Key.Enter, KeyModifiers.None);
        var editor = Assert.IsType<TextEditorView>(window.Editor);
        editor.Select(editor.Project.FindKey("ww:menus.main.quit")!);
        editor.View.GetLogicalDescendants().OfType<TranslationBox>().Single(b => !b.ReadOnly).Text = "Sortir";
        Assert.True(editor.Project.Dirty);
        Assert.EndsWith("(not saved)", window.Title, StringComparison.Ordinal);
        Press(window, Key.S, KeyModifiers.Control);
        Assert.False(editor.Project.Dirty);
        Assert.Contains("ww-menus-main-quit = Sortir", File.ReadAllText(Path.Combine(pack, "text", "fr", "ww.ftl")), StringComparison.Ordinal);
        window.Close();
    });

    // the segments a deletion from start to end may take
    private static List<(int, int)> Deletable(TranslationBox box, int start, int end) =>
        [.. box.Guard.GetDeletableSegments(new TextSegment { StartOffset = start, EndOffset = end }).Select(s => (s.Offset, s.EndOffset))];

    // a key pressed on the window
    private static void Press(Window window, Key key, KeyModifiers modifiers) =>
        window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers, Source = window });

    // the first button with these words clicked
    private static void Click(Control root, string words) =>
        root.GetLogicalDescendants().OfType<Button>().First(b => b.Content as string == words).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    // the words of a page's text blocks
    private static List<string> Words(Control page) => [.. page.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text ?? "")];
}
