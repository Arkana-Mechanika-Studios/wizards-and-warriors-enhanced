using WW.Core.Sound;
using WW.Core.Characters;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>The named commands of party creation's screens.</summary>
// new: the field groups of ButtPCReq_, ABILButtReq_, ChooseSkill_ and ChooseSpell_ (pccreate.c) as commands; the argument is the field's value
public enum CreationCommand
{
    /// <summary>Nothing under the cursor.</summary>
    None = 0,
    /// <summary>A picture to choose (a race, a sex, a likeness, a role); the argument is its number.</summary>
    Picture = 1,
    /// <summary>The ball that goes back to the section before (op 4).</summary>
    Back = 2,
    /// <summary>The ball that goes on to the next section (op 5); shown when the section is done.</summary>
    Continue = 3,
    /// <summary>An ability (0 to 7): a left click spends a point on it, a right click takes one back.</summary>
    Ability = 4,
    /// <summary>A skill (1 to 32) to raise.</summary>
    Skill = 5,
    /// <summary>A spell (its row in the spell table) to add to the spellbook.</summary>
    Spell = 6,
    /// <summary>One of the status book's tabs above the page: closes the open spellbook.</summary>
    Book = 7,
    /// <summary>A scroll arrow of a skill list longer than its page (0 up, 1 down).</summary>
    // new: the original's list does not scroll (original-register 8.8)
    Scroll = 8,
}

/// <summary>The sections of party creation, in <c>CreateChar_</c>'s order.</summary>
// orig: CreateChar_ (pccreate.c); its labels (createchar.md)
public enum CreationStage
{
    /// <summary>The race (<c>ClanReq_</c>).</summary>
    Race,
    /// <summary>The sex (<c>GenderReq_</c>).</summary>
    Sex,
    /// <summary>The likeness (<c>FaceReq_</c>); passed over where the race and sex have one.</summary>
    Likeness,
    /// <summary>The role (<c>RoleReq_</c>).</summary>
    Role,
    /// <summary>The abilities' points (<c>ButtABReq_</c>).</summary>
    Abilities,
    /// <summary>The first spell of a spell-caster (<c>ChooseSpell_</c>).</summary>
    FirstSpell,
    /// <summary>The second spell.</summary>
    SecondSpell,
    /// <summary>The skills (<c>ChooseSkill_</c>, once per pick).</summary>
    Skills,
    /// <summary>The name (<c>GetNewPCName_</c>).</summary>
    Name,
    /// <summary>Over: the member made, or creation left.</summary>
    Over,
}

/// <summary>Where party creation's elements are: a replacement layout implements it; the original's is <see cref="ClassicCreationLayout"/>.</summary>
// new: the door between creation's rules and their places
public interface ICreationLayout
{
    /// <summary>The pictures of a choice (their number <paramref name="count"/>) and the back ball.</summary>
    ScreenLayout Pictures(CreationStage stage, int count);

    /// <summary>The eight abilities and the balls: back, and continue when every point is spent.</summary>
    ScreenLayout Abilities(bool done);

    /// <summary>The skills listed (by number, in order; a longer list's shown part by its scroll, with its arrows) and the balls: back, and continue when <paramref name="done"/>.</summary>
    ScreenLayout Skills(IReadOnlyList<int> skills, bool done, ScrolledList scroll);

    /// <summary>An open spellbook's spells (row, level, name, whether it is a field; in order; none on the cover), the book's tabs and the balls.</summary>
    ScreenLayout Spells(IReadOnlyList<(int Row, int Level, string Name, bool Field)> spells, bool done);

    /// <summary>The spell school under the pointer (the cover's books), -1 none.</summary>
    int SchoolAt(ScreenPointer pointer);
}

/// <summary>The press of a section's ball (<c>gJumpModule</c>, <c>gJumpTime</c>): 400 ms, then the ball acts; the pointer is not read meanwhile.</summary>
// orig: ButtPCReq_, ABILButtReq_, ChooseSkill_, ChooseSpell_ (pccreate.c)
// their branch on gJumpModule != -1
public sealed class CreationBall(SoundCues? sounds = null)
{
    /// <summary>How long a ball shows pressed (ms).</summary>
    public const int PressMs = 400;

    /// <summary>The ball pressed (<see cref="CreationCommand.Back"/> or <see cref="CreationCommand.Continue"/>), None while none is.</summary>
    public CreationCommand Pressed { get; private set; }

    /// <summary>The press's time left (ms).</summary>
    public int Left { get; private set; }

    /// <summary>A ball pressed.</summary>
    // orig: ButtPCReq_, ABILButtReq_, ChooseSkill_, ChooseSpell_ (pccreate.c); sfxHandle[23] when a ball is pressed
    public void Press(CreationCommand ball)
    {
        sounds?.Play(InterfaceSounds.Click);
        Pressed = ball;
        Left = PressMs;
    }

    /// <summary>One turn of a running press: the ball that acts this turn, or None while the press runs (or none was pressed).</summary>
    // C: the time left is compared with the frame's milliseconds first: the ball acts on the turn where at most a frame's time is left
    public CreationCommand Run(int elapsedMs)
    {
        if (Pressed == CreationCommand.None)
        {
            return CreationCommand.None;
        }
        if (Left > elapsedMs)
        {
            Left -= elapsedMs;
            return CreationCommand.None;
        }
        var ball = Pressed;
        Pressed = CreationCommand.None;
        Left = 0;
        return ball;
    }
}

/// <summary>
/// A choice among pictures (a race, a sex, a likeness, a role): a left click on a picture chooses it at once; the back ball, after its press, gives -1. The
/// caller then shows the picture pressed for 300 ms (<see cref="PartyCreation"/>).
/// </summary>
/// <param name="stage">Which choice.</param>
/// <param name="count">How many pictures.</param>
/// <param name="layout">Where they are.</param>
/// <param name="sounds">Where the interface sounds go; none for a request without sound.</param>
// orig: ButtPCReq_ (pccreate.c); as the original behaves; the info line and the text window (the show callbacks) are the drawer's
// tests: NewGameTests, CreationReplayTests (the replay: screen trace hook 16)
public sealed class PictureChoice(CreationStage stage, int count, ICreationLayout layout, SoundCues? sounds = null)
{
    /// <summary>The ball's press.</summary>
    public CreationBall Ball { get; } = new(sounds);

    /// <summary>The picture chosen (0 the first), -1 back; valid once <see cref="Closed"/>.</summary>
    public int Result { get; private set; } = -1;

    /// <summary>The choice has ended.</summary>
    public bool Closed { get; private set; }

    /// <summary>The layout as last built.</summary>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <summary>The picture under the pointer at the last turn, -1 none (the drawer shows its race's or role's text).</summary>
    public int Pointed { get; private set; } = -1;

    /// <summary>Called once a turn where the original's screen trace writes its line (the pointer read); null in a game.</summary>
    // new: an observer, no work of the original's
    public Action? InputRead { get; set; }

    /// <summary>One turn: the fields built and the pointer read; a running press counts down and the ball acts; else a click chooses or presses the ball.</summary>
    public void Turn(ScreenPointer pointer, int elapsedMs)
    {
        Layout = layout.Pictures(stage, count);
        var field = Layout.Field(Layout.FieldAt(pointer.X, pointer.Y));
        InputRead?.Invoke();
        if (Ball.Pressed != CreationCommand.None)
        {
            if (Ball.Run(elapsedMs) == CreationCommand.Back)
            {
                Closed = true;
            }
            return;
        }
        Pointed = field?.Command == (int)CreationCommand.Picture ? field.Argument : -1;
        if (!pointer.Clicked || field is null)
        {
            return;
        }
        switch ((CreationCommand)field.Command)
        {
            case CreationCommand.Picture:
                // orig: PressPCButt_, PressROLEButt_ (pccreate.c); sfxHandle[23] when a picture is chosen
                sounds?.Play(InterfaceSounds.Click);
                Result = field.Argument;
                Closed = true;
                break;
            case CreationCommand.Back:
                Ball.Press(CreationCommand.Back);
                break;
        }
    }
}

/// <summary>
/// The abilities' points: a left click on an ability spends a point on it (while points are left and it is under 18), a right click takes back a point spent
/// on it in this section; the continue ball shows once every point is spent. Result 0 continue, -1 back.
/// </summary>
/// <param name="member">The member: its abilities are changed in place.</param>
/// <param name="points">The points to spend (<c>gABPnts</c>).</param>
/// <param name="layout">Where the abilities are.</param>
/// <param name="sounds">Where the interface sounds go; none for a request without sound.</param>
// orig: ButtABReq_, ABILButtReq_ (pccreate.c); as the original behaves; the sounds and the markers are the drawer's
// tests: NewGameTests, CreationReplayTests (the replay: screen trace hook 17)
public sealed class AbilityPoints(PartyMember member, int points, ICreationLayout layout, SoundCues? sounds = null)
{
    private const int MostScore = 18, Abilities = 8;
    private readonly int[] _added = new int[Abilities];

    /// <summary>The points left (<c>gABPnts</c>).</summary>
    public int Points { get; private set; } = points;

    /// <summary>The points spent on each ability in this section (<c>gABPntAdd</c>).</summary>
    public IReadOnlyList<int> Added => _added;

    /// <summary>The ball's press.</summary>
    public CreationBall Ball { get; } = new(sounds);

    /// <summary>0 continue, -1 back; valid once <see cref="Closed"/>.</summary>
    public int Result { get; private set; } = -1;

    /// <summary>The section has ended.</summary>
    public bool Closed { get; private set; }

    /// <summary>The layout as last built.</summary>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <summary>Called once a turn where the original's screen trace writes its line; null in a game.</summary>
    public Action? InputRead { get; set; }

    /// <summary>One turn (one of <c>ABILButtReq_</c>'s): the fields built and the pointer read; the ball's press; a click on an ability.</summary>
    // C: a right click reaches the ability as a pointed field with the right button's bit pending (gProcButtons bit 1), which the turn takes
    public void Turn(ScreenPointer pointer, int elapsedMs)
    {
        Layout = layout.Abilities(Points == 0);
        var field = Layout.Field(Layout.FieldAt(pointer.X, pointer.Y));
        InputRead?.Invoke();
        if (Ball.Pressed != CreationCommand.None)
        {
            switch (Ball.Run(elapsedMs))
            {
                case CreationCommand.Continue:
                    Result = 0;
                    Closed = true;
                    break;
                case CreationCommand.Back:
                    Result = -1;
                    Closed = true;
                    break;
            }
            return;
        }
        if (field is null)
        {
            return;
        }
        switch ((CreationCommand)field.Command)
        {
            case CreationCommand.Ability when pointer.Clicked:
                Raise(field.Argument);
                break;
            case CreationCommand.Ability when pointer.RightClicked:
                Lower(field.Argument);
                break;
            case CreationCommand.Back or CreationCommand.Continue when pointer.Clicked:
                Ball.Press((CreationCommand)field.Command);
                break;
        }
    }

    // orig: ButtABReq_ (pccreate.c); its branch on a left click: none left or 18 already beeps
    private void Raise(int ability)
    {
        if (Points <= 0 || member.Abilities[ability] >= MostScore)
        {
            // orig: ButtABReq_ (pccreate.c); sfxHandle[22] when no point is left or the score is 18
            sounds?.Play(InterfaceSounds.Refuse);
            return;
        }
        // orig: ButtABReq_ (pccreate.c); sfxHandle[23] when a point is spent
        sounds?.Play(InterfaceSounds.Click);
        _added[ability]++;
        member.Abilities[ability]++;
        Points--;
    }

    // orig: ButtABReq_ (pccreate.c); its branch on a right click: only what this section added comes back
    private void Lower(int ability)
    {
        if (_added[ability] <= 0)
        {
            // orig: ButtABReq_ (pccreate.c); sfxHandle[22] when no point of this section is on the ability
            sounds?.Play(InterfaceSounds.Refuse);
            return;
        }
        // orig: ButtABReq_ (pccreate.c); sfxHandle[23] when a point is taken back
        sounds?.Play(InterfaceSounds.Click);
        _added[ability]--;
        member.Abilities[ability]--;
        Points++;
    }
}

/// <summary>
/// One skill to raise: the skills the member has, then those its role can train (at most 20, past which it scrolls); a click raises one by 100 points (125
/// with the trait 35) unless it is at level 12. With <c>confirm</c> the continue ball must then be pressed (result 1); without, the click ends the section
/// (1). The back ball gives 0 after a pick, -1 before.
/// </summary>
/// <param name="member">The member: its skill points change in place.</param>
/// <param name="confirm">The pick waits for the continue ball (the last pick of creation).</param>
/// <param name="tables">Which skills the role can train.</param>
/// <param name="layout">Where the skills are.</param>
/// <param name="sounds">Where the interface sounds go; none for a request without sound.</param>
/// <param name="rules">The game's rules (none: Classic): a mod's Quick Learner (LM-4).</param>
// orig: ChooseSkill_, ChooseSkillReq_ (pccreate.c); as the original behaves
// tests: NewGameTests, CreationReplayTests (the replay: screen trace hook 18), ScrolledSkillsTests
public sealed class SkillChoice(PartyMember member, bool confirm, CreationTables tables, ICreationLayout layout, SoundCues? sounds = null,
    RuleSets.GameRules? rules = null)
{
    private const int MostListed = 20, MostLevel = 12, Raise = 100, StudyBonus = 25, ModStudyBonus = 15;

    /// <summary>The ball's press.</summary>
    public CreationBall Ball { get; } = new(sounds);

    /// <summary>The points a pick adds to a skill: 100, and a Quick Learner's 25 more (with the rules' LM-4, Ludmeister's ChooseSkill_+0x656: 15).</summary>
    public int PickPoints => Raise + (!member.HasTrait(Trait.QuickLearner) ? 0 : rules?.IsOn(RuleSets.RuleSwitches.ModQuickLearnerFifteen) == true ? ModStudyBonus : StudyBonus);

    /// <summary>A skill was raised.</summary>
    public bool Picked { get; private set; }

    /// <summary>1 raised, 0 back after a pick, -1 back; valid once <see cref="Closed"/>.</summary>
    public int Result { get; private set; } = -1;

    /// <summary>The section has ended.</summary>
    public bool Closed { get; private set; }

    /// <summary>The layout as last built.</summary>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <summary>The list's scroll (past 20 skills).</summary>
    public ScrolledList Scroll { get; } = new(2);

    /// <summary>Called once a turn where the original's screen trace writes its line; null in a game.</summary>
    public Action? InputRead { get; set; }

    /// <summary>The skills listed: those with points first (by number), then the role's, from the last, up to 20 (no limit past 20 with points); by number.</summary>
    // orig: ChooseSkillReq_ (pccreate.c); as the original behaves; ours lists all past 20 with points (original-register 8.8)
    public IReadOnlyList<int> Listed()
    {
        // the skills with points by number, up to the limit; then the role's others from the last while the limit allows
        var skills = Enumerable.Range(1, PartyMember.SkillCount - 1);
        var had = skills.Where(s => member.SkillPoints[s] > 0).ToList();
        var most = had.Count > MostListed ? PartyMember.SkillCount : MostListed;
        var role = skills.Reverse().Where(s => member.SkillPoints[s] <= 0 && tables.CanTrain(s, member.ClassCode));
        return [.. had.Take(most).Concat(role).Take(most).Order()];
    }

    /// <summary>One turn: the fields built and the pointer read; the ball's press; a click on a skill raises it, on an arrow (or the wheel) scrolls a longer list.</summary>
    public void Turn(ScreenPointer pointer, int elapsedMs)
    {
        var skills = Listed();
        Scroll.CountDown(elapsedMs);
        Scroll.Move(pointer.Wheel, skills.Count);
        Layout = layout.Skills(skills, confirm && Picked, Scroll);
        var field = Layout.Field(Layout.FieldAt(pointer.X, pointer.Y));
        InputRead?.Invoke();
        if (Ball.Pressed != CreationCommand.None)
        {
            switch (Ball.Run(elapsedMs))
            {
                case CreationCommand.Continue:
                    Result = 1;
                    Closed = true;
                    break;
                case CreationCommand.Back:
                    Result = Picked ? 0 : -1;
                    Closed = true;
                    break;
            }
            return;
        }
        if (field is null || !pointer.Clicked)
        {
            return;
        }
        switch ((CreationCommand)field.Command)
        {
            case CreationCommand.Skill when !Picked:
                Pick(field.Argument);
                break;
            case CreationCommand.Back or CreationCommand.Continue:
                Ball.Press((CreationCommand)field.Command);
                break;
            case CreationCommand.Scroll:
                // orig: Journal_DoMouseFieldInput_ (journal.c); sfxHandle[23], the journal's arrows' sound, on our arrow (original-register 8.8)
                sounds?.Play(InterfaceSounds.Click);
                Scroll.Press(field.Argument, skills.Count);
                break;
        }
    }

    // orig: ChooseSkill_ (pccreate.c); its click on a skill: the level from the points (100, then half as many again for each), 12 the most
    private void Pick(int skill)
    {
        if (member.BaseSkillLevel(skill) >= MostLevel)
        {
            // orig: ChooseSkill_ (pccreate.c); sfxHandle[22] when the skill is at level 12
            sounds?.Play(InterfaceSounds.Refuse);
            return;
        }
        // orig: ChooseSkill_ (pccreate.c); sfxHandle[23] when a skill is raised
        sounds?.Play(InterfaceSounds.Click);
        Picked = true;
        member.SkillPoints[skill] += (short)PickPoints;
        if (!confirm)
        {
            Result = 1;
            Closed = true;
        }
    }
}

/// <summary>
/// One spell for the spellbook: the cover's books (the schools the role may open) open a school's page, whose unknown spells are listed; a click learns one
/// (its school's mana set), then the continue ball must be pressed (1). The back ball gives 0 after a pick (the spell stays learned), -1 before. A tab or a
/// right click in the page closes the book.
/// </summary>
/// <param name="member">The member: its spells and mana change in place.</param>
/// <param name="schools">For each school, how many of its levels the book offers (0: it does not open).</param>
/// <param name="index">The spells by school, level and slot.</param>
/// <param name="spells">The spell table's rows.</param>
/// <param name="spellName">A row's name.</param>
/// <param name="layout">Where the books and spells are.</param>
/// <param name="sounds">Where the interface sounds go; none for a request without sound.</param>
// orig: ChooseSpell_, ChooseSpellReq_ (pccreate.c), LearnSpell_ (pccreate.c); as the original behaves
// tests: NewGameTests, CreationReplayTests (the replay: screen trace hook 19)
public sealed class SpellChoice(PartyMember member, int[] schools, SpellIndex index, IReadOnlyList<SpellPlace> spells, Func<int, string> spellName,
    ICreationLayout layout, SoundCues? sounds = null)
{
    private const int FirstMana = 20, Spirituality = 2, PageLeft = 100, PageTop = 136, PageRight = 540, PageBottom = 374;

    /// <summary>The ball's press.</summary>
    public CreationBall Ball { get; } = new(sounds);

    /// <summary>The school whose page is open, -1 the cover.</summary>
    public int Open { get; private set; } = -1;

    /// <summary>The schools the role offers (<c>avail</c>: a school's book opens where its value is above 0): the circle greys the others.</summary>
    public IReadOnlyList<int> Schools => schools;

    /// <summary>A spell was learned.</summary>
    public bool Picked { get; private set; }

    /// <summary>The school under the pointer in the last turn (the circle's mask), -1 none.</summary>
    public int PointedSchool { get; private set; } = -1;

    /// <summary>The spell chosen or pointed at last (its row), -1 none.</summary>
    public int Selected { get; private set; } = -1;

    /// <summary>1 learned, 0 back after a pick, -1 back; valid once <see cref="Closed"/>.</summary>
    public int Result { get; private set; } = -1;

    /// <summary>The section has ended.</summary>
    public bool Closed { get; private set; }

    /// <summary>The layout as last built.</summary>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <summary>Called once a turn where the original's screen trace writes its line; null in a game.</summary>
    public Action? InputRead { get; set; }

    /// <summary>The open page's spells: by level (below the school's offered levels), then slot, those not known yet and the selected one (known: no field), as rows.</summary>
    // orig: ChooseSpellReq_ (pccreate.c); as the original behaves
    // orig: ChooseSpellReq_ (pccreate.c)
    // (the level loop's bound is the avail array's value, at the second address): only those not
    // known get a field
    public IReadOnlyList<(int Row, int Level, string Name, bool Field)> Page()
    {
        var page = new List<(int, int, string, bool)>();
        if (Open < 0)
        {
            return page;
        }
        for (var level = 0; level < schools[Open] && level < SpellIndex.Levels; level++)
        {
            var known = member.SpellsKnown[PartyMember.SpellWordsPerSchool * Open + level + 1];
            for (var slot = 0; slot < SpellIndex.Slots; slot++)
            {
                var row = index.Words[(Open * SpellIndex.Levels + level) * SpellIndex.Slots + slot];
                var isKnown = (known & 1u << slot) != 0;
                if (row != -1 && (row == Selected || !isKnown))
                {
                    page.Add((row, level, spellName(row), !isKnown));
                }
            }
        }
        return page;
    }

    /// <summary>One turn: the fields built and the pointer read; the ball's press; a book on the cover, a spell, a tab, the right button.</summary>
    // C: the school under the pointer is tested first, on any page: where there is one, the turn's fields are not looked at
    public void Turn(ScreenPointer pointer, int elapsedMs)
    {
        Layout = layout.Spells(Page(), Picked);
        var field = Layout.Field(Layout.FieldAt(pointer.X, pointer.Y));
        var school = PointedSchool = layout.SchoolAt(pointer);
        InputRead?.Invoke();
        if (Ball.Pressed != CreationCommand.None)
        {
            switch (Ball.Run(elapsedMs))
            {
                case CreationCommand.Continue:
                    Result = 1;
                    Closed = true;
                    break;
                case CreationCommand.Back:
                    Result = Picked ? 0 : -1;
                    Closed = true;
                    break;
            }
            return;
        }
        if (school != -1)
        {
            if (!Picked && schools[school] > 0 && pointer.Clicked)
            {
                // orig: ChooseSpell_ (pccreate.c); sfxHandle[42] when a school's book is opened
                sounds?.Play(InterfaceSounds.NextMember);
                Open = school;
            }
        }
        else if (field is not null && pointer.Clicked)
        {
            switch ((CreationCommand)field.Command)
            {
                case CreationCommand.Back or CreationCommand.Continue:
                    Ball.Press((CreationCommand)field.Command);
                    break;
                case CreationCommand.Spell when !Picked:
                    Learn(field.Argument);
                    break;
                case CreationCommand.Book when !Picked:
                    // orig: ChooseSpell_ (pccreate.c); sfxHandle[23] when the page's tab is pressed
                    sounds?.Play(InterfaceSounds.Click);
                    Open = -1;
                    break;
            }
        }
        if (pointer.RightClicked && !Picked && pointer.X is >= PageLeft and <= PageRight && pointer.Y is >= PageTop and <= PageBottom)
        {
            Open = -1;
        }
    }

    // orig: ChooseSpell_ (pccreate.c); its click on a spell: LearnSpell_, then the school's most mana: the spell's (at least 20) for a first spell, else
    // raised by the spirituality and at least the spell's; the mana filled to it (gPCStatusFlag 0: creation)
    private void Learn(int row)
    {
        // orig: ChooseSpell_ (pccreate.c); sfxHandle[44] when a spell is chosen
        sounds?.Play(InterfaceSounds.LearnSpell);
        Selected = row;
        var spell = spells[row];
        ItemUse.LearnSpell(member, spells, spell.Id);
        var school = spell.School;
        var most = member.MaxMana[school];
        int raised = most == 0 ? FirstMana : most + member.Abilities[Spirituality];
        member.MaxMana[school] = (short)(raised > spell.Mana ? raised : spell.Mana);
        member.Mana[school] = member.MaxMana[school];
        Picked = true;
    }
}
