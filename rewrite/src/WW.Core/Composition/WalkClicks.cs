using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Items;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.Sound;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// The walk's clicks: the steered member acts on what the player clicked (<see cref="TargetAction"/>), and its order is carried out once it is in reach
/// (<see cref="PartyOrders.Execute"/>). A BSP entity's switch is hit at once; a lever is an order. Every stand-in is labelled
/// </summary>
// new: the composition of ProcessAction_ (d6spoke.c) and the party's orders (pcorders.c) in the walk
public sealed class WalkClicks : ITargetActionSeams, IOrderSeams
{
    private const int SpecialSwitchId = 100030;
    private const uint SlotMask = 0xFFFF;

    /// <summary>The ready mode in which a click on a creature orders a blow (<c>gPCReadyMode</c> 0x15).</summary>
    public const int FightReadyMode = 0x15;

    /// <summary>The ready mode in which a pack item is readied for use (<c>gPCReadyMode</c> 0x11); its slot is the ready data.</summary>
    public const int UseItemReadyMode = 0x11;

    /// <summary>The ready mode in which a click on a creature casts the readied spell at it (<c>gPCReadyMode</c> 0x10); the spell is the ready data.</summary>
    public const int SpellReadyMode = 0x10;

    private readonly WalkEvents _events;
    private readonly Party _party;
    private readonly WalkLevel _level;
    private readonly WorldMover _mover;
    private readonly IReadOnlyDictionary<int, StartingProp> _props;
    private readonly int _spoke;
    /// <summary>The member the player steers (gPCaop), as the walk sets it (SetPCAOP_).</summary>
    public int Steered { get; set; }
    private readonly PartyOrders _orders;
    private readonly TargetAction _action;
    private readonly CreatureTable _creatures;
    private readonly PartyMotion _motion;
    private readonly CreatureDecisions _decisions;
    private readonly int[] _readyModes;
    private readonly int[] _readyData;
    private readonly SpellOrder _spells;
    private readonly ItemRequests _requests;

    /// <summary>The clicks of a started walk.</summary>
    public WalkClicks(WalkEvents events, StartingGame start, GameState state, WalkLevel level, WorldMover mover, CreatureDecisions decisions, int[] readyModes,
        int[] readyData, ItemRequests requests, SoundCues sounds, ChestActions chests)
    {
        Chests = chests;
        Sounds = sounds;
        var (creatures, world, party, motion) = (state.Creatures, state.World, state.Party, state.Motion);
        _requests = requests;
        _readyData = readyData;
        _spells = new SpellOrder(motion, creatures);
        _creatures = creatures;
        _motion = motion;
        _decisions = decisions;
        _readyModes = readyModes;
        _events = events;
        _party = party;
        _level = level;
        _mover = mover;
        _props = start.Props;
        _spoke = start.Spoke;
        Steered = start.Steered;
        _orders = new PartyOrders(world, motion, this);
        _action = new TargetAction(creatures, this);
    }

    /// <summary>The player clicked <paramref name="target"/> (an object tag, bit 31 a BSP entity): the steered member acts on it.</summary>
    // orig: MovementLoop_ (d6spoke.c), ProcessAction_
    // MovementLoop_ calls ProcessAction_ with gPCaop and gTargetId when no menu is under the cursor and the left button went down
    public void Click(uint target)
    {
        if (target != 0)
        {
            _action.Act(Steered, target, 0);
        }
    }

    /// <summary>A member clicks a target with the caller's third argument (<c>ProcessAction_</c> from another caller than the view's: the party panel).</summary>
    // orig: ProcessAction_ (d6spoke.c)
    public void Click(int member, uint target, int how) => _action.Act(member, target, how);

    /// <summary>A member's order is carried out when it is in reach; the member's turn calls this (the real member turn).</summary>
    // orig: ExecutePCOrders_ (pcorders.c); MonsterUpdatePC_ (monster.c) calls it
    public void ExecuteOrders(int member) => _orders.Execute(member, Facts(member));

    /// <summary>A member walks towards its order's place; the member's turn calls this.</summary>
    // orig: FollowPCOrders_ (pcorders.c); MonsterUpdatePC_ (monster.c) calls it
    public void FollowOrders(int member) => _orders.Follow(member, Facts(member));

    // the order's facts: single play owns every member
    private OrderFacts Facts(int member) => new(OwnedHere: true, _spoke, _readyModes[member], _readyData[member], FollowsHere: true);

    // ---- ITargetActionSeams ----

    /// <inheritdoc/>
    /// <remarks>Single play sets and clears the lock within one hit (ProcMsgHITSWACK_), so it is never seen set.</remarks>
    public bool ActionLocked(int member) => false;

    /// <inheritdoc/>
    /// <remarks>The walk's ready modes (<c>gPCReadyMode</c>): the interface's mode balls and hot keys set <see cref="FightReadyMode"/> for
    /// the steered member.</remarks>
    public int ReadyMode(int member) => _readyModes[member];

    /// <inheritdoc/>
    /// <remarks>STAND-IN(scam_SetBehavior_): the smart camera's behaviours are not ported.</remarks>
    public void CameraBehaviour(int targetSlot)
    {
    }

    /// <inheritdoc/>
    PropKind? ITargetActionSeams.Prop(int objectSlot) => _props.TryGetValue(objectSlot, out var p) ? new PropKind(p.Kind, p.Kind2, p.MassBits) : null;

    /// <summary>The chest actions for this world.</summary>
    public ChestActions Chests { get; }

    /// <inheritdoc/>
    // orig: ProcessChestSpell_ (d6spoke.c); ChestActions runs the readied deed immediately
    public bool ChestSpell(int member, uint target) => Chests.Click(member, (int)target);

    /// <inheritdoc/>
    // orig: NetMsg_INSPECT_ (network.c); C# (ItemRequests.Inspect)
    public void Inspect(int member, uint target) => _requests.Inspect(member, (int)target);

    /// <inheritdoc/>
    // orig: NetMsg_HITSW_ (network.c); C# (ItemRequests.HitSwitch: the box's trap examined first, then the switch hit with the readied slot)
    public void HitSwitch(int member, uint target) => _requests.HitSwitch(member, (int)target);

    /// <summary>Find the required item in this member's own inventory without changing the ready mode.</summary>
    public int KeySlot(int member, short key)
    {
        if (key <= 0 || (uint)member >= PartyMotion.Members || _party[member] is not { } owner) return -1;
        var items = owner.Items;
        for (var slot = 0; slot < Equipment.PackSlots; slot++)
            if (items[slot].Id == key) return slot;
        return -1;
    }

    // The member can lose the key or the lock can change between the
    // click and the actual turn. Never try another item or another lock.
    private void UsePassageKey(int member, uint target, short key)
    {
        var slot = KeySlot(member, key);
        if (slot < 0 || ReadyMode(member) != FightReadyMode) return;
        var world = _events.World;
        foreach (var control in world.Switches)
        {
            if (control.IsEntity != 0 || control.KeyItem != key || control.On != 0 ||
                control.Enabled == 0 || control.Unlocked != 0 || control.Target <= 0 ||
                world.States[control.Target] != 0 || unchecked((uint)world.Ids.TagOrNone(control.ObjectId)) != target) continue;
            _requests.HitSwitch(member, (int)target, slot);
            return;
        }
    }

    /// <inheritdoc/>
    public void Order(OrderType type, int member, uint target)
    {
        switch (type)
        {
            case OrderType.Mount:
                _orders.GiveMount(member, target);
                break;
            case OrderType.Take:
                _orders.GiveTake(member, target);
                break;
            case OrderType.LatchProp:
                _orders.GiveLatchProp(member, target);
                break;
            default:
                _orders.GiveUse(member, type, target);
                break;
        }
    }

    /// <inheritdoc/>
    public bool InTouch(int member, uint target, int reach) => _orders.InTouch(member, target, reach, false);

    /// <summary>The ordinary interaction a strategic walker can approach without committing to a deed.</summary>
    public (OrderType Type, int Reach) Approach(int member, WorldObject body)
    {
        var tag = new ObjectRef(body.ObjectTag);
        var type = tag.IsItem && (tag.Value & ObjectRef.HeldItemBit) == 0 ? OrderType.Take :
            tag.IsProp && ((ITargetActionSeams)this).Prop(tag.Index) is { } prop
                ? TargetAction.PropOrder(FightReadyMode, prop) : OrderType.None;
        if (type is OrderType.None or OrderType.Smash) return default;
        var reach = _orders.ObjectReach(member, type, body.ModelRadius);
        return (type, type == OrderType.Chest ? Math.Max(reach, TargetAction.ChestReach) : reach);
    }

    /// <inheritdoc/>
    // orig: ProcessAction_ (d6spoke.c); its creature half: C# (CreatureClick, over WalkCreatureClickSeams)
    public void CreatureAction(int member, uint target, int how) => _creatureClick?.Act(member, (int)(target & SlotMask), target, how);

    /// <summary>The world's sound cues.</summary>
    public SoundCues Sounds { get; }

    /// <summary>The walk's parts a click on a creature reaches (the safe mode, the NPCs, the spells, the pointer); null: a click on a creature does nothing.</summary>
    public ClickWorld? World
    {
        get => _world;
        set
        {
            _world = value;
            _creatureClick = value is null ? null
                : new CreatureClick(_creatures, new WalkCreatureClickSeams(_motion, _party, _decisions, _orders, _spells, new DeedRequests(_motion, _creatures), value with { Sounds = () => Sounds }));
        }
    }

    private ClickWorld? _world;

    private CreatureClick? _creatureClick;

    // ---- IOrderSeams ----

    /// <inheritdoc/>
    public int ItemInSlot(int member, int slot) => _party[member]?.ItemIdAt(slot) ?? 0;

    /// <inheritdoc/>
    (int Number, PropKind? Kind) IOrderSeams.Prop(int slot) =>
        _props.TryGetValue(slot, out var p) ? (p.Record, new PropKind(p.Kind, p.Kind2, p.MassBits)) : (0, null);

    /// <inheritdoc/>
    public uint SpecialSwitchTag()
    {
        try
        {
            return unchecked((uint)_events.World.Ids.Tag(SpecialSwitchId));
        }
        catch (IndexOutOfRangeException)
        {
            return 0;                                   // the level has no such object: only level 6 does
        }
    }

    /// <inheritdoc/>
    /// <remarks>Taking an item, opening a chest, hitting a switch and smashing a prop are done (their requests, <see cref="ItemRequests"/>; the smash's
    /// trap examined first, then the swing that queues the smash), drinking at a fountain (<see cref="Fountain"/>), getting on or off a mount
    /// (<see cref="Mount"/>), giving an item (<see cref="Give"/>) and grabbing a prop or a body to drag it (<see cref="Latch"/>). In single play each
    /// message's handler runs at once (its <c>ProcMsg</c> called directly).</remarks>
    // orig: NetMsg_REQITEM_, NetMsg_INSPECT_, NetMsg_HITSW_, NetMsg_SMASH_ (network.c); C# (ItemRequests)
    // orig: NetMsg_LATCHPROP_, NetMsg_GIVEITEM_ (network.c): single play calls their ProcMsg at once
    public void Do(OrderDeed deed, int member, uint target, int extra)
    {
        switch (deed)
        {
            case OrderDeed.TakeItem:
                _requests.RequestItem(member, (int)target, extra);
                break;
            case OrderDeed.Inspect:
                Inspect(member, target);
                break;
            case OrderDeed.HitSwitch:
                if (extra > 0) UsePassageKey(member, target, (short)extra);
                else HitSwitch(member, target);
                break;
            case OrderDeed.Fountain:
                Fountain?.Invoke(member, target);
                break;
            case OrderDeed.Mount:
                Mount?.Invoke(member, target);
                break;
            case OrderDeed.GiveItem:
                Give?.Invoke(member, target, extra);
                break;
            case OrderDeed.Smash:
                _requests.Smash(member, (int)target);
                break;
            case OrderDeed.Latch:
                Latch?.Invoke(member, target);
                break;
        }
    }

    /// <summary>A member grabs (or lets go of) the prop or body it reached (NetMsg_LATCHPROP_, <see cref="PropLatch.Request"/>), set by the walk; null nothing.</summary>
    public Action<int, uint>? Latch { get; set; }

    /// <summary>A member gets on or off the creature it reached (NetMsg_MOUNT_), set by the walk; null nothing.</summary>
    public Action<int, uint>? Mount { get; set; }

    /// <summary>A member gives the item in a pack slot to the creature it reached (NetMsg_GIVEITEM_), set by the walk; null nothing.</summary>
    public Action<int, uint, int>? Give { get; set; }

    /// <summary>A member drinks at the fountain it reached (NetMsg_FOUNTAIN_), set by the walk; null nothing.</summary>
    public Action<int, uint>? Fountain { get; set; }

    /// <inheritdoc/>
    public void Talk(int member, int message)
    {
    }

    /// <inheritdoc/>
    public void OrdersTold(int member)
    {
    }

    /// <inheritdoc/>
    public ILevelAreas Areas => _level;

    /// <inheritdoc/>
    public bool IsOpen(int area, Vec3 point) => _level.Area(area).IsOpenAt(point);

    /// <inheritdoc/>
    public IGround Ground => _mover;

    /// <summary>The level's straight line as the orders trace it (<c>CameraHit_</c>, no sliding, hull 1), set by the walk.</summary>
    public Func<Vec3, Vec3, Vec3>? OrderLine { get; set; }

    /// <inheritdoc/>
    // orig: CameraHit_ (collide.c); C# (WalkCreatureSeams.StraightLineEnd, through OrderLine)
    public Vec3 CameraHit(Vec3 from, Vec3 to) => OrderLine?.Invoke(from, to) ?? to;

    /// <inheritdoc/>
    /// <remarks>The rider's place (attach point 24) of the creature's model, when its model's attach table has frames there (a raft's, a horse's saddle).</remarks>
    // orig: GraphObj_CalcAttachBase_ (graphobj.c); C# (ModelAttachments.PointOf); SetPCOrdersDest_'s test of the table's word at +0x120
    public Vec3? AttachPoint(WorldObject creature) => creature.Attachments is { } points && points.Has(RiderAttach) ? points.PointOf(creature, RiderAttach) : null;

    private const int RiderAttach = 24;
}
