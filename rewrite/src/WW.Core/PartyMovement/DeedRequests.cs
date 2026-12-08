using WW.Core.Creatures;

namespace WW.Core.PartyMovement;

/// <summary>
/// A member's deed asked by a click, as the network's message carries it in single play (each sender calls its handler at once): the deed goes in the member's
/// action queue with its target, argument and flags, the member takes the target, and its panel is drawn again. The use of an item also sends the pack slot's
/// 86 bytes and copies them back into the same slot, which changes nothing.
/// </summary>
// orig: NetMsg_FIGHT_, ProcMsgFIGHT_, NetMsg_USEITEM_, ProcMsgUSEITEM_ (network.c)
// orig: NetMsg_STEAL_, ProcMsgSTEAL_, NetMsg_SPECOP_, ProcMsgSPECOP_ (network.c)
// orig: NetMsg_VBITE_, ProcMsgVBITE_, NetMsg_HIDE_, ProcMsgHIDE_ (network.c)
// from the original, the single-player path
public sealed class DeedRequests(PartyMotion motion, CreatureTable creatures)
{
    /// <summary>The deeds' codes in the action queue.</summary>
    public const short UseDeed = 17, FightDeed = 21, HideDeed = 25, BiteDeed = 29, StealDeed = 34, SpecialDeed = 70;

    /// <summary>The member attacks its target; <paramref name="flags"/> is its record's fight flags (pc +0x275C).</summary>
    // orig: NetMsg_FIGHT_, ProcMsgFIGHT_ (network.c)
    public void Fight(int member, int target, byte flags) => Queue(member, FightDeed, target, 0, flags);

    /// <summary>The member uses the item in its pack slot on its target.</summary>
    // orig: NetMsg_USEITEM_, ProcMsgUSEITEM_ (network.c); the slot's bytes go out and come back unchanged
    public void UseItem(int member, int target, int slot) => Queue(member, UseDeed, target, slot, 0);

    /// <summary>The member steals from its target.</summary>
    // orig: NetMsg_STEAL_, ProcMsgSTEAL_ (network.c)
    public void Steal(int member, int target) => Queue(member, StealDeed, target, 0, 0);

    /// <summary>The member's special operation <paramref name="kind"/> (0 to 2) at its target; <paramref name="flags"/> is the record's byte pc +0x2760.</summary>
    // orig: NetMsg_SPECOP_, ProcMsgSPECOP_ (network.c)
    public void Special(int member, int target, int kind, byte flags) => Queue(member, SpecialDeed, target, kind, flags);

    /// <summary>The member bites its target; <paramref name="flags"/> is the record's byte pc +0x2760.</summary>
    // orig: NetMsg_VBITE_, ProcMsgVBITE_ (network.c)
    public void Bite(int member, int target, byte flags) => Queue(member, BiteDeed, target, 0, flags);

    /// <summary>The member hides: its own slot is the target.</summary>
    // orig: NetMsg_HIDE_, ProcMsgHIDE_ (network.c)
    public void Hide(int member) => Queue(member, HideDeed, member, 0, 0);

    // gPartyU, then the handler: the queue's deed, target, argument and flags, and the creature's target (+0xF0)
    private void Queue(int member, short deed, int target, int argument, byte flags)
    {
        motion.PanelDirty[member] = true;
        motion.ActionQueue[member] = new QueuedDeed(deed, (short)target, (short)argument, flags);
        creatures[member].Target = target;
    }
}
