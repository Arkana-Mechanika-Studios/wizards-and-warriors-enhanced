namespace WW.Core.Characters;

/// <summary>
/// A party member's traits, by the bit number in the record's trait words (pc +400) that <c>HasPCTrait_</c> tests. The names are the game's own: trait k
/// is string 2400 + k of D6STRING.DAT, as the sheet and the guilds' training show it. Where a rule reads a trait whose name does not explain the use, the
/// member says so.
/// </summary>
// orig: HasPCTrait_ (pcskill.c); the bit it tests; the sheet and the guilds' training write string 2400 + the number
public enum Trait
{
    /// <summary>0: War Cry: a blow's special attack may frighten.</summary>
    WarCry = 0,
    /// <summary>1: Giant Strike.</summary>
    GiantStrike = 1,
    /// <summary>2: Ironmight: a stronger blow.</summary>
    Ironmight = 2,
    /// <summary>3: Fury: a critical blow.</summary>
    Fury = 3,
    /// <summary>4: Spellfire: a spell's power.</summary>
    Spellfire = 4,
    /// <summary>5: Guardian Ward: a blow's rules read it.</summary>
    GuardianWard = 5,
    /// <summary>6: Sneak: harder to spot; hiding.</summary>
    Sneak = 6,
    /// <summary>7: Hawk's Brow: a marksman's aim.</summary>
    HawksBrow = 7,
    /// <summary>8: Trickery: stealing reads it.</summary>
    Trickery = 8,
    /// <summary>9: Ancestral Guide: a blow's rules read it.</summary>
    AncestralGuide = 9,
    /// <summary>10: Noble Cause: a blow's rules read it.</summary>
    NobleCause = 10,
    /// <summary>11: Berserk: a blow's rules read it.</summary>
    Berserk = 11,
    /// <summary>12: Spirit Shield.</summary>
    SpiritShield = 12,
    /// <summary>13: Lethal Fist: a slaying special attack.</summary>
    LethalFist = 13,
    /// <summary>14: Mana Seed.</summary>
    ManaSeed = 14,
    /// <summary>15: Backstab: a blow from an ambush.</summary>
    Backstab = 15,
    /// <summary>16: Enlightenment: every skill the member has points in counts two levels higher (<c>SkillLevel_</c>).</summary>
    Enlightenment = 16,
    /// <summary>17: Soul Bane: the damage rules read it.</summary>
    SoulBane = 17,
    /// <summary>18: Firebrand.</summary>
    Firebrand = 18,
    /// <summary>19: Mindspeak.</summary>
    Mindspeak = 19,
    /// <summary>20: Snakeskin.</summary>
    Snakeskin = 20,
    /// <summary>21: Invincible Will.</summary>
    InvincibleWill = 21,
    /// <summary>22: Divine Aura.</summary>
    DivineAura = 22,
    /// <summary>23: Double Strike.</summary>
    DoubleStrike = 23,
    /// <summary>24: Mercury's Heel.</summary>
    MercurysHeel = 24,
    /// <summary>25: Stunning Blow: a blow's special attack may paralyse.</summary>
    StunningBlow = 25,
    /// <summary>26: Dodge: a blow's rules read it.</summary>
    Dodge = 26,
    /// <summary>27: Fletchery: arrows are fletched every minute.</summary>
    Fletchery = 27,
    /// <summary>28: Ancient Lore.</summary>
    AncientLore = 28,
    /// <summary>29: Blacksmith.</summary>
    Blacksmith = 29,
    /// <summary>30: Occultist.</summary>
    Occultist = 30,
    /// <summary>31: Cabalist.</summary>
    Cabalist = 31,
    /// <summary>32: Healer: a healing spell does more.</summary>
    Healer = 32,
    /// <summary>33: Scroll Lore: a charm is kept half the time it is used.</summary>
    ScrollLore = 33,
    /// <summary>34: Merchant: the shops ask less and pay more, by the member's ability word 6.</summary>
    Merchant = 34,
    /// <summary>35: Quick Learner.</summary>
    QuickLearner = 35,
    /// <summary>36: Soul Drain: a spell's rules read it.</summary>
    SoulDrain = 36,
    /// <summary>37: Iron Lung.</summary>
    IronLung = 37,
    /// <summary>38: Grave Bind: a monster's target search reads it.</summary>
    GraveBind = 38,
    /// <summary>39: Nature's Keeper: a monster's target search reads it.</summary>
    NaturesKeeper = 39,
    /// <summary>40: Faery Wings.</summary>
    FaeryWings = 40,
    /// <summary>41: Arm Of Argus: a blow's rules read it.</summary>
    ArmOfArgus = 41,
    /// <summary>42: Boogreism.</summary>
    Boogreism = 42,
    /// <summary>43: Vampirism: blows and spells heal the member.</summary>
    Vampirism = 43,
    /// <summary>44: Crusade: the damage rules read it.</summary>
    Crusade = 44,
    /// <summary>45: Oath Of Swords: blows and spells read it.</summary>
    OathOfSwords = 45,
    /// <summary>46: Oath Of Scrolls: blows and spells read it.</summary>
    OathOfScrolls = 46,
    /// <summary>47: Arcane Void: a spell's effect on the member is resisted.</summary>
    ArcaneVoid = 47,
    /// <summary>48: Bloodscent.</summary>
    Bloodscent = 48,
    /// <summary>49: Blood Realm.</summary>
    BloodRealm = 49,
    /// <summary>50: Regeneration.</summary>
    Regeneration = 50,
    /// <summary>51: Night Vision.</summary>
    NightVision = 51,
    /// <summary>52: Lucky Charm.</summary>
    LuckyCharm = 52,
    /// <summary>53: Gold Digger.</summary>
    GoldDigger = 53,
    /// <summary>54: Tiger Strike: the member fights more quickly.</summary>
    TigerStrike = 54,
    /// <summary>55: Quickspeak: the member casts more quickly.</summary>
    Quickspeak = 55,
    /// <summary>56: Deadfall.</summary>
    Deadfall = 56,
    /// <summary>57: Heroic Legacy.</summary>
    HeroicLegacy = 57,
    /// <summary>58: Guardian Angel: the damage rules read it.</summary>
    GuardianAngel = 58,
    /// <summary>59: Chi Master: a spell's focus.</summary>
    ChiMaster = 59,
    /// <summary>60: Dragon Fire.</summary>
    DragonFire = 60,
    /// <summary>61: Cloak Of Night.</summary>
    CloakOfNight = 61,
    /// <summary>62: Evil Eye.</summary>
    EvilEye = 62,
    /// <summary>63: Vampire Breath.</summary>
    VampireBreath = 63,
    /// <summary>64: Natural Leader: a blow's rules read it.</summary>
    NaturalLeader = 64,
    /// <summary>65: Musician: the member may read a book (as may one with points in <see cref="Skill.Music"/>).</summary>
    Musician = 65,
}
