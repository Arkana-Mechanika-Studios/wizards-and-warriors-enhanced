using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Composition;

namespace WW.Core.Characters;

/// <summary>Party creation's tables, by race (0 to 9), sex (0, 1), role (0 to 14) and ability (0 to 7).</summary>
/// <param name="Heights">The height of each race and sex, feet times 100 plus inches, before the abilities.</param>
/// <param name="Weights">The weight in pounds of each race and sex, before the abilities.</param>
/// <param name="AbilityRanks">For each role, the ability each roll goes to, best roll first ([role * 8 + rank]).</param>
/// <param name="RaceBonus">The race's bonus to each ability ([race * 8 + ability]).</param>
/// <param name="SexBonus">The sex's bonus to each ability ([sex * 8 + ability]).</param>
/// <param name="LikenessFirst">The first portrait of each race and sex ([race * 2 + sex]).</param>
/// <param name="LikenessCount">How many portraits each race and sex has to choose from.</param>
/// <param name="RoleSkills">Whether a role can train a skill ([skill * 15 + role], skills 1 to 32).</param>
/// <param name="ScaleFactor">The factor of the model's scale: the height in 1/1,024 inches times it.</param>
// orig: _CharHtWt, _RoleAbilRank, _ClanAbil, _GendAbil, _picPort, _skilltable (pccreate.c); CreateChar_'s double
public sealed record CreationTables(short[] Heights, short[] Weights, byte[] AbilityRanks, short[] RaceBonus, short[] SexBonus, short[] LikenessFirst, short[] LikenessCount,
    byte[] RoleSkills, double ScaleFactor)
{
    /// <summary>The number of portraits to choose from for a race and sex (1: none to choose).</summary>
    public int Likenesses(int race, int sex) => LikenessCount[race * 2 + sex];

    /// <summary>Whether a role can train a skill.</summary>
    public bool CanTrain(int skill, int role) => RoleSkills[skill * PartyMember.RoleCount + role] != 0;
}

/// <summary>The eight ability rolls, best first, and the bonus points to spend (<c>gCreateRoll</c>, <c>gCreateBonus</c>).</summary>
// orig: _gCreateRoll, _gCreateBonus (pccreate.c)
public sealed record AbilityRolls(int[] Rolls, int Bonus);

/// <summary>
/// The rules that make a new member's record: the blank record, the ability rolls, their places by role, the statistics that follow from the
/// abilities, the role's first spell schools and skills, and the last touches before the record is written. The screens that ask the player are
/// <see cref="Screens.PartyCreation"/>'s; these are the rules between them, in <c>CreateChar_</c>'s order.
/// </summary>
// orig: CreateChar_ (pccreate.c); as the original behaves; the helpers each cite their own
public sealed class NewMember(CharacterTables tables, CreationTables creation, Levels levels, Equipment equipment, Inventory inventory, GameRandom random)
{
    private const int Abilities = 8, MostRolls = 8, Lucky = 18, LuckyBonus = 5, StartAlignment = 50, StartGold = 200, WillpowerRange = 90;
    private const int Str = 0, Int = 1, Spi = 2, Dex = 3, Agi = 4, Fort = 5, Will = 6, Pres = 7;
    private const int SkillBase = 100, PicksAtStart = 3, FirstWords = 3, NoTrait = -1;

    /// <summary>The creation's tables.</summary>
    public CreationTables Tables => creation;

    /// <summary>A blank record: all zeros but the fields a new member starts with as -1 (no race, sex, role, gold ...) and the byte at +0x275A.</summary>
    // orig: ResetPC_ (pccreate.c); as the original behaves
    public static PartyMember Blank() => new()
    {
        Sex = -1, Race = -1, ClassCode = -1, Alignment = -1, SecondAlignment = -1, Petrified = -1, FatigueLimit = -1, Fatigue = -1, Experience = -1, LevelMark = -1,
        Gold = -1, RoleLock = -1, RoleLock2 = -1, ModelPicture = -1, PortraitChoice = -1, BlankMark = 1,
    };

    /// <summary>Eight rolls of three four-sided dice, sorted best first, and 4 to 8 bonus points, 5 more on an 18 of a twenty-sided die, and 5 more on a second.</summary>
    // orig: GenerateAbilRolls_ (pccreate.c)
    // as the original behaves: DiceRoll_(3, 4, 0) eight times, then the exchange sort, then Random_(5) and Random_(20) twice at most
    public AbilityRolls Roll()
    {
        var rolls = new int[MostRolls];
        for (var i = 0; i < MostRolls; i++)
        {
            rolls[i] = new Dice(3, 4, 0).Roll(random);
        }
        for (var j = 0; j < MostRolls; j++)
        {
            for (var k = j + 1; k < MostRolls; k++)
            {
                if (rolls[j] < rolls[k])
                {
                    (rolls[j], rolls[k]) = (rolls[k], rolls[j]);
                }
            }
        }
        var bonus = random.Next(5) + 4;
        if (random.Next(20) == Lucky)
        {
            bonus += LuckyBonus;
            if (random.Next(20) == Lucky)
            {
                bonus += LuckyBonus;
            }
        }
        return new AbilityRolls(rolls, bonus);
    }

    /// <summary>
    /// The rolls placed on the abilities by the role's ranks, the race's and sex's bonuses added, and each ability brought up to the role's minimum (at least 1)
    /// from the bonus points. The points left (at least 0).
    /// </summary>
    // orig: AssignAbilRolls_ (pccreate.c); as the original behaves: the minimums are bytes of _roleMinAbil by rank, the bonuses the first word of each 4-byte pair
    public int Assign(PartyMember m, AbilityRolls rolls)
    {
        var role = m.ClassCode;
        for (var i = 0; i < Abilities; i++)
        {
            m.Abilities[creation.AbilityRanks[role * Abilities + i]] = (short)rolls.Rolls[i];
        }
        for (var k = 0; k < Abilities; k++)
        {
            m.Abilities[k] = (short)(m.Abilities[k] + creation.RaceBonus[m.Race * Abilities + k]);
            m.Abilities[k] = (short)(m.Abilities[k] + creation.SexBonus[m.Sex * Abilities + k]);
        }
        var points = rolls.Bonus;
        for (var k = 0; k < Abilities; k++)
        {
            var rank = creation.AbilityRanks[role * Abilities + k];
            int least = tables.RoleMinimums[role][rank];
            least = least < 1 ? 1 : least;
            if (m.Abilities[rank] < least)
            {
                points -= least - m.Abilities[rank];
                m.Abilities[rank] = (short)least;
            }
        }
        return points < 0 ? 0 : points;
    }

    /// <summary>The model's picture by race and sex; a race outside 0 to 9 leaves it.</summary>
    // orig: SetPicture_ (pccreate.c); as the original behaves
    public static void SetPicture(PartyMember m)
    {
        var female = m.Sex != 0 ? 1 : 0;
        short? picture = m.Race switch
        {
            0 => (short)female,
            1 => (short)(2 + female),
            2 => (short)(4 + female),
            3 => (short)(6 + female),
            4 => (short)(8 + female),
            5 => 12,
            6 => (short)(13 + female),
            7 => (short)(10 + female),
            8 => 15,
            9 => 16,
            _ => null,
        };
        if (picture is { } p)
        {
            m.ModelPicture = p;
        }
    }

    /// <summary>A height as feet times 100 plus inches, with the inches over 11 carried into the feet.</summary>
    // orig: MakeHeight_ (pccreate.c); as the original behaves; CreateChar_ has the same loop inline
    public static int Height(int raw)
    {
        int feet = raw / 100, inches = raw % 100;
        while (inches >= 12)
        {
            inches -= 12;
            feet++;
        }
        return feet * 100 + inches;
    }

    /// <summary>
    /// Once the abilities are spent: the age, the alignment, the height and weight, the experience and level, the hit points (drawn), the fatigue, the
    /// carrying capacity, the ratings, the ramp time and the natural weapons.
    /// </summary>
    // orig: CreateChar_ (pccreate.c); as the original behaves; C: every division is signed toward zero, the words are 16 bits
    // orig: RollHpMax_, SetPCThHc_, SetRampUp_, ItemToInv_ (townsmit.c)
    // orig: ClearWeapons_: C# (Levels, Equipment)
    public void Grow(PartyMember m)
    {
        var a = m.Abilities;
        m.Age = 18 + a[Fort] / 8 + a[Will] / 8 + a[Int] / 8 + a[Spi] / 8 + a[Pres] / 4 - a[Dex] / 8 - a[Agi] / 4;
        m.Alignment = StartAlignment;
        m.SecondAlignment = StartAlignment;
        var body = m.Race * 2 + m.Sex;
        var height = (short)Height((short)(creation.Heights[body] + a[Fort] / 4 + a[Pres] / 3 + a[Str] / 4 - a[Agi] / 4));
        m.BodyWeight = height;
        m.ModelScale = (int)((height / 100 * 12 + height % 100 << 10) * creation.ScaleFactor);
        m.BodySize = (short)(creation.Weights[body] + 2 * a[Fort] + a[Str] - 2 * a[Agi]);
        m.Experience = 0;
        m.NextLevelExperience = tables.FirstLevel[m.ClassCode];
        m.Level = 1;
        m.LevelMark = 0;
        m.MaxHitPoints = m.HitPoints = (short)levels.RollHitPoints(m);
        m.FatigueLimit = (short)(a[Str] + a[Agi] + 2 * a[Fort] + 2 * a[Will] + 100 - m.BodySize / 10);
        m.Stamina = (2 * a[Str] + 5 * a[Agi] + 500 + a[Fort] + a[Will] + m.FatigueLimit - m.BodySize) / 10;
        m.Capacity = (short)(2 * (a[Str] * m.BodySize * 10 / 32));
        m.Petrified = 0;
        m.Carried = 0;
        m.Fatigue = 0;
        Equipment.SetRatings(m);
        m.ArmorClass = 0;
        m.ArmorClassFine = 0;
        m.ShieldRating = 0;
        Levels.SetRampTime(m);
        equipment.MakeNaturalWeapons(m);
    }

    /// <summary>The spells, mana and skill points cleared: what the spell screens start from, each time they are entered.</summary>
    // orig: CreateChar_ (pccreate.c);: memset of +0x1F0 (168), +0x1D8 (12), +0x1E4 (12), +0x140 (80)
    public static void ClearSpellsAndSkills(PartyMember m)
    {
        Array.Clear(m.SpellsKnown, 1, m.SpellsKnown.Length - 1);
        for (var s = 0; s < MemberStatusWords.ManaCount; s++)
        {
            m.Mana[s] = 0;
        }
        Array.Clear(m.MaxMana);
        Array.Clear(m.SkillPoints);
    }

    /// <summary>
    /// The spell schools a role picks its first two spells from: for each school, how many levels of its spells are offered (0: the book does not open);
    /// null for a role without spells.
    /// </summary>
    // orig: CreateChar_ (pccreate.c); the arrays it fills at [esp+0x150] for roles 1, 2 and 11 (ChooseSpellReq_ lists the levels below the value)
    public static int[]? SpellSchools(int role) => role switch
    {
        1 => [0, 1, 0, 0, 1, 0],
        2 => [1, 0, 0, 1, 0, 0],
        11 => [0, 0, 1, 0, 0, 1],
        _ => null,
    };

    /// <summary>
    /// After the spells: the role's schools started with spell points (a spell-caster's), then the role's first skills; how many skills the player still picks
    /// (3, less a school's or the role's skills).
    /// </summary>
    // orig: CreateChar_ (pccreate.c); as the original behaves; InitSpellAvail_ (pccreate.c): C# (Levels.StartSchools)
    public int StartSkills(PartyMember m)
    {
        var a = m.Abilities;
        var picks = m.ClassCode switch
        {
            1 => PicksAtStart - levels.StartSchools(m, 1, 4, 1, 2, 6),
            2 => PicksAtStart - levels.StartSchools(m, 0, 3, 2, 2, 6),
            11 => PicksAtStart - levels.StartSchools(m, 2, 5, 1, 2, 6),
            _ => PicksAtStart,
        };
        void Start(int skill, int points) => m.SkillPoints[skill] = (short)points;
        switch (m.ClassCode)
        {
            case 1 or 2 or 11:
                Start(11, a[Will] + SkillBase + a[Spi]);
                picks--;
                break;
        }
        switch (m.ClassCode)
        {
            case 6:
                Start(1, a[Dex] + SkillBase + 2 * a[Agi] + a[Will]);
                picks--;
                break;
            case 4:
                Start(6, 2 * a[Dex] + SkillBase + a[Agi] + a[Will]);
                Start(20, a[Int] + SkillBase + a[Spi] + a[Will]);
                picks -= 2;
                break;
            case 3 or 5:
                Start(21, 2 * a[Dex] + SkillBase + a[Agi] + a[Int]);
                Start(22, 2 * a[Dex] + SkillBase + a[Agi] + a[Pres]);
                picks -= 2;
                break;
            case 8:
                Start(2, 2 * a[Str] + SkillBase + a[Dex] + a[Agi]);
                Start(21, 2 * a[Dex] + SkillBase + a[Agi] + a[Int]);
                picks -= 2;
                break;
            case 9 or 10 or 12 or 13:
                Start(10, a[Dex] + SkillBase + 2 * a[Agi] + a[Will]);
                picks--;
                break;
        }
        return picks;
    }

    /// <summary>After the skills: the traits (the race's), the willpower (drawn), the resistances, the gold and the first three words of the lexicon.</summary>
    // orig: CreateChar_ (pccreate.c); as the original behaves; GetPCClanTrait_, SetClanResist_ (pccreate.c),
    // orig: GivePCTrait_ (pcskill.c); C# (Levels, PartyTraits)
    public void Finish(PartyMember m, int town)
    {
        Array.Clear(m.TraitWords);
        if (Levels.ClanTrait(m) is var trait and not NoTrait)
        {
            PartyTraits.Give(m, trait);
        }
        m.Willpower = (short)random.Next(WillpowerRange);
        levels.SetClanResistances(m);
        m.BaseResistances.CopyTo(m.Resistances, 0);
        m.Gold = 0;
        m.Dword2768 = 0;
        m.Words.Clear();
        for (short w = 0; w < FirstWords; w++)
        {
            m.Words.Add(w);
        }
        m.HomeTown = town;
    }

    /// <summary>Named: the starting gold given and the record's slot in the roster set.</summary>
    // orig: CreateChar_ (pccreate.c); as the original behaves; GivePCGold_ (townsmit.c): C# (Inventory.GiveGold)
    public void Complete(PartyMember m, int slot)
    {
        inventory.GiveGold(m, Inventory.None, StartGold);
        m.RoleLock = 0;
        m.RoleLock2 = 0;
        m.RosterSlot = slot;
    }
}
