using System.Text;
using WW.Core.Screens;
using WW.Core.Text;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// The options book's page of ours laid out for the shown words (<see cref="OurPageLayout"/>): the original-style places for the English, the value boxes
/// as wide as their widest choice and the labels given their room for a pack's longer words, narrowed only past the page's end. Made-up words and widths.
/// </summary>
public sealed class OurPageLayoutTests
{
    // made-up rows: seven a column, short words
    private static List<OptionsRow> Rows(string label = "Label", string choice = "On") =>
        [.. Enumerable.Range(0, 14).Select(r => new OptionsRow($"{label}{r}", [choice, "Off"], 0, 0))];

    // a made-up measure: 5 pixels a letter
    private static int Five(string text) => 5 * text.Length;

    private static ScreenElement[] Of(OptionsBook book, OptionsText kind) =>
        [.. book.Layout.Elements.Where(e => e.Kind == ScreenElementKind.Text && e.Argument == (int)kind)];

    // configstr 0 to 47, keyfigstr 0 to 36 and the info line, each "s<id>"
    private static StringTable Strings()
    {
        var file = new List<byte>();
        var entries = new List<StringEntry>();
        foreach (var id in Enumerable.Range(4000, 48).Concat(Enumerable.Range(4300, 37)).Append(8518))
        {
            entries.Add(new StringEntry(id, file.Count));
            file.AddRange(Encoding.Latin1.GetBytes($"s{id}"));
            file.Add(0);
        }
        return new StringTable(entries, [.. file]);
    }

    private static OptionsBook Book(List<OptionsRow> rows, Func<string, int>? shown) =>
        new(new OptionSets(), new OptionSets(), rows, Strings(), Five, null, ClassicOptionsBook.OurPage) { ShownWidth = shown };

    [Fact]
    public void WithoutAPackTheRowsKeepTheOriginalStylePlaces()
    {
        var layout = OurPageLayout.Of(Rows(), Five, null);
        Assert.Equal([108, 330], layout.LabelX);
        Assert.Equal([72, 72], layout.LabelRoom);
        Assert.Equal([186, 408], layout.ListX);
        Assert.All(layout.TextRoom, t => Assert.Equal(15, t));
        // a pack whose words fit the places as well: the same places
        Assert.Equal(layout.LabelX, OurPageLayout.Of(Rows(), Five, Five).LabelX);
        Assert.Equal(layout.ListX, OurPageLayout.Of(Rows(), Five, Five).ListX);
        // the book's label and box of the first row
        var book = Book(Rows(), null);
        Assert.Equal(new ScreenArea(108, 155, 180, 169), Of(book, OptionsText.Label)[0].Area);
        Assert.Equal(new ScreenArea(186, 150, 186 + 15 + 8, 150 + ClassicOptionsBook.Arrow), Of(book, OptionsText.DropBox)[0].Area);
    }

    [Fact]
    public void APacksLongerWordsGetTheirRoomWithinThePage()
    {
        // drawn wider than the list font measures them, a longer label and a longer choice
        static int Wide(string text) => 6 * text.Length;
        var rows = Rows("Vertical sync", "Panels edges");
        var book = Book(rows, Wide);
        var labels = Of(book, OptionsText.Label);
        var boxes = Of(book, OptionsText.DropBox);
        for (var r = 0; r < rows.Count; r++)
        {
            // each box as wide as its widest choice as drawn and 8 more; each label as wide as it is drawn
            Assert.True(boxes[r].Area.Right - boxes[r].Area.Left >= rows[r].Choices.Max(Wide) + 8, $"row {r}");
            Assert.True(labels[r].Area.Right - labels[r].Area.Left >= Wide(rows[r].Label), $"row {r}");
        }
        // within the page: every arrow before its end, the second column's labels after the first column's arrows
        var arrows = book.Layout.Elements.Where(e => e.Command == (int)OptionsCommand.DropArrow).ToArray();
        Assert.All(arrows, a => Assert.True(a.Area.Right <= 532, $"{a.Area}"));
        Assert.True(labels[7].Area.Left > arrows[..7].Max(a => a.Area.Right));
    }

    [Fact]
    public void WordsThatFitThePageAreNotNarrowed()
    {
        static int Wide(string text) => 7 * text.Length;
        var rows = Rows("Longer label", "Value");
        var layout = OurPageLayout.Of(rows, Five, Wide);
        Assert.Equal([Wide("Longer label6"), Wide("Longer label13")], layout.LabelRoom);
        Assert.All(layout.TextRoom, room => Assert.Equal(Wide("Value"), room));
        // the first column's lists moved right past their labels, the second column's labels where the original-style places put them
        Assert.Equal([108 + Wide("Longer label6") + 6, 330 + Wide("Longer label13") + 6], layout.ListX);
        Assert.Equal(330, layout.LabelX[1]);
    }

    [Fact]
    public void WordsThePageCannotHoldNarrowTheWidestLabelsFirst()
    {
        static int Wide(string text) => 9 * text.Length;
        var rows = Rows("A very long label indeed", "Value");
        var layout = OurPageLayout.Of(rows, Five, Wide);
        // the boxes keep their room; the labels give up what the page lacks, no less than 40
        Assert.All(layout.TextRoom, room => Assert.Equal(Wide("Value"), room));
        Assert.All(layout.LabelRoom, room => Assert.InRange(room, 40, Wide("A very long label indeed13") - 1));
        Assert.Equal(532, layout.ListX[1] + Wide("Value") + 8 + ClassicOptionsBook.Arrow);
        // too long for anything: the boxes are narrowed too, and the page still holds the rows
        static int Huge(string text) => 40 * text.Length;
        var huge = OurPageLayout.Of(rows, Five, Huge);
        Assert.All(huge.LabelRoom, room => Assert.Equal(40, room));
        Assert.True(huge.ListX[1] + huge.TextRoom.Max() + 8 + ClassicOptionsBook.Arrow <= 532);
    }
}
