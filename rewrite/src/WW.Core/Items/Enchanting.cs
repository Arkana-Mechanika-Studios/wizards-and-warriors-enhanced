using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>
/// The magic shop's enchanting and the temple's blessing of a member's item: which items a shop takes, which enchantments the member's skill
/// and spells allow on one, their prices, and the enchantment's effect on the item. The mage's mode is 4 (its skill 26, the spells of fire, cold and
/// lightning), the priest's 5 (skill 27).
/// </summary>
/// <param name="kinds">The item kinds.</param>
/// <param name="levels">The spells known (<c>HasSpell_</c>).</param>
/// <param name="bodyPartShares">An armour's share by body part (<c>_ACBodyPart</c>).</param>
// orig: ICanEnchant_, GetItemEnchantFlags_, CumulatePrice_, GetEnchantItemPrice_ (townmage.c)
// orig: EnchantItem_, BlessEnchantItem_, BasicEnchantOK_ (townmage.c); as the original behaves and the original
// tests: EnchantingTests; WW.FunctionTests Screens7Adapters
public sealed class Enchanting(IReadOnlyList<ItemKind> kinds, Levels levels, IReadOnlyList<short> bodyPartShares)
{
    /// <summary>The modes: the mage's enchanting, the priest's blessing.</summary>
    public const int Enchant = 4, Bless = 5;

    /// <summary>The enchantments, by kind (<c>itemenchantstr</c> 9300 + k).</summary>
    public const int Zap = 0, Flamestrike = 1, Iceball = 2, Hit = 6, Damage = 7, Toughness = 8, Armor = 9, Regenerate = 10, Special = 11, Recharge = 12;

    private const int Kinds = ItemEnchants.Kinds, NoSlot = -1, NoGold = 900;
    private const int EnchantSkill = 26, ResistanceStep = 20, MostResistance = 90, ToughnessStep = 20, MostToughness = 99;
    // the kinds of item the mage's enchanting refuses (a shield, ammunition), and a weapon of another kind than a close one
    private const short Shield = ItemKind.Shield, Ammunition = ItemKind.Ammunition, Weapon = ItemKind.Weapon;
    // the kinds of item that cannot be recharged (their types 6, 7, 8, 14)
    private static bool NoRecharge(short category) => category is 7 or 8 or 6 or ItemKind.Clothing;
    // the caps on what may be offered again: toughness 99, regeneration 3, a resistance 80
    private const int ToughnessCap = 99, RegenerationCap = 3, ResistanceCap = 80;
    // the spells each enchantment needs (HasSpell_ ids): the mage's and the priest's
    private const int Fire = 0x22, Cold = 0x28, Lightning = 0x4E, Strike = 0x10, Toughen = 0x44, Might = 0x58;
    // the spells an enchantment of kind 0, 1, 2 gives the item (+0x20)
    internal const short ZapSpell = 76, FlamestrikeSpell = 24, IceballSpell = 35;
    private const int ResistanceKinds = ItemEnchants.FirstResistance;

    // the skill of a mode: 26 the mage's, 27 the priest's
    private static int SkillOf(int mode) => (mode != Enchant ? 1 : 0) + EnchantSkill;

    // a dice's most: count times sides plus the bonus
    private static int Most(Dice dice) => (dice.Count * dice.Sides) + dice.Bonus;

    /// <summary>Whether a kind of item may be enchanted (mode 4) or blessed: a weapon, ammunition, armour, a shield or a piece of jewellery with allowed enchantments, not of the flag 0x2000; the mage takes no shield, ammunition or ranged weapon.</summary>
    // orig: BasicEnchantOK_ (townmage.c)
    // as the original behaves: the flag is the BYTE at +0x99's bit 0x20, the flags word's 0x2000 (the function test found the first port
    // read the low byte's 0x20, a thrusting weapon's)
    public bool KindTaken(int kind, int mode)
    {
        var k = kinds[kind];
        if ((k.Flags & ItemKind.NoShopEnchanting) != 0 || k.EnchantKinds == 0)
        {
            return false;
        }
        var ok = k.Category is >= Weapon and <= ItemKind.Jewelry;
        if (mode == Enchant && (k.Category is Ammunition or Shield || (k.Category == Weapon && k.WeaponKind != 0)))
        {
            ok = false;
        }
        return ok;
    }

    /// <summary>
    /// How many more enchantments the member may add to the item in <paramref name="slot"/>: its skill's level less those it has, when it knows one of the
    /// mode's spells (or the item is a mage's with a spell that may be recharged); 0 when its skill is spent, -1 when it may not (or the mage refuses the kind).
    /// </summary>
    // orig: ICanEnchant_ (townmage.c); as the original behaves
    public int MayEnchant(PartyMember member, int kind, int slot, int mode)
    {
        var k = kinds[kind];
        if (mode == Enchant && (k.Category is Shield or Ammunition || (k.Category == Weapon && k.WeaponKind != 0)))
        {
            return -1;
        }
        var have = ItemEnchants.Count(member, k, slot, new int[Kinds]);
        var skill = member.SkillLevel((Skill)SkillOf(mode));
        if (skill <= have)
        {
            return 0;
        }
        var ok = mode == Enchant
            ? levels.Knows(member, Fire) | levels.Knows(member, Cold) | levels.Knows(member, Lightning)
            : levels.Knows(member, Strike) | levels.Knows(member, Toughen) | levels.Knows(member, Might);
        var item = member.Items[slot];
        if (mode == Enchant && item.Spell > 0)
        {
            if (!NoRecharge(k.Category))
            {
                ok = true;
            }
            var full = k.Spell > 0 ? Most(k.Charges) : member.BaseSkillLevel(SkillOf(mode));
            if (full <= item.Charges)
            {
                ok = false;
            }
        }
        return ok ? skill - have : -1;
    }

    /// <summary>
    /// The enchantments the member may add to the item now (<c>itemEnchantType</c>), in order: those its kind allows (+0x11A) and recharging, less a spell's
    /// on an item with one, a recharge of a full item, what is at its cap, the special always, those of the other mode, and those whose spell the member
    /// does not know.
    /// </summary>
    // orig: GetItemEnchantFlags_ (townmage.c); as the original behaves
    public List<int> Offers(PartyMember member, int kind, int slot, int mode)
    {
        var k = kinds[kind];
        var item = member.Items[slot];
        var f = new bool[Kinds];
        for (var e = 0; e < Kinds; e++)
        {
            f[e] = (k.EnchantKinds & (1 << e)) != 0;
        }
        if (!NoRecharge(k.Category))
        {
            f[Recharge] = true;
        }
        if (item.Spell > 0)
        {
            f[Zap] = f[Flamestrike] = f[Iceball] = false;
            var full = k.Spell > 0 ? Most(k.Charges) : member.BaseSkillLevel((int)Skill.Enchants);
            if (full <= item.Charges)
            {
                f[Recharge] = false;
            }
        }
        else
        {
            f[Recharge] = false;
        }
        if (item.Toughness >= ToughnessCap)
        {
            f[Toughness] = false;
        }
        if (item.Regeneration >= RegenerationCap)
        {
            f[Regenerate] = false;
        }
        // the resistances' bytes +0x33, +0x38, +0x32 for enchantments 3, 4, 5
        if (item.Resistances[1] >= ResistanceCap)
        {
            f[ResistanceKinds] = false;
        }
        if (item.Resistances[6] >= ResistanceCap)
        {
            f[ResistanceKinds + 1] = false;
        }
        if (item.Resistances[0] >= ResistanceCap)
        {
            f[ResistanceKinds + 2] = false;
        }
        f[Special] = false;
        if (mode == Enchant)
        {
            f[Hit] = f[Damage] = f[Toughness] = f[Armor] = f[Regenerate] = false;
        }
        else
        {
            for (var e = Zap; e <= ResistanceKinds + 2; e++)
            {
                f[e] = false;
            }
            f[Recharge] = false;
        }
        if (!levels.Knows(member, Fire))
        {
            f[Flamestrike] = f[ResistanceKinds] = false;
        }
        if (!levels.Knows(member, Cold))
        {
            f[ResistanceKinds + 1] = f[Iceball] = false;
        }
        if (!levels.Knows(member, Lightning))
        {
            f[Zap] = f[Armor] = false;
        }
        if (!levels.Knows(member, Strike))
        {
            f[Hit] = f[Regenerate] = false;
        }
        if (!levels.Knows(member, Toughen))
        {
            f[Toughness] = false;
        }
        if (!levels.Knows(member, Might))
        {
            f[ResistanceKinds + 2] = f[Damage] = false;
        }
        return [.. Enumerable.Range(0, Kinds).Where(e => f[e])];
    }

    /// <summary>
    /// The price of an enchantment on the item in <paramref name="slot"/>: a base by kind (the spells by the member's skill level; the resistances by an
    /// armour's share; heft, damage, armour 1,000; toughness the kind's price times the enchantments and one; regeneration 10,000; a recharge by what is
    /// spent), doubled for each of the kind it already has (the series' last term); a priced-per-unit kind's by its charges of its most.
    /// </summary>
    // orig: GetEnchantItemPrice_, CumulatePrice_ (townmage.c); as the original behaves: a jump table of 13; 32-bit products
    public int Price(PartyMember member, int kind, int slot, int enchantment, int mode)
    {
        if (slot == NoSlot)
        {
            return 0;
        }
        var k = kinds[kind];
        var item = member.Items[slot];
        var counts = new int[Kinds];
        var n = ItemEnchants.Count(member, k, slot, counts) + 1;
        var times = (uint)enchantment < Kinds ? counts[enchantment] + 1 : 0;
        var level = member.BaseSkillLevel(SkillOf(mode));
        var worth = 0;
        switch (enchantment)
        {
            case Zap:
                (worth, times) = (200 * level, 1);
                break;
            case Flamestrike:
                (worth, times) = (300 * level, 1);
                break;
            case Iceball:
                (worth, times) = (400 * level, 1);
                break;
            case 3 or 4 or 5:
                worth = ResistanceWorth(k);
                times = counts[ResistanceKinds] + counts[ResistanceKinds + 1] + counts[ResistanceKinds + 2] + 1;
                break;
            case Hit or Damage or Armor:
                worth = 1000;
                break;
            case Toughness:
                worth = k.Price * n;
                break;
            case Regenerate:
                worth = 10000;
                break;
            case Special:
                worth = 5000;
                break;
            case Recharge:
                (worth, times) = (RechargeWorth(member, k, item, mode), 1);
                break;
        }
        // the doubling series' last term
        var price = 0;
        for (; times > 0; times--)
        {
            price = worth;
            worth += worth;
        }
        if ((k.Flags & ItemKind.Stacks) != 0 && Most(k.Charges) is var most and > 0)
        {
            price = item.Charges * price / most;
        }
        return price;
    }

    // a recharge's worth: a spell kind's by the charges spent of its most (at least 1); an enchanted spell's by the skill's level (at least 1) above its
    // charges, 300 Flamestrike, 400 Iceball, 200 Zap a level
    private int RechargeWorth(PartyMember member, ItemKind k, InventoryItem item, int mode)
    {
        if (k.Spell > 0)
        {
            var most = Most(k.Charges) < 1 ? 1 : Most(k.Charges);
            var spent = most - item.Charges;
            return (spent < 0 ? 0 : spent) * k.Price / most;
        }
        if (item.Spell <= 0)
        {
            return 0;
        }
        var each = item.Spell switch
        {
            FlamestrikeSpell => 300,
            IceballSpell => 400,
            ZapSpell => 200,
            _ => 0,
        };
        var level = member.BaseSkillLevel(SkillOf(mode));
        var left = (level < 1 ? 1 : level) - item.Charges;
        return each * (left < 0 ? 0 : left);
    }

    // the resistances' base: 2,500, an armour's by its body part's share (part 5 reads part 2's)
    private int ResistanceWorth(ItemKind k)
    {
        const int Base = 2500, ArmourCategory = 3, OddPart = 5, ItsPart = 2;
        if (k.Category != ArmourCategory)
        {
            return Base;
        }
        var part = k.WeaponKind == OddPart ? ItsPart : k.WeaponKind;
        // STAND-IN(-): a part outside the words read counts 0 (never in the shipped kinds)
        return (part >= 0 && part < bodyPartShares.Count ? bodyPartShares[part] : 0) * Base / 100;
    }

    /// <summary>
    /// An enchantment is laid on the item: a spell with the member's skill level as charges (kinds 0 to 2), a resistance 20 more (to 90), heft and hit,
    /// the damage dice's sides and bonus, toughness 20 more (to 99), armour, regeneration one more, a recharge to the item's most; the item is then known.
    /// </summary>
    // orig: EnchantItem_ (townmage.c); from the original, checked against the original: the resistances are bytes (their sum wraps before the cap)
    public void Lay(PartyMember member, int slot, int enchantment, int mode)
    {
        var item = member.Items[slot];
        var k = kinds[item.Id];
        var level = member.BaseSkillLevel(SkillOf(mode));
        switch (enchantment)
        {
            case Zap or Flamestrike or Iceball:
                item.Spell = enchantment switch { Zap => ZapSpell, Flamestrike => FlamestrikeSpell, _ => IceballSpell };
                item.Charges = level;
                break;
            case 3:
                Resist(item, 1);
                break;
            case 4:
                Resist(item, 6);
                break;
            case 5:
                Resist(item, 0);
                break;
            case Hit:
                item.Heft++;
                item.HitBonus++;
                break;
            case Damage:
                item.Damage = item.Damage with { Sides = item.Damage.Sides + 1, Bonus = item.Damage.Bonus + 1 };
                break;
            case Toughness:
                item.Toughness = (short)(item.Toughness + ToughnessStep);
                if (item.Toughness > MostToughness)
                {
                    item.Toughness = MostToughness;
                }
                break;
            case Armor:
                item.ArmorClass++;
                break;
            case Regenerate:
                item.Regeneration++;
                break;
            case Recharge:
                if (k.Spell > 0)
                {
                    if (Most(k.Charges) > item.Charges)
                    {
                        item.Charges = Most(k.Charges);
                    }
                }
                else if (item.Spell > 0 && level > item.Charges)
                {
                    item.Charges = level;
                }
                break;
        }
        item.Flags |= InventoryItem.Identified | InventoryItem.Unique;
    }

    // a resistance byte 20 more, to 90 (byte arithmetic)
    private static void Resist(InventoryItem item, int harm)
    {
        var r = (byte)(item.Resistances[harm] + ResistanceStep);
        item.Resistances[harm] = r > MostResistance ? (byte)MostResistance : r;
    }

    /// <summary>An enchantment bought: refused (the guildmaster's 900) for want of gold, else its price taken and the enchantment laid. True when bought.</summary>
    // orig: BlessEnchantItem_ (townmage.c); from the original
    public bool Buy(PartyMember member, int slot, int enchantment, int mode, Inventory inventory, Action<int> button)
    {
        var price = Price(member, member.Items[slot].Id, slot, enchantment, mode);
        if (price > member.Gold)
        {
            button(NoGold);
            return false;
        }
        inventory.TakeGold(member, Inventory.None, price);
        Lay(member, slot, enchantment, mode);
        return true;
    }
}
