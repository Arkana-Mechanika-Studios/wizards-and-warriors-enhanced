using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.PartyMovement;

namespace WW.Core.Composition;

/// <summary>What a member's requests about objects call that is not the requests' own: the traps' rules, the item deeds, the switches and the interface.</summary>
// new: the seams of ItemRequests, by the original callee each stands for
public interface IItemRequestSeams
{
    /// <summary>Whether the terrain object of a tag exists (its <c>gTerrObj</c> entry is not null).</summary>
    // orig: _gTerrObj (scenload.c) seam: the level's objects
    bool ObjectExists(int tag);

    /// <summary>The member examines the box of a tag with a key slot: -2 busy or opened, -1 no trap, else the trap's kind; the level is set when examined.</summary>
    // orig: ExamineTrap_ (traps.c) seam; C# (TrapRules.Examine)
    int Examine(int member, int tag, int key, out int level);

    /// <summary>The member picks up the item object in a slot (1 with the long-reach tool).</summary>
    // orig: OpGetItem_ (combat.c) seam; C# (ItemDeeds.GetItem)
    void GetItem(int member, int slot, int how);

    /// <summary>The member hits the switch of a tag with a key slot (-1 none) and a power.</summary>
    // orig: HitTheSwitch_ (events.c) seam; C# (SwitchHits.Hit)
    void HitSwitch(int member, int tag, int slot, int power);

    /// <summary>The member starts to smash the prop of a tag (its swing and the queued smash).</summary>
    // orig: SmashTheCrate_ (combat.c) seam; C# (UseDeeds.StartSmash)
    void SmashTheCrate(int member, int tag);

    /// <summary>The member disarms the trap on a tag (practising when asked): 1.</summary>
    // orig: DisarmTheTrap_ (traps.c) seam; C# (TrapRules.Disarm)
    int Disarm(int member, int tag, int practice);

    /// <summary>The member sets the trap on a tag off with the flags: 1 when the box opened.</summary>
    // orig: SetOffTheTrap_ (traps.c) seam; C# (TrapRules.SetOff); the third register is passed on and not read
    int SetOff(int member, int tag, int practice, int flags);

    /// <summary>The weight the member carries, with everything counted.</summary>
    // orig: CarryLoad_ (pccreate.c) seam; C# (Inventory.Load)
    int Load(int member);

    /// <summary>The kind in a pack slot of the member (its first word), 0 empty.</summary>
    // orig: _pc (d6glob.c); the word at +0x298 + 86 * slot seam: the inventory
    int ItemIn(int member, int slot);

    /// <summary>The weight carried is stored (pc +0xFC).</summary>
    // orig: _pc (d6glob.c); the word at +0xFC seam: the inventory
    void StoreLoad(int member, int load);

    /// <summary>An item kind's type (<c>Item[kind]</c> +0x2C): 12 gold.</summary>
    // orig: _Item (d6glob.c); the word at +0x2C seam: the item kinds
    int ItemType(int kind);

    /// <summary>An item of a kind is dropped near a place within a radius, with the instance it keeps (null none).</summary>
    // orig: DropItemInTheWorld_ (treasure.c) seam; C# (WorldItems.Drop)
    void Drop(int kind, Vec3 at, int radius, InventoryItem? instance);

    /// <summary>The member's action ball shows its ready mode.</summary>
    // orig: SetBallGlow_ (d6spoke.c) seam: the interface
    void BallGlow(int member);

    /// <summary>The cursor shows the member's ready mode.</summary>
    // orig: SetActionCursor_ (d6spoke.c) seam: the interface
    void ActionCursor(int member);
}

/// <summary>
/// A member's requests about the level's objects, as the network's messages carry them in single play (each sender calls its handler, which answers itself with its
/// acknowledgement): taking an item (its trap examined first), inspecting a box, hitting a switch, and disarming or setting off a trap. The copies the messages make of the
/// member's creature fields and pack slot go out and come back unchanged, so only what the handlers and acknowledgements decide is here.
/// </summary>
// orig: NetMsg_REQITEM_, ProcMsgREQITEM_, ProcMsgREQITEMACK_ (network.c); as the original behaves, the single-player path
// orig: NetMsg_INSPECT_, ProcMsgINSPECT_, ProcMsgINSPECTACK_ (network.c); as the original behaves, the single-player path
// orig: NetMsg_HITSW_, ProcMsgHITSW_, ProcMsgHITSWACK_ (network.c); as the original behaves, the single-player path
// orig: NetMsg_USEACK_, ProcMsgUSEACK_ (network.c); as the original behaves, the single-player path
// orig: NetMsg_DISARMTRAP_, ProcMsgDISARMTRAP_, ProcMsgDISARMTRAPACK_ (network.c); as the original behaves, the single-player path
// orig: NetMsg_SMASH_, ProcMsgSMASH_, ProcMsgSMASHACK_ (network.c); as the original behaves, the single-player path
// orig: NetMsg_DROPITEM_, ProcMsgDROPITEM_ (network.c); as the original behaves, the single-player path
// tests: WW.FunctionTests Window8Adapters
public sealed class ItemRequests(PartyControls controls, PartyMotion motion, CreatureTable table, IItemRequestSeams seams)
{
    private const int NoTrap = -1, NoSlot = -1, EntityBit = unchecked((int)0x80000000), Gold = 12, DropRadius = 512;
    private const int Slot = 0xFFFF;

    /// <summary>
    /// The member asks for the item object of a tag (with the long-reach tool, 1): its trap is examined first; with no trap it is picked up. An armed trap found
    /// puts the member in the inspect mode. Nothing when the object is gone.
    /// </summary>
    // orig: NetMsg_REQITEM_, ProcMsgREQITEM_, ProcMsgREQITEMACK_ (network.c); as the original behaves
    // C: OpGetItem_ is given the slot (the tag's low word) and the message's third word
    public void RequestItem(int member, int tag, int how)
    {
        if (!seams.ObjectExists(tag))
        {
            return;
        }
        Send(member);
        var kind = seams.Examine(member, tag, NoSlot, out var level);
        if (kind == NoTrap)
        {
            seams.GetItem(member, tag & Slot, how);
        }
        Acknowledge(member, tag, kind, level);
    }

    /// <summary>The member inspects the box of a tag: its trap is examined; an armed trap puts the member in the inspect mode.</summary>
    // orig: NetMsg_INSPECT_, ProcMsgINSPECT_, ProcMsgINSPECTACK_ (network.c); as the original behaves
    public void Inspect(int member, int tag)
    {
        Send(member);
        var kind = seams.Examine(member, tag, NoSlot, out var level);
        Acknowledge(member, tag, kind, level);
    }

    /// <summary>
    /// The member hits the switch of a tag with the pack slot readied (the use-item mode's data, else none): a terrain object's trap is examined first, and only
    /// with no trap is the switch hit. A readied key that the switch used up leaves the member in the fight mode; an armed trap puts it in the inspect mode.
    /// </summary>
    // orig: NetMsg_HITSW_, ProcMsgHITSW_, ProcMsgHITSWACK_ (network.c); as the original behaves
    // C: a BSP entity's tag (the top bit) is not examined; the acknowledgement's empty-slot test reads the slot the message carried, -1 in the mode it reads
    // C: only when the ready mode is still the use-item mode
    public void HitSwitch(int member, int tag, int? keySlot = null)
    {
        Send(member);
        var slot = keySlot ?? (controls.Modes[member] == PartyControls.UseItemMode ? controls.Data[member] : NoSlot);
        var level = 0;
        var kind = NoTrap;
        if ((tag & EntityBit) == 0)
        {
            kind = seams.Examine(member, tag, slot, out level);
        }
        if (kind == NoTrap)
        {
            seams.HitSwitch(member, tag, slot, 0);
        }
        UsedUp(member, slot);
        Acknowledge(member, tag, kind, level);
    }

    /// <summary>A use was acknowledged (single play: at the member's turn that carried it out): the readied item used up gives the fight mode back.</summary>
    // orig: NetMsg_USEACK_, ProcMsgUSEACK_ (network.c); as the original behaves, the single-player path: the slot is the readied one
    // C: the copies of the slot and the creature's fields go out and come back unchanged
    public void UseTold(int member) => UsedUp(member, controls.Data[member]);

    // a readied item whose slot is now empty: the load counted again, nothing readied, the fight mode with a target needed, the ball and the cursor
    // orig: ProcMsgHITSWACK_, ProcMsgUSEACK_ (network.c); as the original behaves: only while the ready mode is the use-item mode
    private void UsedUp(int member, int slot)
    {
        if (controls.Modes[member] == PartyControls.UseItemMode && seams.ItemIn(member, slot) == 0)
        {
            seams.StoreLoad(member, seams.Load(member));
            table[member].CurrentItem = NoSlot;
            controls.Data[member] = NoSlot;
            controls.SetReadyMode(member, PartyControls.FightMode, 0, 1);
            seams.BallGlow(member);
            seams.ActionCursor(member);
        }
    }

    /// <summary>
    /// The member smashes the prop of a tag: a terrain object's trap is examined first (no key), and only with no trap does the member start to smash it. An
    /// armed trap puts the member in the inspect mode.
    /// </summary>
    // orig: NetMsg_SMASH_, ProcMsgSMASH_, ProcMsgSMASHACK_ (network.c); as the original behaves
    // C: a BSP entity's tag (the top bit) is not examined and is smashed as having no trap
    public void Smash(int member, int tag)
    {
        Send(member);
        var level = 0;
        var kind = NoTrap;
        if ((tag & EntityBit) == 0)
        {
            kind = seams.Examine(member, tag, NoSlot, out level);
        }
        if (kind == NoTrap)
        {
            seams.SmashTheCrate(member, tag);
        }
        Acknowledge(member, tag, kind, level);
    }

    /// <summary>The member ends a disarming: with flags the trap is set off, else disarmed; the disarm lock is released when the box opened.</summary>
    // orig: NetMsg_DISARMTRAP_, ProcMsgDISARMTRAP_, ProcMsgDISARMTRAPACK_ (network.c); as the original behaves
    public void Disarm(int member, int tag, int practice, int flags)
    {
        Send(member);
        var opened = flags != 0 ? seams.SetOff(member, tag, practice, flags) : seams.Disarm(member, tag, practice);
        if (opened != 0)
        {
            controls.DisarmLock[member] = 0;
        }
        motion.ActionLock[member] = 0;
        motion.PanelDirty[member] = true;
        controls.PanelClear = 1;
    }

    /// <summary>An item is dropped at a place, with its instance (null none): gold with no coins is not; the rest falls within 512 of the place, keeping a copy of the instance.</summary>
    // orig: NetMsg_DROPITEM_, ProcMsgDROPITEM_ (network.c); single play: this machine places items and its player is in the spoke
    // C: the coins are the int at +6 of the instance
    public void DropItem(int kind, Vec3 at, InventoryItem? instance)
    {
        if (instance is not null && seams.ItemType(kind) == Gold && instance.Charges == 0)
        {
            return;
        }
        InventoryItem? copy = null;
        if (instance is not null)
        {
            copy = new InventoryItem();
            copy.CopyFrom(instance);
        }
        seams.Drop(kind, at, DropRadius, copy);
    }

    // the sender: the member's request is under way and its panel is redrawn; the handler marks the panel again
    private void Send(int member)
    {
        motion.ActionLock[member] = 1;
        motion.PanelDirty[member] = true;
    }

    // the acknowledgement: an armed trap's kind (0 or more) puts the member in the inspect mode with the trap's level, kind and tag; the request is over
    private void Acknowledge(int member, int tag, int kind, int level)
    {
        if (kind >= 0)
        {
            controls.SetReadyMode(member, PartyControls.InspectMode, kind, 1);
            controls.InspectLevel[member] = level;
            controls.InspectTrap[member] = kind;
            controls.InspectTag[member] = tag;
            seams.BallGlow(member);
            seams.ActionCursor(member);
        }
        controls.PanelClear = 1;
        motion.ActionLock[member] = 0;
        motion.PanelDirty[member] = true;
    }
}
