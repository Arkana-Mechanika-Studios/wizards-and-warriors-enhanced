using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Events;

/// <summary>What a member's click on a target reaches outside the rules ported here.</summary>
// new: the outside calls of ProcessAction_ (d6spoke.c)
public interface ITargetActionSeams
{
    /// <summary>The member's action is locked while a deed it sent is under way (<c>gActionLock</c>).</summary>
    // orig: _gActionLock (network.c)
    bool ActionLocked(int member);

    /// <summary>What the member holds ready (<c>gPCReadyMode</c>): 36 the give pointer, 30 the latch tool, 16, 17, 21, 34, 70, 71 a weapon or tool.</summary>
    // orig: _gPCReadyMode (d6glob.c)
    int ReadyMode(int member);

    /// <summary>The camera looks at the target (behaviour 1).</summary>
    // orig: scam_SetBehavior_ (smartcam.c) seam
    void CameraBehaviour(int targetSlot);

    /// <summary>The type record of the prop a terrain object is, or null.</summary>
    // orig: _gTerrObjData, _Prop (scenload.c); bytes +0x20 and +0x21
    PropKind? Prop(int objectSlot);

    /// <summary>A spell readied is cast at a chest or switch instead: true when it was.</summary>
    // orig: ProcessChestSpell_ (d6spoke.c) seam
    bool ChestSpell(int member, uint target);

    /// <summary>The member opens the chest in reach.</summary>
    // orig: NetMsg_INSPECT_ (network.c) seam
    void Inspect(int member, uint target);

    /// <summary>The member is given an order: to ride, take, hit a switch, drink, drag, open a chest or smash (the order givers check the target again).</summary>
    // orig: PCOrdersMOUNT_, PCOrdersGET_, PCOrdersHITSW_, PCOrdersFOUNTAIN_, PCOrdersLATCHPROP_
    // orig: PCOrdersTCHEST_, PCOrdersSMASH_ (pcorders.c)
    // C#: PartyOrders
    void Order(OrderType type, int member, uint target);

    /// <summary>Whether the member is within a reach of the target.</summary>
    // orig: InTouchRange_ (trange.c); C#: PartyOrders.InTouch
    bool InTouch(int member, uint target, int reach);

    /// <summary>The member hits the switch of a BSP entity at once (no walk: the original asks no reach).</summary>
    // orig: NetMsg_HITSW_ (network.c)
    void HitSwitch(int member, uint target);

    /// <summary>
    /// A click on a creature: talk, attack, cast, heal, give, mount a body, as the ready mode says. NOT PORTED: the creature half of <c>ProcessAction_</c>,
    /// handed over whole.
    /// </summary>
    // orig: ProcessAction_ (d6spoke.c)
    void CreatureAction(int member, uint target, int how);
}

/// <summary>
/// A member's click on what is under the cursor: a creature to ride, an item to take, a prop to use (a switch, a fountain, a chest, one to drag or smash), a BSP
/// entity's switch. A prop is an order the member walks to; a BSP entity's switch is hit at once.
/// </summary>
// orig: ProcessAction_ (d6spoke.c); as the original behaves, all but the creature half (a seam: ITargetActionSeams.CreatureAction)
// tests: WindowAdapters (function tests)
public sealed class TargetAction(CreatureTable creatures, ITargetActionSeams seams)
{
    private const int GivePointer = 36, LatchTool = 30, ChestReach = 0x500;
    private const byte SwitchKind = 0x01, ChestKind = 0x10, Fountain = 0x80, Smashable = 0x40;
    private const byte Rideable = 0x40;
    private static ReadOnlySpan<int> BusyWeaponModes => [21, 16, 17, 34, 70, 71];

    /// <summary>Member <paramref name="member"/> clicks target <paramref name="target"/> (an object tag; bit 31 a BSP entity); <paramref name="how"/> is the click's kind, read only by the creature half.</summary>
    // orig: ProcessAction_ (d6spoke.c)
    public void Act(int member, uint target, int how)
    {
        if (seams.ActionLocked(member))
        {
            return;
        }
        var self = creatures[member];
        // busy in an action (not standing, walking or 16): only a creature can be clicked, with a weapon or tool ready
        if (self.Action is not (0 or 1 or 16) && (!new ObjectRef(target).IsCreature || BusyWeaponModes.IndexOf(seams.ReadyMode(member)) < 0))
        {
            return;
        }
        if (self.DeathState != 0)
        {
            return;
        }
        var slot = new ObjectRef(target).Index;
        seams.CameraBehaviour(slot);
        if ((target & ObjectRef.ShipPartTag) != 0)
        {
            // a creature to ride: its template's kind byte +0x131 bit 0x40; only from standing or walking
            if (creatures[slot].Type is { } type && (type.KindFlags & Rideable) != 0 && self.Action is 0 or 1)
            {
                seams.Order(OrderType.Mount, member, ObjectRef.Creature(slot).Value);
            }
            return;
        }
        if (new ObjectRef(target).IsCreature)
        {
            seams.CreatureAction(member, target, how);
            return;
        }
        var mode = seams.ReadyMode(member);
        if (new ObjectRef(target).IsItem)
        {
            if (mode != GivePointer && (target & ObjectRef.HeldItemBit) == 0)
            {
                seams.Order(OrderType.Take, member, target);
            }
            return;
        }
        if (new ObjectRef(target).IsProp)
        {
            if (mode != GivePointer && seams.Prop(slot) is { } kind)
            {
                Prop(member, target, mode, kind);
            }
            return;
        }
        if ((target & ObjectRef.EntityTag) != 0 && mode != GivePointer)
        {
            seams.HitSwitch(member, target);
        }
    }

    // a prop by its type: a switch, a fountain, one to drag (the latch tool ready), a chest (opened at once in reach, else walked to), one to smash
    private void Prop(int member, uint target, int mode, PropKind kind)
    {
        if ((kind.Kind & SwitchKind) != 0)
        {
            if (!seams.ChestSpell(member, target))
            {
                seams.Order(OrderType.Switch, member, target);
            }
        }
        else if ((kind.Kind2 & Fountain) != 0)
        {
            seams.Order(OrderType.Fountain, member, target);
        }
        else if (mode == LatchTool)
        {
            seams.Order(OrderType.LatchProp, member, target);
        }
        else if ((kind.Kind & ChestKind) != 0)
        {
            if (seams.ChestSpell(member, target))
            {
                return;
            }
            if (seams.InTouch(member, target, ChestReach))
            {
                seams.Inspect(member, target);
            }
            else
            {
                seams.Order(OrderType.Chest, member, target);
            }
        }
        else if ((kind.Kind2 & Smashable) != 0)
        {
            seams.Order(OrderType.Smash, member, target);
        }
    }
}
