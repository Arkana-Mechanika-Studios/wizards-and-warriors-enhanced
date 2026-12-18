using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.PartyMovement;

/// <summary>The order types of <c>gPCOrders</c> (PCORDER.type).</summary>
// orig: _gPCOrders (pcorders.c); the types the givers store, as the original behaves (ExecutePCOrders_'s jump table)
public enum OrderType : short
{
    /// <summary>No order.</summary>
    None = 0,
    /// <summary>Pick up an item lying in the world.</summary>
    Take = 1,
    /// <summary>Open a treasure chest.</summary>
    Chest = 2,
    /// <summary>Hit a switch.</summary>
    Switch = 3,
    /// <summary>Climb on a creature.</summary>
    Mount = 5,
    /// <summary>Grab a prop to drag it.</summary>
    LatchProp = 6,
    /// <summary>Give the item in a pack slot to another member.</summary>
    Give = 7,
    /// <summary>Grab a body.</summary>
    LatchBody = 8,
    /// <summary>Walk to a place or to a creature (no giver calls it in this build).</summary>
    Move = 9,
    /// <summary>Smash a prop.</summary>
    Smash = 10,
    /// <summary>Drink at a fountain.</summary>
    Fountain = 11,
}

/// <summary>What carrying out an order sends to the world once the member is in reach (each a network message that does the deed).</summary>
// orig: NetMsg_REQITEM_, NetMsg_INSPECT_, NetMsg_HITSW_, NetMsg_MOUNT_, NetMsg_LATCHPROP_
// orig: NetMsg_GIVEITEM_, NetMsg_SMASH_, NetMsg_FOUNTAIN_ (network.c)
public enum OrderDeed
{
    /// <summary>Take the item (the extra word: 1 with the long-reach tool).</summary>
    TakeItem,
    /// <summary>Open the chest.</summary>
    Inspect,
    /// <summary>Hit the switch.</summary>
    HitSwitch,
    /// <summary>Climb on the creature.</summary>
    Mount,
    /// <summary>Grab the prop or the body.</summary>
    Latch,
    /// <summary>Give the item (the target is the member's slot, the extra word the pack slot).</summary>
    GiveItem,
    /// <summary>Smash the prop.</summary>
    Smash,
    /// <summary>Drink at the fountain.</summary>
    Fountain,
}

/// <summary>The bytes of a prop's type record the givers read.</summary>
/// <param name="Kind">Byte 32: bit 0 a switch, bit 4 a chest.</param>
/// <param name="Kind2">Byte 33: bit 6 smashable, bit 7 a fountain.</param>
/// <param name="Mass">The word at +40 (a float's bits): 0 (either sign) cannot be dragged.</param>
// orig: Prop (scenload.c); the fields PCOrdersHITSW_ .. PCOrdersLATCHPROP_ read, as the original behaves
public readonly record struct PropKind(byte Kind, byte Kind2, uint Mass);

/// <summary>What the orders read that belongs to other code: the inventory, the prop table, the object table, the network and the voice.</summary>
// new: the boundary of the party's orders
public interface IOrderSeams
{
    /// <summary>The level's areas: which interior holds a point, and whose map rectangle.</summary>
    // new: the one service in place of the per-caller InBSPArea_ and InBSPBounds_ seams
    ILevelAreas Areas { get; }

    /// <summary>The item id in a member's pack or hand slot, 0 when empty.</summary>
    // orig: _pc (d6glob.c); the word at +664 + 86 * slot: the inventory, read only
    int ItemInSlot(int member, int slot);

    /// <summary>The prop number of a terrain object (<c>gTerrObjData</c>), and its type record, or null.</summary>
    // orig: _gTerrObjData, _Prop (scenload.c); content, read only
    (int Number, PropKind? Kind) Prop(int slot);

    /// <summary>The object tag of the scene object numbered 100030 (<c>gOBJTag[GetObjNum_(100030)]</c>): a switch hit from further.</summary>
    // orig: GetObjNum_ (objects.c) seam
    uint SpecialSwitchTag();

    /// <summary>The order is carried out: its deed is sent.</summary>
    // orig: NetMsg_REQITEM_ (network.c); and the NetMsg_ of each other deed (OrderDeed), seams
    void Do(OrderDeed deed, int member, uint target, int extra);

    /// <summary>The member speaks: 3 "on my way", 0x1C "too heavy to drag" (with the prop).</summary>
    // orig: PCTalk_, PCTalkX_ (pctalk.c) seams: presentation
    void Talk(int member, int message);

    /// <summary>A member's order changed or was cleared: the network is told.</summary>
    // orig: NetMsg_PCORDERS_ (network.c) seam
    void OrdersTold(int member);

    /// <summary>Whether a world point is open in an interior: World2BspTrans_ then ValidBSPPoint_ (the interior's own hull, no record).</summary>
    // orig: World2BspTrans_ (bspfile.c), ValidBSPPoint_ (collisio.c); C# 11 and 13
    bool IsOpen(int area, Vec3 point);

    /// <summary>The level's ground (<c>D6_AdjustBase_</c>).</summary>
    // new: the one service in place of the per-caller D6_AdjustBase_ seam
    IGround Ground { get; }

    /// <summary>The camera's line from a point to another, stopped at a wall: the end it reaches.</summary>
    // orig: CameraHit_ (collide.c) seam: the camera's collision
    Vec3 CameraHit(Vec3 from, Vec3 to);

    /// <summary>A creature's attach point 24 in the world, or null when its model has no attach points.</summary>
    // orig: GraphObj_CalcAttachBase_ (graphobj.c); a seam, with the model's attach count (model +0x694, then +0x120)
    Vec3? AttachPoint(WorldObject creature);
}

/// <summary>What carrying out an order reads of the frame besides the party's records.</summary>
/// <param name="OwnedHere">The member is this machine's (<c>gLocalPlayer == pc[who]</c>): always so in single play.</param>
/// <param name="Spoke"><c>gSpokeNumber</c>: the level kind (1 and 6 lengthen a reach).</param>
/// <param name="ReadyMode"><c>gPCReadyMode[who]</c>: 17 a tool readied, 31 the give pointer.</param>
/// <param name="ReadyData"><c>gPCReadyData[who]</c>: the pack slot readied.</param>
/// <param name="FollowsHere">Not a network game, or this machine controls it (<c>!gMultiPlayer || gController</c>).</param>
// orig: _gLocalPlayer, _gSpokeNumber, _gPCReadyMode, _gPCReadyData, _gMultiPlayer
// orig: _gController
// read once per call
public readonly record struct OrderFacts(bool OwnedHere, int Spoke, int ReadyMode, int ReadyData, bool FollowsHere);

/// <summary>
/// The party's orders: what a member is told to do (the givers), where it has to walk for it (<see cref="AimAt"/>), whether the target is still there
/// (<see cref="Follow"/>), and carrying it out once the member is in reach (<see cref="Execute"/>). One order a member: a new order replaces the old one,
/// carrying it out or losing the target clears it. The walk itself is the monsters' walking code (in <c>MonsterUpdatePC_</c>, after <c>FollowPCOrders_</c>), not this.
/// Sums of floats are taken as the x87 takes them under the 53-bit word: in doubles, each step rounded, then chopped where the original chops.
/// </summary>
// orig: ExecutePCOrders_ (pcorders.c), FollowPCOrders_ (pcorders.c), SetPCOrdersDest_ (pcorders.c)
// as the original behaves, the givers as the original behaves; tests: WorldMoveOracleTests
public sealed class PartyOrders(ObjectWorld world, PartyMotion state, IOrderSeams seams)
{
    private const int OnMyWay = 3, TooHeavy = 0x1C;
    private const double ReachNear = 512.0, ReachChest = 256.0, ReachMount = 768.0, ReachLong = 1024.0, ReachFountain = 128.0;
    private const int LeastPropReach = 512;
    private const int AttachPointOfRider = 24;
    private const float MoveStop = 32.0f;
    /// <summary>0x46800000: a creature target farther than 16384 counts as reached (the bits compared as an integer).</summary>
    private const float FarCreature = 16384.0f;
    private const int MountLimitNear = 0x210, MountLimitFar = 0x800;
    private const double TouchBelow = -512.0, TouchAbove = 512.0;
    private const int LongToolSpoke = 1, LongToolProp = 65, LongToolReady = 17, LongToolItem = 76, GiveReady = 31, SpecialSwitchSpoke = 6;

    // ---- the givers ----

    /// <summary>Take an item lying in the world (not one held).</summary>
    // orig: PCOrdersGET_ (pcorders.c); tests: WorldMoveOracleTests
    public void GiveTake(int member, uint target)
    {
        if (new ObjectRef(target).IsItem && (target & ObjectRef.HeldItemBit) == 0 && Thing(target) is not null)
        {
            Give(member, OrderType.Take, target);
        }
    }

    /// <summary>Hit a switch, open a chest, smash a prop, drink at a fountain: a prop whose type record says it is one.</summary>
    // orig: PCOrdersHITSW_, PCOrdersTCHEST_, PCOrdersSMASH_, PCOrdersFOUNTAIN_ (pcorders.c)
    // as the original behaves; tests: WorldMoveOracleTests
    public void GiveUse(int member, OrderType type, uint target)
    {
        if (!new ObjectRef(target).IsProp || Thing(target) is null || seams.Prop(Index(target)).Kind is not { } kind)
        {
            return;
        }
        var fits = type switch
        {
            OrderType.Switch => (kind.Kind & 0x01) != 0,
            OrderType.Chest => (kind.Kind & 0x10) != 0,
            OrderType.Smash => (kind.Kind2 & 0x40) != 0,
            OrderType.Fountain => (kind.Kind2 & 0x80) != 0,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "not a prop's use"),
        };
        if (fits)
        {
            Give(member, type, target);
        }
    }

    /// <summary>Climb on a creature that can be ridden (not a member).</summary>
    // orig: PCOrdersMOUNT_ (pcorders.c); tests: WorldMoveOracleTests
    public void GiveMount(int member, uint target)
    {
        if (!new ObjectRef(target).IsCreature || CreatureAt(target) is not { } c || c.InUse == 0 || Index(target) < Characters.Party.Size)
        {
            return;
        }
        if (c.Type is { } t && ((t.KindFlags & 0x02) != 0 || (t.KindFlags & 0x40) != 0 || (t.KindFlags2 & 0x01) != 0))
        {
            Give(member, OrderType.Mount, target);
        }
    }

    /// <summary>Grab a prop to drag it; one with no mass or a model radius under 1 is too heavy (the member says so).</summary>
    // orig: PCOrdersLATCHPROP_ (pcorders.c); tests: WorldMoveOracleTests
    public void GiveLatchProp(int member, uint target)
    {
        if (!new ObjectRef(target).IsProp || Thing(target) is not { } thing)
        {
            return;
        }
        var kind = seams.Prop(Index(target)).Kind ?? default;
        // the radius compared by its bits as a signed integer: under 1.0, any negative too
        if ((kind.Mass & 0x7FFFFFFF) == 0 || X87.BitsBelow(thing.ModelRadius, 1.0f))
        {
            seams.Talk(member, TooHeavy);
            return;
        }
        Give(member, OrderType.LatchProp, target);
    }

    /// <summary>Grab a body: a creature whose death state is at least 1.</summary>
    // orig: PCOrdersLATCHBODY_ (pcorders.c); tests: WorldMoveOracleTests
    public void GiveLatchBody(int member, uint target)
    {
        if (new ObjectRef(target).IsCreature && CreatureAt(target) is { InUse: not 0, DeathState: >= 1 })
        {
            Give(member, OrderType.LatchBody, target);
        }
    }

    /// <summary>Give the item in a pack slot to a creature in use (not the member itself); an empty slot gives nothing.</summary>
    // orig: PCOrdersGIVE_ (pcorders.c); as the original behaves: the order's byte +3 is the slot
    public void GiveItem(int member, uint target, int slot)
    {
        if (new ObjectRef(target).IsCreature && CreatureAt(target) is { InUse: not 0 } && seams.ItemInSlot(member, slot) != 0 && Index(target) != member)
        {
            state.OrderItem[member] = (byte)slot;
            Give(member, OrderType.Give, target);
        }
    }

    /// <summary>Walk to a creature, or to a place: the goal is the place itself and the distance is measured at the member's own height.</summary>
    // orig: PCOrdersMOVE_ (pcorders.c); no caller in this build; tests: WorldMoveOracleTests
    public void GiveMove(int member, uint target, Vec3 place)
    {
        state.OrderType[member] = (short)OrderType.Move;
        state.OrderTarget[member] = target;
        state.OrderSpoke[member] = 0;
        if (new ObjectRef(target).IsCreature)
        {
            AimAt(member);
        }
        else
        {
            state.OrderPlace[member] = place;
            HandToWalk(member);
        }
        Member(member).Creature!.AiFlags |= CreatureFlags.LostSight;
        seams.OrdersTold(member);
    }

    // orig: PCOrdersGET_ (pcorders.c); the store the givers share, as the original behaves
    private void Give(int member, OrderType type, uint target)
    {
        state.OrderType[member] = (short)type;
        state.SwitchKey[member] = 0;
        state.OrderTarget[member] = target;
        state.OrderSpoke[member] = 0;
        AimAt(member);
        seams.OrdersTold(member);
    }

    // ---- where to walk ----

    /// <summary>
    /// Where the member has to walk for its order, handed to the walking code (the goal and the distance to it). A creature: its object's place, or for one
    /// that can be ridden its own place raised by the walker's lift (or its attach point 24, raised again). A prop or an item: its place, dropped to the floor
    /// (never below its own height) unless it lies in a closed part of an interior, then in an interior pulled back from the walls along the camera's line.
    /// A target that is gone clears the order.
    /// </summary>
    // orig: SetPCOrdersDest_ (pcorders.c); as the original behaves (the second argument is not read); tests: WorldMoveOracleTests
    public void AimAt(int member)
    {
        var target = state.OrderTarget[member];
        var walker = Member(member);
        if (new ObjectRef(target).IsCreature)
        {
            if (CreatureObject(target) is not { Creature: { } c } o || c.InUse == 0 || (c.AiFlags & CreatureFlags.Gone) != 0)
            {
                Clear(member);
                return;
            }
            state.OrderPlace[member] = o.CollisionBase;
            if (c.Type is { } t && ((t.KindFlags & 0x40) != 0 || (t.KindFlags & 0x80) != 0 || (t.KindFlags2 & 0x01) != 0))
            {
                // fld lift; fadd y; fstp: one float sum
                var place = c.Position;
                state.OrderPlace[member] = place with { Y = (float)((double)walker.ModelLift + place.Y) };
                if (seams.AttachPoint(o) is { } attach)
                {
                    state.OrderPlace[member] = attach with { Y = (float)((double)walker.ModelLift + attach.Y) };
                }
            }
        }
        else
        {
            if (((target >> 24) & 0x48) == 0 || Thing(target) is not { } thing)
            {
                Clear(member);
                return;
            }
            state.OrderPlace[member] = thing.Position;
            var area = seams.Areas.AreaAt(thing.Position);
            if (area == -1 || seams.IsOpen(area, thing.Position))
            {
                var floor = seams.Ground.AdjustBase(thing.Position, walker.ModelLift);
                // fld place.y; fcomp floor.y; jae: an unordered pair takes the floor
                if (!(state.OrderPlace[member].Y >= floor.Y))
                {
                    state.OrderPlace[member] = state.OrderPlace[member] with { Y = floor.Y };
                }
            }
            if (area != -1)
            {
                state.OrderPlace[member] = seams.CameraHit(walker.CollisionBase, state.OrderPlace[member]);
            }
        }
        HandToWalk(member);
    }

    // orig: SetPCOrdersDest_ (pcorders.c); its end,: the goal and its distance at the walker's height, as the original behaves
    private void HandToWalk(int member)
    {
        var walker = Member(member);
        var place = state.OrderPlace[member];
        var c = walker.Creature!;
        c.WalkGoal = place;
        c.WalkDistance = X87.Chop(Distance(walker.CollisionBase, place with { Y = walker.CollisionBase.Y }));
    }

    /// <summary>
    /// Each frame before the walk: the order is dropped when its target is gone (or the member is out of play), otherwise aimed at again (the target may
    /// have moved). A move to a place is never aimed again. In a network game only the controlling machine does it.
    /// </summary>
    // orig: FollowPCOrders_ (pcorders.c); as the original behaves (its jump table); tests: WorldMoveOracleTests
    public void Follow(int member, OrderFacts facts)
    {
        var type = (OrderType)state.OrderType[member];
        if (!facts.FollowsHere || type == OrderType.None)
        {
            return;
        }
        if (Member(member).Creature!.DeathState != 0)
        {
            Clear(member);
            return;
        }
        var target = state.OrderTarget[member];
        switch (type)
        {
            case OrderType.Take or OrderType.Chest or OrderType.LatchProp or OrderType.Switch or OrderType.Smash or OrderType.Fountain:
                Keep(member, Thing(target) is not null);
                return;
            case OrderType.Mount or OrderType.Give:
                Keep(member, CreatureAt(target) is { InUse: not 0 } c && (c.AiFlags & CreatureFlags.Gone) == 0);
                return;
            case OrderType.LatchBody:
                Keep(member, CreatureAt(target) is { InUse: not 0, DeathState: >= 1 });
                return;
            case OrderType.Move when new ObjectRef(target).IsCreature:
                Keep(member, CreatureAt(target) is { InUse: not 0 } m && !(m.DeathState >= 3 && Index(target) >= Characters.Party.Size) && (m.AiFlags & CreatureFlags.Gone) == 0);
                return;
        }
    }

    private void Keep(int member, bool there)
    {
        if (there)
        {
            AimAt(member);
        }
        else
        {
            Clear(member);
        }
    }

    // ---- carrying it out ----

    /// <summary>
    /// Each frame, for each member: once the member is in reach of its order's target (the two bodies' radii plus a reach that depends on the order), the deed
    /// is sent and the order cleared; otherwise it says "on my way" once. A target that is gone, or a member out of play, clears the order. A move ends one
    /// body length (32, plus a creature's radius) from its goal.
    /// </summary>
    // orig: ExecutePCOrders_ (pcorders.c); as the original behaves (its jump table); tests: WorldMoveOracleTests
    public void Execute(int member, OrderFacts facts)
    {
        var type = (OrderType)state.OrderType[member];
        if (!facts.OwnedHere || type == OrderType.None)
        {
            return;
        }
        var walker = Member(member);
        if (walker.Creature!.DeathState != 0)
        {
            Clear(member);
            return;
        }
        var target = state.OrderTarget[member];
        var mine = (double)walker.ModelRadius;
        switch (type)
        {
            case OrderType.Take:
            {
                if (Thing(target) is null) { Clear(member); return; }
                var reach = ObjectReach(member, OrderType.Take, 0);
                var tool = facts.Spoke == LongToolSpoke && seams.Prop(Index(target)).Number == LongToolProp && facts.ReadyMode == LongToolReady
                    && seams.ItemInSlot(member, facts.ReadyData) == LongToolItem;
                if (tool)
                {
                    reach = X87.Chop(reach + ReachLong);
                }
                DoOrWalk(member, InTouch(member, target, reach, false), OrderDeed.TakeItem, target, tool ? 1 : 0);
                return;
            }
            case OrderType.Chest:
            {
                if (Thing(target) is not { } chest) { Clear(member); return; }
                DoOrWalk(member, InTouch(member, target, ObjectReach(member, type, chest.ModelRadius), false), OrderDeed.Inspect, target, 0);
                return;
            }
            case OrderType.Switch:
            {
                if (Thing(target) is not { } lever) { Clear(member); return; }
                var reach = ObjectReach(member, type, lever.ModelRadius);
                if (facts.Spoke == SpecialSwitchSpoke && target == seams.SpecialSwitchTag())
                {
                    reach = X87.Chop(reach + ReachLong);
                }
                DoOrWalk(member, InTouch(member, target, reach, false), OrderDeed.HitSwitch, target, state.SwitchKey[member]);
                return;
            }
            case OrderType.Smash or OrderType.Fountain:
            {
                if (Thing(target) is not { } prop) { Clear(member); return; }
                var reach = ObjectReach(member, type, prop.ModelRadius);
                DoOrWalk(member, InTouch(member, target, reach, false), type == OrderType.Smash ? OrderDeed.Smash : OrderDeed.Fountain, target, 0);
                return;
            }
            case OrderType.Mount:
            {
                if (CreatureObject(target) is not { Creature: { } c } o || c.InUse == 0 || (c.AiFlags & CreatureFlags.Gone) != 0) { Clear(member); return; }
                if (c.Type is { } t && ((t.KindFlags & 0x40) != 0 || (t.KindFlags2 & 0x01) != 0))
                {
                    // a creature to ride: close enough to the place it was aimed at, 528 for one kind, 2048 for the other
                    var limit = (t.KindFlags & 0x40) != 0 ? MountLimitNear : MountLimitFar;
                    DoOrWalk(member, limit > Distance(walker.CollisionBase, state.OrderPlace[member]), OrderDeed.Mount, target, 0);
                    return;
                }
                DoOrWalk(member, InTouch(member, target, X87.Chop(mine + o.ModelRadius + ReachMount), true), OrderDeed.Mount, target, 0);
                return;
            }
            case OrderType.LatchProp:
            {
                if (Thing(target) is not { } prop) { Clear(member); return; }
                var touch = InTouch(member, target, X87.Chop(mine + prop.ModelRadius + ReachChest), false) || (int)target == state.LatchedProp[member];
                DoOrWalk(member, touch, OrderDeed.Latch, target, 0);
                return;
            }
            case OrderType.Give:
            {
                if (CreatureObject(target) is not { Creature: { } c } o || c.InUse == 0 || (c.AiFlags & CreatureFlags.Gone) != 0
                    || facts.ReadyMode != GiveReady || seams.ItemInSlot(member, state.OrderItem[member]) == 0)
                {
                    Clear(member);
                    return;
                }
                DoOrWalk(member, InTouch(member, target, X87.Chop(mine + o.ModelRadius + ReachMount), true), OrderDeed.GiveItem, (uint)Index(target), state.OrderItem[member]);
                return;
            }
            case OrderType.LatchBody:
            {
                if (CreatureObject(target) is not { Creature: { } c } o || c.InUse == 0 || c.DeathState < 1) { Clear(member); return; }
                var touch = InTouch(member, target, X87.Chop(mine + o.ModelRadius + ReachChest), true) || (int)target == state.LatchedProp[member];
                DoOrWalk(member, touch, OrderDeed.Latch, target, 0);
                return;
            }
            case OrderType.Move:
                ExecuteMove(member, target);
                return;
        }
    }

    // orig: ExecutePCOrders_ (pcorders.c); its case 9, as the original behaves
    private void ExecuteMove(int member, uint target)
    {
        var stop = MoveStop;
        if (new ObjectRef(target).IsCreature)
        {
            var index = Index(target);
            if (CreatureObject(target) is not { Creature: { } c } o || c.InUse == 0 || (c.DeathState >= 3 && index >= Characters.Party.Size) || (c.AiFlags & CreatureFlags.Gone) != 0)
            {
                Clear(member);
                return;
            }
            stop = (float)((double)stop + o.ModelRadius);
        }
        var walker = Member(member);
        var goal = walker.Creature!.WalkGoal;
        var distance = Distance(walker.CollisionBase, goal with { Y = walker.CollisionBase.Y });
        if (new ObjectRef(target).IsCreature && X87.BitsAbove(distance, FarCreature))
        {
            distance = 0f;
        }
        // fld distance; fcomp stop; jae: an unordered pair clears too
        if (!(distance >= stop))
        {
            Clear(member);
        }
    }

    // Normal reach without a special tool or a scripted extension.
    internal int ObjectReach(int member, OrderType type, float radius)
    {
        var mine = (double)Member(member).ModelRadius;
        return type switch
        {
            OrderType.Take => X87.Chop(mine + ReachNear + ReachChest),
            OrderType.Chest => X87.Chop(mine + radius + ReachChest),
            _ => X87.Chop(AtLeastPropReach(X87.Chop(radius)) + mine + (type == OrderType.Fountain ? ReachFountain : ReachNear)),
        };
    }

    private void DoOrWalk(int member, bool there, OrderDeed deed, uint target, int extra)
    {
        if (there)
        {
            seams.Do(deed, member, target, extra);
            Clear(member);
        }
        else if (state.OrderSpoke[member] == 0)
        {
            state.OrderSpoke[member] = 1;
            seams.Talk(member, OnMyWay);
        }
    }

    /// <summary>
    /// Whether a member is within a reach of a target: a creature's object, or a terrain object's place raised by its model's lift; not when the target is
    /// more than 512 under the member's feet or more than 512 over its head; the distance is measured at the member's height.
    /// </summary>
    // orig: InTouchRange_ (trange.c); as the original behaves; tests: WorldMoveOracleTests
    public bool InTouch(int member, uint target, int reach, bool creature)
    {
        var me = Member(member);
        var c = me.Creature!;
        Vec3 there;
        if (creature)
        {
            there = CreatureObject(target)!.CollisionBase;
        }
        else
        {
            var thing = Thing(target)!;
            there = thing.Position with { Y = (float)((double)thing.Position.Y + thing.ModelLift) };
        }
        if ((double)c.Position.Y + TouchBelow > there.Y)
        {
            return false;
        }
        if (!((double)c.Position.Y + c.Height + TouchAbove >= there.Y))
        {
            return false;
        }
        return reach >= (double)Distance(me.CollisionBase, there with { Y = me.CollisionBase.Y });
    }

    /// <summary>The order is dropped and the network told.</summary>
    // orig: ClearPCOrders_ (pcorders.c); as the original behaves, the path for one member
    private void Clear(int member)
    {
        state.ClearOrder(member);
        seams.OrdersTold(member);
    }

    /// <summary>The length from one point to another, as DeltaVec_ takes it: each difference stored as a float, the root of their unrounded squares stored as one.</summary>
    // orig: DeltaVec_ (deep6.c), Vec3_DotProduct_ (vector.c); as the original behaves
    public static float Distance(Vec3 from, Vec3 to)
    {
        var d = VectorMath.Delta(from, to);
        return (float)X87.Sqrt(VectorMath.Dot(d, d));
    }

    private static int Index(uint target) => new ObjectRef(target).Index;

    // a prop's whole radius, at least 512 (cmp 0x200; jge)
    private static int AtLeastPropReach(int radius) => radius < LeastPropReach ? LeastPropReach : radius;

    private WorldObject Member(int member) => world.CreatureObjects[member];

    private WorldObject? Thing(uint target) => world.TerrainObjects.GetValueOrDefault(Index(target));

    private WorldObject? CreatureObject(uint target) => world.CreatureObjects.GetValueOrDefault(Index(target));

    private Creature? CreatureAt(uint target) => CreatureObject(target)?.Creature;
}
