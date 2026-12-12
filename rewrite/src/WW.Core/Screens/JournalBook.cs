using WW.Core.Sound;
using WW.Core.Text;

namespace WW.Core.Screens;

/// <summary>A member's journal as the book reads it: which keys hold entries, an entry's paragraphs and a key's name.</summary>
// new: what JournalPage_, Journal_CreateNPCList_ and Journal_SetIndexPage_ (jentry.c, journal.c) read of the journal file, the pak strings and the names
public interface IJournalSource
{
    /// <summary>The key (0 to 159 an NPC, 160 to 191 a guild master) has entries.</summary>
    bool Has(int key);

    /// <summary>An entry's paragraphs: each record's own text where it has one, then its string, in the chain's order (at most 256).</summary>
    IReadOnlyList<string> Paragraphs(int key);

    /// <summary>A key's name (an NPC's from D6NPC.DAT, a guild master's from the EXE's table).</summary>
    string Name(int key);
}

/// <summary>A line of a journal page: its text, its row (the page's pixel row) and whether it is a heading (font 10) or not (font 8).</summary>
/// <param name="Text">The text.</param>
/// <param name="Y">The row on the screen.</param>
/// <param name="Heading">The line started with '|': font 10.</param>
// orig: Journal_WrapNPCText_ (journal.c); one Text_FGSTR_ of its loop
public readonly record struct JournalLine(string Text, int Y, bool Heading);

/// <summary>The fonts a journal page is broken in: font 8 for the text, font 10 for a heading's first line.</summary>
/// <param name="Text">Font 8 (D6FNT47).</param>
/// <param name="Heading">Font 10 (D6FNT48).</param>
// orig: Journal_WrapNPCText_ (journal.c); gFont[8], gFont[10]
public sealed record JournalFonts(FontMetrics Text, FontMetrics Heading);

/// <summary>What a sheet needs to open the journal book: a member's journal, the fonts its pages are broken in, the index's top names (D6STRING 7500 to 7503).</summary>
/// <param name="Source">A member's journal, null where none.</param>
/// <param name="Fonts">Fonts 8 and 10, null where not read (no page is drawn).</param>
/// <param name="TopNames">Experience, Quests, Characters, "..".</param>
// new: the journal's inputs handed to a sheet
public sealed record JournalSetup(Func<int, IJournalSource?> Source, JournalFonts? Fonts, IReadOnlyList<string> TopNames)
{
    /// <summary>A member's count of experience pages (<see cref="JournalClasses.Pages"/>): one each where not given.</summary>
    public Func<int, int> ExperiencePages { get; init; } = _ => 1;

    /// <summary>A language pack's words the entries' pages are laid out in (<see cref="JournalBook.Words"/>); null: the English, as the original.</summary>
    public Func<string, bool, int, IReadOnlyList<string>>? Words { get; init; }
}

/// <summary>
/// The journal book of the member's sheet: its index (the experience, quests and characters at the top; the guild masters' or the NPCs' list, eight rows a
/// page, ".." first on the first page), the lit row, the entry's page (its paragraphs broken into lines of 200 pixels) and its arrows: the page arrows turn
/// the entry's pages, the index arrows the list's.
/// </summary>
// orig: PCJournal_, Journal_SetMFields_, Journal_SetIndexPage_, Journal_DoMouseFieldInput_ (journal.c)
// orig: Journal_Draw_, Journal_WrapNPCText_, UpdateJROpButtons_ (journal.c); tests: JournalBookTests
public sealed class JournalBook(int member, ISheetParty party, SheetPanel panel, ISheetLayout layout, IJournalSource? journal, JournalFonts? fonts,
    SoundCues? sounds = null) : ISheetBook
{
    /// <summary>A row's value marking an entry (its key in the low word).</summary>
    public const int EntryMark = 0x10000;

    /// <summary>The index's rows a page.</summary>
    public const int Rows = 8;

    private const int Buttons = 4, PressMs = 200, PageLeft = 0, PageRight = 1, IndexUp = 2, IndexDown = 3, LastPage = 62, Paragraphs = 256;
    // a language pack's pages: as many as a long translation needs (the original keeps 64 pages' starts)
    private const int LastWordsPage = 999;
    private const int NpcKeys = 160, Keys = 192, TopRows = 3;
    /// <summary>An entry's page as <see cref="Wrap"/> lays it: its first row, the rows between lines, the more between paragraphs, the row it ends before,
    /// the row from which a line that leaves text over ends the page, a line's width in pixels.</summary>
    public const int TextTop = 194, LineStep = 12, ParagraphGap = 6, PageEnd = 322, LastLineTop = 310, LineWidth = 200;
    // orig: InitJournalBook_ (journal.c); the host's own four page and index buttons
    private readonly int[] _press = new int[Buttons];
    // where each page of the entry starts (the original's jnpcPageLine): a paragraph, -1 none, and its line (always 0 in the English)
    private readonly (int Paragraph, int Line)[] _pageLines = new (int, int)[LastWordsPage + 2];
    private List<int> _list = [];
    private IReadOnlyList<string> _paragraphs = [];

    /// <inheritdoc/>
    public SheetBook Book => SheetBook.Journal;

    /// <inheritdoc/>
    public int Member => member;

    /// <inheritdoc/>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <inheritdoc/>
    public SheetPick LastPick { get; private set; }

    /// <summary>The index shown: 0 the top, 1 the guild masters (quests), 2 the NPCs (characters).</summary>
    public int IndexType { get; private set; }

    /// <summary>The index's page.</summary>
    public int IndexPage { get; private set; }

    /// <summary>The entry open (its key), -1 none.</summary>
    public int Entry { get; private set; } = -1;

    /// <summary>The entry's page.</summary>
    public int Page { get; private set; }

    /// <summary>Each button shows pressed: page left, page right, index up, index down.</summary>
    public bool[] ButtonDown { get; } = new bool[Buttons];

    /// <summary>The index's rows: each its value (0 to 2 at the top; 0 for ".."; an entry's key with <see cref="EntryMark"/>) and its name.</summary>
    public IReadOnlyList<(int Value, string Name)> IndexRows { get; private set; } = [];

    /// <summary>The row with the dark bar, -1 none.</summary>
    public int LitRow { get; private set; }

    /// <summary>The list is longer than this page ("(more)").</summary>
    public bool More => IndexType > 0 && Rows * (IndexPage + 1) < _list.Count;

    /// <summary>The entry's page as drawn: its lines.</summary>
    public IReadOnlyList<JournalLine> Lines { get; private set; } = [];

    /// <summary>The open entry's name (the page's title), empty with none.</summary>
    public string TitleOf() => Entry >= 0 ? journal?.Name(Entry) ?? "" : "";

    /// <summary>The index's top rows' names (Experience, Quests, Characters) and "..": D6STRING 7500 to 7503, given by the caller.</summary>
    public IReadOnlyList<string> TopNames { get; init; } = ["", "", "", ""];

    /// <summary>How many pages the experience page has (<see cref="JournalClasses.Pages"/>): one in the original, more in Fixed for a member of many classes.</summary>
    public Func<int> ExperiencePages { get; init; } = () => 1;

    /// <summary>
    /// A language pack's words the entry's pages are laid out in (<see cref="WrapWords"/>: the page count follows the translation); null: the English. Given a
    /// paragraph as the journal reads it (without its '~', its leading spaces and a heading's '|'), whether it is a heading and the page's width in pixels: the
    /// paragraph in the pack's words (its English where the pack has none) broken into lines of that width as the drawing measures them, the first in the
    /// heading's font for a heading. (A delegate: the host, which fills it, sees no type of the game's core.)
    /// </summary>
    public Func<string, bool, int, IReadOnlyList<string>>? Words { get; init; }

    /// <summary>The experience page is shown: the top index, no entry open.</summary>
    public bool ShowsExperience => IndexType == 0 && Entry == -1;

    /// <inheritdoc/>
    // orig: PCJournal_ (journal.c); one pass of its loop
    public SheetTurn Turn(ScreenPointer pointer, int elapsedMs)
    {
        panel.CountDown(elapsedMs);
        CountDownButtons(elapsedMs);
        IndexRows = BuildRows();
        var e = new List<ScreenElement>();
        layout.PartyFields(e, party, member);
        layout.JournalFields(e, [.. IndexRows.Select(r => r.Value)]);
        layout.BookFields(e, party, member, panel, Book);
        Layout = new ScreenLayout(e);
        LastPick = layout.Pick(Layout, pointer);
        if (panel.WaitingDeed(member, elapsedMs) is { } deed)
        {
            return deed;
        }
        var turn = SheetTurn.Stay;
        if (LastPick.Field != 0)
        {
            if (LastPick.Command == SheetCommand.BookElement)
            {
                if (pointer.Clicked)
                {
                    Click();
                }
            }
            else
            {
                turn = panel.Command(Book, member, LastPick, pointer) ?? SheetTurn.Stay;
            }
        }
        IndexRows = BuildRows();
        Draw();
        return turn;
    }

    // a click on a button or a row
    // orig: Journal_DoMouseFieldInput_ (journal.c); sfxHandle[23] on each
    private void Click()
    {
        sounds?.Play(InterfaceSounds.Click);
        if (LastPick.Group == 0)
        {
            Press(LastPick.Argument);
            return;
        }
        Entry = -1;
        Page = 0;
        _pageLines[0] = (0, 0);
        var value = LastPick.Argument;
        if ((value & EntryMark) != 0)
        {
            Entry = value & 0xFFFF;
            _paragraphs = journal?.Paragraphs(Entry) ?? [];
            return;
        }
        IndexPage = 0;
        IndexType = value;
        _list = value switch
        {
            1 => [.. Enumerable.Range(NpcKeys, Keys - NpcKeys).Where(k => journal?.Has(k) == true)],
            2 => [.. Enumerable.Range(0, NpcKeys).Where(k => journal?.Has(k) == true)],
            _ => [],
        };
        _paragraphs = [];
    }

    // the arrows: the entry's page back and on (on only where the last drawn page left more), the index's page up and down
    // orig: Journal_DoMouseFieldInput_ (journal.c); the down limit is the list's count plus 3 (one empty page may open, as the original's)
    // Fixed (8.9): an experience page of more than one page turns on to its last
    private void Press(int button)
    {
        ButtonDown[button] = true;
        _press[button] = PressMs;
        switch (button)
        {
            case PageLeft when Page > 0:
                Page--;
                break;
            case PageRight when ShowsExperience && ExperiencePages() > 1:
                Page = Page + 1 < ExperiencePages() ? Page + 1 : Page;
                break;
            case PageRight when _pageLines[Page + 1].Paragraph != -1:
                Page = Page < LastPageOf() ? Page + 1 : LastPageOf();
                break;
            case IndexUp when IndexPage > 0:
                IndexPage--;
                break;
            case IndexDown when Rows * (IndexPage + 1) < (IndexType == 0 ? TopRows : _list.Count + 3):
                IndexPage++;
                break;
        }
    }

    // the last page the arrow turns to: the original's 63rd; a language pack's as many as its translation needs
    private int LastPageOf() => Words is null ? LastPage : LastWordsPage;

    // orig: UpdateJROpButtons_ (journal.c); JROpPress counted down by g_frameMS
    private void CountDownButtons(int elapsedMs)
    {
        for (var i = 0; i < Buttons; i++)
        {
            if (_press[i] > 0)
            {
                _press[i] = _press[i] > elapsedMs ? _press[i] - elapsedMs : 0;
                ButtonDown[i] = _press[i] > 0;
            }
        }
    }

    // the index's rows: the top's three, or the list's page (".." and seven on the first, eight from the list's 8p - 1 on the others); the bar on the open
    // entry's row, else on the first row of the first page
    // orig: Journal_SetIndexPage_ (journal.c)
    private List<(int Value, string Name)> BuildRows()
    {
        var rows = new List<(int Value, string Name)>();
        if (IndexType == 0)
        {
            rows.AddRange(Enumerable.Range(0, TopRows).Select(i => (i, TopNames[i])));
        }
        else
        {
            var from = IndexPage == 0 ? 0 : Rows * IndexPage - 1;
            if (IndexPage == 0)
            {
                rows.Add((0, TopNames[3]));
            }
            rows.AddRange(_list.Skip(from).Take(Rows - rows.Count).Select(k => (k | EntryMark, journal?.Name(k) ?? "")));
        }
        LitRow = Entry == -1 ? (IndexPage == 0 ? 0 : -1) : rows.FindIndex(r => r.Value == (Entry | EntryMark));
        return rows;
    }

    // the entry's page drawn from the paragraph its page starts at; where the next page starts kept for the arrow
    // orig: Journal_Draw_ (journal.c); jnpcPageLine[jnpcPage + 1] = Journal_WrapNPCText_(jnpcPageLine[jnpcPage])
    // orig: DrawJournalText_, CenterJournalText_ (journal.c); our renderer's own journal text rows and alignment
    // new: with a language pack's words the page is laid out in them (WrapWords), so its pages follow the translation
    private void Draw()
    {
        if (Entry == -1 || fonts is null)
        {
            Lines = [];
            return;
        }
        if (Words is null)
        {
            var (lines, next) = Wrap(_paragraphs, _pageLines[Page].Paragraph, fonts);
            (Lines, _pageLines[Page + 1]) = (lines, (next, 0));
            return;
        }
        (Lines, _pageLines[Page + 1]) = WrapWords(_paragraphs, _pageLines[Page], Words);
    }

    /// <summary>
    /// One page of an entry from paragraph <paramref name="first"/>: each paragraph without its '~', broken into lines of 200 pixels (back to the last space),
    /// 12 rows apart from row 194, 6 more between paragraphs, a line starting with '|' a heading; the page ends at row 322, or before a line at row 310 or
    /// below that leaves text over (that paragraph starts the next page again). The next page's first paragraph, -1 none.
    /// </summary>
    // orig: Journal_WrapNPCText_ (journal.c); Font_StrMax_ of font 8 or 10
    public static (List<JournalLine> Lines, int Next) Wrap(IReadOnlyList<string> paragraphs, int first, JournalFonts fonts)
    {
        var lines = new List<JournalLine>();
        var y = TextTop;
        var index = first;
        var count = paragraphs.Count < Paragraphs ? paragraphs.Count : Paragraphs;
        while (index >= 0 && index < count)
        {
            var text = paragraphs[index].Replace("~", "", StringComparison.Ordinal);
            var at = 0;
            while (true)
            {
                while (at < text.Length && text[at] == ' ')
                {
                    at++;
                }
                var heading = at < text.Length && text[at] == '|';
                at += heading ? 1 : 0;
                if (at >= text.Length)
                {
                    break;
                }
                var font = heading ? fonts.Heading : fonts.Text;
                var n = font.StrMax(text, at, LineWidth);
                if (n < text.Length - at)
                {
                    var back = n;
                    while (back > 0 && text[at + back - 1] != ' ')
                    {
                        back--;
                    }
                    n = back > 0 ? back : n;
                }
                // the original: the page is full when text is left and the row is the last line's, even for a line that fits nothing
                if (at + n < text.Length && y >= LastLineTop)
                {
                    return (lines, index);
                }
                if (n <= 0)
                {
                    // the original: a heading whose first glyph is wider than the line has lost its '|' and goes round again as plain text; a plain line that fits nothing
                    // never ends in the original, so it ends the paragraph here
                    if (heading)
                    {
                        continue;
                    }
                    break;
                }
                lines.Add(new JournalLine(text.Substring(at, n), y, heading));
                y += LineStep;
                at += n;
            }
            index++;
            y += ParagraphGap;
            if (y >= PageEnd)
            {
                break;
            }
        }
        return (lines, index >= count ? -1 : index);
    }

    /// <summary>
    /// One page of an entry in a language pack's <paramref name="words"/> from <paramref name="first"/> (a paragraph and its line), by <see cref="Wrap"/>'s
    /// rows and page-full rule: each paragraph read as the journal reads it (without its '~', its leading spaces; a '|' first a heading, its first line in
    /// font 10) and broken by the pack's words at 200 pixels; 12 rows apart from row 194, 6 more between paragraphs; the page ends at row 322, or before a
    /// line at row 310 or below that leaves lines over: that paragraph starts the next page again, as the original's, but one that started this page (it is
    /// longer than a page) goes on from that line, so nothing is cut. The next page's start, paragraph -1 none.
    /// </summary>
    // new: Journal_WrapNPCText_'s layout (journal.c) over a language pack's lines; the original breaks its English only
    public static (List<JournalLine> Lines, (int Paragraph, int Line) Next) WrapWords(IReadOnlyList<string> paragraphs, (int Paragraph, int Line) first,
        Func<string, bool, int, IReadOnlyList<string>> words)
    {
        var lines = new List<JournalLine>();
        var y = TextTop;
        var count = paragraphs.Count < Paragraphs ? paragraphs.Count : Paragraphs;
        for (var index = first.Paragraph; index >= 0 && index < count; index++)
        {
            var core = paragraphs[index].Replace("~", "", StringComparison.Ordinal).TrimStart(' ');
            var heading = core.StartsWith('|');
            core = heading ? core[1..] : core;
            var broken = core.Length == 0 ? [] : words(core, heading, LineWidth);
            for (var line = index == first.Paragraph ? first.Line : 0; line < broken.Count; line++)
            {
                if (line + 1 < broken.Count && y >= LastLineTop)
                {
                    return (lines, (index, index == first.Paragraph ? line : 0));
                }
                lines.Add(new JournalLine(broken[line], y, heading && line == 0));
                y += LineStep;
            }
            y += ParagraphGap;
            if (y >= PageEnd)
            {
                return (lines, (index + 1 < count ? index + 1 : -1, 0));
            }
        }
        return (lines, (-1, 0));
    }
}
