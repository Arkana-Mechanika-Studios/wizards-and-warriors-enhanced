using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>
/// The effect a spell has where it lands: the spell row's external id (+0x20) for a member's spell, the number itself for a creature's spell (1000 and up).
/// Named by the spell table's names; the creature spells have none and are named by their number.
/// </summary>
// orig: _gSpellData (spells.c), SpellCollide_ (combat.c); the row's +0x20 and its names at +0, the cases of the switch
public enum SpellEffect
{
    /// <summary>2: heal the target by focused dice.</summary>
    Heal = 2,
    /// <summary>3: wake a sleeping target.</summary>
    Awaken = 3,
    /// <summary>4: the party is blessed.</summary>
    Blessing = 4,
    /// <summary>5: charm the target.</summary>
    Charm = 5,
    /// <summary>6: a member's spirit eye.</summary>
    SpiritEye = 6,
    /// <summary>7: cure and heal.</summary>
    Remedy = 7,
    /// <summary>8: an enchantment that also ends affliction 1.</summary>
    HeroicMight = 8,
    /// <summary>10: read an NPC's mind.</summary>
    Mindleech = 10,
    /// <summary>11: raise the dead.</summary>
    Resurrect = 11,
    /// <summary>12: damage to the undead near the place.</summary>
    DustToDust = 12,
    /// <summary>13: cure and heal fully.</summary>
    Regeneration = 13,
    /// <summary>14: the party heals.</summary>
    HealingRealm = 14,
    /// <summary>15: raise the dead, more strongly.</summary>
    Rebirth = 15,
    /// <summary>18: cure three afflictions.</summary>
    Exorcism = 18,
    /// <summary>19: cure silence.</summary>
    Unsilence = 19,
    /// <summary>20: fire damage.</summary>
    Burn = 20,
    /// <summary>21: a member's light.</summary>
    Torchlight = 21,
    /// <summary>22: an affliction near the place.</summary>
    Flash = 22,
    /// <summary>24: fire damage near the place.</summary>
    Flamestrike = 24,
    /// <summary>26: an affliction near the place.</summary>
    RainbowLights = 26,
    /// <summary>28: a member's strong light.</summary>
    Illuminate = 28,
    /// <summary>29: hidden creatures are shown.</summary>
    Reveal = 29,
    /// <summary>31: fire damage near the place.</summary>
    FireBomb = 31,
    /// <summary>33: fire damage near the place.</summary>
    Firestorm = 33,
    /// <summary>35: cold damage near the place.</summary>
    Iceball = 35,
    /// <summary>36: sleep near the place.</summary>
    Sleep = 36,
    /// <summary>37: an enchantment, not on a creature that cannot take it.</summary>
    Shadow = 37,
    /// <summary>38: fear near the place.</summary>
    Frighten = 38,
    /// <summary>39: an enchantment.</summary>
    Nimble = 39,
    /// <summary>41: silence near the place.</summary>
    Silence = 41,
    /// <summary>42: cold damage and an affliction.</summary>
    Freeze = 42,
    /// <summary>44: the party is hidden.</summary>
    Invisibility = 44,
    /// <summary>45: damage near the place.</summary>
    SpectralRaven = 45,
    /// <summary>47: banish the target.</summary>
    Vanish = 47,
    /// <summary>48: cold damage near the place.</summary>
    Icestorm = 48,
    /// <summary>49: a member goes home.</summary>
    CallOfHome = 49,
    /// <summary>50: the level's portal is set at the target.</summary>
    CreatePortal = 50,
    /// <summary>51: the target goes through the portal.</summary>
    Gate = 51,
    /// <summary>52: an affliction near the place.</summary>
    Stasis = 52,
    /// <summary>53: an affliction.</summary>
    StinkBomb = 53,
    /// <summary>54: a resisted enchantment.</summary>
    Slow = 54,
    /// <summary>55: an enchantment.</summary>
    Haste = 55,
    /// <summary>56: an enchantment.</summary>
    Lure = 56,
    /// <summary>57: an enchantment.</summary>
    Repel = 57,
    /// <summary>58: pry a box open (the target is a terrain object).</summary>
    Pry = 58,
    /// <summary>59: an affliction.</summary>
    BindingForce = 59,
    /// <summary>60: free a bound target.</summary>
    Unbind = 60,
    /// <summary>61: poison.</summary>
    VenomBite = 61,
    /// <summary>62: cure poison.</summary>
    CurePoison = 62,
    /// <summary>63: disarm a trap (the target is a terrain object).</summary>
    DisarmTrap = 63,
    /// <summary>64: an enchantment.</summary>
    Toughen = 64,
    /// <summary>67: cure four afflictions.</summary>
    Cure = 67,
    /// <summary>69: the caster gives half its hit points to the party's effect.</summary>
    BreathOfAir = 69,
    /// <summary>70: an enchantment.</summary>
    VineOfLife = 70,
    /// <summary>72: lightning damage.</summary>
    Shock = 72,
    /// <summary>73: an enchantment.</summary>
    Armorplate = 73,
    /// <summary>74: a resisted enchantment.</summary>
    Melt = 74,
    /// <summary>75: damage near the place.</summary>
    Meteor = 75,
    /// <summary>77: damage near the place.</summary>
    ElementalMissile = 77,
    /// <summary>79: the party is armoured.</summary>
    ArmoredRealm = 79,
    /// <summary>80: an enchantment, with its visual.</summary>
    MerlinsShield = 80,
    /// <summary>81: every enchantment ends.</summary>
    NegateMagic = 81,
    /// <summary>83: turn to stone.</summary>
    Petrification = 83,
    /// <summary>84: stone back to flesh.</summary>
    StoneToFlesh = 84,
    /// <summary>85: the party walks on lava.</summary>
    Lavawalk = 85,
    /// <summary>86: an enchantment, with its visual.</summary>
    ReflectDamage = 86,
    /// <summary>87: damage near the place.</summary>
    Meteorstorm = 87,
    /// <summary>89: an enchantment.</summary>
    Bloodlust = 89,
    /// <summary>90: damage.</summary>
    Pain = 90,
    /// <summary>91: a resisted enchantment.</summary>
    Enfeeble = 91,
    /// <summary>92: the caster gives up a point of its most hit points.</summary>
    BloodToGold = 92,
    /// <summary>93: summon creatures by the caster's skill.</summary>
    SummonCreature = 93,
    /// <summary>94: an affliction near the place.</summary>
    Dementia = 94,
    /// <summary>95: an enchantment.</summary>
    Frenzy = 95,
    /// <summary>96: damage.</summary>
    DemonicFist = 96,
    /// <summary>97: fear near the place.</summary>
    VoiceOfTerror = 97,
    /// <summary>98: summon the undead by the caster's skill.</summary>
    SummonUndead = 98,
    /// <summary>99: slay the target.</summary>
    FaceOfDeath = 99,
    /// <summary>100: take the target over.</summary>
    TwistedMaster = 100,
    /// <summary>102: summon fiends by the caster's skill.</summary>
    SummonFiend = 102,
    /// <summary>104: the caster's own blood, as damage near the place.</summary>
    Lifesteal = 104,
    /// <summary>105: death near the place.</summary>
    WordOfDeath = 105,
    /// <summary>1000: a creature's tired affliction near the place.</summary>
    Creature1000 = 1000,
    /// <summary>1001: a creature's levelled damage and affliction 9.</summary>
    Creature1001 = 1001,
    /// <summary>1005: a creature's small damage.</summary>
    Creature1005 = 1005,
    /// <summary>1007: the members take their other shape.</summary>
    Creature1007 = 1007,
    /// <summary>1008: a member leaves its other shape.</summary>
    Creature1008 = 1008,
    /// <summary>1009: a creature changes its shape.</summary>
    Creature1009 = 1009,
    /// <summary>1010: a creature changes its shape and heals.</summary>
    Creature1010 = 1010,
    /// <summary>1011: a creature changes its shape and loses its enchantments.</summary>
    Creature1011 = 1011,
    /// <summary>1012: a creature's levelled affliction near the place.</summary>
    Creature1012 = 1012,
    /// <summary>1014: a spirit joins the target.</summary>
    Creature1014 = 1014,
    /// <summary>1015: a creature's levelled damage.</summary>
    Creature1015 = 1015,
    /// <summary>1016: a creature's tired affliction 12.</summary>
    Creature1016 = 1016,
    /// <summary>1018: a creature's tired damage.</summary>
    Creature1018 = 1018,
    /// <summary>1019: a creature summons.</summary>
    Creature1019 = 1019,
    /// <summary>1020: a creature summons by its level.</summary>
    Creature1020 = 1020,
    /// <summary>1022: a creature's levelled damage and affliction 9.</summary>
    Creature1022 = 1022,
    /// <summary>1026: a creature summons.</summary>
    Creature1026 = 1026,
    /// <summary>1027: a creature summons.</summary>
    Creature1027 = 1027,
    /// <summary>1029: a creature's levelled damage and poison.</summary>
    Creature1029 = 1029,
    /// <summary>1030: a creature summons.</summary>
    Creature1030 = 1030,
    /// <summary>1031: a creature summons.</summary>
    Creature1031 = 1031,
    /// <summary>1033: a creature summons.</summary>
    Creature1033 = 1033,
    /// <summary>1035: a creature's tired affliction near the place.</summary>
    Creature1035 = 1035,
    /// <summary>1036: a creature's tired affliction near the place.</summary>
    Creature1036 = 1036,
    /// <summary>1037: a creature summons by its level.</summary>
    Creature1037 = 1037,
    /// <summary>1038: a creature summons.</summary>
    Creature1038 = 1038,
    /// <summary>1039: a creature summons.</summary>
    Creature1039 = 1039,
    /// <summary>1040: mana restored by a fifth.</summary>
    Creature1040 = 1040,
    /// <summary>1041: mana restored by half.</summary>
    Creature1041 = 1041,
    /// <summary>1042: mana food of the third kind.</summary>
    Creature1042 = 1042,
    /// <summary>1043: an affliction on creatures of two kinds.</summary>
    Creature1043 = 1043,
    /// <summary>1044: a member calls its one companion.</summary>
    Creature1044 = 1044,
    /// <summary>1046: a creature summons.</summary>
    Creature1046 = 1046,
}

/// <summary>
/// The globals a spell reads and writes beyond the creatures and the members' light: the level kind, the portals, the level change Call of Home asks for, and the
/// three party record fields the C#'s <see cref="PartyMember"/> does not hold yet.
/// </summary>
// orig: _gSpokeNumber (d6glob.c), _gPortalBase (d6glob.c), _gPortalFlag (d6glob.c), _gPortalHome (d6glob.c)
// orig: _gPortalHRet (d6glob.c), _gTownNumber (d6glob.c), _gGameState (globals.c), _gSafeMode (d6glob.c)
// pc +0xF8, +0x2758, +0x2764 to move onto PartyMember
public sealed class SpellWorld
{
    /// <summary>The levels a portal can be set on (<c>gPortalBase</c>, 12 bytes each, up to <c>gPartyI</c>).</summary>
    public const int PortalLevels = 16;
    /// <summary><c>gSpokeNumber</c>: the level kind.</summary>
    public int Spoke;
    /// <summary><c>gPortalBase</c>: where each level's portal stands.</summary>
    public Vec3[] PortalBase { get; } = new Vec3[PortalLevels];
    /// <summary><c>gPortalFlag</c>: 1 when the level's portal is set.</summary>
    public int[] PortalFlag { get; } = new int[PortalLevels];
    /// <summary><c>gPortalHome</c>: where each member stood when it was called home.</summary>
    public Vec3[] PortalHome { get; } = new Vec3[CreatureTable.PartySlots];
    /// <summary><c>gPortalHRet</c>: 1 when the member may return to <see cref="PortalHome"/>.</summary>
    public int[] PortalHomeReturn { get; } = new int[CreatureTable.PartySlots];
    /// <summary><c>gTownNumber</c>: the town the next level change goes to.</summary>
    public int TownNumber;
    /// <summary><c>gGameState</c>: the game's state; 14 asks for the level change home.</summary>
    public int GameState;
    /// <summary><c>gSafeMode</c>: above 2 a member's area spells spare the party.</summary>
    public int SafeMode;
    /// <summary>pc +0xF8: each member's most hit points as the sheet shows them (UNCERTAIN beyond this spell's use).</summary>
    public short[] MemberMaxHitPoints { get; } = new short[CreatureTable.PartySlots];
    /// <summary>pc +0x2764: the member's home town, where Call of Home sends the party.</summary>
    public int[] MemberHomeTown { get; } = new int[CreatureTable.PartySlots];
}

/// <summary>
/// A spell reaches its target: the big switch over the spell's effect. The caster's power is its level and its spell skill (a member's mage level and skill, a
/// creature's level and a fifth of it, a negative caster's own number); each effect rolls its dice, focuses them by the caster and passes them to its helper, or
/// changes the target, the caster or the party's light, portals and shape itself. The line it leaves goes to the log.
/// </summary>
// orig: SpellCollide_ (combat.c)
// as the original behaves (the C beside it misses several arguments and reads the target's dying state as a word of the caster)
// tests: WW.FunctionTests SpellCollideAdapters
public sealed class SpellCollide(CreatureTable table, Party party, IReadOnlyList<SpellFacts> spells, ObjectWorld world, PartyMotion motion, SpellWorld state,
    SpellRules spellRules, SpecialAttacks specials, Damage damage, CharacterSheet sheet, GameRandom random, IFightSteps steps, ISpellEffectSeams seams)
{
    private const int NoAttacker = -1, MonsterSpells = 1000;
    private const int MageClass = 1;
    private const int Reach = 1024, FullReach = 768;
    private const float PartyRadius = 8192f;
    private const int FullHeal = 10000, CannotEnchantFlag = 0x100;
    private const int SpokeNoPortal = 12, GameStateGoHome = 14;
    private const int SummonHow = 1, SkillSummonHow = 0, CompanionHow = 2;
    private const int LevelPlenty = 10;
    // the combat strings (combatstr) the spell writes itself
    private const int LineNothing = 2, LineShadow = 13, LineEnfeebleResisted = 14, LineEnfeeble = 15, LineAwaken = 18, LineUnbind = 19, LineBloodlust = 27, LineArmorplate = 28,
        LineMeltResisted = 29, LineMelt = 30, LineHaste = 31, LineSlowResisted = 32, LineSlow = 33, LineToughen = 34, LineNoShapeCreature = 35, LineNoShapeMember = 36,
        LinePolymorphMember = 37, LineHeroicMight = 123, LineNimble = 125, LineLure = 126, LineRepel = 127, LineVineOfLife = 130, LineNegateMagic = 134, LineReflectDamage = 136,
        LineShadowRefused = 137, LineFrenzy = 143, LineMerlinsShield = 146, LineMindResisted = 156, LineBloodToGold = 157, LinePortalSet = 213, LineManaFood = 225,
        LineManaFoodNone = 226, LineCompanionThere = 230;
    // orig: _summonALimit (combat.c), _summonCLimit (combat.c); the most creatures a summoning brings at each tier (read only)
    private static ReadOnlySpan<int> SummonLimitA => [9, 7, 5, 4, 3, 2];
    private static ReadOnlySpan<int> SummonLimitC => [7, 6, 4, 3, 2, 1, 1];

    /// <summary>
    /// The spell lands on the target from the caster at the place (<paramref name="at"/>: the creature whose collision base the caller names; handed on to the
    /// area effects). No target, or a spell below 0, does nothing; Pry and Disarm Trap need a terrain object, the others a creature in use.
    /// </summary>
    // orig: SpellCollide_ (combat.c); as the original behaves. eax spell, edx caster, ebx target, ecx the place
    // C: the line buffer starts empty; whatever line the effect leaves is sent once at the end (NetMsg_COMBMSG_(0, line, 1000, 15))
    public void Hit(int spell, int caster, int target, int at)
    {
        if (target == CreatureTable.NoTarget || spell < 0)
        {
            return;
        }
        var effect = (SpellEffect)(spell < MonsterSpells ? spells[spell].Id : spell);
        if (effect is SpellEffect.Pry or SpellEffect.DisarmTrap)
        {
            if (!ObjectRef.Of(target).IsProp || !world.TerrainObjects.ContainsKey(ObjectRef.Of(target).Index))
            {
                return;
            }
        }
        else if (table[target].InUse == 0)
        {
            return;
        }
        var power = CasterPower(caster);
        if (Cast(effect, caster, target, at, power) is { } line)
        {
            seams.Log.Report(line);
        }
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: level and skill, 1 and 0 for a creature with no type
    // C: a negative caster's number made positive is both (cdq/xor/sub: -2^31 stays itself); a member's skill is skill 11 plus 2 with the focus trait
    private (int Level, int Skill) CasterPower(int caster)
    {
        if (caster < 0)
        {
            var n = unchecked(-caster);
            return (n, n);
        }
        if (caster < CreatureTable.PartySlots)
        {
            var pc = party[caster]!;
            var level = CharacterSheet.ClassLevel(pc, MageClass);
            var skill = pc.SkillLevel(Skill.Sorcery);
            if (sheet.HasTrait(caster, (int)Trait.ChiMaster))
            {
                skill += 2;
            }
            return (level, skill);
        }
        return table[caster].Type is { } type ? (type.Level, type.Level / 5) : (1, 0);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: the switch (ids not listed do nothing)
    // C: the original's tests of target -1 inside the cases are dead (Hit returns first), so are its "target -1 means the caster" in Spirit Eye, Torchlight, Illuminate
    private SpellReport? Cast(SpellEffect effect, int caster, int target, int at, (int Level, int Skill) power) => effect switch
    {
        SpellEffect.Heal => Healed(target, HealAmount(caster, new Dice(2, 6, 2))),
        SpellEffect.Awaken => Awaken(target),
        SpellEffect.Blessing => PartyEffect(caster, at, 0),
        SpellEffect.Charm => Charm(target, caster),
        SpellEffect.SpiritEye => SpiritEye(target, caster),
        SpellEffect.Remedy => Remedy(target, caster),
        SpellEffect.HeroicMight => HeroicMight(target, caster),
        SpellEffect.Mindleech => Mindleech(target, caster),
        SpellEffect.Resurrect => seams.Resurrect(target, caster, 3),
        SpellEffect.DustToDust => Radial(caster, target, at, 3072f, 2048f, new Dice((power.Skill - 1) / 2 + 3, power.Skill / 2 + 3, power.Skill), 1, 11, 0),
        SpellEffect.Regeneration => Regeneration(target),
        SpellEffect.HealingRealm => PartyEffect(caster, at, 1),
        SpellEffect.Rebirth => seams.Resurrect(target, caster, 5),
        SpellEffect.Exorcism => Cure(target, 8, 9, 2),
        SpellEffect.Unsilence => Cure(target, 6),
        SpellEffect.Burn => Strike(target, caster, at, Focused(caster, new Dice(1, 6, 3)), 14, 1),
        SpellEffect.Torchlight => Torchlight(target, caster),
        SpellEffect.Flash => Afflictions(caster, target, at, 2280f, 1256f, (int)Affliction.Blinded, new Dice(3, 6, 24), 13, 1),
        SpellEffect.Flamestrike => Radial(caster, target, at, 2048f, 1256f, new Dice(3, 6, 4), 0, 1, 1),
        SpellEffect.RainbowLights => Afflictions(caster, target, at, 3072f, 1520f, -1, new Dice(3, 8, 32), 13, 1),
        SpellEffect.Illuminate => Illuminate(target, caster),
        SpellEffect.Reveal => Reveal(caster, at),
        SpellEffect.FireBomb => Radial(caster, target, at, 3072f, 1256f, new Dice(5, 8, 10), 0, 1, 1),
        SpellEffect.Firestorm => Radial(caster, target, at, 3072f, 1520f, new Dice(3, 6, 4), 0, 1, 1),
        SpellEffect.Iceball => Radial(caster, target, at, 2048f, 1256f, new Dice(3, 8, 6), 0, 6, 2),
        SpellEffect.Sleep => Afflictions(caster, target, at, 2280f, 1256f, (int)Affliction.Asleep, new Dice(1, 8, 8), 2, 1),
        SpellEffect.Shadow => Shadow(target, caster),
        SpellEffect.Frighten => Afflictions(caster, target, at, 3072f, 1256f, (int)Affliction.Frightened, new Dice(3, 6, 24), 2, 1),
        SpellEffect.Nimble => Enchant(target, caster, 300000, 12, 6, LineNimble),
        SpellEffect.Silence => Afflictions(caster, target, at, 2048f, 1256f, (int)Affliction.Silenced, new Dice(3, 7, 21), 12, 1),
        SpellEffect.Freeze => Freeze(target, caster, at),
        SpellEffect.Invisibility => PartyEffect(caster, at, 5),
        SpellEffect.SpectralRaven => Radial(caster, target, at, 3072f, 1256f, new Dice(3, 5, 5), 0, 0, 2),
        SpellEffect.Vanish => Banish(target),
        SpellEffect.Icestorm => Radial(caster, target, at, 2048f, 1256f, new Dice(3, 8, 6), 0, 6, 2),
        SpellEffect.CallOfHome => CallOfHome(target, caster),
        SpellEffect.CreatePortal => CreatePortal(target, caster),
        SpellEffect.Gate => Gate(target),
        SpellEffect.Stasis => Afflictions(caster, target, at, 6144f, 6144f, (int)Affliction.Paralyzed, new Dice(4, 5, 20), 3, 1),
        SpellEffect.StinkBomb => Afflict(target, caster, at, 9, spellRules.Focus(caster, 1000 * damage.Roll(new Dice(3, 5, 15))), 9),
        SpellEffect.Slow => ResistedEnchant(target, caster, 3, 7, 1, LineSlowResisted, LineSlow),
        SpellEffect.Haste => Enchant(target, caster, 300000, 6, 1, LineHaste),
        SpellEffect.Lure => Enchant(target, caster, 300000, 13, 3, LineLure),
        SpellEffect.Repel => Enchant(target, caster, 300000, 14, 3, LineRepel),
        SpellEffect.Pry => PryTheBox(caster, target, power.Skill, 0),
        SpellEffect.BindingForce => Afflict(target, caster, at, 3, spellRules.Focus(caster, 1000 * damage.Roll(new Dice(6, 5, 30))), 3),
        SpellEffect.Unbind => Unbind(target),
        SpellEffect.VenomBite => VenomBite(target, caster, power.Skill),
        SpellEffect.CurePoison => Cure(target, 3),
        SpellEffect.DisarmTrap => PryTheBox(caster, target, power.Skill, 1),
        SpellEffect.Toughen => Enchant(target, caster, 300000, 5, 10, LineToughen),
        SpellEffect.Cure => Cure(target, 3, 1, 5, 4),
        SpellEffect.BreathOfAir => BreathOfAir(caster, at),
        SpellEffect.VineOfLife => Enchant(target, caster, 600000, 15, 0, LineVineOfLife),
        SpellEffect.Shock => Strike(target, caster, at, Focused(caster, new Dice(1, 6, 3)), 14, 10),
        SpellEffect.Armorplate => Enchant(target, caster, 300000, 8, 4, LineArmorplate),
        SpellEffect.Melt => ResistedEnchant(target, caster, 8, 9, 8, LineMeltResisted, LineMelt),
        SpellEffect.Meteor => Radial(caster, target, at, 2048f, 1256f, new Dice(3, 8, 6), 0, 8, 4),
        SpellEffect.ElementalMissile => Radial(caster, target, at, 2048f, 1256f, new Dice(4, 4, 4), 0, 0, 4),
        SpellEffect.ArmoredRealm => PartyEffect(caster, at, 2),
        SpellEffect.MerlinsShield => ShownEnchant(target, caster, 120000, 19, LineMerlinsShield),
        SpellEffect.NegateMagic => NegateMagic(target),
        SpellEffect.Petrification => seams.Petrify(target, caster),
        SpellEffect.StoneToFlesh => seams.Unstone(target, caster),
        SpellEffect.Lavawalk => PartyEffect(caster, at, 4),
        SpellEffect.ReflectDamage => ShownEnchant(target, caster, 60000, 17, LineReflectDamage),
        SpellEffect.Meteorstorm => Radial(caster, target, at, 1024f, 768f, new Dice(5, 8, 8), 0, 8, 4),
        SpellEffect.Bloodlust => Enchant(target, caster, 300000, 10, 4, LineBloodlust),
        SpellEffect.Pain => Strike(target, caster, at, Focused(caster, new Dice(2, 4, 4)), 14, 0),
        SpellEffect.Enfeeble => ResistedEnchant(target, caster, 2, 2, 4, LineEnfeebleResisted, LineEnfeeble),
        SpellEffect.BloodToGold => BloodToGold(caster),
        SpellEffect.SummonCreature => Summon(caster, SummonCreatureKind, 5, SummonLimitA, power.Skill),
        SpellEffect.Dementia => Afflictions(caster, target, at, 3072f, 1520f, (int)Affliction.Insane, new Dice(4, 8, 32), 2, 1),
        SpellEffect.Frenzy => Enchant(target, caster, 300000, 18, 0, LineFrenzy),
        SpellEffect.DemonicFist => Strike(target, caster, at, Focused(caster, new Dice(6, 6, 0)), 14, 0),
        SpellEffect.VoiceOfTerror => Afflictions(caster, target, at, 2048f, 1536f, -2, new Dice(3, 5, 15), 2, 1),
        SpellEffect.SummonUndead => Summon(caster, SummonUndeadKind, 5, SummonLimitA, power.Skill),
        SpellEffect.FaceOfDeath => FaceOfDeath(target, caster),
        SpellEffect.TwistedMaster => seams.TwistedMaster(target, caster),
        SpellEffect.SummonFiend => Summon(caster, SummonFiendKind, 6, SummonLimitC, power.Skill),
        SpellEffect.Lifesteal => Lifesteal(caster, target, at),
        SpellEffect.WordOfDeath => Death(caster, target, at),
        SpellEffect.Creature1000 => Afflictions(caster, target, at, 2048f, 1536f, -2, damage.Tire(caster, new Dice(2, 8, 16)), 2, 1),
        SpellEffect.Creature1001 or SpellEffect.Creature1022 => LevelledAffliction(target, caster, at, power.Level),
        SpellEffect.Creature1005 => Strike(target, caster, at, damage.Roll(new Dice(1, 6, 2)), 14, 1),
        SpellEffect.Creature1007 => ShapeAll(target),
        SpellEffect.Creature1008 => ShapeBack(target),
        SpellEffect.Creature1009 => CreatureShape(caster),
        SpellEffect.Creature1010 => CreatureShapeHeals(caster),
        SpellEffect.Creature1011 => CreatureShapeUnenchanted(caster),
        SpellEffect.Creature1012 => Afflictions(caster, target, at, 4096f, 2048f, -3, new Dice(5, power.Level + 5, 25), 0, 1),
        SpellEffect.Creature1014 => JoinSpirit(target),
        SpellEffect.Creature1015 => Strike(target, caster, at, damage.Roll(LevelDice(power.Level)), 0, 9),
        SpellEffect.Creature1016 => Afflict(target, caster, at, 12, damage.Roll(damage.Tire(caster, new Dice(1, 24, 0))), 4),
        SpellEffect.Creature1018 => Strike(target, caster, at, damage.Roll(damage.Tire(caster, new Dice(3, 3, 3))), 14, 1),
        SpellEffect.Creature1019 => Summoned(caster, 188, 6),
        SpellEffect.Creature1020 => StrongSummon(caster, (74, 3), (1, 2)),
        SpellEffect.Creature1026 => Summoned(caster, 286, 4),
        SpellEffect.Creature1027 => Summoned(caster, 289, 5),
        SpellEffect.Creature1029 => PoisonedStrike(target, caster, at, power.Level),
        SpellEffect.Creature1030 => Summoned(caster, 44, 2),
        SpellEffect.Creature1031 => Summoned(caster, 307, 3),
        SpellEffect.Creature1033 => Summoned(caster, 160, 3),
        SpellEffect.Creature1035 => Afflictions(caster, target, at, 3072f, 1520f, (int)Affliction.Insane, damage.Tire(caster, new Dice(4, 8, 48)), 2, 1),
        SpellEffect.Creature1036 => Afflictions(caster, target, at, 3072f, 1520f, -1, damage.Tire(caster, new Dice(2, 8, 24)), 13, 1),
        SpellEffect.Creature1037 => StrongSummon(caster, (57, 3), (329, 2)),
        SpellEffect.Creature1038 => Summoned(caster, 231, 3),
        SpellEffect.Creature1039 => Summoned(caster, 159, 4),
        SpellEffect.Creature1040 => ManaFood(target, 20, LineManaFood),
        SpellEffect.Creature1041 => ManaFood(target, 50, LineManaFood),
        SpellEffect.Creature1042 => ManaFood(target, 0, LineManaFoodNone),
        SpellEffect.Creature1043 => KindAffliction(target, caster),
        SpellEffect.Creature1044 => Companion(target),
        SpellEffect.Creature1046 => Summoned(caster, 298, 4),
        _ => null,
    };

    private static SpellReport Text(int line, int mon, int amount = 0) => new(SpellLineKind.Text, line, mon, amount);

    // DamageMonster_'s line in the spell's buffer, when it wrote one
    private static SpellReport? HurtLine(bool wrote, int mon) => wrote ? new SpellReport(SpellLineKind.Effect, 0, mon, 0) : null;

    // orig: SpellCollide_ (combat.c); as the original behaves: the focused dice (DiceRoll_ then FocusValue_)
    private int Focused(int caster, Dice dice) => spellRules.Focus(caster, damage.Roll(dice));

    // orig: SpellCollide_ (combat.c); as the original behaves: a third of the level plus 1 dice of that many plus 3 sides, plus as many
    private static Dice LevelDice(int level)
    {
        var n = level / 3 + 1;
        return new Dice(n, n + 3, n);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: SpellDamage_ at reach 1024, full to 768
    private SpellReport? Strike(int target, int caster, int at, int amount, int sound, int resistance)
    {
        seams.SpellDamage(target, amount, caster, at, Reach, FullReach, sound, resistance);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: SpellAffli_ at reach 1024, full to 768
    private SpellReport? Afflict(int target, int caster, int at, int affliction, int ms, int resistance)
    {
        seams.SpellAffliction(target, affliction, ms, caster, at, Reach, FullReach, resistance);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: RadialDamage_
    private SpellReport? Radial(int caster, int target, int at, float radius, float fullRadius, Dice dice, int undeadOnly, int resistance, int effect)
    {
        seams.RadialDamage(caster, target, at, radius, fullRadius, dice, undeadOnly, resistance, effect);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: RadialAffli_
    private SpellReport? Afflictions(int caster, int target, int at, float radius, float fullRadius, int affliction, Dice seconds, int resistance, int flags)
    {
        seams.RadialAffliction(caster, target, at, radius, fullRadius, affliction, seconds, resistance, flags);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: RadialParty_ over 8192
    private SpellReport? PartyEffect(int caster, int at, int kind)
    {
        seams.RadialParty(caster, at, PartyRadius, kind);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: RadialDeath_ over 2580
    private SpellReport? Death(int caster, int target, int at)
    {
        seams.RadialDeath(caster, target, at, 2580f);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: CureMonster_ for each affliction in order
    private SpellReport? Cure(int target, params ReadOnlySpan<int> afflictions)
    {
        foreach (var a in afflictions)
        {
            seams.Cure(target, a);
        }
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a heal's amount, focused; the healer trait (OKHasTrait_ 32) adds a quarter and a draw of a quarter
    private int HealAmount(int caster, Dice dice)
    {
        var amount = Focused(caster, dice);
        if (sheet.TraitUsable(caster, (int)Trait.Healer))
        {
            var quarter = amount / 4;
            amount += random.Next(quarter) + quarter;
        }
        return amount;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: HealMonster_ shown; its line, if it wrote one
    private SpellReport? Healed(int target, int amount)
    {
        var line = spellRules.Heal(target, amount, true);
        return line == HealLine.None ? null : new SpellReport(SpellLineKind.Heal, (int)line, target, line == HealLine.CannotHeal ? 0 : spellRules.Healed);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: Remedy cures afflictions 1 and 4, then heals 4d6+8 focused
    private SpellReport? Remedy(int target, int caster)
    {
        Cure(target, 1, 4);
        return Healed(target, HealAmount(caster, new Dice(4, 6, 8)));
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: Regeneration cures afflictions 1, 4 and 2, then heals fully
    private SpellReport? Regeneration(int target)
    {
        Cure(target, 1, 4, 2);
        return Healed(target, FullHeal);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a target asleep (affliction 0) and not bound (affliction 3, both compared unsigned) is woken
    private SpellReport? Awaken(int target)
    {
        var c = table[target];
        if (c.Afflictions[Affliction.Asleep] == 0 || c.Afflictions[Affliction.Paralyzed] != 0)
        {
            return null;
        }
        seams.Unbind(target);
        return Text(LineAwaken, target);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a target asleep or bound is freed
    private SpellReport? Unbind(int target)
    {
        var c = table[target];
        if (c.Afflictions[Affliction.Asleep] == 0 && c.Afflictions[Affliction.Paralyzed] == 0)
        {
            return null;
        }
        seams.Unbind(target);
        return Text(LineUnbind, target);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: charmed for 6d5+30 seconds (DamageDice_)
    private SpellReport? Charm(int target, int caster) => seams.Charm(target, caster, 1000 * damage.Roll(new Dice(6, 5, 30)));

    // orig: SpellCollide_ (combat.c); as the original behaves: a member's spirit eye lasts 300 seconds more, focused
    private SpellReport? SpiritEye(int target, int caster)
    {
        if (target is < 0 or >= CreatureTable.PartySlots)
        {
            return null;
        }
        motion.SpiritEye[target] += spellRules.Focus(caster, 300000);
        seams.SpiritEyeTold(target);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a member's light; one brighter than 3000 lasts 180 seconds more, else it becomes 3000 for 600 more
    private SpellReport? Torchlight(int target, int caster)
    {
        if (target is < 0 or >= CreatureTable.PartySlots)
        {
            return null;
        }
        if (motion.SpellBrite[target] > 3000)
        {
            motion.SpellLight[target] += spellRules.Focus(caster, 180000);
        }
        else
        {
            var more = spellRules.Focus(caster, 600000);
            motion.SpellBrite[target] = 3000;
            motion.SpellLight[target] += more;
        }
        seams.LightTold(target);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a member's light becomes 6000 for 900 seconds more, focused
    private SpellReport? Illuminate(int target, int caster)
    {
        if (target is < 0 or >= CreatureTable.PartySlots)
        {
            return null;
        }
        var more = spellRules.Focus(caster, 900000);
        motion.SpellBrite[target] = 6000;
        motion.SpellLight[target] += more;
        seams.LightTold(target);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: the range 5000 focused, as a float (fild then fstp: rounded to nearest)
    private SpellReport? Reveal(int caster, int at)
    {
        seams.RevealCreatures(at, spellRules.Focus(caster, 5000));
        return null;
    }

    // orig: SpellCollide_ (combat.c)
    // as the original behaves: affliction 1 ends (on the member's sheet too), then enchantment 11 of power 4 for 300 seconds, focused
    private SpellReport? HeroicMight(int target, int caster)
    {
        var c = table[target];
        c.Afflictions[Affliction.Frightened] = 0;
        if (target < CreatureTable.PartySlots)
        {
            c.MemberAfflictions[Affliction.Frightened] = 0;
        }
        seams.AddEnchant(target, 11, 4, spellRules.Focus(caster, 300000));
        return Text(LineHeroicMight, target);
    }

    // orig: SpellCollide_ (combat.c)
    // as the original behaves: an NPC in play and alive; the focused 100 against its resistance 2, then a draw of 100 below it reads its mind
    private SpellReport? Mindleech(int target, int caster)
    {
        var c = table[target];
        if (c.InUse == 0 || c.DeathState != 0 || c.Npc is null)
        {
            return null;
        }
        var chance = specials.Resist(target, 2, spellRules.Focus(caster, 100), caster);
        if (random.Next(100) < chance)
        {
            seams.ReadMind(caster, target);
            return null;
        }
        return Text(LineMindResisted, target);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: the common enchantment: a target not dying, the time focused
    private SpellReport? Enchant(int target, int caster, int ms, int enchant, int power, int line)
    {
        if (table[target].DeathState != 0)
        {
            return null;
        }
        seams.AddEnchant(target, enchant, power, spellRules.Focus(caster, ms));
        return Text(line, target);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: an enchantment of power 0 with its visual (effect 66) when the caster is a slot
    private SpellReport? ShownEnchant(int target, int caster, int ms, int enchant, int line)
    {
        if (table[target].DeathState != 0)
        {
            return null;
        }
        if (caster >= 0)
        {
            seams.StartEffect(caster, target, 66);
        }
        seams.AddEnchant(target, enchant, 0, spellRules.Focus(caster, ms));
        return Text(line, target);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: 180 seconds focused, against the target's resistance; the spell-power trait (4) of the caster adds a
    // draw of 2 and a fifth, the resisting trait (47) of the target takes them away; nothing left is resisted; a dying target takes nothing and no line
    private SpellReport? ResistedEnchant(int target, int caster, int resistance, int enchant, int power, int resistedLine, int line)
    {
        var ms = specials.Resist(target, resistance, spellRules.Focus(caster, 180000), caster);
        if (sheet.HasTrait(caster, (int)Trait.Spellfire))
        {
            ms += random.Next(2) + ms / 5;
        }
        if (sheet.HasTrait(target, (int)Trait.ArcaneVoid))
        {
            ms -= random.Next(2) + ms / 5;
        }
        if (ms <= 0)
        {
            return Text(resistedLine, target);
        }
        if (table[target].DeathState != 0)
        {
            return null;
        }
        seams.AddEnchant(target, enchant, power, ms);
        return Text(line, target);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a creature whose AI flags have bit 8 cannot be shadowed; else enchantment 3 for 300 seconds focused
    private SpellReport? Shadow(int target, int caster)
    {
        if ((table[target].AiFlags & CreatureFlags.Unseen) != 0)
        {
            return Text(LineShadowRefused, target);
        }
        seams.AddEnchant(target, 3, 0, spellRules.Focus(caster, 300000));
        return Text(LineShadow, target);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: every enchantment ends
    private SpellReport? NegateMagic(int target)
    {
        seams.RemoveAllEnchantments(target);
        return Text(LineNegateMagic, target);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: cold damage 2d5+2 focused, then affliction 3 for (2d5+10) seconds focused
    private SpellReport? Freeze(int target, int caster, int at)
    {
        Strike(target, caster, at, Focused(caster, new Dice(2, 5, 2)), 11, 6);
        return Afflict(target, caster, at, 3, spellRules.Focus(caster, 1000 * damage.Roll(new Dice(2, 5, 10))), 3);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: BanishMonster_
    private SpellReport? Banish(int target)
    {
        seams.Banish(target);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: TeleportToPortal_
    private SpellReport? Gate(int target)
    {
        seams.TeleportToPortal(target);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: PryTheBox_ with the skill plus 1
    private SpellReport? PryTheBox(int caster, int target, int skill, int how)
    {
        seams.PryTheBox(caster, target, skill + 1, how);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: poison of strength skill + 1 + (focused 2 - 2), resisted with kind 15
    private SpellReport? VenomBite(int target, int caster, int skill)
    {
        var focus = spellRules.Focus(caster, 2);
        seams.Poison(target, caster, skill + 1 + (focus - 2), 15);
        return null;
    }

    // orig: SpellCollide_ (combat.c)
    // as the original behaves: a member on the open levels (0, 3, 11) whose group (pc +0x2758, the creature's Group) is the caster's goes
    // home: its place is kept to
    // return to, the town becomes the caster's home town and the game state asks for the change. Anything else: nothing happens (the line).
    // C: the places are copied through the x87 (fld/fstp: the same values; a signalling NaN would come back quiet)
    private SpellReport? CallOfHome(int target, int caster)
    {
        if (target is >= 0 and < CreatureTable.PartySlots && state.Spoke is 0 or 3 or 11 && table[target].Group == table[caster].Group)
        {
            state.PortalHomeReturn[target] = 1;
            state.PortalHome[target] = table[target].Position;
            state.TownNumber = state.MemberHomeTown[caster];
            state.GameState = GameStateGoHome;
            return null;
        }
        return Text(LineNothing, CreatureTable.NoTarget);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a member sets the level's portal at the target's place; on level 12 nothing happens (the line)
    private SpellReport? CreatePortal(int target, int caster)
    {
        if (state.Spoke == SpokeNoPortal)
        {
            return Text(LineNothing, CreatureTable.NoTarget);
        }
        if (caster is < 0 or >= CreatureTable.PartySlots)
        {
            return null;
        }
        state.PortalBase[state.Spoke] = table[target].Position;
        state.PortalFlag[state.Spoke] = 1;
        return Text(LinePortalSet, CreatureTable.NoTarget);
    }

    // orig: SpellCollide_ (combat.c)
    // as the original behaves: a caster with more than 1 hit point gives up half (a word, halved toward 0, at least 1) for the party's effect 3
    private SpellReport? BreathOfAir(int caster, int at)
    {
        if (caster < 0 || table[caster].HitPoints <= 1)
        {
            return null;
        }
        var c = table[caster];
        c.HitPoints = (short)(c.HitPoints / 2);
        if (c.HitPoints < 1)
        {
            c.HitPoints = 1;
        }
        return PartyEffect(caster, at, 3);
    }

    // orig: SpellCollide_ (combat.c)
    // as the original behaves: a caster in play, alive, with more than 1 most hit point loses one (its hit points no more than that)
    // a member's sheet follows; gold and the state are told. Otherwise nothing happens (the line).
    private SpellReport? BloodToGold(int caster)
    {
        if (caster < 0)
        {
            return Text(LineNothing, CreatureTable.NoTarget);
        }
        var c = table[caster];
        if (c.InUse == 0 || c.DeathState != 0 || c.MaxHitPoints <= 1)
        {
            return Text(LineNothing, CreatureTable.NoTarget);
        }
        c.MaxHitPoints--;
        if (c.HitPoints > c.MaxHitPoints)
        {
            c.HitPoints = c.MaxHitPoints;
        }
        if (caster < CreatureTable.PartySlots)
        {
            state.MemberMaxHitPoints[caster] = c.MaxHitPoints;
            c.MemberHitPoints = c.HitPoints;
        }
        seams.GoldTold(caster, 50);
        seams.StateTold(caster);
        return Text(LineBloodToGold, caster);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: Face of Death slays, focused; each line is sent as it stands, the log shown, and the buffer emptied
    private SpellReport? FaceOfDeath(int target, int caster)
    {
        var (first, second) = spellRules.Slay(target, caster, true);
        if (first != SlayLine.None)
        {
            seams.Log.Report(new SpellReport(SpellLineKind.Slay, (int)first, target, 0));
        }
        if (second != SlayLine.None)
        {
            seams.Log.Report(new SpellReport(SpellLineKind.Slay, (int)second, target, 0));
        }
        seams.Log.ShowMessages();
        return null;
    }

    // orig: SpellCollide_ (combat.c)
    // as the original behaves: a caster in play and alive spends half its hit points (halved toward 0) as dice: below 8 one die of that
    // many sides, else sevens: count a seventh, bonus the remainder plus the count. It hurts itself by count times sides (sound 4, kind 0); a caster it kills gives no
    // dice. Then the dice hit near the place.
    private SpellReport? Lifesteal(int caster, int target, int at)
    {
        var dice = new Dice(0, 0, 0);
        var wrote = false;
        if (caster >= 0 && table[caster].InUse != 0 && table[caster].DeathState == 0)
        {
            var half = table[caster].HitPoints / 2;
            dice = half <= 7 ? new Dice(1, half, 0) : new Dice(half / 7, 7, half % 7 + half / 7);
            steps.Hurt(caster, dice.Count * dice.Sides, NoAttacker, 4, 0);
            wrote = steps.HurtWroteLine();
            if (table[caster].DeathState != 0)
            {
                dice = dice with { Count = 0 };
            }
        }
        if (dice.Count > 0)
        {
            Radial(caster, target, at, 3072f, 1580f, dice, 0, 0, -1);
        }
        return HurtLine(wrote, caster);
    }

    // orig: SpellCollide_ (combat.c)
    // as the original behaves: a levelled damage (no focus), then affliction 9 for (5 dice of level + 5 sides, plus twice the level) seconds
    private SpellReport? LevelledAffliction(int target, int caster, int at, int level)
    {
        Strike(target, caster, at, damage.Roll(LevelDice(level)), 0, 9);
        return Afflict(target, caster, at, 9, 1000 * damage.Roll(new Dice(5, level + 5, 2 * level)), 9);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a levelled damage (no focus), then poison of strength 1, resisted with kind 30
    private SpellReport? PoisonedStrike(int target, int caster, int at, int level)
    {
        Strike(target, caster, at, damage.Roll(LevelDice(level)), 0, 9);
        seams.Poison(target, caster, 1, 30);
        return null;
    }

    // orig: SpellCollide_ (combat.c)
    // as the original behaves: a member target and every other member in play and not yet changed (pc +0x2762) take their other shape
    // a creature target cannot (the line). The party's count is read again at each turn.
    private SpellReport? ShapeAll(int target)
    {
        if (target >= CreatureTable.PartySlots)
        {
            return Text(LineNoShapeCreature, target);
        }
        seams.Polymorph(target, 1);
        for (var i = 0; i < world.Party.Count; i++)
        {
            var member = world.Party[i];
            if (member != target && table[member].InUse != 0 && party[member]!.WisdomTest == 0)
            {
                seams.Polymorph(member, 1);
            }
        }
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a member in its other shape (pc +0x2762) takes its own back; a creature cannot (the line)
    private SpellReport? ShapeBack(int target)
    {
        if (target >= CreatureTable.PartySlots)
        {
            return Text(LineNoShapeMember, target);
        }
        if (party[target]!.WisdomTest != 0)
        {
            seams.Polymorph(target, 0);
        }
        return null;
    }

    // orig: SpellCollide_ (combat.c)
    // as the original behaves: a creature caster in play and not dead (dying below 3) changes shape (kind 3, effect 119); a member writes the line
    private SpellReport? CreatureShape(int caster)
    {
        if (caster < 0)
        {
            return null;
        }
        if (caster < CreatureTable.PartySlots)
        {
            return Text(LinePolymorphMember, caster);
        }
        if (table[caster].InUse == 0 || table[caster].DeathState >= DeathStates.Dead)
        {
            return null;
        }
        seams.PolymorphTold(caster, 3, 119);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a caster in play changes shape with its visual (72) and heals fully, its heal line dropped
    private SpellReport? CreatureShapeHeals(int caster)
    {
        if (caster < 0 || table[caster].InUse == 0)
        {
            return null;
        }
        seams.StartEffect(caster, caster, 72);
        seams.PolymorphTold(caster, 4, 71);
        spellRules.Heal(caster, FullHeal, false);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a caster in play changes shape and loses every enchantment
    private SpellReport? CreatureShapeUnenchanted(int caster)
    {
        if (caster < 0 || table[caster].InUse == 0)
        {
            return null;
        }
        seams.PolymorphTold(caster, 5, 71);
        seams.RemoveAllEnchantments(caster);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a target in play is joined by its spirit; the line is emptied
    private SpellReport? JoinSpirit(int target)
    {
        if (table[target].InUse != 0)
        {
            seams.SpiritJoinTold(target);
            seams.JoinWithSpirit(target);
        }
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a summoning's own kind and count (how 1)
    private SpellReport? Summoned(int caster, int kind, int count) => seams.Summon(caster, kind, count, SummonHow);

    // orig: SpellCollide_ (combat.c); as the original behaves: a caster whose type's level is above 10 summons the strong kind, else the weak
    private SpellReport? StrongSummon(int caster, (int Kind, int Count) strong, (int Kind, int Count) weak)
    {
        var (kind, count) = table[caster].Type is { Level: > LevelPlenty } ? strong : weak;
        return Summoned(caster, kind, count);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: mana food of the percent, the line naming the target (and the percent)
    private SpellReport? ManaFood(int target, int percent, int line)
    {
        seams.ManaFood(target, percent);
        return Text(line, target, percent);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a creature (not a member) in play and alive of kind 23 or 347 is afflicted (0) for 600 seconds
    private SpellReport? KindAffliction(int target, int caster)
    {
        var c = table[target];
        if (c.InUse == 0 || c.DeathState != 0 || target < CreatureTable.PartySlots || c.Kind is not (23 or 347))
        {
            return null;
        }
        seams.Afflict(target, caster, 0, 600000);
        return null;
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: a member's companion (kind 147) comes (how 2) unless one is in the world (the line)
    private SpellReport? Companion(int target)
    {
        if (target is < 0 or >= CreatureTable.PartySlots)
        {
            return null;
        }
        if (seams.CreatureExists(147))
        {
            return Text(LineCompanionThere, target);
        }
        return seams.Summon(target, 147, 1, CompanionHow);
    }

    // orig: SpellCollide_ (combat.c); as the original behaves: Summon Creature's kinds by tier
    private int SummonCreatureKind(int tier) => tier switch
    {
        <= 1 => random.Next(2) != 0 ? 6 : 259,
        2 => random.Next(2) != 0 ? 188 : 258,
        3 => 173,
        4 => random.Next(2) != 0 ? 143 : 170,
        _ => random.Next(2) != 0 ? 242 : 283,
    };

    // orig: SpellCollide_ (combat.c); as the original behaves: Summon Undead's kinds by tier
    private int SummonUndeadKind(int tier) => tier switch
    {
        <= 1 => 1,
        2 => 329,
        3 => random.Next(3) != 0 ? (random.Next(2) != 0 ? 3 : 7) : 200,
        4 => random.Next(3) != 0 ? (random.Next(2) != 0 ? 281 : 268) : 163,
        _ => random.Next(2) != 0 ? 230 : 228,
    };

    // orig: SpellCollide_ (combat.c); as the original behaves: Summon Fiend's kinds by tier
    private int SummonFiendKind(int tier) => tier switch
    {
        <= 1 => 75,
        2 => 343,
        3 => 279,
        4 => 307,
        5 => random.Next(2) != 0 ? 340 : 350,
        _ => 342,
    };

    // orig: SpellCollide_ (combat.c)
    // as the original behaves: the tier starts at the skill (1 to the top) and falls by one on each draw of 2 that comes 0, down to 1
    // the count starts at 2 below tier 3, else 1, and grows by one for each 0 in a draw of 2 for each point of skill above the tier; then at least 1, at most the
    // tier's limit. The kind is drawn for the tier after the count; the summoning is told how 0.
    private SpellReport? Summon(int caster, Func<int, int> kindOf, int top, ReadOnlySpan<int> limits, int skill)
    {
        var tier = skill < top ? skill : top;
        if (tier < 1)
        {
            tier = 1;
        }
        while (tier > 1 && random.Next(2) == 0)
        {
            tier--;
        }
        var count = tier < 3 ? 2 : 1;
        for (var i = skill; i > tier; i--)
        {
            if (random.Next(2) == 0)
            {
                count++;
            }
        }
        count = count < 1 ? 1 : count > limits[tier] ? limits[tier] : count;
        return seams.Summon(caster, kindOf(tier), count, SkillSummonHow);
    }
}
