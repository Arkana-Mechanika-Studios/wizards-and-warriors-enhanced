using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>What grabbing a prop or a body calls outside the rule: the names said and the member's line.</summary>
// new: the seams of PropLatch, by the original callee each stands for
public interface IPropLatchSeams
{
    /// <summary>The name of the prop in a terrain slot (its type record's first bytes, <c>Prop[gTerrObjData[slot]]</c>).</summary>
    // orig: _Prop, _gTerrObjData (scenload.c) seam: the level's props
    string PropName(int slot);

    /// <summary>A creature's name.</summary>
    // orig: MyName_ (combat.c) seam
    string CreatureName(int mon);

    /// <summary>The member says its numbered line with a text for its '$'.</summary>
    // orig: NetMsg_PCTALK_ (network.c) seam; C# (WalkWorld.MemberTalk)
    void Talk(int member, int line, string text);
}

/// <summary>
/// A member grabs a prop or a dead body to drag it, or lets go: the latch word (<c>gPCLatchProp</c>: the prop's or the creature's tag) the member's turn
/// drags by (<see cref="LatchDragging"/>). Grabbing what one holds lets it go; grabbing what another member holds takes it from a member asleep or paralysed,
/// and is refused by one awake. A prop with no mass or a model radius under 1 cannot be grabbed; a living creature is refused in words but still held.
/// </summary>
// orig: OpLatchProp_ (combat.c); as the original behaves
// orig: NetMsg_LATCHPROP_, ProcMsgLATCHPROP_, ProcMsgLATCHPROPACK_ (network.c); the single-player path
// orig: NetMsg_PCLATCH_, ProcMsgPCLATCH_ (network.c); the single-player path
// tests: WW.FunctionTests LatchAdapters
public sealed class PropLatch(CreatureTable table, ObjectWorld world, PartyMotion motion, PartyControls controls, IPropLatchSeams seams)
{
    private const int PropTag = 0x08000000, CreatureTag = 0x20000000, Slot = 0xFFFF;
    private const byte PulledByHand = 0x08;
    private const int CreatureLatched = 0x10000000;
    private const int CannotLine = 0x1C, HoldsLine = 0x1D, LetsGoLine = 0x1E;

    /// <summary>
    /// The member's request to grab the prop or body of a tag (the order reached it): the request's lock and panel around the grab, then the held thing's
    /// hand flag cleared (the drag sets it again each turn) and the panel cleared.
    /// </summary>
    // orig: NetMsg_LATCHPROP_, ProcMsgLATCHPROP_, ProcMsgLATCHPROPACK_ (network.c); as the original behaves
    // C: the acknowledgement copies back the action words and the latch the handler sent, unchanged in single play
    public void Request(int member, int tag)
    {
        motion.ActionLock[member] = 1;
        motion.PanelDirty[member] = true;
        Latch(member, tag);
        ClearHold(motion.LatchedProp[member]);
        controls.PanelClear = 1;
        motion.ActionLock[member] = 0;
        motion.PanelDirty[member] = true;
    }

    /// <summary>The member grabs the prop or body of a tag, or lets go of it when it already holds it.</summary>
    // orig: OpLatchProp_ (combat.c); as the original behaves
    // C: the mass's bits without the sign are tested against 0; the radius's bits are compared as a signed integer with 1.0's (any negative is under)
    public void Latch(int member, int tag)
    {
        var old = motion.LatchedProp[member];
        motion.LatchedProp[member] = 0;
        ClearHold(old);
        var slot = tag & Slot;
        string text;
        if ((tag & PropTag) != 0)
        {
            if (!world.TerrainObjects.TryGetValue(slot, out var prop))
            {
                return;
            }
            text = seams.PropName(slot);
            // the mass's bits without the sign are 0 exactly when it equals 0 (either zero; a NaN or a denormal is not)
            if (prop.PropMass == 0f || X87.BitsBelow(prop.ModelRadius, 1f))
            {
                seams.Talk(member, CannotLine, text);
                return;
            }
        }
        else if ((tag & CreatureTag) != 0)
        {
            if (table[slot].InUse == 0)
            {
                return;
            }
            text = seams.CreatureName(slot);
            if (table[slot].DeathState < 1)
            {
                seams.Talk(member, CannotLine, text);
            }
        }
        else
        {
            return;
        }
        foreach (var other in world.Party.ToArray())
        {
            if (other == member || tag != motion.LatchedProp[other])
            {
                continue;
            }
            if (table[other].Afflictions[(int)Affliction.Asleep] == 0 && table[other].Afflictions[(int)Affliction.Paralyzed] == 0)
            {
                seams.Talk(member, CannotLine, text);
                return;
            }
            LetGo(other);
        }
        if (tag == old)
        {
            motion.LatchedProp[member] = 0;
            seams.Talk(member, LetsGoLine, text);
        }
        else
        {
            motion.LatchedProp[member] = tag;
            seams.Talk(member, HoldsLine, text);
        }
    }

    /// <summary>The member lets go of what it holds: its hand flag is cleared, the latch emptied and the panel cleared.</summary>
    // orig: NetMsg_PCLATCH_, ProcMsgPCLATCH_ (network.c); single play applies the message here and sends nothing
    public void LetGo(int member)
    {
        ClearHold(motion.LatchedProp[member]);
        controls.PanelClear = 1;
        motion.LatchedProp[member] = 0;
    }

    // the held thing's hand flag cleared: a prop's object flag 8, a creature's latched flag (only while the creature is in play)
    // orig: OpLatchProp_ (combat.c); the same in ProcMsgPCLATCH_ and ProcMsgLATCHPROPACK_
    private void ClearHold(int latch)
    {
        if (latch == 0)
        {
            return;
        }
        var slot = latch & Slot;
        if ((latch & PropTag) != 0)
        {
            if (world.TerrainObjects.TryGetValue(slot, out var prop))
            {
                prop.ObjectFlags &= unchecked((byte)~PulledByHand);
            }
        }
        else if ((latch & CreatureTag) != 0 && table[slot].InUse != 0)
        {
            table[slot].AiFlags &= ~CreatureLatched;
        }
    }
}
