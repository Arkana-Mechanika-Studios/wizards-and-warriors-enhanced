using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Composition;

// new: WalkWorld's half of a segment change (SegmentTransfer's seams that act on one level): the members leave this level's grid, or are filed and set up in
// the new one
public sealed partial class WalkWorld
{
    // the world's set-up for segment changes and riding: the request InitSpoke_ leaves (the level's own segment, no BSP, no switch: no change waits), the
    // mounts' seats as the save and segment hold them, the rider's fitting and flight, and the orders' straight line
    // orig: InitSpoke_ (d6spoke.c); its stores to gSegLoadSeg .. gSegLoadBounds
    // orig: RestoreCurrentGame_, SegRead_MonsterData_ (segwrite.c); their freads into gPCMount
    private void SetUpSegmentsAndRiding(StartingGame start, WalkDeedSeams deedSeams, FrameSteps frameSeams)
    {
        if (Events is { } events)
        {
            events.DeedState.Segment = new SegmentRequest(start.Spoke, 0, -1, 0, 0);
        }
        foreach (var (index, record) in start.MountRecords.Where(r => (uint)r.Index < MountTable.Count))
        {
            Mounts.Records[index].Take(record);
        }
        var mountSeams = new WalkMountSeams(World, Mounts, frameSeams.SyncCreatureObject);
        (deedSeams.Mounts, deedSeams.Riding) = (Mounts, new WalkRidingSeams(this, mountSeams));
        Seating = new MountSeating(_roster, World, mountSeams);
        MountRequests = new WalkMountRequestSeams(this, deedSeams);
        _creatureSeams.SeatRiders = SeatRiders;
        if (Clicks is { } clicks)
        {
            clicks.OrderLine = _creatureSeams.StraightLineEnd;
            clicks.Mount = Ride;
        }
    }

    /// <summary>The riders' seating on their mounts (<c>SetMonsterMount_</c>).</summary>
    public MountSeating Seating { get; private set; } = null!;

    // a mount's riders seated on it, for every caller of SetMonsterMount_ (the creatures' updates, the pushes, the events' moves)
    // orig: SetMonsterMount_ (monster.c); C# (MountSeating.Seat)
    private void SeatRiders(int mon, int mount) => Seating.Seat(mon, mount);

    /// <summary>The answers to the members' requests to ride (and the lines they said).</summary>
    public WalkMountRequestSeams MountRequests { get; private set; } = null!;

    // a member's request to get on or off the creature it reached: the member's action lock and panel around it, then the panel cleared
    // orig: NetMsg_MOUNT_, ProcMsgMOUNT_ (network.c); single play: gActionLock and gPartyU set, OpMount_, gLexiClear 1, gActionLock 0
    private void Ride(int member, uint target)
    {
        Motion.ActionLock[member] = 1;
        Motion.PanelDirty[member] = true;
        MountRequest.Request(_roster, MountRequests, member, new ObjectRef(target).Index);
        Controls.PanelClear = 1;
        Motion.ActionLock[member] = 0;
        Motion.PanelDirty[member] = true;
    }

    /// <summary>The mounts the party rides: each mount's seats and riders (<c>gPCMount</c>).</summary>
    // orig: _gPCMount (pcmounts.c); InitPCMounts_ at the level's load empties it (a world built again starts empty)
    public MountTable Mounts { get; } = new();

    /// <summary>The member's fight target and latched prop are forgotten (<c>gPCCombatID</c>, <c>gPCLatchProp</c> 0).</summary>
    // orig: NewSpokeSegment_ (d6spoke.c); its stores of 0 to _gPCCombatID and _gPCLatchProp
    public void ForgetTargets(int member)
    {
        Motion.CombatId[member] = 0;
        Motion.LatchedProp[member] = 0;
    }

    /// <summary>The member gets off its mount, as a segment change asks (<c>DismountRider_</c> with 1 and 1).</summary>
    // orig: DismountRider_ (combat.c); C# (KillBookkeeping.Dismount), its walk ended and forced
    public void Dismount(int member, int mount) => Deeds.Bookkeeping.Dismount(member, mount, endWalk: true, forced: true);

    /// <summary>The member's body leaves the object grid.</summary>
    // orig: RemOList_ (olist.c)
    public void Unfile(int member)
    {
        if (World.CreatureObjects.TryGetValue(member, out var body))
        {
            World.Grid.Remove(body, _roster[member].Position);
        }
    }

    /// <summary>The member's body leaves the BSP leaf and the terrain tile it is filed in.</summary>
    // orig: bsp_remove_object_ (bspobj.c), Tile_RemoveObject_ (terrain.c); C# (TerrainRegistry.Remove)
    public void RemoveFromRegistry(int member)
    {
        if (World.CreatureObjects.TryGetValue(member, out var body))
        {
            _registry.Remove(body);
        }
    }

    /// <summary>The interior the member stands in, -1 none.</summary>
    // orig: InBSPArea_ (collisio.c)
    public int InteriorOf(int member) => _level.AreaAt(_roster[member].Position);

    /// <summary>The member's body is filed in the grid at its place and its collision base set.</summary>
    // orig: AddOList_ (olist.c), GraphObj_CalcCollBase_ (graphobj.c)
    public void File(int member)
    {
        if (World.CreatureObjects.TryGetValue(member, out var body))
        {
            if (InSession)
                body.Position = _roster[member].Position;
            World.Grid.Add(body, _roster[member].Position);
            body.SetCollisionBase(_roster[member].Position);
        }
    }

    /// <summary>Bring separated players into the room the rest of the party entered.</summary>
    public void RegroupAtArrival(IReadOnlyList<int> separated)
    {
        if (separated.Count == 0)
            return;

        // A transfer preserves offsets inside a shared room. Someone still outdoors has no such offset.
        var arrived = World.Party.FirstOrDefault(m => !separated.Contains(m), -1);
        foreach (var member in separated)
        {
            var entry = arrived < 0 ? Screens.TownGates.Place(Spoke, 0, default) : Beside(arrived);
            // Start at the anchor so even a packed doorway leaves the character on this map.
            var c = _roster[member];
            c.Position = new Vec3(entry.X, entry.Y, entry.Z);
            File(member);
            PlaceAtEntry(member, entry, arrived);
            var body = World.CreatureObjects[member];
            body.Position = c.Position;
            body.FallTime = 0;
            c.FallStart = 0;
            if (arrived < 0)
                arrived = member;
        }
    }

    private Screens.EntryPlace Beside(int member)
    {
        var c = _roster[member];
        var p = c.Position;
        return new Screens.EntryPlace((int)p.X, (int)p.Y, (int)p.Z, (int)c.Angle);
    }

    /// <summary>The member is dressed again as it arrives: its eyes shut (the blink's draws follow from them); the rest of the costume is the models'.</summary>
    // orig: SetPCCostume_ (monster.c); its TwiddleEyes_ with 5 (C#: CreatureTurn.ShutEyes); the textures, the hung items, the hair and the
    // overlays are drawing (WalkInventory.Redress)
    public void Dress(int member)
    {
        WW.Core.Creatures.CreatureTurn.ShutEyes(_roster[member]);
        Inventory.Redress(member);
    }

    /// <summary>A switch ring of the level is set without a hit (a segment's arrival).</summary>
    // orig: SetLinkSwitch_ (events.c); C# (LinkStates.SetSwitch) with -1 first
    public void SetSwitch(int sw, int state)
    {
        if (Events is { } events)
        {
            new LinkStates(events.World).SetSwitch(-1, sw, state);
        }
    }

    /// <summary>The quests the members began set the level's states.</summary>
    // orig: PCEntry_QuestInit_ (monster.c); C# (PartyQuestStates), as the entry from the town runs it
    public void QuestStates()
    {
        if (Events is { } events)
        {
            new PartyQuestStates(_roster, Inventory.Members, events.World.States, new WalkQuestSeams(Items.World, _roster)).Set(World.Party, _net.MultiPlayer, _net.Controller);
        }
    }

    /// <summary>The pointer's target and its hold are cleared, and the creatures' tick starts afresh, as the segment change leaves them.</summary>
    // orig: NewSpokeSegment_ (d6spoke.c): gTargetId, gLastTargetId, gLastTargetTimer 0; Deep6Spoke_ (d6spoke.c): gUPDTime 0 after it
    // C: g_NumModSel, gObjectHiLite and HiLiteFlag are the drawing's; ClearKeyStates_ and the mouse's buttons are the host's
    public void ClearPointer()
    {
        Simulation.ClearTarget();
        Simulation.UpdateRemainder = 0;
    }
}
