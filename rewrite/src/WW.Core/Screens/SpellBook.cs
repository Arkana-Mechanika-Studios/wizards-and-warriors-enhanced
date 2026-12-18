using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Screens;

/// <summary>An indexed picture: a byte a pixel, rows from the top.</summary>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
/// <param name="Pixels">Width times height bytes.</param>
// orig: Bitmap_LoadFromBMP_ (bitmap.c); the D6BITMAP it makes of an 8-bit file: the width, the height, the bytes from +8
public sealed record IndexedPicture(int Width, int Height, byte[] Pixels);

/// <summary>
/// The spell book of the member's sheet: the six schools on the page's cover; a click on a school with mana opens it and lists the member's known spells by
/// level; a click on a spell readies it (the member's creature's spell to cast) and closes the sheet; a right click closes the school. The open school is kept
/// when the sheet goes to another member.
/// </summary>
// orig: PCSpellBook_, SpellRequest_, SpellMaskField_ (pcspell.c); as the original behaves and the drawing (the mana
// balls, the greyed spells, the highlight) is the drawer's
// tests: MemberSheetTests (a scripted tour opens a school), SessionReplayTests
public sealed class SpellBook : ISheetBook
{
    /// <summary>A spell row's targeting byte that no member can cast (gSpellData +0x2C == 8).</summary>
    public const int NotCastable = 8;

    private readonly ISheetParty _party;
    private readonly SheetPanel _panel;
    private readonly ISheetLayout _layout;
    private readonly SpellIndex _index;
    private readonly IReadOnlyList<SpellFacts> _spells;
    private readonly PartyMember _record;
    private readonly Action<int> _keepSchool;
    private readonly Func<int, string> _spellName;

    /// <summary>The spell book of a member: the school kept from the last member's book, or none.</summary>
    public SpellBook(int member, int school, ISheetParty party, SheetPanel panel, ISheetLayout layout, SpellIndex index, IReadOnlyList<SpellFacts> spells, Func<int, string> spellName, Action<int> keepSchool)
    {
        Member = member;
        School = school;
        _party = party;
        _panel = panel;
        _layout = layout;
        _index = index;
        _spells = spells;
        _keepSchool = keepSchool;
        _spellName = spellName;
        _record = party.Record(member);
    }

    /// <inheritdoc/>
    public SheetBook Book => SheetBook.Spells;

    /// <inheritdoc/>
    public int Member { get; }

    /// <summary>The open school, -1 the cover.</summary>
    public int School { get; private set; }

    /// <summary>The spell under the pointer (a row), -1 none: the page shows its description.</summary>
    public int Pointed { get; private set; } = -1;

    /// <summary>A session can deliver the first pointer movement and the press in the same turn.</summary>
    public bool SelectOnFirstClick { get; init; }

    /// <summary>The row explicitly chosen on this visit. Closing the book without choosing leaves it empty.</summary>
    public int? Chosen { get; private set; }

    /// <inheritdoc/>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <inheritdoc/>
    public SheetPick LastPick { get; private set; }

    /// <summary>The member's known spells of the open school, by level, as rows of the spell table (the spells' fields).</summary>
    // orig: SpellRequest_ (pcspell.c); the bits of pc +0x1F0 + (school * 7 + level) * 4 and the rows of gSpellIndex
    public IReadOnlyList<(int Level, int Row)> Known()
    {
        var list = new List<(int, int)>();
        if (School < 0)
        {
            return list;
        }
        for (var level = 0; level < SpellIndex.Levels; level++)
        {
            var word = _record.SpellsKnown[PartyMember.SpellWordsPerSchool * School + level + 1];
            for (var slot = 0; slot < SpellIndex.Slots; slot++)
            {
                if ((word & 1u << slot) != 0)
                {
                    list.Add((level, _index.Words[(School * SpellIndex.Levels + level) * SpellIndex.Slots + slot]));
                }
            }
        }
        return list;
    }

    /// <inheritdoc/>
    // orig: PCSpellBook_ (pcspell.c); one pass of its loop: the school under the pointer first, then the groups, then the right button
    public SheetTurn Turn(ScreenPointer pointer, int elapsedMs)
    {
        _panel.CountDown(elapsedMs);
        Build(pointer);
        if (_panel.WaitingDeed(Member, elapsedMs) is { } deed)
        {
            return deed;
        }
        var school = _layout.SchoolAt(pointer);
        if (school >= 0)
        {
            // the cover's school under the pointer, the mouse's field not read; a school with no mana does nothing
            if (_record.MaxMana[school] > 0 && pointer.Clicked)
            {
                // orig: PCSpellBook_ (pcspell.c); sfxHandle[42] when a school with mana is clicked
                _panel.Sounds?.Play(Sound.InterfaceSounds.NextMember);
                School = school;
                // C: the original goes back to its loop's "again": the new school's page is built at the next reading of the mouse, in the same frame
            }
            return SheetTurn.Stay;
        }
        if (LastPick.Field != 0)
        {
            var spell = LastPick.Command == SheetCommand.BookElement ? LastPick.Argument : -1;
            if (spell >= 0 && Pointed != spell && !(SelectOnFirstClick && pointer.Clicked))
            {
                Pointed = spell;
                Build(pointer);
                return SheetTurn.Stay;
            }
            Pointed = spell;
            if (_panel.Command(Book, Member, LastPick, pointer) is { } turn)
            {
                if (turn.Member >= 0)
                {
                    _keepSchool(School);
                }
                return turn;
            }
            if (spell >= 0 && pointer.Clicked && _spells[spell].Targeting == NotCastable)
            {
                // orig: PCSpellBook_ (pcspell.c); sfxHandle[22] when the spell pointed is clicked and cannot be cast from the sheet
                _panel.Sounds?.Play(Sound.InterfaceSounds.Refuse);
            }
            if (spell >= 0 && pointer.Clicked && _spells[spell].Targeting != NotCastable)
            {
                // orig: PCSpellBook_ (pcspell.c); sfxHandle[44] when the spell pointed is clicked and is chosen to cast
                _panel.Sounds?.Play(Sound.InterfaceSounds.LearnSpell);
                Chosen = spell;
                _party.Creature(Member).CurrentSpell = spell;
                return SheetTurn.Closed;
            }
        }
        else
        {
            Pointed = -1;
        }
        if (pointer.RightClicked && LastPick.Command != SheetCommand.Member && School >= 0)
        {
            School = -1;
            Build(pointer);
        }
        return SheetTurn.Stay;
    }

    private void Build(ScreenPointer pointer)
    {
        var e = new List<ScreenElement>();
        _layout.PartyFields(e, _party, Member);
        _layout.Spells(e, [.. Known().Select(k => (k.Level, k.Row, _spellName(k.Row)))], Pointed);
        _layout.BookFields(e, _party, Member, _panel, Book);
        Layout = new ScreenLayout(e);
        LastPick = _layout.Pick(Layout, pointer);
    }
}

/// <summary>
/// The skill book of the member's sheet: its skills (two columns of ten) and its traits (a column of ten), each pointed at to show its description; nothing
/// is clicked on the page itself but a longer list's scroll arrows (the wheel scrolls too: the traits when one is pointed at or only they scroll).
/// </summary>
// orig: PCSkillBook_, SkillRequest_, TraitRequest_, MakeTraitList_ (pcskill.c)
// as the original behaves and the scrolling is ours (ScrolledList, original-register 8.8)
// tests: SessionReplayTests (the tour's skill book), MemberSheetTests, ScrolledSkillsTests
public sealed class SkillBook(int member, ISheetParty party, SheetPanel panel, ISheetLayout layout, bool originalLimits = false) : ISheetBook
{
    private const int Traits = 66, Skills = 33;

    private readonly SkillPageScroll _scroll = new(originalLimits);

    /// <inheritdoc/>
    public SheetBook Book => SheetBook.Skills;

    /// <inheritdoc/>
    public int Member => member;

    /// <inheritdoc/>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <inheritdoc/>
    public SheetPick LastPick { get; private set; }

    /// <summary>The skill or trait pointed at (its group 0 skill, 1 trait, and number), or none.</summary>
    public (int Group, int Number)? Pointed { get; private set; }

    /// <summary>The member's skills with points (1 to 32), in order.</summary>
    // orig: SkillRequest_ (pcskill.c); the words at pc +0x140 + 2 * skill
    public IReadOnlyList<int> SkillList()
    {
        var record = party.Record(member);
        return [.. Enumerable.Range(1, Skills - 1).Where(s => record.SkillPoints[s] > 0)];
    }

    /// <summary>The member's traits, in the order of their bits: every one (the page shows ten at a time).</summary>
    // orig: MakeTraitList_ (pcskill.c); the 66 bits at pc +0x190; TraitRequest_ shows the first ten. The original writes every trait into a
    // ten-entry list (traitList) and runs past it from the 11th; ours is a list of its own count (original-register 8.8)
    public IReadOnlyList<int> TraitList()
    {
        var record = party.Record(member);
        return [.. Enumerable.Range(0, Traits).Where(t => (record.TraitWords[t >> 5] & 1u << (t & 31)) != 0)];
    }

    /// <inheritdoc/>
    // orig: PCSkillBook_ (pcskill.c); one pass of its loop: a skill or a trait only shows its description
    public SheetTurn Turn(ScreenPointer pointer, int elapsedMs)
    {
        panel.CountDown(elapsedMs);
        _scroll.CountDown(elapsedMs);
        var (skills, traits) = (SkillList(), TraitList());
        Build(pointer, skills, traits);
        if (panel.WaitingDeed(member, elapsedMs) is { } deed)
        {
            return deed;
        }
        if (_scroll.Take(LastPick, pointer, skills.Count, traits.Count, panel.Sounds))
        {
            Build(pointer, skills, traits);
        }
        Pointed = LastPick.Command == SheetCommand.BookElement ? (LastPick.Group, LastPick.Argument) : null;
        return LastPick.Field == 0 || LastPick.Command == SheetCommand.ListScroll ? SheetTurn.Stay : panel.Command(Book, member, LastPick, pointer) ?? SheetTurn.Stay;
    }

    private void Build(ScreenPointer pointer, IReadOnlyList<int> skills, IReadOnlyList<int> traits)
    {
        var e = new List<ScreenElement>();
        layout.PartyFields(e, party, member);
        layout.Skills(e, skills, traits, _scroll.Skills, _scroll.Traits);
        layout.BookFields(e, party, member, panel, Book);
        Layout = new ScreenLayout(e);
        LastPick = layout.Pick(Layout, pointer);
    }
}
