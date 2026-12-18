using WW.Core.Characters;
using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Walking;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// The walk's event chain: the level's event state with the ported rules over it, bound to the walk's world. The frame calls <see cref="Frame"/> where the
/// original calls <c>CheckEvents_</c>, and <see cref="MemberMoved"/> where <c>MonsterUpdatePC_</c> ends with <c>CheckHoldTrigger_</c>. Every stand-in is
/// labelled and listed in the project's design notes
/// </summary>
// new: the composition; the rules are WW.Core.Events
// orig: CheckEvents_ (events.c), CheckHoldTrigger_ (monster.c), SegRead_BSPEntityData_ (segwrite.c); where the walk calls them
public sealed class WalkEvents : IEventSeams, IEntityPushSeams, IPartyRoster, ISwitchSeams
{
    private const int LocalPlayer = 1;
    private const int Place = 3;

    private readonly IReadOnlyDictionary<int, BspEntities> _doors;
    private readonly NavTables _nav;
    private readonly IReadOnlyDictionary<int, IReadOnlyDictionary<int, int>> _navIds;
    private readonly CreatureDecisions _decisions;
    private readonly DoorMover _mover;
    private readonly PartyTargets _targets;
    private readonly EventMachine _machine;
    private readonly EventChecks _checks;
    private readonly SwitchHits _switches;
    private readonly WalkWorld _walk;
    private readonly WalkEventDeedSeams _deedSeams;
    private WalkInventory Inventory => _walk.Inventory;
    private readonly EntitySounds _entitySounds;

    /// <summary>Builds the event world of a started game and puts back the doors the save left moved.</summary>
    public WalkEvents(StartingEvents start, StartingGame game, GameState state, NavTables nav, CreatureDecisions decisions, ClipHullSizes hulls, IBspTranslationSeams translation,
        WalkWorld walk, EventDeedState deedState, Items.LevelObjects objects, WalkEventDeedSeams deedSeams, Func<List<Physics.WorldObject>> pushList)
    {
        _pushList = pushList;
        var (creatures, world, party, random) = (state.Creatures, state.World, state.Party, state.Random);
        _party = party;
        _walk = walk;
        _deedSeams = deedSeams;
        _doors = start.Doors;
        _nav = nav;
        _navIds = game.Nav is { } n ? n.Interiors.ToDictionary(i => i.Key, i => i.Value.Ids) : new Dictionary<int, IReadOnlyDictionary<int, int>>();
        _decisions = decisions;
        _mover = new DoorMover(TrigTables.Game, hulls, this);
        _targets = new PartyTargets(creatures, this, random);
        World = new EventWorld(start.Code, new WorldStates(start.WorldStates, game.Spoke), creatures, world, start.Ids, this)
        {
            Triggers = start.Triggers, BoundAreas = start.BoundAreas, Specials = start.Specials, Switches = start.Switches,
            Party = world.Party, Steered = game.Steered, CameraMan = game.CameraMan,
        };
        World.PlayerIds[0] = LocalPlayer;
        World.PlayerSteered[0] = game.Steered;
        foreach (var (creature, radius) in start.Holds)
        {
            World.Holds.Creatures[World.Holds.Count] = creature;
            World.Holds.Radii[World.Holds.Count++] = radius;
        }
        Restore(start);
        // the 51 instructions are the table (EventInstructions) over the walk's deed state, objects and item kinds; their callees are the walk's
        deedSeams.Events = World;
        DeedState = deedState;
        Instructions = new EventInstructions(World, deedState, party, objects, Inventory.Kinds, random, deedSeams, translation) { GameRules = game.GameRules };
        _machine = new EventMachine(World, new BspTranslation(World, translation), Instructions);
        _checks = new EventChecks(World, _machine, new EventQueueRunner(World, _machine));
        _switches = new SwitchHits(World, _machine, party, Inventory.Kinds, this) { GameRules = game.GameRules };
        // the props' animation, the crusher's items and the obelisk level's rules
        var outside = new WalkObeliskSeams(() => _doors.Count == 0 ? 0 : _doors.Keys.Max() + 1, BspLoaded, deedSeams.BspOrigin, () => deedSeams.WalkEffects);
        Props = new PropAnimation(World, deedState, deedSeams, outside);
        var soundSeams = new WalkEntitySoundSeams(() => deedSeams.Sounds, EntityPlace, () => walk.SoundOff);
        PropSounds = new PropSounds(World, deedState, soundSeams) { GameRules = game.GameRules };
        _entitySounds = new EntitySounds(World, game.EventSounds, soundSeams);
        _crush = new CrushedItems(World, objects, deedSeams);
        if (game.Obelisks is { } places)
        {
            ObeliskLevel = new Obelisks(World, deedState, objects, outside, places);
            ObeliskLevel.Init();
        }
    }

    private const int CrushedKind = 0x76, CrushedState = 0x59, CrushBound = 0x17;
    private readonly Func<List<Physics.WorldObject>> _pushList;
    private readonly Party _party;
    private readonly CrushedItems _crush;

    /// <summary>The props' animations and walks.</summary>
    public PropAnimation Props { get; }

    /// <summary>The props' looping sounds, set as the level's props load (<see cref="StartPropSounds"/>).</summary>
    public PropSounds PropSounds { get; }

    /// <summary>A looping sound is set for each prop whose record has a sound and a radius, in the order of the objects' slots.</summary>
    // orig: LoadPropObject_ (scenload.c); its end: a sound above 0 and a radius above 0 (+0x30, +0x34) set the prop's loop (SetPropSFX_)
    public void StartPropSounds(IReadOnlyDictionary<int, Physics.WorldObject> objects, IReadOnlyDictionary<int, StartingProp> records)
    {
        foreach (var slot in objects.Keys.Order())
        {
            if (records.TryGetValue(slot, out var record) && record.Sound > 0 && record.SoundRadius > 0)
            {
                PropSounds.Set(slot, record.Sound, record.SoundRadius);
            }
        }
    }

    /// <summary>The obelisk level's rules, when the level's places are known (null otherwise).</summary>
    public Obelisks? ObeliskLevel { get; }

    /// <summary>The records of the saved segment's entity part: the doors as the world holds them now.</summary>
    // orig: SegWrite_BSPEntityData_ (events.c); C# (SegmentEntities.Write)
    public IReadOnlyList<EntityRecord> EntityRecords()
    {
        var records = new EntityWriter(_nav);
        new SegmentEntities(World, records).Write();
        return records.Records;
    }

    // new: the entity part's file as a list; a nav point is closed by the walk's table
    private sealed class EntityWriter(NavTables nav) : ISegmentEntitySeams
    {
        public List<EntityRecord> Records { get; } = [];

        public bool NavPointBlocked(int bsp, int index) => nav.Areas.TryGetValue(bsp, out var table) && index < table.Count && (table.Nodes[index].Flags & NavFlags.Blocked) != 0;

        public void WriteEntity(EntityRecord record) => Records.Add(record);
    }

    /// <summary>The event state.</summary>
    public EventWorld World { get; }

    /// <summary>Each loaded BSP slot's doors.</summary>
    public IReadOnlyDictionary<int, BspEntities> Doors => _doors;

    /// <summary>Every instruction no handler holds that a routine reached, in order (none of the 51 is left; an opcode beyond them would be). A test reads it.</summary>
    public List<EventInstruction> NotDone { get; } = [];

    /// <summary>The events' 51 instructions (the EventInstructions table).</summary>
    public EventInstructions Instructions { get; }

    /// <summary>The state the instructions write beside the event tables: the weather, the segment and town asked for, the occupied slots, the walking props.</summary>
    public EventDeedState DeedState { get; }

    /// <summary>The party's slots in their order now: the events' world's (<c>gPartyI</c>), which a portrait dragged to another place reorders.</summary>
    // orig: FindATarget_ (genenc.c) reads _gPartyI as DragPC_ (d6spoke.c) left it
    public IReadOnlyList<int> Slots => World.Party;

    /// <summary>The frame's event work, with the frame's facts.</summary>
    // orig: CheckEvents_ (events.c), D6ProcessSystem_ (d6spoke.c); the second calls the first
    public void Frame(int frameMs, int updateRate, uint timeOfDay)
    {
        World.FrameMs = frameMs;
        _mover.KeepsFraction = World.ShortFrame;
        World.UpdateRate = updateRate;
        World.TimeOfDay = timeOfDay;
        // In a session the front in view can belong to a guest while the host is in town.
        if (!World.MultiPlayer)
        {
            World.PlayerSteered[0] = World.Steered;
        }
        _checks.Frame();
    }

    /// <summary>A member's turn ended: held creatures within reach rise (unless another machine runs the world).</summary>
    // orig: MonsterUpdatePC_ (monster.c): its end, NpcRadiusMove_ then CheckHoldTrigger_
    public void MemberMoved(int member)
    {
        if (!World.MultiPlayer || World.Controller)
        {
            World.Holds.Check(World, member);
        }
    }

    // orig: SegRead_BSPEntityData_ (segwrite.c), SegRead_EventData_ (segwrite.c)
    // MoveEntity_ in mode 3 and the nav point's bit, then the queue
    private void Restore(StartingEvents start)
    {
        foreach (var d in start.MovedDoors)
        {
            if (!_doors.TryGetValue(d.Bsp, out var bsp))
            {
                continue;
            }
            _mover.Move(bsp, d.Entity, d.Position, 1, Place);
            if (d.NavPoint > 0 && d.NavState is 0 or 1)
            {
                MarkNavPoint(d.Bsp, d.NavPoint, d.NavState == 1);
            }
        }
        var q = World.Queue;
        q.Head = start.QueueHead;
        q.Tail = start.QueueTail;
        for (var i = 0; i < EventQueue.Slots && i < start.QueueNext.Count; i++)
        {
            q.Next[i] = start.QueueNext[i];
            q.Previous[i] = start.QueuePrevious[i];
        }
        foreach (var e in start.Queue)
        {
            var slot = q.Events[e.Slot];
            slot.Code = e.Code;
            slot.Timer = e.Timer;
            slot.Active = e.Active;
            slot.TimerStarted = e.TimerStarted;
            slot.Who = e.Who;
            slot.Data = World.Triggers[e.Trigger].Data;
        }
    }

    /// <summary>A member hits a switch with a key slot (-1 none) and a power: the switch's rules (the request before it, its trap examined, is <see cref="ItemRequests.HitSwitch"/>).</summary>
    /// <param name="member">The member who hits it.</param>
    /// <param name="target">The switch's object tag, or a BSP entity's.</param>
    /// <param name="slot">The pack slot readied for it, or -1.</param>
    /// <param name="power">The power (0 a hand, 1 a deed's).</param>
    // orig: HitTheSwitch_ (events.c); C# (SwitchHits.Hit)
    public void HitTheSwitch(int member, uint target, int slot, int power) => _switches.Hit(member, target, slot, power);

    // ---- what hitting a switch reaches: the keys are the inventory's; sound, text and network are stand-ins ----

    /// <inheritdoc/>
    // orig: SwitchItemOK_ (events.c); C# (KeyRules.KeyFits, through WalkInventory)
    public bool KeyFits(int member, int key, int slot) => Inventory.Keys.KeyFits(member, key, slot);

    /// <inheritdoc/>
    /// <remarks>The seam's third argument is the spell (SetItemStats_'s ebx), not an enchantment; the order is SetItemStats_'s.</remarks>
    // orig: SetItemStats_ (events.c); C# (KeyRules.SetStats, through WalkInventory)
    public void SetItemStats(int member, int slot, int enchantment, int a, int b, int c, int d, int e, int f) => Inventory.SetItemStats(member, slot, enchantment, a, b, c, d, e, f);

    /// <inheritdoc/>
    // orig: _pc (d6glob.c) +0x18 (the gender word, 1 female); level 12's switch asks it
    public int Gender(int member) => _party[member]?.Sex ?? 0;

    /// <inheritdoc/>
    // orig: _pc (d6glob.c) +0x1CE6 + flag (the quest flags)
    public byte QuestFlag(int member, int flag) => _party[member]?.QuestFlags[flag] ?? 0;

    /// <inheritdoc/>
    public void SetQuestFlag(int member, int flag, byte value)
    {
        if (_party[member] is { } m)
        {
            m.QuestFlags[flag] = value;
        }
    }

    /// <inheritdoc/>
    public void TellQuestFlag(int member, int flag)
    {
    }

    /// <inheritdoc/>
    /// <remarks>Single play applies the message here: the key used up leaves the slot (it was kept: the drawer's writ doubled).</remarks>
    // orig: NetMsg_ZEROINVITEM_ (network.c) calls ProcMsgZEROINVITEM_ before its multiplayer test; C# (Inventory.Remove)
    public void TellSlotEmptied(int member, int slot) => Inventory.Inventory.Remove(member, slot);

    /// <inheritdoc/>
    /// <remarks>Single play applies the message here: a switch turned off gives its key back (it was lost).</remarks>
    // orig: NetMsg_GIVEITEMTOPC_ (network.c) with way 0 and no instance; ProcMsgGIVEITEMTOPC_, C# (ItemDeeds.Receive)
    public void GiveItem(int member, int item) => _walk.Items.Deeds.Receive(member, item, WW.Core.Items.Receipt.PickedUp, null);

    /// <inheritdoc/>
    // new: the item made as found (as GiveItem makes it), its flags the ones it had, handed on (switch X6)
    public void GiveItemMarked(int member, int item, byte flags)
    {
        var instance = new WW.Core.Fight.InventoryItem();
        Inventory.Maker.Make(instance, item, WW.Core.Items.MakeMode.Found);
        instance.Flags = flags;
        _walk.Items.Deeds.Receive(member, item, WW.Core.Items.Receipt.PickedUp, instance);
    }

    /// <summary>The switches keep the sockets' key marks in what the game keeps beyond the original's save (the walk gives the game's).</summary>
    public void ShareExtras(RuleSets.GameExtras extras) => _switches.Extras = extras;

    /// <inheritdoc/>
    public void TellPolygons(int objectSlot, int group, int hide)
    {
    }

    /// <inheritdoc/>
    // orig: HitTheSwitch_ (events.c); NetMsg_SFX_Ex_ (network.c): the switch's sound at its entity (type 11) or prop (type 10)
    public void Sound(int sound, int kind, int who, Vec3 place) => _deedSeams.SoundAt(sound, kind, who, place);

    /// <inheritdoc/>
    // orig: GetEntityWorldPos_ (entity.c); C# (EntityPlaces.WorldPosition)
    public Vec3 EntityPlace(int bsp, int entity) => _doors.TryGetValue(bsp, out var entities) ? EntityPlaces.WorldPosition(entities, entity) : default;

    /// <inheritdoc/>
    // orig: HitTheSwitch_ (events.c): the model's height word (+1696 of the prop's model, the lift the chime uses)
    public float ModelHeight(int objectSlot) => _walk.World.TerrainObjects.GetValueOrDefault(objectSlot)?.ModelLift ?? 0f;

    /// <inheritdoc/>
    // orig: _Prop (scenload.c): the record's name and its sound word (+0x30); an object with no record has none
    public (string Name, short Sound) Prop(int objectSlot) => _walk.PropKinds.TryGetValue(objectSlot, out var kind) ? (kind.Name, kind.Sound) : ("", (short)0);

    /// <inheritdoc/>
    public string EntityName(int packed) => "";

    /// <inheritdoc/>
    public void Talk(int member, int message, string text)
    {
    }

    // ---- the seams the walk has ----

    /// <inheritdoc/>
    public EntityMove MoveEntity(int bsp, int entity, float step, int hull, int mode) => _mover.Move(_doors[bsp], entity, step, hull, mode);

    /// <inheritdoc/>
    public bool BspLoaded(int bsp) => _doors.ContainsKey(bsp);

    /// <inheritdoc/>
    // orig: GetNavPntIdx_ (nav_sys.c); the navlookup is built by the loader from the nav file's ids
    public int NavPointIndex(int bsp, int id) => _navIds.TryGetValue(bsp, out var ids) && ids.TryGetValue(id, out var index) ? index : 0;

    /// <inheritdoc/>
    // orig: ProcessEventQueue_ (events.c), SegRead_BSPEntityData_ (segwrite.c); as the original behaves
    // C: bit 0 of the nav point's flags byte (+0x1C) is set with an or and cleared with an and of 0FEh
    public void MarkNavPoint(int bsp, int index, bool blocked)
    {
        if (_nav.Areas.TryGetValue(bsp, out var table) && index < table.Count)
        {
            var n = table.Nodes[index];
            n.Flags = blocked ? n.Flags | NavFlags.Blocked : n.Flags & ~NavFlags.Blocked;
        }
    }

    /// <inheritdoc/>
    public int FindATarget(int fallback) => _targets.FindATarget(fallback);

    /// <inheritdoc/>
    public void SetTarget(int creature, int target, int flag) => _decisions.SetTarget(creature, target, flag);

    /// <inheritdoc/>
    // orig: PlayerIndex_ (deep6.c): the player id's place in gPlayerIds; the member's id is its record's first word
    public int PlayerOf(int member)
    {
        if ((uint)member >= Party.Size || _party[member] is not { } record)
        {
            return -1;
        }
        // A saved "once per player" bit belongs to a session seat. Entry order can
        // change at the next gate, especially if the host joined the guest outside.
        if (!World.MultiPlayer)
        {
            return 0;
        }
        return record.Player is >= 1 and <= Party.Size ? record.Player - 1 : -1;
    }

    /// <inheritdoc/>
    // orig: PCHaveItem_ (townsmit.c); C# (Inventory.Find, through WalkInventory)
    public int MemberHasItem(int member, int item) => Inventory.Find(member, item);

    /// <inheritdoc/>
    public int LifeState(int slot) => World.Creatures[slot].DeathState;

    /// <summary>The party's march order by creature slot (<c>gMarchOrder</c>: the frame's <see cref="Creatures.MarchOrder"/> writes it).</summary>
    public IReadOnlyList<int> MarchPlaces { get; init; } = [];

    /// <inheritdoc/>
    // orig: _gMarchOrder (d6glob.c); written by GetPartyMarchOrder_ (C#: MarchOrder) each frame; a slot past the table counts 0
    public int MarchOrder(int slot) => slot >= 0 && slot < MarchPlaces.Count ? MarchPlaces[slot] : 0;

    /// <inheritdoc/>
    /// <remarks>What is in the door's way is pushed or met by <see cref="Pusher"/>; without one the door passes through.</remarks>
    // orig: MoveEntity_ (entity.c); C# (EntityPushing)
    public PushOutcome Push(EntityPush push) => Pusher?.Push(push) ?? PushOutcome.Clear;

    /// <summary>The loop over the objects in a moving door's way, set by the walk's composition.</summary>
    public IEntityPushSeams? Pusher { get; set; }

    // ---- drawing, sound, network: stand-in, nothing ----

    /// <inheritdoc/>
    // orig: DoPropSFX_ (events.c); C# (PropSounds.Frame)
    void IEventSeams.PropSounds(int listener) => PropSounds.Frame(listener);

    /// <inheritdoc/>
    // orig: DoPropAnimation_ (events.c); C# (PropAnimation.Frame)
    public void PropAnimation() => Props.Frame();

    /// <inheritdoc/>
    // orig: HandleObelisks_ (events.c); C# (Obelisks.Handle), only where the level has its places (the obelisk level)
    public void Obelisks() => ObeliskLevel?.Handle();

    /// <inheritdoc/>
    // orig: DoEventEntitySFX_ (events.c); C# (EntitySounds.Run)
    public void EntitySound(int bsp, int entity, int sound, int mode, int slot) => _entitySounds.Run(bsp, entity, sound, mode, slot);

    /// <inheritdoc/>
    public void TellEntityMove(int bsp, int entity, float position, int navPoint, int blocked)
    {
    }

    /// <inheritdoc/>
    // orig: BACheckCrushItem_ (events.c) with the crusher's arguments (item kind 0x76, world state 0x59, bound area 0x17); C# (CrushedItems.Crush)
    public void CrushProps() => _crush.Crush(CrushedKind, CrushedState, CrushBound, _pushList());

    /// <inheritdoc/>
    public void AnimateSwitchProp(int objectSlot, int backward) => _walk.Items.PlayPropAnimation(objectSlot, (short)backward);

    /// <inheritdoc/>
    public bool SwitchPropAnimationLoaded(int objectSlot) => World.Objects.TerrainObjects.GetValueOrDefault(objectSlot)?.Animations?.IsLoaded(1) == true;

    /// <inheritdoc/>
    public void ShowSwitchPropEnd(int objectSlot, int sequence)
    {
        if (World.Objects.TerrainObjects.GetValueOrDefault(objectSlot) is { Animations: { } sets } prop)
        {
            prop.Frame = sets.Sequences[sequence].Last;
        }
    }

    /// <inheritdoc/>
    public void HidePolygons(int objectSlot, int group, int hide) => World.Objects.TerrainObjects.GetValueOrDefault(objectSlot)?.SetPolygonGroup(group, (byte)hide);

    /// <inheritdoc/>
    /// <remarks>The 51 instructions are <see cref="Instructions"/>' and GOTOBSP is BspTranslation's, so no opcode of the original reaches this; one
    /// that did (the original's "EVENT CMD ERROR", fatal) is noted and does nothing.</remarks>
    // orig: ExecuteEventCode_ (events.c); its default case, D6Err_ "DEEP6: EVENT CMD ERROR"
    public bool Instruction(EventInstruction instruction)
    {
        NotDone.Add(instruction);
        return false;
    }
}
