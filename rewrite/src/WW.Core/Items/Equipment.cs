using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>A spell's place in the spell table, as the item rules read it.</summary>
/// <param name="Id">The external id.</param>
/// <param name="School">The school, -1 none.</param>
/// <param name="Level">The level: the word of the school's known spells.</param>
/// <param name="Slot">The bit plus one in that word.</param>
/// <param name="Mana">Its mana: the least a school's most mana is raised to when the spell is learnt from an item.</param>
/// <param name="NeedsTarget">Whether it needs a target (+0x2A): the ready mode of a readied wand of it takes it.</param>
// orig: _gSpellData (d6glob.c); the row's id (+0x20), school (+0x22), level (+0x23), slot (+0x24), mana (+0x28), needs a target (+0x2A)
public readonly record struct SpellPlace(short Id, sbyte School, byte Level, byte Slot, short Mana, byte NeedsTarget = 0);

/// <summary>The spell rules the item rules ask.</summary>
// new: the seams of Equipment, by the original callee each stands for
public interface IItemSpellSeams
{
    /// <summary>The highest level of spell the member can learn.</summary>
    // orig: SpellLevelTest_ (pccreate.c) seam: the spells
    int HighestSpellLevel(PartyMember member);

    /// <summary>The highest level of spell the member can learn in the spell's school (the original passes the school; the walk's seam has none).</summary>
    // orig: SpellLevelTest_ (pccreate.c) seam: ItemIsRestricted_ calls it with the spell's school in edx
    int HighestSpellLevel(PartyMember member, int school) => HighestSpellLevel(member);
}

/// <summary>The spell row of an item's external spell id (the fight's <see cref="Fight.SpellRules"/>, or the town's table).</summary>
// new: the one rule of the fight's spells the use rules need
public interface IItemSpellIndex
{
    /// <summary>The spell row of an item's external spell id; -1 none.</summary>
    // orig: ItemSpell_ (combat.c)
    int ItemSpell(int id);
}

/// <summary>
/// Who may use and wear what, and what a member's worn items make of it: the restrictions, the places an item may be worn, and the sums of armour,
/// ratings and resistances that wearing gives.
/// </summary>
// orig: IsItemUsableByPC_ (townsmit.c), ItemIsRestricted_, ItemIsUsable_, ItemIsResource_
// orig: ItemIsEquipable_, GetValidEquipSlots_, CheckEquipItem_ (pcinvent.c), ReEquip_, SetPCThHc_
// orig: ClearWeapons_ (pccreate.c)
// as the original behaves; tests: WW.FunctionTests ItemAdapters
// a member outside the world (party creation) has no fight: its spell rules and seams are absent, and only the wand's spell test needs them
public sealed class Equipment(ItemMaker maker, IReadOnlyList<IconSize> icons, IReadOnlyList<SpellPlace> spells, IItemSpellIndex? spellRules, IItemSpellSeams? spellSeams)
{
    /// <summary>The pack's slots, 0 to 55.</summary>
    public const int PackSlots = 56;
    /// <summary>The first of the four natural weapons (fists, feet...), kinds 1 to 4.</summary>
    public const int FirstNatural = 56;
    /// <summary>The first worn slot.</summary>
    public const int FirstWorn = 60;
    /// <summary>The slots of a record.</summary>
    public const int Slots = PartyMember.ItemCount;
    /// <summary>The worn weapon's slot and the other hand's (a bow, a shield, clothing for the hand).</summary>
    public const int WornWeapon = 66, WornOther = 67;
    /// <summary>The pouches (ammunition, thrown weapons) and the belt (small items).</summary>
    public const int FirstPouch = 68, LastPouch = 70, FirstBelt = 75, LastBelt = 77;
    /// <summary>The two worn slots the order's dress is told by (armour parts 0 and 1).</summary>
    public const int DressSlot = 62, RobeSlot = 63;
    /// <summary>The places in <see cref="PartyMember.Ready"/>: the hand, the second hand, the other weapon, the ammunition.</summary>
    public const int ReadyHand = 0, ReadySecond = 1, ReadyThrown = 2, ReadyAmmunition = 4;
    /// <summary>No slot.</summary>
    public const short NoSlot = -1;
    /// <summary>The trait that lets a member read books without the skill.</summary>
    /// <summary>The trait that adds to the armour of a member in its order's dress.</summary>
    /// <summary>The skill that reads books (pc +0x180).</summary>
    /// <summary>The skill that gives a second natural weapon (pc +0x154).</summary>

    // the worn slot of each armour part, and of each kind of jewelry (the second ring may go to either of two)
    private static ReadOnlySpan<int> ArmorSlots => [62, 63, 61, 65, 64, 60];
    private static ReadOnlySpan<int> JewelrySlots => [72, 71, 74, WornOther];
    private const int SecondRing = 73;

    // the weights of the five body parts in the armour class, percent (the table after the armour code: 40, 30, 20, 15, 15; the sixth part counts as the third)
    private static ReadOnlySpan<int> PartWeights => [40, 30, 20, 15, 15];
    private const int Parts = 6, WeightedParts = 5, LegsPart = 2, ArmsPart = 5;
    private const int AlignmentBand = 33, Bands = 2;
    private const int RaceBit = 0, ClassBit = 10, SexBit = 25, BandBit = 27;
    private const short NaturalHand = FirstNatural, NaturalSecond = FirstNatural + 1;

    // the robes and their matching dress: a robe of the first list, or of the second with its dress of the third, is the order's dress
    private static ReadOnlySpan<short> OrderRobes => [0x255, 0x273, 0x277, 0x256, 0x274, 0x278, 0x257, 0x275, 0x279, 0x258, 0x276, 0x27A, 0x29C];
    private static ReadOnlySpan<short> PairedRobes => [0x2C, 0x270, 0x21F, 0x29D, 0x223, 0x29E];
    private static ReadOnlySpan<short> PairedDress => [0x2D, 0x271, 0x220, 0x29F, 0x224, 0x2A0];

    private ItemKind Kind(int id) => maker.Kinds[id];

    /// <summary>Whether the member may use a kind at all: its race, class, sex and alignment band are not restricted, and a book needs the reading skill or trait.</summary>
    // orig: IsItemUsableByPC_ (townsmit.c); as the original behaves; C: the shifts take their count modulo 32, as x86's
    public bool MayUse(PartyMember member, int kind)
    {
        var band = member.Alignment / AlignmentBand;
        band = band < 0 ? 0 : band > Bands ? Bands : band;
        var k = Kind(kind);
        if ((k.Restrictions & (1u << (member.Race + RaceBit))) != 0 || (k.Restrictions & (1u << (member.ClassCode + ClassBit))) != 0
            || (k.Restrictions & (1u << (member.Sex + SexBit))) != 0 || (k.Restrictions & (1u << (band + BandBit))) != 0)
        {
            return false;
        }
        return k.Category != ItemKind.Book || member.SkillPoints[(int)Skill.Music] > 0 || member.HasTrait(Trait.Musician);
    }

    /// <summary>1 when the member may not use the kind; for a wand of a spell, -1 when the member knows the spell already, 1 when the spell is above its level; else 0.</summary>
    // orig: ItemIsRestricted_ (pcinvent.c); ItemSpell_ (combat.c) is the fight's SpellRules.ItemSpell (items part 2 merged the copies)
    // as the original behaves
    public int Restricted(PartyMember member, int kind)
    {
        if (!MayUse(member, kind))
        {
            return 1;
        }
        var k = Kind(kind);
        if (k.Category != ItemKind.Wand || k.InvokeKind != WandSpell)
        {
            return 0;
        }
        var place = spells[(spellRules ?? throw OutsideTheWorld()).ItemSpell(k.InvokeParameter)];
        if ((member.SpellsKnown[place.School * SchoolWords + place.Level] & (1u << (place.Slot - 1))) != 0)
        {
            return -1;
        }
        return place.Level > (spellSeams ?? throw OutsideTheWorld()).HighestSpellLevel(member, place.School) ? 1 : 0;
    }

    // a rule that needs the fight, asked of a member outside the world
    internal static InvalidOperationException OutsideTheWorld() => new("this rule needs the fight's rules, and the member is outside the world (party creation)");

    private const int WandSpell = 4, SchoolWords = PartyMember.SpellWordsPerSchool;

    // the abilities the ratings read (the record's order: strength, intellect, spirituality, dexterity, agility, ...)
    private const int DexterityScore = 3, AgilityScore = 4;

    /// <summary>Whether the item in a slot can be used from the pack: a usable kind or a spell in it, and not restricted.</summary>
    // orig: ItemIsUsable_ (pcinvent.c); as the original behaves; C: the kind is the caller's, the spell the slot's; a known wand's -1 does not make it unusable
    public bool Usable(PartyMember member, int kind, int slot)
    {
        var k = Kind(kind);
        if ((k.StyleB & NotUsable) != 0)
        {
            return false;
        }
        var use = k.UseKind > 0 || member.Items[slot].Spell > 0;
        var restricted = Restricted(member, kind);   // C: asked whether or not the item is usable (it may ask the spell rules)
        return use && restricted <= 0;
    }

    private const byte NotUsable = 0x20;

    /// <summary>For a resource in a slot, its subtype plus one (negative in the second inventory mode); else 0.</summary>
    // orig: ItemIsResource_ (pcinvent.c); as the original behaves; the mode is the screen's global gINVType
    public int Resource(PartyMember member, int slot, bool secondMode)
    {
        var id = member.Items[slot].Id;
        if (id == 0 || Kind(id).Category != ItemKind.Resource)
        {
            return 0;
        }
        var value = Kind(id).WeaponKind + 1;
        return secondMode ? -value : value;
    }

    /// <summary>Whether the item in a slot can be worn: not restricted, and of a worn type (weapon to jewelry, or clothing).</summary>
    // orig: ItemIsEquipable_ (pcinvent.c); as the original behaves; C: the type is compared unsigned
    public bool Wearable(PartyMember member, int slot)
    {
        var id = member.Items[slot].Id;
        if (Restricted(member, id) > 0)
        {
            return false;
        }
        int type = (ushort)Kind(id).Category;
        return type is >= 1 and <= ItemKind.Jewelry || type == ItemKind.Clothing;
    }

    /// <summary>The worn slots a kind may go to, a bit per slot from 60: none for a kind the member may not use.</summary>
    // orig: GetValidEquipSlots_ (pcinvent.c); as the original behaves; jump tables at the original's three switches
    public int WornSlots(PartyMember member, int kind)
    {
        if (kind == 0 || !MayUse(member, kind))
        {
            return 0;
        }
        var k = Kind(kind);
        return (int)(ushort)k.Category switch
        {
            1 => (k.Flags & ItemKind.Thrusts) != 0 || (k.Flags & ItemKind.Unwieldy) != 0 ? 0x80 : k.WeaponKind switch { 0 => 0x40, 1 => 0x780, _ => 0x80 },
            2 => 0x700,
            3 => k.WeaponKind switch { 0 => 4, 1 => 8, 2 => 2, 3 => 0x20, 4 => 0x10, 5 => 1, _ => 0 },
            4 or ItemKind.Clothing => 0x80,
            ItemKind.Jewelry => k.WeaponKind switch { 0 => 0x3000, 1 => 0x800, 2 => 0x4000, 3 => 0x80, _ => 0 },
            0 or (>= 6 and <= 11) => Small(kind) ? 0x38000 : 0,
            _ => 0,
        };
    }

    private bool Small(int kind)
    {
        var size = icons[Kind(kind).Icon];
        return size.Width <= 1 && size.Height <= 1;
    }

    /// <summary>
    /// Whether the item being dragged may be put in a worn slot: 0 yes, -1 no. Nothing dragged (no slot selected or no item) is a yes. Two-handed items
    /// keep the other hand empty; an exclusive armour keeps the robe off.
    /// </summary>
    // orig: CheckEquipItem_ (pcinvent.c); as the original behaves; the dragged item and the selected slot are the screen's globals (_selectInvSlot)
    public int MayWear(PartyMember member, int slot, int selected, int dragged)
    {
        const int Yes = 0, No = -1;
        if (selected == NoSlot || dragged == 0)
        {
            return Yes;
        }
        if (!MayUse(member, dragged))
        {
            return No;
        }
        var k = Kind(dragged);
        switch ((int)(ushort)k.Category)
        {
            case 1:
                if ((k.Flags & ItemKind.Thrusts) != 0 || (k.Flags & ItemKind.Unwieldy) != 0)
                {
                    return slot == WornOther ? Hands(member, dragged, WornWeapon) : No;
                }
                if (k.WeaponKind == ItemKind.CloseWeapon)
                {
                    return slot == WornWeapon ? Hands(member, dragged, WornOther) : No;
                }
                if (k.WeaponKind == ItemKind.ThrownWeapon)
                {
                    return slot == WornOther ? Hands(member, dragged, WornWeapon) : slot is >= FirstPouch and <= LastPouch ? Yes : No;
                }
                return slot == WornOther ? Hands(member, dragged, WornWeapon) : No;
            case 2:
                return slot is >= FirstPouch and <= LastPouch ? Yes : No;
            case 3:
                if (k.WeaponKind is >= 0 and < Parts && slot != ArmorSlots[k.WeaponKind])
                {
                    return No;
                }
                return (k.Flags & ItemKind.Exclusive) != 0 && member.Items[RobeSlot].Id != 0 ? No : Yes;
            case 4:
            case ItemKind.Clothing:
                return slot == WornOther ? Hands(member, dragged, WornWeapon) : No;
            case ItemKind.Jewelry:
                if (k.WeaponKind is < 0 or >= 4)
                {
                    return Yes;
                }
                return slot == JewelrySlots[k.WeaponKind] || (k.WeaponKind == 0 && slot == SecondRing) ? Yes : No;
            case 0 or (>= 6 and <= 11):
                return slot is >= FirstBelt and <= LastBelt && Small(dragged) ? Yes : No;
            default:
                return No;
        }
    }

    // the other hand's item: none is a yes; a two-handed item on either side is a no
    private int Hands(PartyMember member, int dragged, int otherHand)
    {
        var other = member.Items[otherHand].Id;
        if (other == 0)
        {
            return 0;
        }
        return (Kind(dragged).Flags & ItemKind.TwoHanded) != 0 || (Kind(other).Flags & ItemKind.TwoHanded) != 0 ? -1 : 0;
    }

    /// <summary>The natural weapons are made again (kinds 1 to 4 in slots 56 to 59) and the hands hold the first.</summary>
    // orig: ClearWeapons_ (pccreate.c); as the original behaves
    public void MakeNaturalWeapons(PartyMember member)
    {
        for (var n = 0; n < 4; n++)
        {
            maker.Make(member.Items[FirstNatural + n], 1 + n, MakeMode.Whole);
        }
        member.Ready[0] = NaturalHand;
        for (var r = 1; r < PartyMember.ReadyCount; r++)
        {
            member.Ready[r] = NoSlot;
        }
    }

    /// <summary>
    /// After the worn items changed: marks what is worn, makes the natural weapons again and readies the worn weapons, ammunition and shield, and sums
    /// the armour class, the ratings and the resistances that the worn items give.
    /// </summary>
    // orig: ReEquip_ (pccreate.c)
    // as the original behaves; C: the words are 16 bits; the armour's sums are divided by 100 toward zero; the sixth body part adds to the third
    public void Wear(PartyMember member)
    {
        var items = member.Items;
        for (var s = 0; s < PackSlots; s++)
        {
            items[s].Flags &= unchecked((byte)~InventoryItem.Equipped);
        }
        for (var s = FirstWorn; s < Slots; s++)
        {
            if (items[s].Id == 0)
            {
                items[s].Flags = 0;
                items[s].FlagsHigh = 0;
            }
            else
            {
                items[s].Flags |= InventoryItem.Equipped;
            }
        }
        var oldHand = member.Ready[ReadyHand];
        var oldThrown = member.Ready[ReadyThrown];
        MakeNaturalWeapons(member);
        member.ArmorClass = 0;
        member.ArmorClassFine = 0;
        member.ShieldRating = 0;
        SetRatings(member);
        member.BaseResistances.CopyTo(member.Resistances, 0);
        var armor = new int[Parts];
        var penalty = new int[Parts];
        var resist = new int[Parts, InventoryItem.ResistanceCount];
        var ammunitionKind = -1;
        var dressed = false;
        for (var s = FirstWorn; s < Slots; s++)
        {
            var it = items[s];
            if (it.Id == 0)
            {
                continue;
            }
            var k = Kind(it.Id);
            if (k.Cursed == 1)
            {
                it.Flags |= InventoryItem.CursedWorn;
            }
            switch (k.Category)
            {
                case ItemKind.Weapon:
                    ReadyWeapon(member, k, (short)s);
                    if (k.WeaponKind == ItemKind.Bow)
                    {
                        ammunitionKind = k.AmmunitionKind;
                    }
                    break;
                case ItemKind.Ammunition:
                    if (member.Ready[ReadyAmmunition] == NoSlot && k.WeaponKind == ammunitionKind)
                    {
                        member.Ready[ReadyAmmunition] = (short)s;
                    }
                    break;
                case ItemKind.Armor:
                    if (k.WeaponKind is < 0 or >= Parts)
                    {
                        break;   // the original writes a debug line (D6Debug_) for armour of no body part
                    }
                    armor[k.WeaponKind] += it.ArmorClass;
                    penalty[k.WeaponKind] += it.Penalty;
                    for (var r = 0; r < InventoryItem.ResistanceCount; r++)
                    {
                        resist[k.WeaponKind, r] += it.Resistances[r];
                    }
                    dressed |= (k.Flags & ItemKind.Exclusive) != 0;
                    break;
                case ItemKind.Shield:
                    member.ShieldRating += it.ArmorClass;
                    break;
                case ItemKind.Jewelry:
                    member.ArmorClass += it.ArmorClass;
                    member.ParryRating += it.Penalty;
                    member.HitRating += it.HitBonus;
                    for (var r = 0; r < InventoryItem.ResistanceCount; r++)
                    {
                        member.Resistances[r] += it.Resistances[r];
                    }
                    break;
            }
        }
        dressed |= InOrderDress(items[DressSlot].Id, items[RobeSlot].Id);
        armor[LegsPart] += armor[ArmsPart];
        penalty[LegsPart] += penalty[ArmsPart];
        int armorSum = 0, penaltySum = 0;
        for (var p = 0; p < WeightedParts; p++)
        {
            armorSum += armor[p] * PartWeights[p];
            penaltySum += penalty[p] * PartWeights[p];
        }
        member.ArmorClassFine = member.ArmorClass * 100 + armorSum;   // C: the dword at +0x120 shifted right 16 is the word at +0x122 (the armour class with the jewelry), not the parry rating
        member.ParryRating += (short)(penaltySum / 100);
        member.ArmorClass += (short)(armorSum / 100);
        if (dressed && member.HasTrait(Trait.SpiritShield))
        {
            member.ArmorClass += 4;
            member.ArmorClassFine += 400;
        }
        for (var r = 0; r < InventoryItem.ResistanceCount; r++)
        {
            resist[LegsPart, r] += resist[ArmsPart, r];
            var sum = 0;
            for (var p = 0; p < WeightedParts; p++)
            {
                sum += resist[p, r] * PartWeights[p];
            }
            var value = (short)(member.Resistances[r] + sum / 100);
            member.Resistances[r] = value > 100 ? (short)100 : value < 0 ? (short)0 : value;
        }
        SecondFist(member);
        if (member.Ready[ReadyHand] == oldThrown && member.Ready[ReadyThrown] == oldHand)
        {
            member.Ready[ReadyHand] = oldHand;
            member.Ready[ReadyThrown] = oldThrown;
        }
    }

    // a worn weapon goes to the hand (a close weapon), the second hand (a close weapon for one hand, thrusting) or the thrown place (any other, if free)
    private static void ReadyWeapon(PartyMember member, ItemKind k, short slot)
    {
        if (k.WeaponKind == ItemKind.CloseWeapon)
        {
            var second = (k.Flags & ItemKind.Thrusts) != 0 && (k.Flags & ItemKind.TwoHanded) == 0;
            member.Ready[second ? ReadySecond : ReadyHand] = slot;
        }
        else if (member.Ready[ReadyThrown] == NoSlot)
        {
            member.Ready[ReadyThrown] = slot;
        }
    }

    private static bool InOrderDress(short robe, short dress) =>
        OrderRobes.Contains(robe) || (PairedRobes.Contains(robe) && PairedDress.Contains(dress));

    /// <summary>With fists only in hand and the skill of the second fist, the second hand holds the second natural weapon.</summary>
    // orig: ReEquip_ (pccreate.c), ProcMsgZEROINVITEM_ (network.c); the same test at the end of both, as the original behaves
    public static void SecondFist(PartyMember member)
    {
        if (member.Ready[ReadyHand] == NaturalHand && member.Ready[ReadySecond] == NoSlot && member.Ready[ReadyThrown] == NoSlot
            && member.SkillPoints[(int)Skill.KungFu] > 0)
        {
            member.Ready[ReadySecond] = NaturalSecond;
        }
    }

    /// <summary>
    /// The to-hit and parry ratings from the member's roles: each role with a level adds its share, the sums are averaged over the roles, then the
    /// dexterity, the body and the agility adjust them.
    /// </summary>
    // orig: SetPCThHc_ (pccreate.c); as the original behaves; C: every division truncates toward zero; the member's own role counts its level (at least 1)
    public static void SetRatings(PartyMember member)
    {
        int hit = 0, parry = 0, roles = 0;
        for (var r = 0; r < PartyMember.RoleCount; r++)
        {
            int level = r == member.ClassCode ? (member.Level < 1 ? 1 : member.Level) : member.RoleLevels[r];
            if (level <= 0)
            {
                continue;
            }
            var share = ShareOf(r);
            hit += level * share.HitTimes / share.HitPer;
            parry += level / share.ParryPer;
            roles++;
        }
        if (roles != 0)
        {
            hit /= roles;
            parry /= roles;
        }
        hit += member.Abilities[DexterityScore] / 3 - 3;
        member.HitRating = (short)(hit + 10);
        parry += 6 - member.BodyWeight / 100;
        parry += 4 - member.BodySize / 50;
        parry += member.Abilities[AgilityScore] / 3 - 3;
        member.ParryRating = (short)parry;
    }

    // a role's share of the ratings: to hit level * HitTimes / HitPer, to parry level / ParryPer (the original's jump table, roles 0..14: 9, 10, 12, 13 the last)
    // new: groups the three divisors of a role's share
    private readonly record struct RoleShare(int HitTimes, int HitPer, int ParryPer);

    private static RoleShare ShareOf(int role) => role switch
    {
        0 or 8 => new(1, 1, 4),
        1 or 11 => new(1, 2, 5),
        2 => new(2, 3, 5),
        3 or 4 => new(1, 1, 2),
        5 => new(2, 3, 3),
        6 or 7 or 14 => new(3, 2, 3),
        _ => new(2, 1, 1),
    };
}
