using System.Numerics;
using WW.HostApi;

namespace WW.Host.Common;

// new: Continue from the actual exit of a passage. Keep the requested
// destination, but never keep a route through geometry that just moved.
internal sealed partial class StrategicWalk
{
    private const int MaxPassages = 4;

    private ScenePassage? ClickedPassage(in SceneFrame scene, CameraSpace space, int pick)
    {
        if (ScenePick.IsBspModel(pick)) return PassageFor(scene, pick);
        if (pick < 0) return null;
        ScenePassage? result = null;
        foreach (ref readonly var passage in scene.PassageSpan)
        {
            if (passage.Control == pick && passage.Travel == 0 && passage.NeedsKey) return passage;
            if (passage.LiftButton != pick || !CanCall(scene, space, passage)) continue;
            // A switch controlling multiple cars is still an ordinary switch.
            if (result.HasValue) return null;
            result = passage;
        }
        return result;
    }

    // Test the lift's own mesh at both stops. A switch on the deck itself
    // starts a ride. A landing button calls a car from the other floor.
    private bool CanCall(in SceneFrame scene, CameraSpace space, ScenePassage lift)
    {
        if (lift.Travel == 0 || lift.LiftButton == ScenePick.None) return false;
        var here = new Vector3(lift.Centre.X, _feet.Y, lift.Centre.Z);
        return !space.OnPlatform(scene, lift with { Offset = 0 }, here) &&
            space.OnPlatform(scene, lift with { Offset = lift.Travel }, here);
    }

    private FrameInput WaitForLift(Trip trip, CameraSpace space, in SceneFrame scene,
        StrategicFocus focus, FrameInput input)
    {
        var lift = trip.Passage;
        if (trip.Time > 35000 || (!lift.Running && trip.Time > 2500)) return StopTrip(input);
        if (lift.Offset != lift.Travel || trip.Time < trip.NextCheck) return input;
        trip.NextCheck = trip.Time + 200;
        var landing = trip.Centre with { Y = _feet.Y };
        if (!space.OnPlatform(scene, lift, landing) || !Vacant(scene, landing)) return input;
        PlanLeg(trip, Stage.Board, landing, space, scene, focus);
        return input;
    }

    private void WalkBeyond(CameraSpace space, in SceneFrame scene, StrategicFocus focus, Vector3 goal, int remaining)
    {
        Begin(space, scene, focus, goal);
        if (_blockedMs > 0 && remaining > 0 && DoorAcross(scene, goal) is { } door)
            StartTrip(space, scene, focus, door, remaining, false, goal);
    }

    private void FinishTrip(Trip trip, CameraSpace space, in SceneFrame scene, StrategicFocus focus)
    {
        Cancel();
        if (trip.Beyond is { } goal)
        {
            WalkBeyond(space, scene, focus, goal, trip.Remaining);
            return;
        }
        if (!trip.Extend || trip.Remaining == 0) return;
        if (NextPassage(scene, trip) is { } next)
            StartTrip(space, scene, focus, next, trip.Remaining, true);
    }

    // Run-click follows an aligned passage, never a side branch or
    // another lock. Only an explicit click may use a key.
    private ScenePassage? NextPassage(in SceneFrame scene, Trip trip)
    {
        ScenePassage? nearest = null;
        var best = 6200f;
        foreach (ref readonly var next in scene.PassageSpan)
        {
            if (next.Pick == trip.Passage.Pick || next.NeedsKey) continue;
            var delta = new Vector3(next.Centre.X - _feet.X, 0, next.Centre.Z - _feet.Z);
            var ahead = Vector3.Dot(delta, trip.Direction);
            if (ahead < 400 || ahead >= best || (delta - ahead * trip.Direction).LengthSquared() > 900 * 900) continue;
            if (next.Travel == 0 && (Math.Abs(next.Centre.Y - _feet.Y) > 1800 ||
                Vector3.Dot(Normal(next), trip.Direction) == 0)) continue;
            nearest = next;
            best = ahead;
        }
        return nearest;
    }
}
