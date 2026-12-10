using WW.Content;
using WW.Content.Events;
using WW.Content.Saves;
using WW.Content.Triggers;
using WW.Core;
using WW.Core.Collision;
using WW.Core.Events;
using WW.Core.Composition;
using WW.Runner.Assets;

namespace WW.Runner.Walk;

/// <summary>A level's events as the load leaves them: its tables from the level's files, then the save's segment over them, the world states, the doors.</summary>
// orig: InitEvents_, LoadEventDCL_, EventLoadCode_, LoadTriggerData_, LoadBoundAreaData_
// orig: LoadSpecials_, LoadSwitches_ (events.c); SegRead_EventData_, SegRead_BSPEntityData_ (segwrite.c)
// tests: WalkEventsTests
public static class LevelEvents
{
    private const int PerPlayer = 0x3F;
    private const int ObeliskSpoke = 10, ObeliskTrigger = 97;

    // the Pyramid of Cet (level 12): world states 12,73 and 12,80 (WState+0xC49, +0xC50) mark the game won; trigger 89 and bound area 52 are its teleporter
    private const int PyramidSpoke = 12, PyramidTrigger = 89, PyramidArea = 52, WonStateA = 0xC49, WonStateB = 0xC50;

    /// <summary>
    /// The start-up event state of the save's level; <paramref name="doors"/> are the loaded BSP slots' entity tables. A level never visited
    /// (<paramref name="fromSegment"/> false) keeps its tables as their first set-up leaves them: no segment's event block is read over them.
    /// </summary>
    // orig: LoadSpokeSegment_ (d6spoke.c); InitEvents_ runs for every level, SegRead_EventData_ only where SegRead_Segment_ found a segment
    public static StartingEvents Load(SaveGame save, LevelSegment segment, IGameFiles files, IReadOnlyList<Vec3> bspOrigins, IReadOnlyDictionary<int, BspEntities> doors,
        bool fromSegment = true)
    {
        var spoke = save.Spoke;
        var declarations = EventDeclarations.Parse(files.Read("EVENTS.DCL"));
        var code = new EventCode(EventCodeWords.Read(files.Read("EVENTS.COD")));
        var states = save.WorldStates.Count == 4096 ? [.. save.WorldStates] : new byte[4096];
        var triggers = Triggers(TriggerTable.Parse(files.Read($"D6TRIG{spoke:00}.DAT")), declarations, spoke);
        var bounds = Bounds(BoundAreaTable.Parse(files.Read($"D6BOUN{spoke:00}.DAT")), bspOrigins);
        var specials = Specials(SpecialTable.Parse(files.Read($"D6SPEC{spoke:00}.DAT")));
        var switches = Switches(SwitchTable.Parse(files.Read($"D6SWIT{spoke:00}.DAT")), states, spoke);
        PerPlayerArming(bounds, triggers);
        var events = segment.Events ?? throw new ContentFormatException("the save's segment has no event blocks");
        if (fromSegment)
        {
            Overlay(events, triggers, bounds, specials, switches, spoke);
            DisarmPyramidAfterWin(triggers, bounds, states, spoke, save.GameRules);
        }
        return new StartingEvents(
            code, states, triggers, bounds, specials, switches, new ObjectIds([.. segment.BspObjectFirst], [.. segment.ObjectTags]), doors,
            [.. events.Entities.Select(e => new StartingDoor(e.Bsp, e.Entity, e.Position, e.NavPoint, e.NavBlocked))],
            [.. segment.HoldTriggers.Select(h => (h.Creature, h.Radius))],
            events.QueueHead, events.QueueTail, events.QueuePrevious, events.QueueNext,
            [.. events.Queue.Select(q => Queued(q))])
        {
            Occupied = events.OccupiedSlots(),
        };
    }

    // orig: LoadTriggerData_ (events.c)
    // orig: FindEventAddress_, CmpStr_ (events.c)
    // the first declaration whose name starts the trigger's name, upper-cased
    private static EventTrigger[] Triggers(Content.Records.RecordTable<TriggerRecord> table, EventDeclarations declarations, int spoke)
    {
        var list = new EventTrigger[table.Records.Count + 1];
        list[0] = new EventTrigger();
        foreach (var r in table.Records)
        {
            var name = r.EventName.ToUpperInvariant();
            var decl = declarations.Events.FirstOrDefault(d => name.StartsWith(d.Name, StringComparison.Ordinal))
                ?? throw new ContentFormatException($"DEEP6: Trigger Link Error On Event <{r.EventName}>");
            var t = new EventTrigger { Code = decl.CodeOffset, WatchedState = r.State, Armed = r.Enabled, LastSeen = r.LastState, OneShot = r.OneShot, Mode = (byte)r.Mode };
            for (var i = 0; i < r.Parameters.Count; i++)
            {
                t.Data[i] = r.Parameters[i];
            }
            (t.Data[EventTrigger.DataWords - 2], t.Data[EventTrigger.DataWords - 1]) = EventCodeWords.TriggerQueue(r.RecordBytes);
            list[r.Id] = t;
        }
        if (spoke == ObeliskSpoke && list.Length > ObeliskTrigger)
        {
            list[ObeliskTrigger].Armed = 1;
            list[ObeliskTrigger].OneShot = 0;
        }
        return list;
    }

    // orig: LoadBoundAreaData_ (events.c): a box of a BSP has the BSP's origin added (float sums)
    private static BoundArea[] Bounds(Content.Records.RecordTable<BoundAreaRecord> table, IReadOnlyList<Vec3> origins)
    {
        var list = new BoundArea[table.Records.Count + 1];
        list[0] = new BoundArea();
        foreach (var r in table.Records)
        {
            var min = new Vec3(r.Min.X, r.Min.Y, r.Min.Z);
            var max = new Vec3(r.Max.X, r.Max.Y, r.Max.Z);
            if (r.Bsp != -1 && r.Bsp < origins.Count)
            {
                var o = origins[r.Bsp];
                min = new Vec3((float)((double)o.X + min.X), (float)((double)o.Y + min.Y), (float)((double)o.Z + min.Z));
                max = new Vec3((float)((double)o.X + max.X), (float)((double)o.Y + max.Y), (float)((double)o.Z + max.Z));
            }
            list[r.Id] = new BoundArea
            {
                State = r.State, Trigger = r.Trigger, Armed = r.Enabled, Inside = r.HandledMask, OneShot = r.OneShot, Watch = (BoundAreaWatch)(byte)r.Actors, Min = min, Max = max, ObjectId = r.ObjectId,
            };
        }
        return list;
    }

    // orig: LoadSpecials_ (events.c)
    private static EventSpecial[] Specials(Content.Records.RecordTable<SpecialRecord> table)
    {
        var list = new EventSpecial[table.Records.Count + 1];
        list[0] = new EventSpecial();
        foreach (var r in table.Records)
        {
            var s = new EventSpecial { State = r.State, Trigger = r.Trigger, Kind = (SpecialKind)(byte)r.Condition, Armed = r.Enabled, Unknown8 = r.Reserved08, OneShot = r.OneShot };
            for (var i = 0; i < s.Arguments.Length && i < r.Arguments.Count; i++)
            {
                s.Arguments[i] = r.Arguments[i];
            }
            list[r.Id] = s;
        }
        return list;
    }

    // orig: LoadSwitches_ (events.c)
    // as the original behaves: a switch that starts on sets its world state; SegmentProps applies its initial frame and polygon groups when the props are placed
    private static EventSwitch[] Switches(Content.Records.RecordTable<SwitchRecord> table, byte[] states, int spoke)
    {
        var list = new EventSwitch[table.Records.Count + 1];
        list[0] = new EventSwitch();
        foreach (var r in table.Records)
        {
            var s = new EventSwitch
            {
                ObjectId = r.ObjectId, Link = r.LinkedSwitch, Target = r.Target, Sound = r.Sound, KeyItem = r.KeyItem, IsEntity = (byte)(r.IsBspEntity ? 1 : 0), Flags = r.Flags,
                Enabled = (byte)(r.Enabled ? 1 : 0), On = (byte)(r.On ? 1 : 0), OneShot = (byte)(r.OneShot ? 1 : 0), Unlocked = 0,
            };
            s.InitiallyOn = r.On;
            if (s.On != 0)
            {
                states[WorldStates.PerSpoke * spoke + s.Target] = s.On;
            }
            list[r.Id] = s;
        }
        return list;
    }

    // orig: InitEvents_ (events.c); an area that fires once per player and its trigger start with a bit per player
    private static void PerPlayerArming(BoundArea[] bounds, EventTrigger[] triggers)
    {
        for (var b = 1; b < bounds.Length; b++)
        {
            var area = bounds[b];
            if (area.OneShot != 2)
            {
                continue;
            }
            if (area.Armed != 0)
            {
                area.Armed = PerPlayer;
            }
            if (area.Trigger > 0 && triggers[area.Trigger].Armed != 0)
            {
                triggers[area.Trigger].Armed = PerPlayer;
            }
        }
    }

    // orig: SegRead_EventData_ (segwrite.c): the saved run-time fields over the level's; level 12's exception is DisarmPyramidAfterWin
    private static void Overlay(SegmentEvents e, EventTrigger[] triggers, BoundArea[] bounds, EventSpecial[] specials, EventSwitch[] switches, int spoke)
    {
        foreach (var s in e.Triggers)
        {
            var t = triggers[s.Trigger];
            t.WatchedState = s.State;
            t.Armed = s.Armed;
            t.LastSeen = s.LastSeen;
            t.OneShot = s.OneShot;
            for (var i = 0; i < EventTrigger.DataWords; i++)
            {
                t.Data[i] = s.Data[i];
            }
        }
        if (spoke == ObeliskSpoke && triggers.Length > ObeliskTrigger)
        {
            triggers[ObeliskTrigger].Armed = 1;
            triggers[ObeliskTrigger].OneShot = 0;
        }
        foreach (var s in e.BoundAreas)
        {
            var b = bounds[s.Area];
            b.State = s.State;
            b.Armed = s.Armed;
            b.Inside = s.Inside;
            b.OneShot = s.OneShot;
        }
        foreach (var s in e.Specials)
        {
            var p = specials[s.Special];
            p.State = s.State;
            p.Armed = s.Armed;
            p.Unknown8 = s.Unknown8;
            p.OneShot = s.OneShot;
        }
        foreach (var s in e.Switches)
        {
            var w = switches[s.Switch];
            w.Target = s.Target;
            w.Enabled = s.Enabled;
            w.On = s.On;
            w.OneShot = s.OneShot;
            w.Unlocked = s.Unlocked;
        }
    }

    /// <summary>
    /// On level 12, once the game is won (state 12,73 or 12,80 is 1), the Pyramid's teleporter is disarmed: trigger 89 (+0x30) and bound area 52 (+6) set to 0, so a
    /// party going back in after the end is not thrown out or trapped. The patched game (v1.00) does this after reading the segment's bound areas.
    /// </summary>
    // orig: SegRead_EventData_ (segwrite.c); the v1.00 patch's level-12 block (H-11)
    private static void DisarmPyramidAfterWin(EventTrigger[] triggers, BoundArea[] bounds, byte[] states, int spoke, Core.RuleSets.GameRules rules)
    {
        if (!rules.IsOn(Core.RuleSets.RuleSwitches.PyramidTeleporterAfterWin) || spoke != PyramidSpoke || (states[WonStateA] != 1 && states[WonStateB] != 1))
        {
            return;
        }
        triggers[PyramidTrigger].Armed = 0;
        bounds[PyramidArea].Armed = 0;
    }

    private static StartingQueuedEvent Queued(SavedQueuedEvent q) => new(q.Slot, q.Code, q.Timer, q.Active, q.TimerStarted, q.Who, q.Trigger);
}
