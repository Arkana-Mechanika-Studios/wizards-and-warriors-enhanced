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

    // NPCs 1 to 9 and Gareth (181) have entries; Gareth's: a heading and twenty paragraphs of two lines each (or the paragraphs given)
    private sealed class Source(IReadOnlyList<string>? paragraphs = null) : IJournalSource
    {
        public bool Has(int key) => key is >= 1 and <= 9 or 181;

        public IReadOnlyList<string> Paragraphs(int key) =>
            paragraphs ?? ["|Gareth's Dream", .. Enumerable.Range(1, 20).Select(i => $"Paragraph {i} is long enough to need a second line on the page")];

        public string Name(int key) => key == 181 ? "Gareth" : $"npc {key}";
    }

    // every character 6 pixels wide, no spacing: 33 characters a line of 200 pixels
    private static readonly FontMetrics Font = new([.. Enumerable.Repeat((short)6, 256)], 0, 12);

    private static readonly ScreenPointer Rest = new(450, 420, ScreenButtons.None);

    // a pseudo-language's words: each paragraph said twice in marks (twice the English's length), broken at the test font's 33 characters a line
    private sealed class Twice
    {
        public List<string> Given { get; } = [];

        public IReadOnlyList<string> Lines(string english, bool heading, int width)
        {
            var words = $"«{english} {english}»";
            Given.Add(english);
            return Broken(words, width / 6);
        }

        // the words in lines of at most <paramref name="chars"/> characters, broken at spaces (each line keeps its trailing space, as the book's)
        public static List<string> Broken(string words, int chars)
        {
            var lines = new List<string>();
            while (words.Length > chars)
            {
                var at = words.LastIndexOf(' ', chars - 1) + 1;
                lines.Add(words[..at]);
                words = words[at..];
            }
            return [.. lines, words];
        }
    }

    private static JournalBook Open(int experiencePages = 1, IJournalSource? source = null, Func<string, bool, int, IReadOnlyList<string>>? words = null)
    {
        var party = new Party();
        return new JournalBook(0, party, new SheetPanel(party, new Seams()), new ClassicSheetLayout(null, WW.Core.Text.FontMetrics.None), source ?? new Source(),
            new JournalFonts(Font, Font))
        {
            TopNames = ["Experience", "Quests", "Characters", ".."],
            ExperiencePages = () => experiencePages,
            Words = words,
        };
    }

    // Gareth's entry opened and turned on by the right arrow to its last page: each page's lines (the arrow stops where the last page left nothing over)
    private static List<IReadOnlyList<JournalLine>> AllPages(JournalBook book)
    {
        ClickAt(book, 450, 215);
        ClickAt(book, 450, 215);
        var pages = new List<IReadOnlyList<JournalLine>> { book.Lines };
        for (var page = 1; page < 100; page++)
        {
            ClickAt(book, 378, 209);
            if (book.Page != page)
            {
                break;
            }
            pages.Add(book.Lines);
        }
        return pages;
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

    [Fact]
    public void AnExperiencePageOfTwoPagesTurnsToItsLastAndBack()
    {
        // Fixed (8.9): a member of many classes; the right arrow stops at the last page, the left one returns
        var book = Open(experiencePages: 2);
        book.Turn(Rest, 45);
        Assert.True(book.ShowsExperience);
        ClickAt(book, 378, 209);
        Assert.Equal(1, book.Page);
        ClickAt(book, 378, 209);
        Assert.Equal(1, book.Page);
        ClickAt(book, 378, 183);
        Assert.Equal(0, book.Page);
        // a click on the experience row opens its first page again
        ClickAt(book, 378, 209);
        ClickAt(book, 450, 200);
        Assert.Equal((0, true), (book.Page, book.ShowsExperience));
    }
    [Fact]
    public void APacksLongerWordsGetMorePagesAndNothingIsCut()
    {
        var english = AllPages(Open());
        var words = new Twice();
        var book = Open(words: words.Lines);
        var translated = AllPages(book);
        // twice the words: more pages than the English's five
        Assert.Equal(5, english.Count);
        Assert.True(translated.Count > english.Count, $"{translated.Count} pages");
        // every paragraph laid in the pack's lines, each line drawn on a page (a paragraph that does not fit starts the next page again, as the English's)
        var drawn = translated.SelectMany(p => p.Select(l => l.Text)).ToHashSet();
        Assert.Equal(21, words.Given.Distinct().Count());
        Assert.All(words.Given.Distinct(), p => Assert.All(Twice.Broken($"«{p} {p}»", 33), l => Assert.Contains(l, drawn)));
        // the last page ends with the last paragraph's last line; the heading's first line in its font, on the first row
        Assert.Equal("need a second line on the page»", translated[^1][^1].Text);
        Assert.Equal(new JournalLine("«Gareth's Dream Gareth's Dream»", 194, true), translated[0][0]);
        Assert.All(translated, p => Assert.All(p, l => Assert.InRange(l.Y, JournalBook.TextTop, JournalBook.PageEnd - 1)));
        // turned back, the pages are the same; the page's number follows
        ClickAt(book, 378, 183);
        Assert.Equal(translated.Count - 2, book.Page);
        Assert.Equal(translated[^2], book.Lines);
    }

    [Fact]
    public void APacksParagraphLongerThanAPageGoesOnOnTheNextPage()
    {
        // one paragraph of 30 lines in the pack's words: ten lines a page (the last row from which a line leaves more is 310), each line once, in order
        var english = string.Join(" ", Enumerable.Range(1, 60).Select(i => $"word{i:D2}"));
        var book = Open(source: new Source([english]), words: new Twice().Lines);
        var pages = AllPages(book);
        Assert.Equal([10, 10, 10], pages.Select(p => p.Count));
        Assert.Equal(Twice.Broken($"«{english} {english}»", 33), pages.SelectMany(p => p.Select(l => l.Text)));
        Assert.All(pages, p => Assert.Equal(JournalBook.TextTop, p[0].Y));
    }

    [Fact]
    public void WithoutAPackTheEnglishPagesAreTheOriginals()
    {
        // the book without a pack's words lays each page as Wrap does (the original's layout), page by page
        var pages = AllPages(Open());
        var paragraphs = new Source().Paragraphs(181);
        var first = 0;
        foreach (var page in pages)
        {
            var (lines, next) = JournalBook.Wrap(paragraphs, first, new JournalFonts(Font, Font));
            Assert.Equal(lines, page);
            first = next;
        }
        Assert.Equal(-1, first);
    }
}
