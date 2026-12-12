using System.Text;
using WW.Core.Screens;
using WW.Core.Text;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// The original pages' drop lists (graphics, game, keyboard) in a language pack's words: without a pack each box is as the original sizes it (its widest
/// item by the list font, and 8); with a pack's measure each is as wide as its widest item as drawn, but never past what comes next on its row
/// (<see cref="ClassicOptionsBook.DropListEnds"/>, a gap away); a pack whose words are no wider changes nothing. Made-up words and widths.
/// </summary>
public sealed class OptionsListWidthTests
{
    private static readonly int[] Pages = [ClassicOptionsBook.GraphicsPage, ClassicOptionsBook.GamePage, ClassicOptionsBook.KeyboardPage];

    // a made-up measure: 5 pixels a letter
    private static int Five(string text) => 5 * text.Length;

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

    // each list of a page: its box and its arrow
    private static Dictionary<int, (ScreenArea Box, ScreenArea Arrow)> Lists(int page, Func<string, int>? shown)
    {
        var book = new OptionsBook(new OptionSets(), new OptionSets(), [], Strings(), Five, null, page) { ShownWidth = shown };
        var elements = book.Layout.Elements;
        var boxes = elements.Where(e => e.Kind == ScreenElementKind.Text && e.Argument == (int)OptionsText.DropBox).ToList();
        var arrows = elements.Where(e => e.Command == (int)OptionsCommand.DropArrow).ToList();
        return arrows.Select((a, i) => (a.Argument, (boxes[i].Area, a.Area))).ToDictionary(p => p.Argument, p => p.Item2);
    }

    [Fact]
    public void WithoutAPackTheListsAreTheOriginals()
    {
        foreach (var page in Pages)
        {
            foreach (var (list, (box, arrow)) in Lists(page, null))
            {
                var (x, y, items) = (ClassicOptionsBook.DropLists[list].X, ClassicOptionsBook.DropLists[list].Y, ClassicOptionsBook.DropLists[list].Items);
                var widest = items.Max(n => Five($"s{4000 + n}"));
                Assert.Equal(new ScreenArea(x, y, x + widest + 8, y + ClassicOptionsBook.Arrow), box);
                Assert.Equal(box.Right, arrow.Left);
            }
        }
    }

    [Fact]
    public void APacksLongerWordsWidenTheListsAsFarAsTheirRowHasRoom()
    {
        static int Long(string text) => 30 * text.Length;
        foreach (var page in Pages)
        {
            var english = Lists(page, null);
            foreach (var (list, (box, arrow)) in Lists(page, Long))
            {
                var x = ClassicOptionsBook.DropLists[list].X;
                var widest = ClassicOptionsBook.DropLists[list].Items.Max(n => Long($"s{4000 + n}"));
                Assert.True(arrow.Right <= ClassicOptionsBook.DropListEnds[list] - 6, $"list {list}'s arrow ends at {arrow.Right}");
                Assert.True(box.Right >= english[list].Box.Right, $"list {list} narrowed");
                Assert.True(box.Right - box.Left == widest + 8 || arrow.Right == ClassicOptionsBook.DropListEnds[list] - 6, $"list {list}: {box}");
                Assert.Equal(box.Right, arrow.Left);
                Assert.Equal(x, box.Left);
            }
        }
    }

    [Fact]
    public void APackWhoseWordsAreNoWiderChangesNothing()
    {
        foreach (var page in Pages)
        {
            Assert.Equal(Lists(page, null), Lists(page, Five));
        }
    }
    [Fact]
    public void TheLargestBoxIsWhatTheRowCanGiveAnyWords()
    {
        // render quality's list (1): up to the label to its right, a gap away; the item's text and 8
        var book = new OptionsBook(new OptionSets(), new OptionSets(), [new OptionsRow("Label", ["On", "Off"], 0, 0)], Strings(), Five, null,
            ClassicOptionsBook.GraphicsPage);
        Assert.Equal(ClassicOptionsBook.DropListEnds[1] - 6 - ClassicOptionsBook.DropLists[1].X - ClassicOptionsBook.Arrow, book.LargestBox("s4003"));
        // our page's row: its label and its value box as wide as the page lets them be
        var layout = OurPageLayout.Of(book.OurRows, Five, t => t == "Label" ? 4000 : Five(t));
        Assert.Equal(layout.LabelRoom[0], book.LargestBox("Label"));
        Assert.True(book.LargestBox("Label") > 72);
        Assert.True(book.LargestBox("Off") > Five("Off") + 8);
        Assert.Null(book.LargestBox("not a list's word"));
    }
}
