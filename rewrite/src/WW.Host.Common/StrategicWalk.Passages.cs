using System.Numerics;
using WW.HostApi;

namespace WW.Host.Common;

// new: Break a passage into ordinary walks, one checked switch press and
// stationary waits. Never predict a moving floor or steer through a panel.
internal sealed partial class StrategicWalk
{
    private Trip? _trip;

    // new: All stages belong to the window that received the click.
    private enum Stage { Switch, Approach, WaitDoor, WaitLift, Board, Ride, Exit }

    // new: Retain values only. Reacquire the mechanism from each fresh frame.
    private sealed class Trip(ScenePassage passage, int remaining, bool extend, Vector3? beyond)
    {
        public ScenePassage Passage = passage;
        public readonly Vector3 Centre = new(passage.Centre.X, passage.Centre.Y, passage.Centre.Z);
        public readonly Vector3? Beyond = beyond;
        public readonly int Remaining = remaining;
        public readonly bool Extend = extend;
        public bool Summon;
        public StrategicTarget Control;
        public Stage Stage;
        public Vector3 Direction;
        public float Deck, DestinationOffset;
        public bool DirectionKnown;
        public bool Arrived;
        public uint Time, NextCheck, DockedAt, WaitingSince;
    }

    private static ScenePassage? PassageFor(in SceneFrame scene, int pick)
    {
        foreach (ref readonly var door in scene.PassageSpan)
            if (door.Pick == pick || (pick != ScenePick.None && door.Mate == pick)) return door;
        return null;
    }

    private static Vector3 Normal(ScenePassage door) => door.HalfX < door.HalfZ ? Vector3.UnitX : Vector3.UnitZ;

    // Consider only a door intersecting the failed ground walk. A switch
    // elsewhere in the room must never be operated by an unrelated click.
    private ScenePassage? DoorAcross(in SceneFrame scene, Vector3 goal)
    {
        ScenePassage? nearest = null;
        var best = 1f;
        foreach (ref readonly var door in scene.PassageSpan)
        {
            if (door.Travel != 0 || !door.Automatic || door.NeedsKey) continue;
            var centre = new Vector3(door.Centre.X, door.Centre.Y, door.Centre.Z);
            var axis = Normal(door);
            var length = Vector3.Dot(goal - _feet, axis);
            if (Math.Abs(length) < 1) continue;
            var t = Vector3.Dot(centre - _feet, axis) / length;
            if (t <= 0 || t >= best) continue;
            var delta = Vector3.Lerp(_feet, goal, t) - centre;
            if (Math.Abs(delta.Y) > 1800 || Horizontal(delta).Length() > Math.Max(door.HalfX, door.HalfZ)) continue;
            nearest = door;
            best = t;
        }
        return nearest;
    }

    private void StartTrip(CameraSpace space, in SceneFrame scene, StrategicFocus focus, ScenePassage passage,
        int remaining, bool extend, Vector3? beyond = null)
    {
        _route ??= new StrategicRoute();
        _consumed |= PointerButtons.LeftHeld;
        _blockedMs = _elapsed = 0;
        var trip = _trip = new Trip(passage, remaining - 1, extend, beyond);
        _goal = trip.Centre with { Y = _feet.Y };
        var axis = Normal(passage);
        trip.Direction = Vector3.Dot(trip.Centre - _feet, axis) < 0 ? -axis : axis;
        if (passage.MissingKey || (passage.Travel == 0 && Math.Abs(_feet.Y - trip.Centre.Y) > 1800))
        {
            _blockedMs = passage.MissingKey ? 1200u : 500u;
            return;
        }
        trip.Summon = CanCall(scene, space, passage);
        if (trip.Summon && passage.Running && !OnDeck(trip))
        {
            // A second rider must not toggle the car back to its starting floor.
            trip.Stage = Stage.WaitLift;
            _goal = _feet;
            return;
        }
        if (!passage.Automatic && passage.Control != ScenePick.None)
        {
            var control = StrategicTarget.Find(scene, passage.Control);
            if (control is not { Use.Action: SceneAction.Switch } button || !button.Visible(scene, focus, space))
            {
                _blockedMs = 500;
                return;
            }
            trip.Control = button;
            trip.Stage = Stage.Switch;
            if (button.Use.Ready)
            {
                trip.Arrived = true;
                _goal = button.At;
                return;
            }
            // A recessed keyhole can leave the character caught on the jamb.
            // Use the doorway itself if the lock is within reach from there.
            if (passage.NeedsKey && Horizontal(NearDoor(trip) - button.At).Length() <= button.Use.Reach - Arrival &&
                PlanLeg(trip, Stage.Switch, NearDoor(trip), space, scene, focus)) return;
            if (button.Approach(_route, space, scene, focus.Room, _feet)) StartLeg(trip, Stage.Switch);
            else _blockedMs = 500;
            return;
        }
        if (!Approach(trip, space, scene, focus)) _blockedMs = 500;
    }

    private static Vector3 NearDoor(Trip trip) =>
        trip.Centre - trip.Direction * (trip.Passage.NeedsKey ? 864 : 1088);

    private bool Approach(Trip trip, CameraSpace space, in SceneFrame scene, StrategicFocus focus)
    {
        if (trip.Passage.Travel == 0)
            return PlanLeg(trip, Stage.Approach, NearDoor(trip), space, scene, focus);
        if (BeginRide(trip, space, scene)) return true;
        if (trip.Passage.Offset != 0 && trip.Passage.Offset != trip.Passage.Travel) return false;
        return PlanLeg(trip, Stage.Board, trip.Centre, space, scene, focus);
    }

    private void StartLeg(Trip trip, Stage stage)
    {
        trip.Stage = stage;
        trip.Arrived = false;
        trip.Time = trip.NextCheck = trip.WaitingSince = 0;
        _goal = _route!.Destination;
        _previous = Horizontal(_feet);
        _best = float.PositiveInfinity;
        _sinceCheck = _stalled = 0;
    }

    private bool PlanLeg(Trip trip, Stage stage, Vector3 point, CameraSpace space, in SceneFrame scene, StrategicFocus focus)
    {
        point.Y = _feet.Y;
        if (space.Floor(scene, point, focus.Room is not null) is not float y || Math.Abs(y - _feet.Y) > WalkSurface.StairReach)
            return false;
        point.Y = y;
        space.ScanWalk(scene, focus.Room, _feet, point, _route!.Surface);
        // A shifted goal could put the lock out of reach or miss the deck.
        var exact = stage == Stage.Switch || (stage == Stage.Board && trip.Summon);
        if (!_route.Plan(focus.Room, scene.Water, point, exact) || Vector3.Distance(_route.Destination, point) > 320)
            return false;
        StartLeg(trip, stage);
        return true;
    }

    private FrameInput? ContinueTrip(Trip trip, CameraSpace space, in SceneFrame scene, StrategicFocus focus, FrameInput input)
    {
        var old = trip.Passage;
        if (PassageFor(scene, old.Pick) is not { } current || current.Centre != old.Centre || old.Travel != current.Travel)
            return StopTrip(input);
        trip.Passage = current;
        trip.Time += _elapsed;
        switch (trip.Stage)
        {
            case Stage.Switch:
                return UseControl(trip, space, scene, focus, input);
            case Stage.Approach:
                if (!trip.Arrived) return null;
                trip.Stage = Stage.WaitDoor;
                trip.Time = 0;
                _goal = trip.Centre with { Y = _feet.Y };
                return input;
            case Stage.WaitDoor:
                if (trip.Time > 6000) return StopTrip(input);
                if (current.Offset != 0 && trip.Time >= trip.NextCheck)
                {
                    trip.NextCheck = trip.Time + 160;
                    PlanLeg(trip, Stage.Exit, trip.Centre + trip.Direction * 1280, space, scene, focus);
                }
                return input;
            case Stage.Board:
                if (!trip.Arrived && current.Offset == old.Offset) return null;
                return BeginRide(trip, space, scene) ? input : StopTrip(input);
            case Stage.WaitLift:
                return WaitForLift(trip, space, scene, focus, input);
            case Stage.Ride:
                if (!trip.DirectionKnown && current.Offset != old.Offset)
                {
                    trip.DestinationOffset = (current.Offset - old.Offset) * current.Travel > 0 ? current.Travel : 0;
                    trip.DirectionKnown = true;
                }
                return Ride(trip, space, scene, focus, input);
            case Stage.Exit:
                if (current.Travel != 0 && current.Offset != old.Offset && OnDeck(trip)) return StopTrip(input);
                if (current.Travel == 0 && current.Offset < old.Offset &&
                    Vector3.Dot(_feet - trip.Centre, trip.Direction) < 0) return StopTrip(input);
                if (!trip.Arrived) return null;
                FinishTrip(trip, space, scene, focus);
                return input;
            default:
                return StopTrip(input);
        }
    }

    private FrameInput? UseControl(Trip trip, CameraSpace space, in SceneFrame scene, StrategicFocus focus, FrameInput input)
    {
        var passage = trip.Passage;
        if (!passage.Running)
        {
            if (passage.MissingKey || passage.Control != trip.Control.Pick ||
                StrategicTarget.Find(scene, passage.Control) is not { } button ||
                !trip.Control.Matches(button) || !button.Visible(scene, focus, space)) return StopTrip(input);
            if (!button.Use.Ready) return trip.Arrived ? StopTrip(input) : null;
            if (_moving) return input;
            if (passage.RimOccupied)
            {
                if (trip.WaitingSince == 0) trip.WaitingSince = trip.Time;
                return trip.Time - trip.WaitingSince < 6000 ? input : StopTrip(input);
            }
        }
        if (trip.Summon)
        {
            trip.Stage = Stage.WaitLift;
            trip.Time = trip.NextCheck = 0;
            _goal = _feet;
        }
        else if (passage.Travel != 0)
        {
            if (!BeginRide(trip, space, scene)) return StopTrip(input);
        }
        else if (!Approach(trip, space, scene, focus)) return StopTrip(input);
        // The other seat may have started it during our approach.
        return passage.Running ? input : input with
        {
            PickedObjectId = passage.Control, Commands = WalkCommands.StartPassage, PickSource = PickSource.Tactical,
        };
    }

    private FrameInput StopTrip(FrameInput input)
    {
        _blockedMs = 500;
        return input;
    }

    private bool OnDeck(Trip trip) =>
        Math.Abs(_feet.X - trip.Centre.X) < trip.Passage.HalfX - 400 &&
        Math.Abs(_feet.Z - trip.Centre.Z) < trip.Passage.HalfZ - 400;

    private bool BeginRide(Trip trip, CameraSpace space, in SceneFrame scene)
    {
        if (!OnDeck(trip) || !space.OnPlatform(scene, trip.Passage, _feet)) return false;
        trip.Stage = Stage.Ride;
        trip.Deck = _feet.Y - trip.Passage.Offset;
        trip.DestinationOffset = trip.Passage.Offset == trip.Passage.Travel ? 0 : trip.Passage.Travel;
        trip.DirectionKnown = trip.Passage.Offset == 0 || trip.Passage.Offset == trip.Passage.Travel;
        trip.Time = trip.NextCheck = 0;
        _goal = trip.Centre with { Y = _feet.Y };
        return true;
    }

    private FrameInput Ride(Trip trip, CameraSpace space, in SceneFrame scene, StrategicFocus focus, FrameInput input)
    {
        var lift = trip.Passage;
        if (!lift.Running && !lift.Automatic && trip.DestinationOffset != 0 && trip.Time > 2500) return StopTrip(input);
        if (trip.Time > 35000 || !OnDeck(trip) || Math.Abs(_feet.Y - trip.Deck - lift.Offset) > WalkSurface.Step)
            return StopTrip(input);
        _goal = trip.Centre with { Y = _feet.Y };
        if (lift.Offset != trip.DestinationOffset) return trip.DockedAt == 0 ? input : StopTrip(input);
        if (trip.DockedAt == 0) trip.DockedAt = trip.Time;
        if (trip.Time - trip.DockedAt > 6000) return StopTrip(input);
        if (trip.Time < trip.NextCheck) return input;
        trip.NextCheck = trip.Time + 250;
        // An open landing must actually support the whole walk. A shaft
        // wall or a gap at the end of the track is never an exit.
        for (var side = 0; side < 4; side++)
        {
            var axis = side < 2 ? Vector3.UnitX : Vector3.UnitZ;
            var direction = side % 2 == 0 ? axis : -axis;
            var edge = trip.Centre + direction * (side < 2 ? lift.HalfX : lift.HalfZ);
            // Some landings end at a closed door just beyond the shaft.
            if (Landing(trip, edge + direction * 1152, direction, space, scene, focus) ||
                Landing(trip, edge + direction * 720, direction, space, scene, focus))
            {
                trip.Direction = direction;
                break;
            }
        }
        return input;
    }

    private bool Landing(Trip trip, Vector3 point, Vector3 direction, CameraSpace space,
        in SceneFrame scene, StrategicFocus focus)
    {
        if (Vacant(scene, point)) return PlanLeg(trip, Stage.Exit, point, space, scene, focus);
        // A player waiting at the entrance can occupy the middle of the
        // landing. Try stepping beside them before giving up on this side.
        var side = new Vector3(direction.Z, 0, -direction.X) * 1280;
        return (Vacant(scene, point + side) && PlanLeg(trip, Stage.Exit, point + side, space, scene, focus)) ||
            (Vacant(scene, point - side) && PlanLeg(trip, Stage.Exit, point - side, space, scene, focus));
    }

    private bool Vacant(in SceneFrame scene, Vector3 point)
    {
        foreach (ref readonly var body in scene.ObjectSpan)
        {
            if (body.Kind != SceneObjectKind.Creature || body.Id.Value >= scene.PartyCount ||
                body.Id.Value == _view.Subject?.Slot || !body.Visible) continue;
            var at = body.Position;
            if (Math.Abs(at.Y - _feet.Y) < StrategicTreads.Headroom &&
                Math.Abs(at.X - point.X) < 960 && Math.Abs(at.Z - point.Z) < 960) return false;
        }
        return true;
    }
}
