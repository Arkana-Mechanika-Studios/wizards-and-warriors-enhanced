using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Items;

// orig: GroupAllItem_, TryToGroupItem_ (pcinvent.c)
public sealed partial class Inventory
{
    /// <summary>In multiplayer, manual grouping observes the same limit as incoming gifts.</summary>
    public bool LimitManualStacks { get; set; }

    // DIVERGENCE (D62): a manual merge takes the whole stack or leaves the two stacks intact.
    internal bool CanGroup(InventoryItem into, InventoryItem other) =>
        Stacks(into, other) && (!LimitManualStacks || (long)into.Charges + other.Charges <= StackLimit);

    // a unique item stacks only on an equal unique one; any other only on a stack that is not unique
    private static bool Stacks(InventoryItem stack, InventoryItem? handed)
    {
        var handedUnique = handed is not null && (handed.Flags & InventoryItem.Unique) != 0;
        if ((stack.Flags & InventoryItem.Unique) == 0)
        {
            return !handedUnique;
        }
        return handedUnique && stack.SameMake(handed!);
    }

    /// <summary>Gathers into a slot's stack every other pack stack of its kind (from slot 1 on), by the rule below.</summary>
    public void GroupStacks(PartyMember member, int slot) => GroupStacks(member.Items[slot], member.Items.Take(PackSlots).Skip(1));

    /// <summary>Gathers into a stack every other stack of its kind among records (the pack's from slot 1 on, or a pouch's items, switch 2.2.4): a unique
    /// stack takes only equal unique ones, any other only stacks that are not unique. Each one gathered is emptied; one identified makes all identified.</summary>
    // orig: GroupAllItem_ (pcinvent.c); as the original behaves; C: the search starts at slot 1, so slot 0 is never gathered into another
    public void GroupStacks(InventoryItem into, IEnumerable<InventoryItem> others)
    {
        var kind = into.Id;
        if (kind == 0 || (Kind(kind).Flags & ItemKind.Stacks) == 0)
        {
            return;
        }
        foreach (var it in others)
        {
            if (ReferenceEquals(it, into) || it.Id != kind || !CanGroup(into, it))
            {
                continue;
            }
            if ((it.Flags & InventoryItem.Identified) != 0)
            {
                into.Flags |= InventoryItem.Identified;
            }
            into.Charges += it.Charges;
            it.Id = 0;
        }
    }
}
