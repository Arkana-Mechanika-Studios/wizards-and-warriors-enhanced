using WW.Core.Creatures;
using WW.Core.Fight;

namespace WW.Core.Composition;

// new: WalkWorld's answer to a member's give order: the message's request and its acknowledgement in single play, around the item deed
public sealed partial class WalkWorld
{
    private const int GiveMode = 31, EmptySlot = 0, NoItem = -1;

    // a member's order to give the item in a pack slot to the creature it reached (ProcMsgGIVEITEM_ in single play): its action lock and panel, the
    // creature's target and current item set, the deed (OpGiveItem_); then the acknowledgement: a member in the give mode whose slot is empty now has its
    // load counted again, its current item and ready data forgotten and the fight mode set; the panel cleared and the lock released
    // orig: NetMsg_GIVEITEM_, ProcMsgGIVEITEM_, ProcMsgGIVEACK_ (network.c); as the original behaves
    // the creature's fields and the pack slot the messages carry come back unchanged in single play
    private void GiveAnItem(int member, uint target, int slot)
    {
        // The pack screen refuses pouches. A world order must do the same, since Inventory.Remove leaves a pouch with its owner.
        if (InSession && target < CreatureTable.PartySlots && Items.ItemType(Items.ItemIn(member, slot)) == ItemKind.Resource)
        {
            return;
        }
        Motion.ActionLock[member] = 1;
        Motion.PanelDirty[member] = true;
        var giver = _roster[member];
        giver.Target = (int)target;
        giver.CurrentItem = slot;
        Items.Deeds.GiveItem(member, (int)target, slot);
        if (Controls.Modes[member] == GiveMode && Items.ItemIn(member, slot) == EmptySlot)
        {
            Items.StoreLoad(member, Items.Load(member));
            giver.CurrentItem = NoItem;
            Controls.Data[member] = NoItem;
            Controls.SetReadyMode(member, PartyControls.FightMode, 0, 1);
        }
        Controls.PanelClear = 1;
        Motion.ActionLock[member] = 0;
        Motion.PanelDirty[member] = true;
    }
}
