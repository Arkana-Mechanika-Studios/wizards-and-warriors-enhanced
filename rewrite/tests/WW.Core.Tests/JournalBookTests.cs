using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.Screens;
using WW.Core.Text;

namespace WW.Core.Tests;

/// <summary>
/// The journal book's rules without the game: the top index, the quests' (guild masters') and characters' (NPCs') lists with ".." first and eight rows a
/// page, the lit row, an entry's page broken into lines and paged by the arrows (a paragraph that does not fit starts the next page again), the index's
/// pages (their limit the list's count plus 3, as the original's).
/// </summary>
// new: unit tests for JournalBook (orig: Journal_DoMouseFieldInput_, Journal_SetIndexPage_, Journal_WrapNPCText_)
public sealed class JournalBookTests
{
    private sealed class Party : ISheetParty
    {
        public int Count => 1;

        public int Member(int place) => place;

        public bool InPlay(int member) => true;

        public bool CanShow(int member) => true;

        public PartyMember Record(int member) => new() { NextLevelExperience = 100 };

        public Creature Creature(int member) => new();
    }

    private sealed class Seams : ISheetSeams
    {
        public void LevelUp(int member)
        {
        }

        public void Refuse()
        {
        }
    }

    // NPCs 1 to 9 and Gareth (181) have entries; Gareth's: a heading and twenty paragraphs of two lines each
    private sealed class Source : IJournalSource
    {
        public bool Has(int key) => key is >= 1 and <= 9 or 181;

        public IReadOnlyList<string> Paragraphs(int key) =>
            ["|Gareth's Dream", .. Enumerable.Range(1, 20).Select(i => $"Paragraph {i} is long enough to need a second line on the page")];

        public string Name(int key) => key == 181 ? "Gareth" : $"npc {key}";
    }

    // every character 6 pixels wide, no spacing: 33 characters a line of 200 pixels
    private static readonly FontMetrics Font = new([.. Enumerable.Repeat((short)6, 256)], 0, 12);

    private static readonly ScreenPointer Rest = new(450, 420, ScreenButtons.None);

    private static JournalBook Open()
    {
        var party = new Party();
        return new JournalBook(0, party, new SheetPanel(party, new Seams()), new ClassicSheetLayout(null, WW.Core.Text.FontMetrics.None), new Source(), new JournalFonts(Font, Font))
        {
            TopNames = ["Experience", "Quests", "Characters", ".."],
        };
    }

    private static void ClickAt(JournalBook book, int x, int y)
    {
        book.Turn(new ScreenPointer(x, y, ScreenButtons.LeftPressed | ScreenButtons.LeftHeld), 45);
        book.Turn(Rest, 300);
    }

    [Fact]
    public void TheIndexListsTheQuestsAndTheCharacters()
    {
        var book = Open();
        book.Turn(Rest, 45);
        Assert.Equal(["Experience", "Quests", "Characters"], book.IndexRows.Select(r => r.Name));
        Assert.Equal(0, book.LitRow);
        ClickAt(book, 450, 215);
        Assert.Equal([(0, ".."), (181 | JournalBook.EntryMark, "Gareth")], book.IndexRows);
        ClickAt(book, 450, 200);
        ClickAt(book, 450, 232);
        Assert.Equal(["..", .. Enumerable.Range(1, 7).Select(i => $"npc {i}")], book.IndexRows.Select(r => r.Name));
        Assert.True(book.More);
        ClickAt(book, 460, 350);
        Assert.Equal((1, -1), (book.IndexPage, book.LitRow));
        Assert.Equal(["npc 8", "npc 9"], book.IndexRows.Select(r => r.Name));
        // the limit is the list's count plus 3: 8 * 2 is not below 12, the page stays
        ClickAt(book, 460, 350);
        Assert.Equal((1, 2), (book.IndexPage, book.IndexRows.Count));
    }

    [Fact]
    public void AnEntryIsPagedByTheArrows()
    {
        var book = Open();
        ClickAt(book, 450, 215);
        ClickAt(book, 450, 215);
        Assert.Equal((181, 1, "Gareth"), (book.Entry, book.LitRow, book.TitleOf()));
        Assert.Equal(new JournalLine("Gareth's Dream", 194, true), book.Lines[0]);
        Assert.Equal(new JournalLine("Paragraph 1 is long enough to ", 212, false), book.Lines[1]);
        // a line at row 310 or below is drawn only when it ends its paragraph: four paragraphs of two lines fit after the heading, the last at 314
        Assert.Equal(new JournalLine("need a second line on the page", 314, false), book.Lines[^1]);
        ClickAt(book, 378, 209);
        Assert.Equal((1, "Paragraph 5 is long enough to "), (book.Page, book.Lines[0].Text));
        ClickAt(book, 378, 183);
        ClickAt(book, 378, 183);
        Assert.Equal(0, book.Page);
    }
}
