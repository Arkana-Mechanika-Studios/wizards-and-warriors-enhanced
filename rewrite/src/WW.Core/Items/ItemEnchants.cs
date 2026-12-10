using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>
/// The enchantments a member's item carries beyond its kind's, by kind of enchantment (<c>enchantCount</c>, 13), and their worth in a shop:
/// a spell added; fire, cold and electricity resistance by twenties; heft, damage, toughness by twenties, armour and regeneration above the kind's; a
/// mark in the tail. Their worth doubles with each more of a kind.
/// </summary>
// orig: CountItemEnchants_, CalcEnchantItemValue_ (townmage.c); _enchantCount; as the original behaves
// tests: ItemEnchantsTests; WW.FunctionTests Screens7Adapters (CountItemEnchants_, CalcEnchantItemValue_)
public static class ItemEnchants
{
    /// <summary>The kinds of enchantment counted.</summary>
    public const int Kinds = 13;

    /// <summary>The enchantments a spell, the three resistances, heft, damage, toughness, armour, regeneration and the mark stand at.</summary>
    public const int Spell = 0, FirstResistance = 3, Heft = 6, Damage = 7, Toughness = 8, Armor = 9, Regeneration = 10, Mark = 11;

    /// <summary>The words of <c>_ACBodyPart</c> read (the body parts and what follows them: an armour's part beyond 5 reads on).</summary>
    public const int BodyParts = 16;

    private const int NoSlot = -1, ResistanceStep = 20, ToughnessStep = 20, MarkByte = 1;
    // the resistances counted for enchantments 3, 4, 5: the instance's bytes +0x33, +0x38, +0x32
    private static ReadOnlySpan<int> CountedResistances => [1, 6, 0];

    /// <summary>
    /// Counts the enchantments of the item in <paramref name="slot"/> of <paramref name="member"/> (of kind <paramref name="kind"/>) into
    /// <paramref name="counts"/> (13, cleared first) and returns their total; none for no slot.
    /// </summary>
    // orig: CountItemEnchants_ (townmage.c); as the original behaves: a jump table of 13; cases 0 to 2 share one block that counts once, so
    // only count 0 can be 1; damage and armour are not clamped (a negative count adds to the total)
    // BUG: with switches 1.1.21i and X2 on (Fixed) the count is the one the code meant: an added spell counts under its own enchantment (Zap 0, Flamestrike 1,
    // Iceball 2: their price rates 200, 300, 400), and the resistances, heft and regeneration count only what is above the kind's own (CountItemEnchants_
    // takes the kind's own for damage, toughness and armour, not for these), so a shop item is not worth more than its price
    public static int Count(PartyMember member, ItemKind kind, int slot, int[] counts, RuleSets.GameRules? rules = null)
    {
        rules ??= RuleSets.GameRules.Classic;
        var spellByKind = rules.IsOn(RuleSets.RuleSwitches.AddedSpellByKind);
        var addedOnly = rules.IsOn(RuleSets.RuleSwitches.SaleCountsAddedEnchantments);
        Array.Clear(counts, 0, Kinds);
        if (slot == NoSlot)
        {
            return 0;
        }
        var item = member.Items[slot];
        var total = 0;
        // a spell the kind does not carry (the kind's word +0x5C 0, the instance's +0x20 not)
        if (kind.Spell == 0 && item.Spell != 0)
        {
            counts[spellByKind ? SpellEnchantment(item.Spell) : Spell] = 1;
            total++;
        }
        for (var r = 0; r < CountedResistances.Length; r++)
        {
            var resisted = item.Resistances[CountedResistances[r]] - (addedOnly ? kind.Resistances[CountedResistances[r]] : 0);
            counts[FirstResistance + r] = resisted > 0 ? resisted / ResistanceStep : 0;
            total += counts[FirstResistance + r];
        }
        // the heft above the kind's, a negative kind's taken off (a cursed kind's heft is not a debt), never below 0
        var heft = item.Heft - (kind.Heft < 0 || addedOnly ? kind.Heft : 0);
        counts[Heft] = heft > 0 ? heft : 0;
        total += counts[Heft];
        counts[Damage] = item.Damage.Bonus - kind.Damage.Bonus;
        total += counts[Damage];
        var tough = item.Toughness - kind.Toughness;
        counts[Toughness] = tough > 0 ? (tough / ToughnessStep) + (tough % ToughnessStep != 0 ? 1 : 0) : 0;
        total += counts[Toughness];
        counts[Armor] = item.ArmorClass - kind.ArmorClass;
        total += counts[Armor];
        var regeneration = item.Regeneration - (addedOnly ? kind.Regeneration : 0);
        if (regeneration > 0)
        {
            counts[Regeneration] = regeneration;
            total += regeneration;
        }
        if (item.Tail[MarkByte] > 0)
        {
            counts[Mark]++;
            total++;
        }
        return total;
    }

    /// <summary>
    /// The worth of the enchantments of the item in <paramref name="slot"/>: per kind counted, a base doubled for each more (<c>v (2^m - 1)</c>): the spell by
    /// the item's charges (200, 300, 400), the resistances together once by the armour's body part (2,500 or its share), heft, damage and armour 1,000,
    /// toughness the kind's price times the total and one, regeneration 10,000, the mark 5,000; a priced-per-unit kind's by the charges left of its most.
    /// </summary>
    // orig: CalcEnchantItemValue_ (townmage.c); as the original behaves: a jump table of 13; _ACBodyPart (pccreate.c: the armour's share by
    // body part, words; part 5 reads part 2's); 32-bit products
    public static int Value(PartyMember member, ItemKind kind, int slot, IReadOnlyList<short> bodyPartShares, RuleSets.GameRules? rules = null)
    {
        if (slot == NoSlot)
        {
            return 0;
        }
        var counts = new int[Kinds];
        var n = Count(member, kind, slot, counts, rules) + 1;
        var charges = member.Items[slot].Charges;
        var resistances = counts[FirstResistance] + counts[FirstResistance + 1] + counts[FirstResistance + 2];
        var resisted = false;
        var sum = 0;
        for (var k = 0; k < Kinds; k++)
        {
            if (counts[k] <= 0)
            {
                continue;
            }
            var (worth, times) = k switch
            {
                0 => (charges * 200, 1),
                1 => (charges * 300, 1),
                2 => (charges * 400, 1),
                3 or 4 or 5 when resisted => (0, counts[k]),
                3 or 4 or 5 => (ResistanceWorth(kind, bodyPartShares), resistances),
                6 or 7 or 9 => (1000, counts[k]),
                8 => (kind.Price * n, counts[k]),
                10 => (10000, counts[k]),
                11 => (5000, counts[k]),
                _ => (0, 0),
            };
            if (k is 3 or 4 or 5)
            {
                resisted = true;
            }
            for (var j = 0; j < times; j++)
            {
                sum += worth;
                worth += worth;
            }
        }
        if ((kind.Flags & ItemKind.Stacks) != 0)
        {
            var most = (kind.Charges.Count * kind.Charges.Sides) + kind.Charges.Bonus;
            if (most > 0)
            {
                sum = charges * sum / most;
            }
        }
        return sum;
    }

    // the enchantment an added spell is, by the spell the magic shop lays (Enchanting.Lay): Flamestrike 1, Iceball 2, else Zap 0
    // new: CountItemEnchants_'s cases 1 and 2 as the code meant them (switch 1.1.21i)
    private static int SpellEnchantment(short spell) => spell switch { Enchanting.FlamestrikeSpell => 1, Enchanting.IceballSpell => 2, _ => Spell };

    // the resistances' base: 2,500, an armour's (category 3) by its body part's share in percent (part 5 reads part 2's)
    private static int ResistanceWorth(ItemKind kind, IReadOnlyList<short> shares)
    {
        const int Base = 2500, ArmourCategory = 3, OddPart = 5, ItsPart = 2;
        if (kind.Category != ArmourCategory)
        {
            return Base;
        }
        var part = kind.WeaponKind == OddPart ? ItsPart : kind.WeaponKind;
        // STAND-IN(-): a part outside the words read (never in the shipped kinds) counts 0 where the original reads further memory
        return (part >= 0 && part < shares.Count ? shares[part] : 0) * Base / 100;
    }
}
