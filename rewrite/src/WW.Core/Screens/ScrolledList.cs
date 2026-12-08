using WW.Core.Sound;

namespace WW.Core.Screens;

/// <summary>
/// A list of the skill page longer than its page (the skill book's skills or traits, the level-up's skills): which entries show and the arrows' press.
/// Within the page (ten rows a column) nothing scrolls and the original's places stay; past it a column shows nine rows, an up arrow over the first row
/// and a down arrow in the tenth row's place, and an arrow or the wheel moves the list by a step: a whole column where there are two, else a row. The
/// shown entries are always within the list: nothing is written past its end (the original's trait list is, original-register 8.8).
/// </summary>
/// <param name="columns">The page's columns: 2 for the skills, 1 for the traits.</param>
// new: the original's skill book and level-up show the first 20 skills and 10 traits and nothing scrolls; ours scrolls past them (original-register 8.8)
// orig: SkillRequest_, TraitRequest_ (pcskill.c), ChooseSkillReq_ (pccreate.c); the limits this goes past
// tests: ScrolledSkillsTests
public sealed class ScrolledList(int columns)
{
    /// <summary>The rows of a column within the page (the original's).</summary>
    public const int Rows = 10;

    /// <summary>The rows of a column when the list scrolls: the tenth row's place holds the down arrow.</summary>
    public const int ScrolledRows = Rows - 1;

    /// <summary>The arrows: up, down.</summary>
    public const int Up = 0, Down = 1;

    // an arrow shows pressed this long after its click (the journal's arrows' JROpPress)
    private const int PressMs = 200;

    private readonly int[] _press = new int[2];

    /// <summary>The index of the first entry shown.</summary>
    public int Top { get; private set; }

    /// <summary>
    /// The original's limits instead of the scroll: nothing scrolls, the page shows the list's first entries it holds (20 skills, 10 traits). For a replay
    /// of the original's recordings alone; a game always scrolls (original-register 8.8).
    /// </summary>
    // orig: SkillRequest_, TraitRequest_ (pcskill.c)
    public bool OriginalLimits { get; init; }

    /// <summary>Whether a list of this count scrolls (more than the page holds).</summary>
    public bool Scrolls(int count) => !OriginalLimits && count > columns * Rows;

    /// <summary>Whether an arrow shows pressed.</summary>
    public bool Pressed(int arrow) => _press[arrow] > 0;

    /// <summary>The entries shown of a list of this count: the index, the column and the row. Within the page every entry in the original's places.</summary>
    public IEnumerable<(int Index, int Column, int Row)> Shown(int count)
    {
        if (!Scrolls(count))
        {
            Top = 0;
            return Enumerable.Range(0, Math.Min(count, columns * Rows)).Select(i => (i, i / Rows, i % Rows));
        }
        Top = Math.Clamp(Top, 0, Last(count));
        return Enumerable.Range(Top, Math.Min(count - Top, columns * ScrolledRows)).Select(i => (i, (i - Top) / ScrolledRows, (i - Top) % ScrolledRows));
    }

    /// <summary>The list moves by a step: -1 up, 1 down; it stops at either end.</summary>
    public void Move(int direction, int count)
    {
        if (Scrolls(count))
        {
            Top = Math.Clamp(Top + direction * Step, 0, Last(count));
        }
    }

    /// <summary>An arrow is clicked: it shows pressed a moment and the list moves its way.</summary>
    public void Press(int arrow, int count)
    {
        _press[arrow] = PressMs;
        Move(arrow == Up ? -1 : 1, count);
    }

    /// <summary>The arrows' press counts down by the turn's time.</summary>
    public void CountDown(int elapsedMs)
    {
        for (var i = 0; i < _press.Length; i++)
        {
            _press[i] = Math.Max(0, _press[i] - elapsedMs);
        }
    }

    // a column where there are two (the entries stay in their column order), a row where there is one
    private int Step => columns > 1 ? ScrolledRows : 1;

    // the last top that still shows something new: the list's end shown, in whole steps
    private int Last(int count) => (count - columns * ScrolledRows + Step - 1) / Step * Step;
}

/// <summary>
/// The skill book's two scrolled lists: a click on an arrow moves its list; the wheel moves the traits when a trait or its arrow is pointed at or only they
/// scroll, else the skills.
/// </summary>
/// <param name="originalLimits">The original's limits instead of the scroll (<see cref="ScrolledList.OriginalLimits"/>).</param>
// new: the original's page does not scroll (original-register 8.8); an arrow's click sounds as the journal's arrows'
// orig: Journal_DoMouseFieldInput_ (journal.c); sfxHandle[23] on its arrows' click
// tests: ScrolledSkillsTests
public sealed class SkillPageScroll(bool originalLimits = false)
{
    // the arrows' values: the skills' up and down, then the traits'
    private const int TraitArrows = 2;

    /// <summary>The skills' scroll (two columns).</summary>
    public ScrolledList Skills { get; } = new(2) { OriginalLimits = originalLimits };

    /// <summary>The traits' scroll (one column).</summary>
    public ScrolledList Traits { get; } = new(1) { OriginalLimits = originalLimits };

    /// <summary>The arrows' press counts down.</summary>
    public void CountDown(int elapsedMs)
    {
        Skills.CountDown(elapsedMs);
        Traits.CountDown(elapsedMs);
    }

    /// <summary>The turn's arrow click or wheel, by what the pointer is on; whether a list moved (the page is built again).</summary>
    public bool Take(SheetPick pick, ScreenPointer pointer, int skills, int traits, SoundCues? sounds)
    {
        if (pick.Command == SheetCommand.ListScroll && pointer.Clicked)
        {
            sounds?.Play(InterfaceSounds.Click);
            var onTraits = pick.Argument >= TraitArrows;
            (onTraits ? Traits : Skills).Press(pick.Argument % TraitArrows, onTraits ? traits : skills);
            return true;
        }
        if (pointer.Wheel == 0)
        {
            return false;
        }
        var pointed = pick is { Command: SheetCommand.BookElement, Group: 1 } || pick is { Command: SheetCommand.ListScroll, Argument: >= TraitArrows };
        var traitsMove = Traits.Scrolls(traits) && (pointed || !Skills.Scrolls(skills));
        (traitsMove ? Traits : Skills).Move(pointer.Wheel, traitsMove ? traits : skills);
        return true;
    }
}
