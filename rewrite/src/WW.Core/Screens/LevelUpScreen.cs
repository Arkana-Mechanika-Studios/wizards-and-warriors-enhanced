using WW.Core.Characters;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.Sound;
using WW.Core.Text;

namespace WW.Core.Screens;

/// <summary>What the level-up's screen needs beside the member: creation's dialogs' tables and places, the spells, the strings, the sounds.</summary>
/// <param name="Layout">Creation's places (the abilities on the statistics page's rows, the skills on the skill book's).</param>
/// <param name="Tables">Which skills a role trains.</param>
/// <param name="Index">The spells by school, level and slot.</param>
/// <param name="Spells">The spells' places.</param>
/// <param name="SpellName">A spell's name by its row.</param>
/// <param name="Strings">The string table (pccrstr 2700 + n, splvlstr 1900 + n).</param>
/// <param name="Sounds">The interface's sounds.</param>
// new: the level-up screen's inputs
public sealed record LevelUpSetup(ICreationLayout Layout, CreationTables Tables, SpellIndex Index, IReadOnlyList<SpellPlace> Spells, Func<int, string> SpellName,
    StringTable Strings, SoundCues? Sounds);

/// <summary>The level-up's rules' tables and its screen's set-up, which the runner reads from creation's files.</summary>
/// <param name="Tables">The character tables (the levels' rules).</param>
/// <param name="Setup">The screen's set-up.</param>
/// <param name="Record">A member's whole record to rise (the walk's record keeps only some fields), null: the walk's own.</param>
// new: the walk's sheet's level-up inputs
public sealed record LevelUpRules(CharacterTables Tables, LevelUpSetup Setup, Func<int, PartyMember?>? Record = null);

/// <summary>
/// The level-up as a screen over the member's sheet: the steps of <see cref="LevelUp.Steps"/> played turn by turn, the text window's three lines
/// ("You Made 2nd Level!", the hit points' gain, the ability points), each shown a second; then creation's dialogs: the ability points on the statistics
/// page (no back ball), each skill pick on the skill page, the spells on the spell page; the info bar's line with each. The member's creature takes the
/// hit points' gain at once.
/// </summary>
// orig: PCLevelUp_, PCLevelUpBuild_, PCLevelUpDelay_ (pccreate.c); ButtABReq_(pc, 0), ChooseSkill_(pc, 0, last, prompt),
// ChooseSpell_(pc, 0, 51, gains) (pccreate.c); as the original behaves; tests: LevelUpScreenTests
public sealed class LevelUpScreen : ILevelUpSeams, ILevelSeams
{
    // pccrstr: the level-up's lines (2700 + n): 42/43 the hit points, 44/45 the level, 46/75 the ability points, 48/49 the skills to choose
    private const int GainHitPoint = 2742, GainHitPoints = 2743, MadeLevel = 2744, MadeHighLevel = 2745, GainAbilityPoints = 2746, GainAbilityPoint = 2775,
        PickSkill = 2748, PickSkills = 2749, Ordinals = 1900, HighLevel = 10;
    private const int ShowMs = 1000, ClearMs = 200, NetworkStatus = 1;

    private readonly int _member;
    private readonly PartyMember _record;
    private readonly Creature _creature;
    private readonly LevelUpSetup _setup;
    private readonly List<(int Ms, Action? Then)> _waits = [];
    private IEnumerator<LevelUpPause>? _steps;
    private int _picks;
    private int[] _gains = [];

    /// <summary>A level-up of a member of the world (its record and its creature).</summary>
    public LevelUpScreen(int member, PartyMember record, Creature creature, LevelUpSetup setup)
    {
        _member = member;
        _record = record;
        _creature = creature;
        _setup = setup;
    }

    /// <summary>The level-up's steps begin (the rules made over this screen as their seams).</summary>
    public void Start(LevelUp rules)
    {
        _steps = rules.Steps(_record, _member).GetEnumerator();
        Advance();
    }

    /// <summary>The member.</summary>
    public int Member => _member;

    /// <summary>The record the level-up runs on.</summary>
    public PartyMember Record => _record;

    /// <summary>The page under the screen: the statistics, the skill book or the spell book.</summary>
    public SheetBook Page { get; private set; } = SheetBook.Statistics;

    /// <summary>The text window's three lines.</summary>
    public string[] Lines { get; } = ["", "", ""];

    /// <summary>The ability points' dialog, while it runs.</summary>
    public AbilityPoints? Abilities { get; private set; }

    /// <summary>A skill pick's dialog, while it runs.</summary>
    public SkillChoice? Skill { get; private set; }

    /// <summary>The spells' dialog, while it runs.</summary>
    public SpellChoice? Spell { get; private set; }

    /// <summary>The prompt of the skill pick running ("Choose 1 Skill To Increase").</summary>
    public string SkillPrompt { get; private set; } = "";

    /// <summary>The level-up is over.</summary>
    public bool Done { get; private set; }

    /// <summary>The fields of this turn (the running dialog's, in creation's commands), none while the screen waits.</summary>
    public ScreenLayout Layout => (Abilities?.Layout ?? Skill?.Layout ?? Spell?.Layout) ?? ScreenLayout.Empty;

    /// <summary>One turn: a wait counted down (the world runs behind it), or the running dialog's turn; then the next step.</summary>
    // orig: PCLevelUpDelay_ (pccreate.c): g_frameMS counted off; ButtABReq_, ChooseSkill_, ChooseSpell_: one pass of their loops
    public void Turn(ScreenPointer pointer, int elapsedMs)
    {
        if (_waits.Count > 0)
        {
            var (ms, then) = _waits[0];
            if (ms > elapsedMs)
            {
                _waits[0] = (ms - elapsedMs, then);
                return;
            }
            _waits.RemoveAt(0);
            then?.Invoke();
            if (_waits.Count == 0 && Abilities is null && Skill is null && Spell is null)
            {
                Advance();
            }
            return;
        }
        if (Abilities is { } a)
        {
            a.Turn(pointer, elapsedMs);
            if (a.Closed)
            {
                Abilities = null;
                Clear();
                Advance();
            }
        }
        else if (Skill is { } s)
        {
            s.Turn(pointer, elapsedMs);
            if (s.Closed)
            {
                Clear();
                NextPick();
            }
        }
        else if (Spell is { } p)
        {
            p.Turn(pointer, elapsedMs);
            if (p.Closed)
            {
                Spell = null;
                Clear();
                Page = SheetBook.Statistics;
                Advance();
            }
        }
    }

    // the next step of the rules, or the end
    private void Advance()
    {
        if (_steps is null || !_steps.MoveNext())
        {
            Done = true;
            return;
        }
        switch (_steps.Current)
        {
            case LevelUpPause.Level:
            case LevelUpPause.HitPoints:
                _waits.Add((ShowMs, null));
                break;
            case LevelUpPause.Abilities:
                _waits.Add((ShowMs, () => { Clear(); Abilities = new AbilityPoints(_record, _points, new NoBackLayout(_setup.Layout), _setup.Sounds); }));
                break;
            case LevelUpPause.Skills:
                Page = SheetBook.Skills;
                NextPick();
                break;
            case LevelUpPause.Spells:
                Page = SheetBook.Spells;
                Spell = new SpellChoice(_record, _gains, _setup.Index, _setup.Spells, _setup.SpellName, new NoBackLayout(_setup.Layout), _setup.Sounds);
                break;
        }
    }

    // the next skill pick ("Choose n Skills To Increase", the last confirmed by the continue ball), or the next step
    // orig: PCLevelUp_ (pccreate.c); its do-while over v28 with ChooseSkill_(pc, 0, v28-- <= 1, prompt)
    private void NextPick()
    {
        if (_picks <= 0)
        {
            Skill = null;
            Page = SheetBook.Statistics;
            Advance();
            return;
        }
        SkillPrompt = CFormat.Sprintf(_setup.Strings.Text(_picks <= 1 ? PickSkill : PickSkills), _picks);
        Skill = new SkillChoice(_record, _picks <= 1, _setup.Tables, new NoBackLayout(_setup.Layout), _setup.Sounds);
        _picks--;
    }

    // ClearTextWindow_
    private void Clear() => Array.Fill(Lines, "");

    private int _points;

    // ---- ILevelUpSeams ----

    /// <inheritdoc/>
    // orig: ReversePolymorph_ (combat.c); C# (ShapeSheets.Leave)
    public void LeaveShape(PartyMember member, int form) => ShapeSheets.Leave(member, form);

    /// <inheritdoc/>
    // orig: ApplyPolymorph_ (combat.c); C# (ShapeSheets.Take)
    public void TakeShape(PartyMember member, int form) => ShapeSheets.Take(member, form);

    /// <inheritdoc/>
    public void Begin()
    {
    }

    /// <inheritdoc/>
    // orig: PCLevelUp_ (pccreate.c); ClearInfoBarLine_, ClearTextWindow_, PCLevelUpDelay_(200), then iMsg0 "You Made %s Level!" (pccrstr 44 with
    // splvlstr[level]; 45 with the number from the 10th)
    public void ShowLevel(PartyMember member, int level)
    {
        Clear();
        var made = level >= HighLevel ? CFormat.Sprintf(_setup.Strings.Text(MadeHighLevel), level)
            : CFormat.Sprintf(_setup.Strings.Text(MadeLevel), _setup.Strings.Text(Ordinals + level));
        _waits.Add((ClearMs, () => Lines[0] = made));
    }

    /// <inheritdoc/>
    public void ShowHitPoints(PartyMember member)
    {
    }

    /// <inheritdoc/>
    // orig: PCLevelUp_ (pccreate.c); iMsg2 "You Gain %d Ability Point" (pccrstr 75) or "Points" (46)
    public void ChooseAbilities(PartyMember member, int points)
    {
        _points = points;
        Lines[2] = CFormat.Sprintf(_setup.Strings.Text(points <= 1 ? GainAbilityPoint : GainAbilityPoints), points);
    }

    /// <inheritdoc/>
    public void ChooseSkills(PartyMember member, int picks) => _picks = picks;

    /// <inheritdoc/>
    public void ChooseSpells(PartyMember member, int[] gains) => _gains = gains;

    /// <inheritdoc/>
    public void Finish() => Clear();

    /// <inheritdoc/>
    public void End()
    {
    }

    /// <inheritdoc/>
    /// <remarks>The walk's creature keeps its own hit points (<see cref="SendHitPoints"/>); nothing else of the record is the creature's.</remarks>
    public void CopyToCreature(int member)
    {
    }

    // ---- ILevelSeams ----

    /// <inheritdoc/>
    /// <remarks>The world's sheet (<c>gPCStatusFlag</c> 1).</remarks>
    public int StatusFlag => NetworkStatus;

    /// <inheritdoc/>
    // orig: NetMsg_HPMAX_ (network.c); C#: single play's message taken at once: the record's most and the creature's most and hit points gain
    public void SendHitPoints(int member, int gain)
    {
        _record.MaxHitPoints += (short)gain;
        _creature.MaxHitPoints += (short)gain;
        _creature.HitPoints += (short)gain;
    }

    /// <inheritdoc/>
    // orig: GainHitPoints_ (pccreate.c); iMsg1 "You Gain %d HitPoint!" (pccrstr 42) or "HitPoints!" (43)
    public void HitPointsLine(int gain) => Lines[1] = CFormat.Sprintf(_setup.Strings.Text(gain <= 1 ? GainHitPoint : GainHitPoints), gain);

    // creation's places without the back ball
    // new: a filter over ICreationLayout: the level-up's dialogs are called with 0 (ButtABReq_(pc, 0), ChooseSkill_(pc, 0, ...))
    private sealed class NoBackLayout(ICreationLayout inner) : ICreationLayout
    {
        public ScreenLayout Pictures(CreationStage stage, int count) => inner.Pictures(stage, count);

        public ScreenLayout Abilities(bool done) => Without(inner.Abilities(done));

        public ScreenLayout Skills(IReadOnlyList<int> skills, bool done, ScrolledList scroll) => Without(inner.Skills(skills, done, scroll));

        public ScreenLayout Spells(IReadOnlyList<(int Row, int Level, string Name, bool Field)> spells, bool done) => Without(inner.Spells(spells, done));

        public int SchoolAt(ScreenPointer pointer) => inner.SchoolAt(pointer);

        private static ScreenLayout Without(ScreenLayout layout) => new([.. layout.Elements.Where(e => e.Command != (int)CreationCommand.Back)]);
    }
}
