using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>
/// The item of an open pouch whose box is open (switch 2.2.4, Fixed): its record, the pouch's own pack slot lent to the rules that work on a member's slot
/// (use, identify, repair), a new place in the pouch for a divided stack, the gathering of the pouch's like stacks, and the pouch tidied after an operation
/// (an item used up, dropped or a division taken back leaves it).
/// </summary>
// new: not in the original, whose pouch holds nothing; the box's operations as the pack's
public sealed class PouchBoxItem(PartyMember member, int pouchSlot, InventoryItem item, Inventory inventory, Func<int, IconSize> icon)
{
    /// <summary>The item's record in the pouch.</summary>
    public InventoryItem Item => item;

    private InventoryItem Pouch => member.Items[pouchSlot];

    private List<PouchItem> Items => inventory.Pouches!.Open(Pouch);

    /// <summary>
    /// A rule on a member's slot runs on the item: it stands in the pouch's slot for the rule (the rules read and write the slot at once), then goes back to
    /// the pouch and the pouch to its slot.
    /// </summary>
    public void Lend(Action<int> rule)
    {
        var pouch = Pouch.Copy();
        Pouch.CopyFrom(item);
        rule(pouchSlot);
        item.CopyFrom(Pouch);
        Pouch.CopyFrom(pouch);
    }

    /// <summary>An empty record in the first place of the pouch where the item's icon fits (a divided stack's other half), or null when there is none.</summary>
    public InventoryItem? NewPlace()
    {
        var cell = PouchRules.FreeCell(PouchRules.Grid(Items, icon), icon(item.Id));
        if (cell < 0)
        {
            return null;
        }
        var place = new InventoryItem();
        Items.Add(new PouchItem((byte)cell, place));
        return place;
    }

    /// <summary>Every other stack of the item's kind in the pouch is gathered into it, by the pack's rule.</summary>
    public void Gather() => inventory.GroupStacks(item, Items.Select(p => p.Item));

    /// <summary>The records left empty leave the pouch; an empty pouch gives its key up.</summary>
    public void Tidy()
    {
        Items.RemoveAll(p => p.Item.Id == 0);
        inventory.Pouches!.Settle(Pouch);
    }
}
