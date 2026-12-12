using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>What the inventory screen's drag rules call that is the screen's: the pointer, sounds, redraws and lines.</summary>
// new: the seams of ItemDrag, by the original callee each stands for
public interface IItemDragSeams
{
    /// <summary>The pointer becomes the held item's picture (from a slot, of a kind).</summary>
    // orig: MakeItemPointer_ (pcinvent.c) seam: the cursor
    void HoldPointer(int slot, int kind);

    /// <summary>The pointer is the plain one again and the held item's offsets are cleared.</summary>
    // orig: UseMousePointer_, _gMouseNoDraw, _itemPointerMX, _itemPointerMY (pcinvent.c) seam: the cursor
    void ReleasePointer();

    /// <summary>The pointer is restored (a worn slot took the held item).</summary>
    // orig: RestorePointer_ (pcinvent.c) seam: the cursor
    void RestorePointer();

    /// <summary>The refusal sound.</summary>
    // orig: Audio__WavePlay_ (audio.c) seam: sound (gSndRefuse)
    void Refuse();

    /// <summary>A worn slot is drawn again.</summary>
    // orig: RedrawEquipSlot_ (pcinvent.c) seam: the screen
    void RedrawWorn(PartyMember member, int slot);

    /// <summary>A pack (kind type 13) is opened in the screen, or closed when one is open.</summary>
    // orig: _gINVType, _gOpenPackSlot (pcinvent.c) seam: the screen's state
    void TogglePack(int slot);

    /// <summary>A giving line: the held item given to the receiver, refused, or an equipped item that cannot be given.</summary>
    // orig: InvName_, sprintf_, CombatMessage_ (combat.c) seam: messages
    void GiveLine(GiveResult result, int receiver);

    /// <summary>The screen is told its sheet changed (<c>gNewInfoReady</c>).</summary>
    // orig: _gNewInfoReady (pcinvent.c) seam: the screen
    void SheetChanged();

    /// <summary>Whether the worn items changed in this select (cleared as a worn slot is clicked, set as the member is dressed again).</summary>
    // orig: _gNewEquipmentFlag (pcinvent.c) seam: the screen's state (the inventory's member model, PCMInit_)
    void NewEquipment(bool changed)
    {
    }

    /// <summary>The member's robes before the select are noted (<c>gNewPCInRobesFlag</c>), for the screen's change of model after it.</summary>
    // orig: _gNewPCInRobesFlag (pcinvent.c), PCInRobes_ (pcmodel.c) seam: the screen's state
    void NoteRobes()
    {
    }
}

/// <summary>How a giving from the screen ended.</summary>
// new: the three lines GiveTheItem_ writes, named
public enum GiveResult
{
    /// <summary>Given.</summary>
    Given,
    /// <summary>The receiver could not take it.</summary>
    NotTaken,
    /// <summary>It is equipped and cannot be given.</summary>
    Equipped,
}

/// <summary>
/// The inventory screen's drag rules: an item is picked up under the pointer (a slot's copy, the held item), put down in a pack cell or a worn slot, swapped
/// with what is worn, merged into a stack of the same make, or given to another member. Only one item is held at a time.
/// </summary>
// orig: PickUpItem_, PickUpPutDownItem_, EquipPutDownItem_, PickUpSlotSelect_
// orig: EquipSlotSelect_ (pcinvent.c)
// orig: TryToGroupItem_, GiveTheItem_ (pcinvent.c)
// _selectInvItem, _selectInvSlot (pcinvent.c); as the original behaves; tests: WW.FunctionTests DragAdapters
public sealed class ItemDrag(IReadOnlyList<ItemKind> kinds, IReadOnlyList<IconSize> icons, Equipment equipment, Inventory inventory, IItemDragSeams seams)
{
    /// <summary>A kind type that is a pack: it opens rather than being picked up, and is never given.</summary>
    public const short PackType = 13;
    /// <summary>No slot held.</summary>
    public const int None = -1;

    private const byte Equipped = 1, Cursed = 2, Unique = 8, Bonus = 4;

    /// <summary>The item under the pointer (<c>selectInvItem</c>).</summary>
    public InventoryItem Held { get; } = new();

    /// <summary>The slot it was taken from, -1 none (<c>selectInvSlot</c>).</summary>
    public int HeldSlot = None;

    /// <summary>
    /// The item in a slot goes under the pointer (not when empty, nor slot 0's gold with no coins): a copy, no longer marked equipped; the slot is emptied, but
    /// slot 0's gold keeps its kind and loses its coins.
    /// </summary>
    // orig: PickUpItem_ (pcinvent.c); as the original behaves
    public void PickUp(PartyMember member, int slot)
    {
        var it = member.Items[slot];
        var kind = it.Id;
        if (kind == 0)
        {
            return;
        }
        var gold = kinds[kind].Category == ItemKind.Gold && slot == 0;
        if (gold && it.Charges == 0)
        {
            return;
        }
        Held.CopyFrom(it);
        Held.Flags &= unchecked((byte)~Equipped);
        if (gold)
        {
            it.Charges = 0;
        }
        else
        {
            it.Id = 0;
        }
        HeldSlot = slot;
        seams.HoldPointer(slot, kind);
    }

    /// <summary>The held item is put down at a pack cell where its icon fits (else the refusal, -1); 0.</summary>
    // orig: PickUpPutDownItem_ (pcinvent.c); as the original behaves; the grid is the one the screen made for the member (MakeInventoryGrid_)
    public int PutDown(PartyMember member, int cell)
    {
        if (HeldSlot == None)
        {
            return 0;
        }
        var size = icons[kinds[Held.Id].Icon];
        if (!inventory.Grid.Fits(cell, size.Width, size.Height))
        {
            seams.Refuse();
            return -1;
        }
        PlaceHeld(member, cell);
        seams.ReleasePointer();
        return 0;
    }

    /// <summary>The held item is put in a worn slot as it is; 0.</summary>
    // orig: EquipPutDownItem_ (pcinvent.c); as the original behaves
    public int PutDownWorn(PartyMember member, int slot)
    {
        if (HeldSlot != None)
        {
            PlaceHeld(member, slot);
            seams.ReleasePointer();
        }
        return 0;
    }

    /// <summary>
    /// A pack slot is clicked: with nothing held a pack opens (or closes) and anything else is picked up; holding, a stack takes the held item, an empty
    /// place takes it at the cell under the pointer (when it is one of the 56), else the refusal.
    /// </summary>
    // orig: PickUpSlotSelect_ (pcinvent.c)
    // as the original behaves; C: the pointed cell (the mouse less the pointer's offset, in 27-pixel cells from 102, 155) is the screen's, an input here; it is
    // compared unsigned
    public void SelectPackSlot(PartyMember member, int slot, int pointedCell)
    {
        var kind = member.Items[slot].Id;
        if (HeldSlot == None)
        {
            if (kind == 0)
            {
                return;
            }
            if (kinds[kind].Category == PackType)
            {
                seams.TogglePack(slot);
            }
            else
            {
                PickUp(member, slot);
            }
            return;
        }
        if (kind != 0)
        {
            if (TryToGroup(member, slot))
            {
                return;
            }
        }
        else if ((uint)pointedCell < PackGrid.Cells)
        {
            PutDown(member, pointedCell);
            return;
        }
        seams.Refuse();
    }

    /// <summary>
    /// A worn slot is clicked: with nothing held its item is taken off (unless cursed); holding, a stack takes it, else it is swapped with what is worn (when
    /// the slot takes it and the worn item is not cursed) or worn in the empty slot. The member is dressed again and the slot drawn; a cursed item left there
    /// sounds the refusal.
    /// </summary>
    // orig: EquipSlotSelect_ (pcinvent.c); as the original behaves; gNewEquipmentFlag cleared at its start and set before each ReEquip_ (NewEquipment);
    // gNewPCInRobesFlag set from PCInRobes_ right after the clear (NoteRobes)
    public void SelectWornSlot(PartyMember member, int slot)
    {
        seams.NewEquipment(false);
        seams.NoteRobes();
        var worn = member.Items[slot];
        var kind = worn.Id;
        if (HeldSlot == None)
        {
            if (kind == 0)
            {
                return;
            }
            if ((worn.Flags & Cursed) != 0)
            {
                seams.Refuse();
                return;
            }
            PickUp(member, slot);
            Dress(member, slot);
            return;
        }
        if (kind != 0)
        {
            if (TryToGroup(member, slot))
            {
                return;
            }
            if ((worn.Flags & Cursed) != 0 || equipment.MayWear(member, slot, HeldSlot, Held.Id) != 0)
            {
                seams.Refuse();
                return;
            }
            var taken = worn.Copy();
            worn.CopyFrom(Held);
            Held.CopyFrom(taken);
            Held.Flags &= unchecked((byte)~Equipped);
            seams.HoldPointer(slot, kind);
        }
        else
        {
            if (equipment.MayWear(member, slot, HeldSlot, Held.Id) != 0)
            {
                seams.Refuse();
                return;
            }
            PlaceHeld(member, slot);
            seams.RestorePointer();
        }
        Dress(member, slot);
        if ((member.Items[slot].Flags & Cursed) != 0)
        {
            seams.Refuse();
        }
    }

    /// <summary>
    /// The held item joins the stack in a slot when it is of the same kind, the kind stacks, and both are unique of the same make or neither is; the stack
    /// takes its count (and its bonus mark) and the member is dressed again. Whether it joined.
    /// </summary>
    // orig: TryToGroupItem_ (pcinvent.c); as the original behaves; C: the make is the 76 bytes from +0xA
    public bool TryToGroup(PartyMember member, int slot) => slot != None && TryToGroup(member, member.Items[slot]);

    /// <summary>The held item joins a stack kept outside the member's slots (a pouch's, switch 2.2.4) by the same rule; the member is dressed again as well.</summary>
    // orig: TryToGroupItem_ (pcinvent.c); its test and merge on a record
    public bool TryToGroup(PartyMember member, InventoryItem it)
    {
        var kind = it.Id;
        if (kind == 0 || HeldSlot == None || Held.Id != kind || (kinds[kind].Flags & ItemKind.Stacks) == 0)
        {
            return false;
        }
        if ((it.Flags & Unique) != 0 ? (Held.Flags & Unique) == 0 || !it.SameMake(Held) : (Held.Flags & Unique) != 0)
        {
            return false;
        }
        if ((Held.Flags & Bonus) != 0)
        {
            it.Flags |= Bonus;
        }
        it.Charges += Held.Charges;
        DropHeld();
        seams.ReleasePointer();
        equipment.Wear(member);
        return true;
    }

    /// <summary>
    /// The held item is given to another member (not to itself, not when equipped or a pack): on the status screen it leaves the pointer even when not taken
    /// (the receiver's number is then told); else only when taken. The giver's gold and load are counted again.
    /// </summary>
    // orig: GiveTheItem_ (pcinvent.c)
    // as the original behaves; C: GiveItemToPC_ is called with the receiver's number on the status screen, -1 elsewhere (no tell, no drop)
    public void Give(PartyMember giver, PartyMember receiver, int receiverNumber, bool statusScreen)
    {
        var kind = Held.Id;
        if (kind == 0)
        {
            return;
        }
        if (ReferenceEquals(giver, receiver))
        {
            seams.Refuse();
            return;
        }
        if ((Held.Flags & Equipped) != 0)
        {
            seams.Refuse();
            seams.GiveLine(GiveResult.Equipped, -1);
            return;
        }
        if (kinds[kind].Category == PackType)
        {
            seams.Refuse();
            return;
        }
        if (HeldSlot == None)
        {
            return;
        }
        var slot = inventory.Give(receiver, statusScreen ? receiverNumber : None, kind, ItemSource.Handed, Held, out _);
        var released = statusScreen || slot >= 0;
        if (slot > None)
        {
            seams.GiveLine(GiveResult.Given, receiverNumber);
        }
        else
        {
            seams.Refuse();
            seams.GiveLine(GiveResult.NotTaken, receiverNumber);
        }
        if (released)
        {
            DropHeld();
            seams.ReleasePointer();
            giver.Gold = Inventory.GoldIn(giver);
            giver.Carried = (short)inventory.Load(giver);
            seams.SheetChanged();
        }
    }

    /// <summary>An item kept outside the member's slots (a pouch's) goes under the pointer, counted as taken from a slot (the pouch's).</summary>
    // new: a pouch's item picked up (switch 2.2.4, Fixed); as PickUp_ does for a slot
    public void Hold(InventoryItem item, int slot)
    {
        Held.CopyFrom(item);
        Held.Flags &= unchecked((byte)~Equipped);
        HeldSlot = slot;
        seams.HoldPointer(slot, item.Id);
    }

    /// <summary>The held item is put into a record kept outside the member's slots (a pouch's cell) and nothing is held.</summary>
    // new: a pouch's cell takes the held item (switch 2.2.4, Fixed); as PickUpPutDownItem_ does for a slot
    public void Release(InventoryItem into)
    {
        into.CopyFrom(Held);
        DropHeld();
        seams.ReleasePointer();
    }

    // the held item's 86 bytes are copied into a slot and nothing is held
    private void PlaceHeld(PartyMember member, int slot)
    {
        member.Items[slot].CopyFrom(Held);
        DropHeld();
    }

    // selectInvSlot = -1; selectInvItem's kind = 0 (a word: the condition is kept; items part 2's function test found the first port cleared it too)
    private void DropHeld()
    {
        HeldSlot = None;
        Held.Id = 0;
    }

    // the member is dressed again (ReEquip_) and the slot drawn; the screen is told the worn items changed (gNewEquipmentFlag 1)
    private void Dress(PartyMember member, int slot)
    {
        seams.NewEquipment(true);
        equipment.Wear(member);
        seams.RedrawWorn(member, slot);
    }
}
