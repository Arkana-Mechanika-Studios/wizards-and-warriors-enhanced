using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>How a new instance is made: the three ways of the original's callers.</summary>
// orig: ItemToInv_ (townsmit.c), GetItemCharges_ (townsmit.c); the third argument (0, 1, 2)
public enum MakeMode
{
    /// <summary>Found: condition and charges rolled; identified only if the kind says so.</summary>
    Found = 0,
    /// <summary>Made whole: condition and charges at their most, identified.</summary>
    Whole = 1,
    /// <summary>A copy of an instance that already exists: nothing is made, the charges are the instance's.</summary>
    Existing = 2,
}

/// <summary>Makes new item instances from their kinds: condition, charges, the copied fields.</summary>
// orig: GetItemCharges_ (townsmit.c), ItemToInv_ (townsmit.c); as the original behaves; tests: WW.FunctionTests ItemAdapters
// orig: DiceRoll_ (deep6.c); the fight's Damage.Roll (items part 2 merged the two copies), passed as a function (party creation makes items
// without a fight)
public sealed class ItemMaker(IReadOnlyList<ItemKind> kinds, Func<Dice, int> dice)
{
    /// <summary>The kinds, by id.</summary>
    public IReadOnlyList<ItemKind> Kinds => kinds;

    /// <summary>The sum of the dice: the fight's roll.</summary>
    // orig: DiceRoll_ (deep6.c); the fight's Damage.Roll, the one copy
    public int Roll(Dice d) => dice(d);

    /// <summary>
    /// The charges of a new instance: found, one for a single-charge kind and the charge dice otherwise; whole, the dice's most; existing, the instance's;
    /// any other mode none.
    /// </summary>
    // orig: GetItemCharges_ (townsmit.c); as the original behaves; C: the mode is compared unsigned, the most is count*sides+bonus in 32 bits
    public int Charges(int kind, MakeMode mode, InventoryItem? existing)
    {
        var k = kinds[kind];
        return mode switch
        {
            MakeMode.Found => (k.Flags & ItemKind.SingleCharge) != 0 ? 1 : Roll(k.Charges),
            MakeMode.Whole => k.Charges.Count * k.Charges.Sides + k.Charges.Bonus,
            MakeMode.Existing => existing!.Charges,
            _ => 0,
        };
    }

    /// <summary>
    /// Makes <paramref name="item"/> a new instance of a kind: emptied, its condition rolled (found) or at its most (any other mode but existing), its
    /// charges, its name and the kind's fields copied. An existing instance is left as it is.
    /// </summary>
    // orig: ItemToInv_ (townsmit.c); as the original behaves; C: the whole condition is count*sides+bonus in 16 bits; the charges are added to the emptied 0
    public void Make(InventoryItem item, int kind, MakeMode mode)
    {
        if (mode == MakeMode.Existing)
        {
            return;
        }
        var k = kinds[kind];
        item.Clear();
        item.Id = (short)kind;
        if (mode == MakeMode.Found)
        {
            if ((k.Flags & ItemKind.KnownAtOnce) != 0)
            {
                item.Flags = InventoryItem.Identified;
            }
            item.Condition = (short)Roll(k.Durability);
        }
        else
        {
            item.Flags = InventoryItem.Identified;
            item.Condition = (short)((short)(k.Durability.Count * k.Durability.Sides) + (short)k.Durability.Bonus);
        }
        item.Charges += Charges(kind, mode, null);
        CopyName(k.Name, item.Name);
        item.Spell = k.Spell;
        item.Damage = k.Damage;
        item.Parry = k.Parry;
        item.Guard = k.Guard;
        k.Resistances.CopyTo(item.Resistances, 0);
        item.Heft = k.Heft;
        item.HitBonus = k.HitBonus;
        item.Penalty = k.Penalty;
        item.ArmorClass = k.ArmorClass;
        item.Regeneration = k.Regeneration;
        item.Tail[1] = 0;
        item.Toughness = k.Toughness;
    }

    // orig: ItemToInv_ (townsmit.c); its strcpy of the kind's name: up to the first NUL, the rest of the emptied name stays 0
    // BUG: a name of 22 bytes without a NUL runs on into the fields after it in the original; those are all written again just after, so only the 22 bytes stay
    private static void CopyName(byte[] from, byte[] to)
    {
        for (var i = 0; i < to.Length; i++)
        {
            to[i] = from[i];
            if (from[i] == 0)
            {
                return;
            }
        }
    }
}
