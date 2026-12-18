using WW.Core;
using WW.Core.Events;
using WW.Core.PartyMovement;
using WW.HostApi;

namespace WW.Runner.Walk;

// new: Match event keys to the actual model and switch picks once per
// level. The frame carries just the nearby mechanisms and their state.
public sealed unsafe partial class WalkScene
{
    private readonly Passage[] _links;
    private readonly ScenePassage[] _passages;
    private readonly ScenePassage* _passagesAt;

    // new: The event and model references stay on the simulation side.
    private sealed record Passage(ScenePassage Shape, BspEntities Building, EventTrigger Trigger,
        BoundArea? Sensor, EventSwitch? Switch, int Side = 0)
    {
        private readonly short _key = Switch?.KeyItem ?? 0;

        public short Key => Switch is { Unlocked: 0 } && _key > 0 ? _key : (short)0;

        public bool Faces(Vec3 eye)
        {
            if (Side == 0) return true;
            var delta = Shape.HalfX < Shape.HalfZ ? eye.X - Shape.Centre.X : eye.Z - Shape.Centre.Z;
            return Side == (delta < 0 ? -1 : 1);
        }

        public ScenePassage Read(EventWorld world)
        {
            var shift = Building.Models[ScenePick.ModelOf(Shape.Pick)].Origin;
            var offset = (Shape.Travel != 0 ? shift.Y :
                Math.Max(Math.Abs(shift.Y), Math.Max(Math.Abs(shift.X), Math.Abs(shift.Z)))) * WorldPerBspUnit;
            var active = world.States[Trigger.WatchedState] != 0;
            var start = Trigger.Armed != 0 && !active && offset == 0 &&
                Switch is { Enabled: > 0, On: 0, OneShot: 0 } && Switch.KeyItem == _key &&
                Switch.Target == Trigger.WatchedState;
            return Shape with
            {
                Control = start ? Shape.Control : ScenePick.None,
                LiftButton = Shape.Travel != 0 ? Shape.Control : ScenePick.None,
                NeedsKey = start && Key > 0,
                Automatic = Sensor is { Armed: > 0 } && Trigger.Armed != 0 && Key == 0,
                Running = active || offset != 0,
                RimOccupied = start && Shape.Travel != 0 && SomeoneOnEdge(world),
                Offset = offset,
            };
        }

        // A body straddling the shaft can make the original lift reverse
        // repeatedly. Let everyone board or step clear before starting it.
        private bool SomeoneOnEdge(EventWorld world)
        {
            for (var i = 0; i < world.PlayerSteered.Length; i++)
            {
                var member = world.PlayerSteered[i];
                if (world.PlayerIds[i] <= 0 || member < 0) continue;
                var at = world.Creatures[member].Position;
                if (Math.Abs(at.Y - Shape.Centre.Y) > Math.Abs(Shape.Travel) + 1600) continue;
                var x = Math.Abs(at.X - Shape.Centre.X) - Shape.HalfX;
                var z = Math.Abs(at.Z - Shape.Centre.Z) - Shape.HalfZ;
                if (Math.Abs(Math.Max(x, z)) < 640) return true;
            }
            return false;
        }
    }

    private Passage[] PassageLinks()
    {
        if (_world.Events is not { } events) return [];
        var world = events.World;
        var links = new List<Passage>();
        foreach (var trigger in world.Triggers)
        {
            if (PassageEvents.Opening(world.Code, trigger) is not { } keys) continue;
            var bsp = keys.First / 100000;
            if (keys.First < 0 || !events.Doors.TryGetValue(bsp, out var building)) continue;
            var first = SlidingPart(building, keys.First);
            var mate = SlidingPart(building, keys.Second);
            if (first is null || (keys.Second >= 0 && (mate is null || keys.Second / 100000 != bsp))) continue;
            var shape = Shape(bsp, building, first, mate);
            var sensor = Array.Find(world.BoundAreas, area => area.Trigger <= 0 && area.State == trigger.WatchedState &&
                area.Watch is BoundAreaWatch.Players or BoundAreaWatch.Party);
            var control = PassageEvents.Control(world, trigger.WatchedState);
            if (shape.Travel != 0 && control is { Link: > 0 }) control = null;
            var pick = ControlPick(control);
            if (control is { Link: > 0 } && pick >= 0 && shape.Travel == 0)
            {
                var reverse = world.Switches[control.Link];
                var handle = ControlPick(reverse);
                var side = SideOf(shape, pick);
                if (handle >= 0 && side != 0 && SideOf(shape, handle) == -side)
                {
                    links.Add(new Passage(shape with { Control = pick }, building, trigger, sensor, control, side));
                    links.Add(new Passage(shape with { Control = handle }, building, trigger, sensor, reverse, -side));
                    continue;
                }
            }
            if (sensor is null && pick == ScenePick.None && shape.Travel == 0) continue;
            links.Add(new Passage(shape with { Control = pick }, building, trigger, sensor, control));
        }
        return links.ToArray();

        int ControlPick(EventSwitch? sw)
        {
            if (sw is null) return ScenePick.None;
            var tag = unchecked((uint)world.Ids.TagOrNone(sw.ObjectId));
            var index = _props.FindIndex(p => p.Body.ObjectTag == tag);
            return tag != 0 && index >= 0 ? _partyCount + _creatures.Count + index : ScenePick.None;
        }

        int SideOf(ScenePassage shape, int pick)
        {
            var at = _props[pick - _partyCount - _creatures.Count].Body.Position;
            return Math.Sign(shape.HalfX < shape.HalfZ ? at.X - shape.Centre.X : at.Z - shape.Centre.Z);
        }
    }

    private static BspEntity? SlidingPart(BspEntities building, int key)
    {
        var id = key % 100000;
        if ((uint)id >= building.Lookup.Length || building.Lookup[id] < 0) return null;
        var part = building.Entities[building.Lookup[id]];
        return part is { Type: 1, Model: > 0 } && part.MaxMove != 0 ? part : null;
    }

    private static ScenePassage Shape(int bsp, BspEntities building, BspEntity first, BspEntity? mate)
    {
        var a = building.Models[first.Model];
        var b = building.Models[mate?.Model ?? first.Model];
        var left = Math.Min(a.Mins.X, b.Mins.X) * WorldPerBspUnit;
        var right = Math.Max(a.Maxs.X, b.Maxs.X) * WorldPerBspUnit;
        var front = Math.Min(a.Mins.Z, b.Mins.Z) * WorldPerBspUnit;
        var back = Math.Max(a.Maxs.Z, b.Maxs.Z) * WorldPerBspUnit;
        var origin = building.Origin;
        var centre = new SceneVec3(origin.X + (left + right) / 2, origin.Y + (a.Mins.Y + a.Maxs.Y) * WorldPerBspUnit / 2,
            origin.Z + (front + back) / 2);
        // A vertical portcullis has a narrow footprint. A lift must have
        // room to stand clear of its edges in both directions.
        var lift = first.Axis == 1 && mate is null && Math.Min(right - left, back - front) >= 1400;
        return new ScenePassage(ScenePick.BspModel(bsp, first.Model),
            mate is null ? ScenePick.None : ScenePick.BspModel(bsp, mate.Model), ScenePick.None,
            centre, (right - left) / 2, (back - front) / 2, lift ? first.MaxMove * WorldPerBspUnit : 0, 0, false, false);
    }

    private int NearbyPassages(Vec3 eye, int member)
    {
        if (_world.Events is not { } events) return 0;
        var count = 0;
        foreach (var link in _links)
        {
            var centre = link.Shape.Centre;
            if (Math.Abs(eye.X - centre.X) > DrawRange || Math.Abs(eye.Z - centre.Z) > DrawRange || !link.Faces(eye))
                continue;
            var passage = link.Read(events.World);
            if (passage.NeedsKey && _world.Clicks?.KeySlot(member, link.Key) is not >= 0)
                passage = passage with { MissingKey = true };
            if (passage.Automatic || passage.Running || passage.Control != ScenePick.None)
                _passages[count++] = passage;
        }
        return count;
    }

    // A second player may have operated the switch after this seat's
    // picture. Never turn it back off with an automatic request.
    internal bool CanStartPassage(int member, int pick, uint tag, out short key)
    {
        key = 0;
        if (pick < 0 || _world.Events is not { } events) return false;
        // Both seats can order a press before the next world step actually
        // changes the switch. The first member's pending order owns that press.
        if (PendingPress(tag)) return false;
        foreach (var link in _links)
        {
            if (link.Shape.Control != pick || !link.Faces(_world.Creatures[member].Position) ||
                link.Read(events.World) is not { RimOccupied: false } live ||
                live.Control != pick) continue;
            // Both sides of a door can drive the same state on this turn.
            if (link.Switch is { Link: > 0 } sw)
            {
                var other = events.World.Switches[sw.Link];
                var pairedTag = unchecked((uint)events.World.Ids.TagOrNone(other.ObjectId));
                if (PendingPress(pairedTag)) return false;
            }
            key = link.Key;
            return key == 0 || _world.Clicks?.KeySlot(member, key) >= 0;
        }
        return false;
    }

    private bool PendingPress(uint tag)
    {
        var orders = _world.Motion;
        for (var i = 0; i < orders.OrderType.Length; i++)
            if (orders.OrderType[i] == (short)OrderType.Switch && orders.OrderTarget[i] == tag) return true;
        return false;
    }
}
