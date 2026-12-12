using WW.Core.Creatures;
using WW.Core.Items;

namespace WW.Core.Characters;

/// <summary>The character tables the advancement rules read, from the EXE (WW.Content's <c>CharacterExeTables</c>).</summary>
/// <param name="FirstLevel">Per class (<c>expBase</c>): the experience of the second level.</param>
/// <param name="Growth">Per class: each further level's step is the last times this ...</param>
/// <param name="GrowthDivisor">... divided by this.</param>
/// <param name="HitDie">Per class (<c>CharHD</c>): the sides of a level's hit die.</param>
/// <param name="ConstitutionDivisor">Per class: a constitution above 6 adds itself divided by this to the first level's hit points.</param>
/// <param name="ClanResistances">Per race (<c>ClanResist</c>): 16 resistances.</param>
/// <param name="RoleMinimums">Per role (<c>roleMinAbil</c>): the least of each of the 8 abilities.</param>
/// <param name="SchoolAbility">Per school: the ability that feeds its spell points.</param>
/// <param name="TraitPrices">Per trait (<c>epowerPrice</c>): what a guild asks to teach it.</param>
// orig: _expBase, _roleMinAbil, _CharHD, _ClanResist (pccreate.c)
// orig: _epowerPrice (towntmpl.c); the schools' abilities
public sealed record CharacterTables(int[] FirstLevel, int[] Growth, int[] GrowthDivisor, int[] HitDie, int[] ConstitutionDivisor, short[][] ClanResistances,
    byte[][] RoleMinimums, short[] SchoolAbility, int[] TraitPrices);

/// <summary>A member's spells by school, level and slot as the spellbook lists them (<c>gSpellIndex</c>): -1 where no spell is.</summary>
// orig: SpellCount_ (pccreate.c); its table, 6 schools of 7 levels of 32 words
// The table is the one InitSpells_ builds from the spell table (not ported: the composition builds it from the rows)
public sealed class SpellIndex
{
    /// <summary>The schools, levels and slots.</summary>
    public const int Schools = 6, Levels = 7, Slots = 32;

    /// <summary>The words, school-major.</summary>
    public short[] Words { get; } = Enumerable.Repeat((short)-1, Schools * Levels * Slots).ToArray();

    /// <summary>The index of a spell table: each row at its school, level and slot (the sheet's and party creation's one copy).</summary>
    // orig: InitSpells_ (not ported: built from the rows, as WalkSheet builds it)
    public static SpellIndex Of(IReadOnlyList<Items.SpellPlace> places)
    {
        var index = new SpellIndex();
        for (var row = 0; row < places.Count; row++)
        {
            var p = places[row];
            if (p.School is >= 0 and < Schools && p.Level is >= 1 and <= Levels && p.Slot is >= 1 and <= Slots)
            {
                index.Words[(p.School * Levels + p.Level - 1) * Slots + p.Slot - 1] = (short)row;
            }
        }
        return index;
    }

    /// <summary>Whether a spell is at a school's level (0-based) and slot (0-based).</summary>
    public bool Exists(int school, int level, int slot) => Words[(school * Levels + level) * Slots + slot] != -1;
}

/// <summary>What gaining hit points calls that is not the rules'.</summary>
// new: the seams of the level rules, by the original callee each stands for
public interface ILevelSeams
{
    /// <summary>The status screen's mode (<c>gPCStatusFlag</c>): 1 the network's sheet (the hit points go by message).</summary>
    int StatusFlag { get; }

    /// <summary>The hit points gained are sent, and the machine waits for the answer.</summary>
    // orig: NetMsg_HPMAX_, WaitForNetAckno_, _gLocalAckno seam: the network
    void SendHitPoints(int member, int gain);

    /// <summary>The gain's line.</summary>
    // orig: sprintf_, DisplayTextAlign3_ seam: the screen
    void HitPointsLine(int gain);
}

/// <summary>
/// A member's levels: which level its experience reaches and what the next takes, the skill points a level needs, its hit points rolled and gained, its
/// spell levels per school, the spells it knows, its ramp time and resistances, its clan's and role's traits, and the roles its abilities allow.
/// </summary>
// orig: CurrentPCLevel_, RequiredSkillForLevel_, SkillAtLevel_, RollHpMax_, GainHitPoints_ (pccreate.c)
// orig: SpellLevelTest_, SpellLevelGain_, SpellCount_, InitSpellAvail_, HasSpell_
// orig: ForgetSpell_ (pccreate.c)
// orig: SetRampUp_, SetClanResist_, GetPCClanTrait_, GetPCRoleTrait_, RoleQualify_ (pccreate.c)
// orig: TakePCTrait_ (pcskill.c)
// as the original behaves; tests: WW.FunctionTests CharacterAdapters
public sealed class Levels(CharacterTables tables, IReadOnlyList<SpellPlace> spells, SpellIndex index, CreatureTable table, GameRandom random, ILevelSeams seams)
{
    private const int StepCap = 250000, MostSpellLevel = 7, FirstSpellSkill = 12, Schools = 6, Roles = 15, Abilities = 8;
    private const int Constitution = 5, StatusNetwork = 1;
    private const short ClassAllSchools = 13, ClassAllSchools2 = 11;
    private const int MostPracticedSkills = 20, MostSkillLevel = 12;
    private const int ManaAbility = 2, QualifiedRoles = 12;

    /// <summary>The rules in play (<see cref="RuleSets.GameRules.Classic"/> unless the game sets them): a mod's spell levels (LM-1).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>
    /// The level the member's experience reaches (from 1; each step the last times the class's growth, at most 250,000), or its own level when
    /// <paramref name="capAtOwn"/> and it reaches that; the experience the next level takes is stored (+0x114).
    /// </summary>
    // orig: CurrentPCLevel_ (pccreate.c); as the original behaves; C: the step is multiplied then divided (signed, 32 bits); the table is by class
    // ([+0x1A] >> 16 is the word at +0x1C: items part 2's function test found the first port indexed it by race)
    public int ReachedLevel(PartyMember member, bool capAtOwn)
    {
        var cls = member.ClassCode;
        var need = tables.FirstLevel[cls];
        var step = need;
        var level = 1;
        while (member.Experience >= need)
        {
            if (capAtOwn && level == member.Level)
            {
                member.NextLevelExperience = need;
                return member.Level;
            }
            step = step * tables.Growth[cls] / tables.GrowthDivisor[cls];
            level++;
            if (step > StepCap)
            {
                step = StepCap;
            }
            need += step;
        }
        member.NextLevelExperience = need;
        return level;
    }

    /// <summary>The skill points a level takes in all: 100, then each level half as many again as the last (150, 225, 337 ...).</summary>
    // orig: RequiredSkillForLevel_ (pccreate.c), SkillAtLevel_ (pccreate.c)
    // as the original behaves: the same loop twice (the second takes one more argument it does not read)
    public static int PointsForLevel(int level)
    {
        int step = 100, points = 0;
        for (var i = 0; i < level; i++)
        {
            points += step;
            step = 3 * step / 2;
        }
        return points;
    }

    /// <summary>
    /// The most hit points rolled for the member: the first level half the class's die plus a draw on the other half, plus 6, with its size and constitution;
    /// then the class's die for each further level (with the constitution's draw), at least 1 each; the races 1, 4 and 8 lose one per level; at least 3.
    /// </summary>
    // orig: RollHpMax_ (pccreate.c); as the original behaves; C: every division is signed toward 0; the hit die and the divisor are by class ([+0x1A] >> 16;
    // items part 2's function test found the first port indexed them by race), the weak races by race (the word at +0x1A)
    public int RollHitPoints(PartyMember member)
    {
        var die = tables.HitDie[member.ClassCode];
        var half = die / 2;
        var hp = random.Next(die - half) + 1 + half + 5;
        if (member.BodySize > 175)
        {
            hp += (member.BodySize - 175) / 40;
        }
        else if (member.BodySize < 125)
        {
            hp -= (125 - member.BodySize) / 40;
        }
        var con = member.Abilities[Constitution];
        if (con > 6)
        {
            hp += con / tables.ConstitutionDivisor[member.ClassCode];
        }
        else if (con < 6)
        {
            hp -= (6 - con) / 2;
        }
        if (WeakRace(member))
        {
            hp--;
        }
        if (hp < 3)
        {
            hp = 3;
        }
        for (var level = 2; level <= member.Level; level++)
        {
            var gain = random.Next(tables.HitDie[member.ClassCode]) + 1;
            gain = member.Abilities[Constitution] < 6 ? gain - random.Next(6 - member.Abilities[Constitution]) : gain + random.Next(member.Abilities[Constitution] / 6);
            if (WeakRace(member))
            {
                gain--;
            }
            hp += gain < 1 ? 1 : gain;
        }
        return hp;
    }

    private static bool WeakRace(PartyMember m) => m.Race is 1 or 4 or 8;

    /// <summary>
    /// The member gains hit points: what a new roll exceeds its most by, at least 1, added to its most and (when above 0) to its hit points, or sent on the
    /// network's status screen; the line.
    /// </summary>
    // orig: GainHitPoints_ (pccreate.c); as the original behaves; C: +0xF8 is the most, +0xF6 the hit points (words; the C#'s one copy of +0xF6 is the
    // member's creature's MemberHitPoints, as the fight and the turns keep it)
    public void GainHitPoints(PartyMember member, int memberNumber)
    {
        var gain = RollHitPoints(member) - member.MaxHitPoints;
        if (gain < 1)
        {
            gain = 1;
        }
        if (seams.StatusFlag == StatusNetwork)
        {
            seams.SendHitPoints(memberNumber, gain);
        }
        else
        {
            member.MaxHitPoints += (short)gain;
            var c = table[memberNumber];
            if (c.MemberHitPoints > 0)
            {
                c.MemberHitPoints += (short)gain;
            }
        }
        seams.HitPointsLine(gain);
    }

    /// <summary>The spell level the member may cast in a school: its skill level (skill 12 + school), 0 outside its class's schools, at most 7 and its own level.</summary>
    // orig: SpellLevelTest_ (pccreate.c); as the original behaves
    public int SpellLevel(PartyMember member, int school)
    {
        var level = member.SkillLevel((Skill)(FirstSpellSkill + school));
        if (!ClassSchool(member.ClassCode, school))
        {
            level = 0;
        }
        return Math.Min(Math.Min(level, MostSpellLevel), member.Level);
    }

    // the class's schools: 13 and 11 all; school 0: 14, 9, 7, 2; 1: 6, 1; 2: 12, 10, 5; 3: 4, 2; 4: 14, 1; 5: 12
    private static bool ClassSchool(short cls, int school) => cls is ClassAllSchools or ClassAllSchools2 || school switch
    {
        0 => cls is 14 or 9 or 7 or 2,
        1 => cls is 6 or 1,
        2 => cls is 12 or 10 or 5,
        3 => cls is 4 or 2,
        4 => cls is 14 or 1,
        5 => cls == 12,
        _ => true,
    };

    /// <summary>
    /// At a new level, per school the member has skill or spells in: the spell level it may now learn (its skill level, at least 1, halved outside its
    /// class's schools, at most 7 and its level; 0 when no spell is left to learn there); a school of its class still short of spells gains spell points
    /// (the school's ability times its level, a quarter more with spell study) while it practises fewer than 20 skills or already has points; its mana
    /// grows by its ability 2 while below ten times that ability plus its level. The number of schools with something to learn.
    /// </summary>
    // orig: SpellLevelGain_ (pccreate.c); as the original behaves; C: the halvings are signed toward 0; the product of two words is stored as a word
    public int SpellGains(PartyMember member, int[] gains)
    {
        var practised = Enumerable.Range(1, PartyMember.SkillCount - 1).Count(s => member.SkillPoints[s] > 0);
        var schools = 0;
        for (var s = 0; s < Schools; s++)
        {
            var skill = member.SkillLevel((Skill)(FirstSpellSkill + s));
            var known = SpellCount(member, s, MostSpellLevel, false);
            if (skill > 0 || known != 0)
            {
                gains[s] = skill < 1 ? 1 : skill;
                var ofClass = ClassSchool(member.ClassCode, s);
                if (!ofClass)
                {
                    // a mod's spell level "skill less 2" (Ludmeister's: the five halvings made two decrements); below 1 the spell count is 0 and the gain 0,
                    // and in Fixed a level below 0 is 0 at once (LM-1b)
                    gains[s] = GameRules.ModRules.SpellLevel == RuleSets.SpellLevelRule.SkillLessTwo ? gains[s] - 2 : gains[s] / 2;
                    if (gains[s] < 0 && GameRules.IsOn(RuleSets.RuleSwitches.ModSpellLevelFloor))
                    {
                        gains[s] = 0;
                    }
                }
                gains[s] = Math.Min(Math.Min(gains[s], MostSpellLevel), member.Level);
                var points = member.SkillPoints[FirstSpellSkill + s];
                if (ofClass && member.BaseSkillLevel(FirstSpellSkill + s) < MostSkillLevel && skill < known && (practised < MostPracticedSkills || points > 0))
                {
                    if (points == 0)
                    {
                        practised++;
                    }
                    var ability = member.Abilities[tables.SchoolAbility[s]];
                    member.SkillPoints[FirstSpellSkill + s] = (short)(points + ability * member.Level);
                    if (member.HasTrait(Trait.QuickLearner))
                    {
                        member.SkillPoints[FirstSpellSkill + s] += (short)(member.Level * ability / 4);
                    }
                }
                if (member.MaxMana[s] > 0 && member.MaxMana[s] < 10 * (member.Level + member.Abilities[ManaAbility]))
                {
                    member.Mana[s] += member.Abilities[ManaAbility];
                    member.MaxMana[s] += member.Abilities[ManaAbility];
                }
            }
            if (SpellCount(member, s, gains[s], true) <= 0)
            {
                gains[s] = 0;
            }
            if (gains[s] != 0)
            {
                schools++;
            }
        }
        return schools;
    }

    /// <summary>The member's spells of a school's first levels: those it knows, or (with <paramref name="unknown"/>) those the spellbook has that it does not know.</summary>
    // orig: SpellCount_ (pccreate.c); as the original behaves; C: level L's word is the spells known at 7 * school + L + 1 (the word before is never read)
    public int SpellCount(PartyMember member, int school, int levels, bool unknown)
    {
        var count = 0;
        for (var level = 0; level < MostSpellLevel && level < levels; level++)
        {
            var word = member.SpellsKnown[PartyMember.SpellWordsPerSchool * school + level + 1];
            for (var bit = 0; bit < SpellIndex.Slots; bit++)
            {
                var knows = (word & (1u << bit)) != 0;
                if (unknown ? index.Exists(school, level, bit) && !knows : knows)
                {
                    count++;
                }
            }
        }
        return count;
    }

    /// <summary>A new member's two schools that have first-level spells start with spell points: 100 plus three abilities. How many schools started.</summary>
    // orig: InitSpellAvail_ (pccreate.c); as the original behaves
    public int StartSchools(PartyMember member, int first, int second, int abilityA, int abilityB, int abilityC)
    {
        var a = SpellCount(member, first, 1, false);
        var b = SpellCount(member, second, 1, false);
        var started = 0;
        var points = (short)(member.Abilities[abilityC] + member.Abilities[abilityB] + member.Abilities[abilityA] + 100);
        if (a != 0)
        {
            started = 1;
            member.SkillPoints[FirstSpellSkill + first] = points;
        }
        if (b != 0)
        {
            started++;
            member.SkillPoints[FirstSpellSkill + second] = points;
        }
        return started;
    }

    /// <summary>Whether the member knows a spell by its id (false for an id not in the table).</summary>
    // orig: HasSpell_ (pccreate.c); as the original behaves; C: the word is 7 * school + level, the bit the slot less 1
    public bool Knows(PartyMember member, int id) => Row(id) is { } p && (member.SpellsKnown[Word(p)] & (1u << (p.Slot - 1))) != 0;

    /// <summary>The member forgets a spell by its id (nothing for an id not in the table).</summary>
    // orig: ForgetSpell_ (pccreate.c); as the original behaves
    public void Forget(PartyMember member, int id)
    {
        if (Row(id) is { } p)
        {
            member.SpellsKnown[Word(p)] &= ~(1u << (p.Slot - 1));
        }
    }

    private SpellPlace? Row(int id)
    {
        foreach (var p in spells)
        {
            if (p.Id == id)
            {
                return p;
            }
        }
        return null;
    }

    private static int Word(SpellPlace p) => p.School * PartyMember.SpellWordsPerSchool + p.Level;

    /// <summary>
    /// The member's ramp time (+0x12C): the average over its roles with a level (its own counts its level, at least 1; at most 12) of each role's base less
    /// its level times the role's step, less a dexterity term; at least 500.
    /// </summary>
    // orig: SetRampUp_ (pccreate.c); as the original behaves; C: the ability term is 100 * (ability 4 / 3 - 3), raised by its averaged share when above 0; all
    // divisions signed ([+0x24] >> 16 is ability 4 at +0x26: items part 2's function test found the first port read ability 3)
    public static void SetRampTime(PartyMember member)
    {
        var dex = 100 * (member.Abilities[4] / 3 - 3);
        int bases = 0, steps = 0, shares = 0, roles = 0;
        for (var r = 0; r < Roles; r++)
        {
            var level = r == member.ClassCode ? (member.Level < 1 ? 1 : member.Level) : member.RoleLevels[r];
            if (level <= 0)
            {
                continue;
            }
            level = Math.Min(level, 12);
            var (step, roleBase) = RampOfRole(r);
            bases += roleBase;
            steps += step * level;
            shares += dex * level / 12;
            roles++;
        }
        if (roles != 0)
        {
            bases /= roles;
            steps /= roles;
            shares /= roles;
        }
        if (dex > 0)
        {
            dex += shares;
        }
        var ramp = bases - dex - steps;
        member.RampTime = ramp < 500 ? 500 : ramp;
    }

    // SetRampUp_'s switch (its jump table): per role, the step per level and the base
    private static (int Step, int Base) RampOfRole(int role) => role switch
    {
        0 => (45, 2600), 1 => (35, 2900), 2 => (35, 2800), 3 => (55, 2200), 4 => (50, 2300), 5 => (40, 2700), 6 => (60, 2000), 7 => (50, 2400),
        8 => (45, 2500), 9 => (70, 1800), 10 => (65, 1900), 11 => (30, 3000), 12 => (75, 1700), 13 => (80, 1600), _ => (55, 2100),
    };

    /// <summary>The member's resistances before items: its race's, each raised by its level in every role (at most 15).</summary>
    // orig: SetClanResist_ (pccreate.c); as the original behaves
    public void SetClanResistances(PartyMember member)
    {
        var level = Math.Min(CharacterSheet.ClassLevel(member, 0), 15);
        for (var i = 0; i < PartyMember.ResistanceCount; i++)
        {
            member.BaseResistances[i] = (short)(tables.ClanResistances[member.Race][i] + level);
        }
    }

    /// <summary>The trait the member's race gives, -1 none.</summary>
    // orig: GetPCClanTrait_ (pccreate.c); as the original behaves
    public static int ClanTrait(PartyMember member) => member.Race switch
    {
        0 => 64, 1 => 35, 2 => 0, 3 => 52, 4 => 26, 5 => 14, 6 => 51, 7 => 48, 8 => 53, 9 => 20,
        _ => -1,
    };

    /// <summary>The trait the member's role gives (roles 4 to 14), -1 none.</summary>
    // orig: GetPCRoleTrait_ (pccreate.c); as the original behaves
    public static int RoleTrait(PartyMember member) => member.ClassCode switch
    {
        4 => 7, 5 => 65, 6 => 9, 7 => 10, 8 => 3, 9 => 39, 10 => 61, 11 => 28, 12 => 15, 13 => 21, 14 => 38,
        _ => -1,
    };

    /// <summary>A trait is taken away.</summary>
    // orig: TakePCTrait_ (pcskill.c); as the original behaves; C: the trait is unsigned (shr)
    public static void TakeTrait(PartyMember member, int trait) => member.TraitWords[(uint)trait >> 5] &= ~(1u << (trait & 31));

    /// <summary>For each of the first 12 roles still offered (not 0): what each ability falls short of the role's least, and the role marked 2 when any does.</summary>
    // orig: RoleQualify_ (pccreate.c); as the original behaves: the loop ends at the 12th entry, so roles 12 to 14 are never qualified (no guild offers them;
    // items part 2's function test found the first port looped 15)
    public void QualifyRoles(PartyMember member, int[] offered, int[][] shortfall)
    {
        for (var r = 0; r < QualifiedRoles; r++)
        {
            if (offered[r] == 0)
            {
                continue;
            }
            for (var a = 0; a < Abilities; a++)
            {
                var d = tables.RoleMinimums[r][a] - member.Abilities[a];
                shortfall[r][a] = d > 0 ? d : 0;
                if (d > 0)
                {
                    offered[r] = 2;
                }
            }
        }
    }
}
