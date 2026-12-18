using WW.Content.Saves;
using WW.Core;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.Composition;
using WW.Core.PartyMovement;

namespace WW.Runner.Walk;

/// <summary>
/// The level's state written as a segment when the party leaves it (<c>D6SEGnn.GAM</c>): its creatures, active NPCs, held creatures and events as the world holds
/// them now, over the segment the level was loaded from. The walk's loader reads it back on the way in, as the original reads the file it wrote
///.
/// </summary>
// orig: SegWrite_Segment_, SegWrite_MonsterData_, SegWrite_NPCData_, SegWrite_EventData_ (segwrite.c)
// new: the world's fields
// put back where LevelContents.Restore, LevelEvents and the NPCs' load took them from (the inverse of the walk's load, field by field)
public static class LevelArchive
{
    private const int EnchantTimesInRecord = 20;

    /// <summary>The segment of the world's level now, over <paramref name="loaded"/>, the one it was loaded from (what the world does not hold is kept from it).</summary>
    public static LevelSegment Segment(WalkWorld world, LevelSegment loaded)
    {
        var before = loaded.Creatures.ToDictionary(c => c.Slot);
        var creatures = new List<SegmentCreature>();
        for (var slot = CreatureTable.PartySlots; slot < world.Creatures.Count; slot++)
        {
            // SegWrite_MonsterData_: every slot from 6 that is in use, in slot order
            if (world.Creatures[slot].InUse != 0 && world.World.CreatureObjects.TryGetValue(slot, out var body))
            {
                creatures.Add(Creature(slot, world.Creatures[slot], body, before.GetValueOrDefault(slot)) with { MountRecord = MountRecord(world, world.Creatures[slot].Mount) });
            }
        }
        var holds = world.Events?.World.Holds;
        return loaded with
        {
            Objects = Objects(world, loaded),
            ObjectCount = Math.Max(loaded.ObjectCount, world.ItemObjects.Objects.End),
            CreatureCount = world.Creatures.Count,
            HoldTriggers = holds is null ? loaded.HoldTriggers : [.. Enumerable.Range(0, holds.Count).Select(i => new HoldTrigger(holds.Creatures[i], holds.Radii[i]))],
            Creatures = creatures,
            Npcs = Npcs(world, loaded),
            // SegWrite_NPCMSGQueue_: gMsgMDRID, the awaited ids and the queue with its tables' places as the walk holds them
            MessageIds = new SavedMessageIds(world.Npcs.Local.LastId, [.. world.Npcs.Messages.Ids], [.. world.Npcs.Messages.IdNpcs])
            {
                Queued = world.Npcs.Messages.Queue.Count, Places = world.Npcs.Messages.Queue.PlacesNow(),
            },
            Events = world.Events is { } events && loaded.Events is { } saved ? Events(world, events, saved) : loaded.Events,
        };
    }

    // the level's terrain objects: the ones it was loaded with, placed as the world holds them, then every one made since in a slot past them (an arrow that
    // fell to the ground, an item dropped), in slot order
    // orig: SegWrite_ObjectData_ (segwrite.c); as the original behaves: every slot from gFirstTerrObject below gTerrObjN whose gTerrObj is set: its number,
    // gTerrObjData (an item's kind), 'I' for an item (object +0x73 bit 0x40) or 'P' for a prop (bit 8), its place (+8), turn (+0x14), frame (+0x20) and shown byte
    // C: the kind byte of an object with neither bit is the stack's byte (a made object is always an item); a dropped item's extension (kind 2, its instance) is
    // written with it, as gTerrObjExt holds it
    // a loaded object that left the world (picked up, smashed) is not written again, nor is one whose slot an item made since took (it is written as made)
    private static List<SegmentObject> Objects(WalkWorld world, LevelSegment loaded)
    {
        var madeSlots = world.ItemObjects.Made.Select(m => m.Slot).ToHashSet();
        var objects = loaded.Objects.Where(o => !madeSlots.Contains(o.Index) && !world.ItemObjects.WasRemoved(o.Index)).Select(o => Placed(world, o)).ToList();
        var known = objects.Select(o => o.Index).ToHashSet();
        var level = world.ItemObjects.Objects;
        for (var slot = level.First; slot < level.End; slot++)
        {
            if (!known.Contains(slot) && level.Slots.TryGetValue(slot, out var made) && world.World.TerrainObjects.TryGetValue(slot, out var body))
            {
                var prop = (made.ObjectFlags & WW.Core.Items.LevelObject.ItemFlag) == 0 && (made.ObjectFlags & PropBit) != 0;
                // the turn (+0x14): pitch, heading and roll; a missile's body holds its pitch and roll (a fallen arrow's pitch is 0)
                var flown = world.ItemObjects.Made.FirstOrDefault(m => m.Slot == slot)?.Missile;
                var turn = new Vec3(flown?.Pitch ?? made.Turn.X, body.Heading, flown?.Roll ?? made.Turn.Z);
                var saved = new SegmentObject(slot, level.Data[slot], prop, body.Position, turn, body.Frame, (byte)body.Visible);
                objects.Add(made.KeptInstance is { } instance ? saved.WithInstance(instance) : saved);
            }
        }
        return [.. objects.OrderBy(o => o.Index)];
    }

    private const byte PropBit = 0x08;

    // an object's record with its place and frame as the world holds them (a level never visited set its props and items on the ground as it loaded them; a lever's pull
    // and a prop's looping sequence moved its frame)
    // orig: SegWrite_ObjectData_ (segwrite.c); the object's +8 place and +0x20 frame
    private static SegmentObject Placed(WalkWorld world, SegmentObject o) =>
        world.World.TerrainObjects.TryGetValue(o.Index, out var body) ? o with { Position = body.Position, Frame = body.Frame } : o;

    // the item kinds a creature the level did not read carries on its attach places, as its body holds them: each place's object's tag word, 0 where none
    // orig: SegWrite_MonsterData_ (segwrite.c);: the low word (+0x70) of each attached object, for the model's places (+0x690)
    internal static short[] Hanging(WorldObject body)
    {
        const int Places = 28;
        var kinds = new short[Places];
        var places = Math.Min(Places, Math.Min(body.Parts.Length, body.Attachments?.Count ?? 0));
        for (var p = 0; p < places; p++)
        {
            kinds[p] = body.Parts[p] is { } hung ? unchecked((short)hung.ObjectTag) : (short)0;
        }
        return kinds;
    }

    // one creature's block: the fields LevelContents.Restore, ManFields and the fighter took from it
    // orig: SegWrite_MonsterData_ (segwrite.c); LoadManToNetMan_ (network.c) for its man record
    // C: every creature's attach items are the ones its body holds (Hanging, as SegWrite_MonsterData_ reads its body's places); a creature the level loaded keeps its body offset; one it did not load
    // (summoned, an encounter's) has a body offset (0, ShadowOffset, 0): +0x298 and +0x2A0 are only copied by the network packs (NetMsg_ADDGMONPACK_, ProcMsgGMONPACK_,
    // ProcMsgNEWMONS_) and read by MonsterUpdateMON_, never computed, and MonsterEntry_ sets +0x29C
    private static SegmentCreature Creature(int slot, Creature c, WorldObject body, SegmentCreature? was)
    {
        var man = Man(c, body);
        var offset = was?.Offset ?? default;
        var now = new SegmentCreature(
            slot, c.Kind, c.Position, c.Angles, Hanging(body), c.AiFlags, body.Visible, c.WalkGoal, man, c.LastStep, c.WalkDistance, c.LockedTarget,
            c.TargetFlag, c.Target, c.CurrentSpell, c.CurrentItem, c.Riding, c.Mount, (ushort)((byte)c.Flags | (byte)c.Flags2 << 8), (byte)body.State, body.FallTime,
            c.ImpulseDirection, c.ImpulseSpeed, offset with { Y = c.ShadowOffset }, body.Turning?.Saved())
        {
            FightWords = new SegmentFightWords([.. c.Equipment], [.. c.Loot.Select(l => (short)l)], c.ThrownWord, c.Damagers),
            Shadow = unchecked((sbyte)body.ShadowTexture),
            Height = c.Height,
        };
        // a creature the level loaded keeps the bytes of its record no rule reads (SegmentWriter writes them back)
        return was is null ? now : was with
        {
            Slot = now.Slot, RecordId = now.RecordId, Position = now.Position, Angles = now.Angles, AttachedItems = now.AttachedItems, AiFlags = now.AiFlags,
            Visible = now.Visible, WalkGoal = now.WalkGoal, Man = now.Man, LastStep = now.LastStep, WalkDistance = now.WalkDistance, LockedTarget = now.LockedTarget,
            TargetFlag = now.TargetFlag, Target = now.Target, CurrentSpell = now.CurrentSpell, CurrentItem = now.CurrentItem, Riding = now.Riding, Mount = now.Mount,
            MoveFlags = now.MoveFlags, PhysicsState = now.PhysicsState, FallTime = now.FallTime, ImpulseDirection = now.ImpulseDirection, ImpulseSpeed = now.ImpulseSpeed,
            Offset = now.Offset, Turning = now.Turning, FightWords = now.FightWords, Shadow = now.Shadow, Height = now.Height,
        };
    }

    /// <summary>The 18 bytes of the mount record a creature's mount word names, as the walk's table holds it now; null for -1 (no one rides it).</summary>
    // orig: SegWrite_MonsterData_, SaveCurrentGame_ (segwrite.c); their fwrite of _gPCMount[mount]
    public static byte[]? MountRecord(WalkWorld world, short mount) =>
        (uint)mount < MountTable.Count ? MountRecordReader.ToBytes(world.Mounts.Records[mount]) : null;

    /// <summary>A creature's man record as the world holds it (a level's creature, or a member in a save).</summary>
    // orig: LoadManToNetMan_ (network.c)
    public static SavedManRecord Man(Creature c, WorldObject body)
    {
        return new SavedManRecord(
            c.HitPoints, c.MaxHitPoints, c.DeathState, [.. c.Afflictions.AsSpan()[..14]], c.Action, c.ActionArg, c.Gait, c.PhaseClock, body.Frame, c.AnimSeq, c.AnimSeqBack,
            c.RiseLimit, c.SinkClock, c.FallStart, c.MoveBudget, c.EnchantCount, [.. c.EnchantTime, .. new int[EnchantTimesInRecord - c.EnchantTime.Length]],
            c.FadeMode, c.FadeLevel, c.FadeDirection, c.FadeTarget, c.FadePeriod, c.FadeClock, c.Air, c.AirMax, c.AirClock)
        {
            Fight = new SavedManFight(c.Fatigue, c.Accuracy, c.Defense, c.ArmorClass, c.ShieldValue, c.ActionTime, c.Might, c.Agility, c.ArmorBonus, c.DamageBonus, c.Threat,
                c.Quickness, c.Status, c.Status2, c.BlowFlags, c.ActionAnimation, [.. c.LaterSequences], c.CorpseTurn),
            Breath = c.Breath,
            BreathMax = c.BreathMax,
        };
    }

    // the active NPCs in their list's order: the dialogue facts (the creature's) and the script half (its mind's)
    // orig: SegWrite_NPCData_ (segwrite.c)
    private static List<SegmentNpc> Npcs(WalkWorld world, LevelSegment loaded)
    {
        var npcs = new List<SegmentNpc>();
        var active = world.Npcs.Active;
        var saved = loaded.Npcs.GroupBy(n => n.Creature).ToDictionary(g => g.Key, g => g.First());
        for (var i = 0; i < active.Count; i++)
        {
            var c = world.Creatures[active[i]];
            if (c.Mind is not { } mind)
            {
                continue;
            }
            var facts = c.Npc ?? new NpcFacts(-1, 0);
            // an NPC the level loaded keeps the bytes of its record no rule reads (its 224 bytes at +292, its waiting entries)
            var was = saved.GetValueOrDefault(active[i]) ?? new SegmentNpc(active[i], facts.TalkingTo, facts.BusyTime, [], [], [], 0);
            npcs.Add(was with
            {
                Creature = active[i], TalkingTo = facts.TalkingTo, BusyTime = facts.BusyTime, Greeted = [.. c.NpcGreeted], BusyFor = [.. c.NpcBusyFor], Wait = [.. c.NpcWait],
                GreetRange = c.NpcGreetRange,
                ActiveSlot = i, Number = c.Species, Purse = mind.Purse, Stock = [.. c.NpcStock], Prices = [.. c.NpcPrices], SellList = [.. mind.SellList], RunState = mind.RunState,
                Trade = mind.Trade, Flags = [.. mind.Flags], ByeRange = c.NpcByeRange, IdleSeconds = mind.IdleSeconds, Handlers = [.. mind.Handlers.Take(NpcHandlers)],
                YieldMark = mind.YieldMark,
                Acts = [.. c.NpcActions.Take(c.NpcActionCount).Select(a => new SegmentNpcAct(a.By, a.Act, a.Resume, a.Argument, a.Extra, a.Talk))],
                Waits = [.. mind.Waits.Select(w => new SegmentNpcWait(w.Member, w.Kind, w.Resume, w.MsLeft))], WaitEntries = SegmentNpcWaits.Bytes(mind.Waits.EntriesNow()),
            });
        }
        // an NPC the world could not start (no script, or its start's run stopped) keeps its saved record
        npcs.AddRange(loaded.Npcs.Where(n => !active.Contains(n.Creature) && world.Creatures[n.Creature].InUse != 0).Select(n => n with { ActiveSlot = npcs.Count }));
        return npcs;
    }

    private const int NpcHandlers = 16;

    // the triggers', areas', specials' and switches' run-time fields, the level's occupied slots and the queue, as LevelEvents put them in
    // orig: SegWrite_EventData_ (segwrite.c)
    // the doors' places are SegWrite_BSPEntityData_'s (SegmentEntities), as the world holds them
    // STAND-IN(-): the event block preserves the loaded traps' script records
    private static SegmentEvents Events(WalkWorld world, WalkEvents events, SegmentEvents saved)
    {
        var w = events.World;
        var q = w.Queue;
        var queue = new List<SavedQueuedEvent>();
        for (int slot = q.Head, guard = 0; slot != Core.Events.EventQueue.None && guard < Core.Events.EventQueue.Slots; slot = q.Next[slot], guard++)
        {
            var e = q.Events[slot];
            // SegWrite_EventData_ names the trigger whose data the event holds, -1 none
            var trigger = Array.FindIndex(w.Triggers, 1, t => ReferenceEquals(t.Data, e.Data));
            queue.Add(SavedQueuedEvent.Of(slot, e.Code, e.Timer, e.Active, e.TimerStarted, e.Who, trigger));
        }
        return saved with
        {
            Triggers = [.. Enumerable.Range(1, w.Triggers.Length - 1).Select(i => w.Triggers[i]).Select((t, i) => new SavedTrigger(i + 1, t.WatchedState, t.Armed, t.LastSeen, t.OneShot, [.. t.Data]))],
            BoundAreas = [.. Enumerable.Range(1, w.BoundAreas.Length - 1).Select(i => (i, b: w.BoundAreas[i])).Select(x => new SavedBoundArea(x.i, x.b.State, x.b.Armed, x.b.Inside, x.b.OneShot))],
            Specials = [.. Enumerable.Range(1, w.Specials.Length - 1).Select(i => (i, s: w.Specials[i])).Select(x => new SavedSpecial(x.i, x.s.State, x.s.Armed, x.s.Unknown8, x.s.OneShot))],
            Switches = [.. Enumerable.Range(1, w.Switches.Length - 1).Select(i => (i, s: w.Switches[i])).Select(x => new SavedSwitch(x.i, x.s.Target, x.s.Enabled, x.s.On, x.s.OneShot, x.s.Unlocked))],
            Entities = [.. events.EntityRecords().Select(e => new SavedEntity(e.Bsp, e.Entity, e.Position, e.NavPoint, e.Blocked))],
            SwitchProps = [.. SegmentProps.Switches(w)],
            Traps = LevelTreasure.TrapRecords(world.Items.Traps),
            TrapProps = [.. SegmentProps.Traps(w, world.Items.Traps)],
            // the level's occupied slots as the events and the picked-up objects left them
            Occupied = SegmentEvents.OccupiedBytesOf(events.DeedState.Occupied.Skip(world.Items.World.Spoke * Core.Events.EventDeedState.SlotsPerSpoke).Take(Core.Events.EventDeedState.SlotsPerSpoke)),
            QueueHead = q.Head,
            QueueTail = q.Tail,
            QueuePrevious = [.. q.Previous],
            QueueNext = [.. q.Next],
            Queue = queue,
            // the encounters', fauna's and summons' slots and their purges' places as the world holds them (gConjureIdx: as read; no rule touches it)
            Slots = saved.Slots with
            {
                EncounterIndex = world.EncounterState.PurgeIndex, Encounters = [.. world.EncounterState.Creature], FaunaIndex = world.FaunaState.Index,
                Fauna = [.. world.FaunaState.Creature], Conjured = [.. world.Conjured.Creature], ConjureTime = [.. world.Conjured.Time], ConjureTurn = [.. world.Conjured.Turn],
            },
            // the dropped items' list and its purge's place as the world holds them
            WorldItems = SegmentEvents.WorldItemBlock(world.Items.World.PurgeIndex, world.Items.World.List),
        };
    }
}
