namespace WW.Core.Characters;

/// <summary>
/// A party member's skills, by the number the record's skill points (pc +320) and the rules use. The names are the game's own: skill k is string 1800 + k of
/// D6STRING.DAT, as the sheet and the creation screen show it beside the skill's level. Where a rule reads a skill whose name does not explain the use, the
/// member says so (UNCERTAIN: why the original reads that skill there).
/// </summary>
// orig: SkillLevel_ (pccreate.c); the skill number it reads; the sheet writes string 1800 + the number beside SkillLevel_'s answer
public enum Skill
{
    /// <summary>0: no skill (its name is empty).</summary>
    None = 0,
    /// <summary>1: Sword.</summary>
    Sword = 1,
    /// <summary>2: Axe.</summary>
    Axe = 2,
    /// <summary>3: Mace.</summary>
    Mace = 3,
    /// <summary>4: Pole and Staff.</summary>
    PoleAndStaff = 4,
    /// <summary>5: Dagger.</summary>
    Dagger = 5,
    /// <summary>6: Bow.</summary>
    Bow = 6,
    /// <summary>7: Throwing.</summary>
    Throwing = 7,
    /// <summary>8: the second weapon: the off hand's blow reads it.</summary>
    SecondWeapon = 8,
    /// <summary>9: Shield.</summary>
    Shield = 9,
    /// <summary>10: Kung Fu: fighting with bare hands, either fist.</summary>
    KungFu = 10,
    /// <summary>11: Sorcery: a spell's power, its focus and a spell's special attack read it.</summary>
    Sorcery = 11,
    /// <summary>12: Spiritcraft, the first of the six schools' skills (12 to 17, by school).</summary>
    Spiritcraft = 12,
    /// <summary>13: Suncraft.</summary>
    Suncraft = 13,
    /// <summary>14: Mooncraft.</summary>
    Mooncraft = 14,
    /// <summary>15: Vinecraft.</summary>
    Vinecraft = 15,
    /// <summary>16: Stonecraft.</summary>
    Stonecraft = 16,
    /// <summary>17: Fiendcraft.</summary>
    Fiendcraft = 17,
    /// <summary>18: Leadership: a member's dodge against a blow and how hard a monster's search finds it read it (UNCERTAIN: why this skill).</summary>
    Leadership = 18,
    /// <summary>19: Athletics: wall climbing and swimming read it.</summary>
    Athletics = 19,
    /// <summary>20: Scout: a member may notice the creatures a random encounter brings.</summary>
    Scout = 20,
    /// <summary>21: Traps and Locks.</summary>
    TrapsAndLocks = 21,
    /// <summary>22: Pickpocket: stealing reads it.</summary>
    Pickpocket = 22,
    /// <summary>23: Stealth.</summary>
    Stealth = 23,
    /// <summary>24: Forge.</summary>
    Forge = 24,
    /// <summary>25: Artifacts.</summary>
    Artifacts = 25,
    /// <summary>26: Enchants: enchanting an item reads it.</summary>
    Enchants = 26,
    /// <summary>27: Blessings.</summary>
    Blessings = 27,
    /// <summary>28: Gallantry: a member's aim in a blow reads it (UNCERTAIN: why this skill).</summary>
    Gallantry = 28,
    /// <summary>29: Prowess: how quickly a member fights.</summary>
    Prowess = 29,
    /// <summary>30: Deathstrike: the slaying special attack.</summary>
    Deathstrike = 30,
    /// <summary>31: Incantation: how quickly a member casts.</summary>
    Incantation = 31,
    /// <summary>32: Music: a member with points in it may read a book (as may one with <see cref="Trait.Musician"/>).</summary>
    Music = 32,
}
