using System.Globalization;
using WW.Core.Characters;
using WW.Core.RuleSets;
using WW.Core.Screens;
using WW.Core.Text;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>
/// What creation's screens show beside the layout: each choice's picture and name (a race's, sex's or likeness's portrait, a role's icon), the info bar's
/// line and the text window's help, for the choice under the pointer (its value "Command@left,top.hover" and ".help") and for none ("infobar", "help"),
/// from the original's string table. Read only, after the frame.
/// </summary>
// orig: ClanReq_ (pccreate.c), GenderReq_ (pccreate.c), FaceReq_ (pccreate.c), RoleReq_ (pccreate.c)
// orig: ButtPCReq_ (pccreate.c), ShowClanAbils_ (pccreate.c), ShowGenderAbils_ (pccreate.c)
// orig: ShowFaceAbils_ (pccreate.c), ShowRoleAbils_ (pccreate.c), ShowButtAbils_ (pccreate.c)
// orig: ChooseSkill_ (pccreate.c), ChooseSpell_ (pccreate.c)
// the pickers' pictures and names, ButtPCReq_'s lines and the show functions' texts (the creation spec's sections 1 to 6)
internal static class CreationHelp
{
    // D6STRING: abilstr 1100, clanstr 1300, rolestr 1400, gendstr 1500, skillstr 1800, sptypestr 2000, mfadjstr 2500, clanadjstr 2600 (two a race),
    // pccrstr 2700 + n, helprolestr 5500, helpabilstr 5600, helpskilstr 5700 (LoadStrings_'s loops)
    private const int Abilities = 1100, Races = 1300, Roles = 1400, Sexes = 1500, Skills = 1800, Schools = 2000, SexAdjustments = 2500, RaceAdjustments = 2600,
        RoleHelp = 5500, AbilityHelp = 5600, SkillHelp = 5700;

    // pccrstr: the info bar's lines (2700 + n)
    private const int ChooseAbility = 2712, ClickAbility = 2713, FirstSpell = 2715, SecondSpell = 2716, ChooseBook = 2730,
        AddSpell = 2731, ImproveSkill = 2733, ImproveSkillPercent = 2734, SkillAtMost = 2823, ChooseRoleOf = 2762, ChooseRaceOf = 2763, ChooseSexOf = 2764,
        ChooseThisLikeness = 2765, ChooseRole = 2766, ChooseRace = 2767, ChooseSex = 2768, ChooseLikeness = 2769, GoBack = 2770, BackToInn = 2771,
        GoOn = 2772, BackTag = 8000, ContinueTag = 8174, OpenBook = 2773, ContinueOrBack = 2774;

    /// <summary>The picture set of the role's large icons (<c>roleIcon</c>, <c>roleicon/ROLEBInn.BMP</c>).</summary>
    public const string RoleIcons = "roleicon";

    /// <summary>The picture set of the portraits (<c>rosterPicHead</c>, <c>portrait/PCHEADnn.BMP</c>).</summary>
    public const string Portraits = "portrait";

    // a skill's top level and its first level's points, the quick learner's share (SkillMeter_, ChooseSkill_)
    private const int TopSkillLevel = 12, FirstLevelPoints = 100;

    /// <summary>The values of creation's section now shown.</summary>
    public static void Add(PartyCreation creation, StringTable s, Dictionary<string, string> texts, Dictionary<string, IReadOnlyList<PanelPicture>> pictures,
        GameRules rules)
    {
        // the left box's member: its jewel, and once its role is chosen the role's disc and its armour (PCBox_: PCHead_, DrawPCShield_)
        var m = creation.Member;
        pictures["creation.jewel"] = [new("jewel", m.Group)];
        if (m.ClassCode != -1)
        {
            pictures["creation.role"] = [new("role", m.ClassCode)];
            texts["creation.armour"] = Number(m.ArmorClass);
        }
        switch (creation.Request)
        {
            case PictureChoice choice:
                Pictures(creation, choice, s, texts, pictures, rules);
                break;
            case AbilityPoints points:
                AbilityLines(points, s, texts);
                break;
            case SkillChoice skills:
                SkillLines(creation, skills, s, texts);
                break;
            case SpellChoice spells:
                SpellLines(creation.Member, creation.Stage == CreationStage.SecondSpell, spells, s, texts, pictures, Key);
                break;
        }
    }

    // the four pickers: each picture's portrait or icon in its frame and its name under it, its lines; the ball's line
    private static void Pictures(PartyCreation creation, PictureChoice choice, StringTable s, Dictionary<string, string> texts,
        Dictionary<string, IReadOnlyList<PanelPicture>> pictures, GameRules rules)
    {
        var m = creation.Member;
        var tables = creation.Tables;
        var (prompt, back) = creation.Stage switch
        {
            CreationStage.Race => (ChooseRace, BackToInn),
            CreationStage.Sex => (ChooseSex, GoBack),
            CreationStage.Likeness => (ChooseLikeness, GoBack),
            _ => (ChooseRole, GoBack),
        };
        texts[InfoBar] = s.Text(prompt);
        foreach (var e in choice.Layout.Elements)
        {
            var key = Key(e);
            if (e.Command == (int)CreationCommand.Back)
            {
                texts[key + Hover] = s.Text(back);
                texts[key + Tag] = s.Text(BackTag);
                continue;
            }
            if (e.Command != (int)CreationCommand.Picture)
            {
                continue;
            }
            var k = e.Argument;
            // the race's picture is ClanPicHead_'s portrait (0, 18, 24, 31, 37, 45, 46, 43, 47, 48: each race's first male likeness), the sex's
            // GenderPicHead_'s (the race and sex's first likeness), a likeness its own; a role's its large icon
            var (set, number) = creation.Stage switch
            {
                CreationStage.Race => (Portraits, tables.LikenessFirst[k * 2]),
                CreationStage.Sex => (Portraits, tables.LikenessFirst[(m.Race * 2) + k]),
                CreationStage.Likeness => (Portraits, tables.LikenessFirst[(m.Race * 2) + m.Sex] + k),
                _ => (RoleIcons, (int)(short)k),
            };
            pictures[$"{nameof(CreationCommand.Picture)}:{Number(k)}"] = [new(set, number)];
            switch (creation.Stage)
            {
                case CreationStage.Race:
                    texts[key + Name] = s.Text(Races + k);
                    texts[key + Hover] = Format(s.Text(ChooseRaceOf), s.Text(Races + k));
                    texts[key + Help] = $"{s.Text(Races + k)}~{s.Text(RaceAdjustments + (2 * k))}~{s.Text(RaceAdjustments + (2 * k) + 1)}";
                    break;
                case CreationStage.Sex:
                    texts[key + Name] = s.Text(Sexes + k);
                    texts[key + Hover] = Format(s.Text(ChooseSexOf), s.Text(Sexes + k));
                    texts[key + Help] = $"{s.Text(Sexes + k)}~{s.Text(SexAdjustments + k)}";
                    break;
                case CreationStage.Likeness:
                    texts[key + Hover] = s.Text(ChooseThisLikeness);
                    break;
                default:
                    texts[key + Name] = s.Text(Roles + k);
                    texts[key + Hover] = Format(s.Text(ChooseRoleOf), s.Text(Roles + k));
                    texts[key + Help] = RoleHelpText(k, s, rules);
                    break;
            }
        }
    }

    /// <summary>
    /// A role's help on the role picker: the game's text (helprolestr, string 5500 + role); in Fixed (8.14) the Warlock's names the two schools its
    /// guild trains (Moon and Fiend, as the manual says) instead of "magic spells of all the different varieties".
    /// </summary>
    // orig: ShowRoleAbils_ (pccreate.c); the Warlock's schools: _skilltable (role 11 trains Moon's and Fiend's skills only)
    internal static string RoleHelpText(int role, StringTable s, GameRules rules) =>
        role == Warlock && rules.IsOn(RuleSwitches.WarlockClassText) ? WarlockHelpFixed : s.Text(RoleHelp + role);

    // the Warlock's role number (rolestr 1411) and its Fixed help, written in the game's other role texts' style (5501 the Wizard's, 5506 the Samurai's)
    private const int Warlock = 11;
    internal const string WarlockHelpFixed = "The Warlock is the mightiest sorcerer of all, able to acquire magic spells of the Moon and Fiend varieties";

    /// <summary>
    /// Our texts here by key (the table of our words, <c>WW.Runner.Menus.MenuTexts</c>; a pack's <c>ww:rules.warlockClassText</c>): the Warlock's Fixed help,
    /// which the drawing recognises by its English as it recognises the game's own texts.
    /// </summary>
    internal static IEnumerable<(string Key, string English)> Texts() => [("rules.warlockClassText", WarlockHelpFixed)];

    // the abilities' page: the points left, an ability's line and help; its marks: "+" on an ability raised in this section, the arrows on the one pointed
    // at (PCDrawAbil_: _lptabil 0x1E and _rptabil 0x1F in font 6, the "+" in its place once raised)
    private static void AbilityLines(AbilityPoints points, StringTable s, Dictionary<string, string> texts)
    {
        texts[InfoBar] = points.Points == 0 ? s.Text(ContinueOrBack) : Format(s.Text(ChooseAbility), points.Points);
        foreach (var e in points.Layout.Elements)
        {
            var key = Key(e);
            BallLine(e, key, s, texts);
            if (e.Command != (int)CreationCommand.Ability)
            {
                continue;
            }
            MoveNumber(texts, e.Argument, key);
            var raised = points.Added[e.Argument] > 0;
            texts[key + ".raised"] = raised ? "+" : "";
            texts[key + ".left"] = raised ? "" : "\u001e";
            texts[key + ".right"] = "\u001f";
            if (points.Points > 0)
            {
                texts[key + Hover] = Format(s.Text(ClickAbility), s.Text(Abilities + e.Argument), points.Points);
                texts[key + Help] = s.Text(AbilityHelp + e.Argument);
            }
        }
    }

    /// <summary>
    /// The ability's number moved from the sheet's place to its row's (<c>KEY.value</c>), where the original draws it: centred on the marker's column + 97,
    /// between the "+" or left arrow and the right arrow.
    /// </summary>
    // orig: PCDrawAbil_ (pccreate.c): Text_FGSTR_(6, number, marker x + 100 - width / 2 - 3, AbilX y - 4, 15)
    internal static void MoveNumber(Dictionary<string, string> texts, int ability, string key)
    {
        if (texts.Remove("ability." + ability.ToString(System.Globalization.CultureInfo.InvariantCulture), out var number))
        {
            texts[key + ".value"] = number;
        }
    }

    // the skills' page: the prompt (how many are left to choose), a skill's line (the level it would reach, or the share of the way there) and help
    private static void SkillLines(PartyCreation creation, SkillChoice skills, StringTable s, Dictionary<string, string> texts)
    {
        var m = creation.Member;
        texts[InfoBar] = skills.Picked ? s.Text(ContinueOrBack) : creation.SkillPrompt;
        foreach (var e in skills.Layout.Elements)
        {
            var key = Key(e);
            BallLine(e, key, s, texts);
            // orig: ChooseSkill_ (pccreate.c); once a skill is picked the skills' fields are ignored: no line, no help, the prompt stays
            if (e.Command != (int)CreationCommand.Skill || skills.Picked)
            {
                continue;
            }
            var skill = (Skill)e.Argument;
            var name = s.Text(Skills + e.Argument);
            var level = m.SkillLevel(skill);
            if (level >= TopSkillLevel)
            {
                texts[key + Hover] = Format(s.Text(SkillAtMost), name);
                continue;
            }
            // the points between this level and the next, the share already made and what a pick adds (SkillChoice.PickPoints)
            var (from, to) = (LevelPoints(level), LevelPoints(level + 1));
            var span = to - from;
            var share = ((m.SkillPoints[e.Argument] - from) * 100 / span) + (skills.PickPoints * 100 / span);
            texts[key + Hover] = share >= 100 ? Format(s.Text(ImproveSkill), name, level + 1) : Format(s.Text(ImproveSkillPercent), name, level + 1, share, '%');
            texts[key + Help] = s.Text(SkillHelp + e.Argument);
        }
    }

    // the points a skill's level needs from none: 100, then each step half as many again as the one before
    private static int LevelPoints(int level)
    {
        var (total, step) = (0, FirstLevelPoints);
        for (var i = 0; i < level; i++)
        {
            total += step;
            step = 3 * step / 2;
        }
        return total;
    }

    /// <summary>
    /// The spells' book of a choice of spells (creation's, the level-up's): the circle and the cover or the open school's page (its header, the school's mana,
    /// a header over each level's spells); the prompt (the cover's, then the spell's), a spell's line, each element named by <paramref name="key"/>.
    /// </summary>
    // orig: ChooseSpellReq_ (pccreate.c)
    internal static void SpellLines(PartyMember m, bool second, SpellChoice spells, StringTable s, Dictionary<string, string> texts,
        Dictionary<string, IReadOnlyList<PanelPicture>> pictures, Func<ScreenElement, string> key)
    {
        SpellPageValues.Add(m, spells.Open, school => spells.Schools[school] > 0, pictures);
        texts[InfoBar] = spells.Picked ? s.Text(ContinueOrBack) : spells.Open < 0 ? s.Text(OpenBook)
            : s.Text(second ? SecondSpell : FirstSpell);
        SpellPageValues.AddOpen(m, spells.Open, spells.Page().Select(p => (int)p.Level), s, texts);
        if (spells.PointedSchool >= 0 && !spells.Picked && spells.Schools[spells.PointedSchool] > 0)
        {
            // orig: ChooseSpell_ (pccreate.c); a school offered under the pointer (SpellMaskField_), on any page, until a spell is picked
            texts[InfoBar] = Format(s.Text(ChooseBook), s.Text(Schools + spells.PointedSchool));
        }
        foreach (var e in spells.Layout.Elements)
        {
            BallLine(e, key(e), s, texts);
            if (e.Command == (int)CreationCommand.Spell && e.Text.Length > 0)
            {
                texts[key(e) + Hover] = Format(s.Text(AddSpell), e.Text);
            }
        }
        for (var school = 0; school < SchoolCount; school++)
        {
            texts[$"school.{Number(school)}{Hover}"] = Format(s.Text(ChooseBook), s.Text(Schools + school));
        }
    }

    private const int SchoolCount = 6;

    // the balls' lines and tags: back to the section before, on to the next (bopstr[0] GO BACK, bopstr[174] CONTINUE: string 8000 + n)
    private static void BallLine(ScreenElement e, string key, StringTable s, Dictionary<string, string> texts)
    {
        if (e.Command == (int)CreationCommand.Back)
        {
            texts[key + Hover] = s.Text(GoBack);
            texts[key + Tag] = s.Text(BackTag);
        }
        else if (e.Command == (int)CreationCommand.Continue)
        {
            texts[key + Hover] = s.Text(GoOn);
            texts[key + Tag] = s.Text(ContinueTag);
        }
    }

    /// <summary>The value names: the info bar's line for no element, an element's line, its help, the name under its picture.</summary>
    public const string InfoBar = "infobar", Hover = ".hover", Help = ".help", Name = ".name", Tag = ".tag";

    // an element's name among the values (the painter's: its command and place)
    private static string Key(ScreenElement e) =>
        $"{(CreationCommand)e.Command}@{Number(e.Area.Left)},{Number(e.Area.Top)}";

    private static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);

    private static string Format(string format, params object[] args) => ScreenValues.Format(format, args);
}
