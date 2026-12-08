using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>
/// How many units of an item kind a member carries, and taking a number of them, as the guilds' scripts ask (<c>QTY</c>, <c>TAKEQTY</c>): a stacking kind
/// counts its charges, any other kind one an item; the pack first, then the worn slots.
/// </summary>
// orig: PCHaveQTY_, TakeQTYFromPC_ (townsmit.c); as the original behaves
// tests: ItemQuantitiesTests
public static class ItemQuantities
{
    private const int PackSlots = Equipment.PackSlots, FirstWorn = Equipment.FirstWorn, Slots = Equipment.Slots;

    /// <summary>The units of <paramref name="kind"/> in the member's pack and worn slots (the natural weapons are not counted).</summary>
    // orig: PCHaveQTY_ (townsmit.c); as the original behaves: slots 0 to 55, then 60 to 77; a stacking kind (flag 0x10) adds its charges
    public static int Count(PartyMember member, IReadOnlyList<ItemKind> kinds, int kind)
    {
        var stacks = (kinds[kind].Flags & ItemKind.Stacks) != 0;
        var count = 0;
        foreach (var s in Carried())
        {
            if (member.Items[s].Id == kind)
            {
                count += stacks ? member.Items[s].Charges : 1;
            }
        }
        return count;
    }

    /// <summary>
    /// Takes <paramref name="units"/> units of <paramref name="kind"/>: whole items while the units outnumber them, the rest off a stack's charges (an item
    /// emptied is cleared, but gold in slot 0 only loses its count); the pack first, then the worn slots (which are taken off as they are, no gold kept).
    /// The weight carried is counted again after each change (<paramref name="load"/>).
    /// </summary>
    // orig: TakeQTYFromPC_ (townsmit.c); as the original behaves. C: a worn item is only cleared (the original does not wear the rest again); a kind that does
    // not stack takes one item a unit and stops at the last
    public static void Take(PartyMember member, IReadOnlyList<ItemKind> kinds, int kind, int units, Func<PartyMember, int> load)
    {
        var k = kinds[kind];
        var stacks = (k.Flags & ItemKind.Stacks) != 0;
        foreach (var s in Carried())
        {
            var item = member.Items[s];
            if (item.Id != kind)
            {
                continue;
            }
            var goldKept = s == 0 && k.Category == ItemKind.Gold;      // the pack's slot 0 of gold keeps its record (the worn loop has no such test)
            if (!stacks)
            {
                item.Id = 0;
                member.Carried = (short)load(member);
                if (--units < 1)
                {
                    return;
                }
                continue;
            }
            var charges = item.Charges;
            if (charges >= units)
            {
                item.Charges = charges - units;
                if (item.Charges <= 0)
                {
                    Empty(item, goldKept);
                }
                member.Carried = (short)load(member);
                return;
            }
            Empty(item, goldKept);
            units -= charges;
            member.Carried = (short)load(member);
        }
    }

    // an item used up: cleared, or gold in the pack's slot 0 left with no count
    private static void Empty(InventoryItem item, bool goldKept)
    {
        if (goldKept)
        {
            item.Charges = 0;
        }
        else
        {
            item.Id = 0;
        }
    }

    // the pack's slots, then the worn ones
    private static IEnumerable<int> Carried() => Enumerable.Range(0, PackSlots).Concat(Enumerable.Range(FirstWorn, Slots - FirstWorn));
}
