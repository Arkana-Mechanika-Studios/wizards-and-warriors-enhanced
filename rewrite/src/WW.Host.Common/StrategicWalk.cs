using System.Numerics;
using WW.Host.Common.Gpu;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Host.Common;

// new: Each walk belongs to the window and character that saw the click.
// Steer with ordinary movement buttons. Each action needs a fresh game picture.
internal sealed partial class StrategicWalk
{
    private const float Arrival = 144;
    private const PointerButtons Right = PointerButtons.RightPressed | PointerButtons.RightHeld;
    private ViewPoint _view;
    private WalkOverlay? _overlay;
    private Vector3 _feet;
    private Vector2 _forward;
    private bool _levelView;
    private int _spoke;
    private Vector3? _goal;
    private StrategicTarget? _target;
    private StrategicRoute? _route;
    private Vector2 _previous;
    private float _best;
    private uint _stalled, _sinceCheck, _elapsed, _blockedMs;
    private uint _coasting;
    private bool _moving;
    private bool _fresh;
    private PointerButtons _consumed;

    public void Reset()
    {
        Cancel();
        _overlay = null;
        _consumed = PointerButtons.None;
    }

    private void Cancel()
    {
        _goal = null;
        _target = null;
        _trip = null;
        ResetPursuit();
    }

    public ViewPoint Show(in SceneFrame scene, ViewPoint view, WalkOverlay overlay, bool repeated = false)
    {
        if (view.Subject is not { Strategy: { Amount: >= 0.25f } } subject ||
            overlay.Members.FirstOrDefault(m => m.Steered) is not { HitPoints: > 0 } member ||
            (!member.FightMode && !overlay.CanResumeFight) ||
            member.Slot != subject.Slot || overlay.Answers is { Count: > 0 })
        {
            Reset();
            return view;
        }
        foreach (ref readonly var body in scene.ObjectSpan)
        {
            if (body.Kind != SceneObjectKind.Creature || body.Id.Value != subject.Slot) continue;
            var at = new Vector3(body.Position.X, body.Position.Y, body.Position.Z);
            var previous = _view.Subject?.Slot;
            if (previous != subject.Slot && _spoke == scene.Spoke && _target is { Enemy: true } &&
                previous == overlay.AutomaticTurnFrom)
            {
                // In a session this player's next member can stand elsewhere.
                // Carry only the enemy selection, never the first member's path.
                ResetPursuit();
            }
            else if (_spoke != scene.Spoke || previous != subject.Slot || Vector3.DistanceSquared(at, _feet) > 1600 * 1600)
            {
                Reset();
            }
            if (!repeated) _moving = Horizontal(_feet) != Horizontal(at) && _overlay is not null;
            var rotation = body.Orientation;
            _forward = StrategicFacing.GroundHeading(rotation);
            _levelView = rotation.M22 < 0.6f;
            (_view, _overlay, _feet, _spoke) = (view, overlay, at, scene.Spoke);
            _fresh = !repeated;
            return MarkGoal(scene, view, overlay.CanStrike);
        }
        Reset();
        return view;
    }

    private ViewPoint MarkGoal(in SceneFrame scene, ViewPoint view, bool canStrike)
    {
        if (_goal is not { } point) return view;
        // Once the turn lies inside the member's ring, the cue would cover their feet.
        Vector3? turn = _blockedMs == 0 && _target is not { Use.Ready: true } && _route is { Turning: true } &&
            Vector2.DistanceSquared(Horizontal(_route.Next), Horizontal(_feet)) > 800 * 800 ? _route.Next : null;
        Vector3? target = null;
        if (_target is { } selected && _blockedMs == 0)
        {
            if (StrategicTarget.Find(scene, selected.Pick) is not { } current || !selected.Matches(current))
            {
                Cancel();
                return view;
            }
            if (current.Enemy)
            {
                var approaching = _hasApproach && !current.Use.Ready;
                var mark = new WalkDestination(point, false, approaching ? turn : null, current.At)
                {
                    Enemy = true, HideStop = !approaching, Waiting = !canStrike || _strikeWait > 0,
                };
                var aim = Horizontal(current.At) - Horizontal(_feet);
                if (!approaching && aim != default && view.Subject is { Strategy: { } focus } subject)
                    view = view with { Subject = subject with { Strategy = focus with { Heading = Vector2.Normalize(aim) } } };
                return view with { Destination = mark };
            }
            target = current.At;
        }
        var waiting = _trip is { Stage: Stage.WaitDoor or Stage.WaitLift or Stage.Ride } or { WaitingSince: > 0 };
        var goal = new WalkDestination(point, _blockedMs > 0, turn, target)
        {
            Waiting = waiting,
            Locked = _trip?.Passage.MissingKey == true,
        };
        return view with { Destination = goal };
    }

    public FrameInput Input(FrameInput input, IWalkDrawing drawing, (int X, int Y) pixel, (int Width, int Height) size)
    {
        if (_overlay is null || _view.Subject?.Strategy is not { } focus || drawing.CameraSpace is not { } space)
        {
            return input;
        }
        var buttons = (WalkButtons)input.PressedButtons;
        // A held click must not start the classic mouse walk after the press
        // was used to set or cancel a destination.
        if (input.Pointer.HasFlag(PointerButtons.LeftPressed)) _consumed &= ~PointerButtons.LeftHeld;
        if (input.Pointer.HasFlag(PointerButtons.RightPressed)) _consumed &= ~PointerButtons.RightHeld;
        _consumed &= input.Pointer;
        input = input with { Pointer = input.Pointer & ~_consumed };
        if (_goal.HasValue && (input.Pointer & PointerButtons.RightPressed) != 0)
        {
            Cancel();
            _consumed |= PointerButtons.RightHeld;
            return input with { Pointer = input.Pointer & ~Right };
        }
        if ((buttons & ~(WalkButtons.Use | WalkButtons.Run)) != 0 || (input.Pointer & Right) != 0 ||
            (input.SafeModeOverride && (_target is { Enemy: true } || _trip is not null)) ||
            input.HotKey != default || input.Commands != default || input.Typed.Count != 0)
        {
            Cancel();
            return input;
        }

        var scene = drawing.Scene;
        var click = buttons.HasFlag(WalkButtons.Use) || input.Pointer.HasFlag(PointerButtons.LeftPressed);
        if (click)
        {
            Cancel();
            if (!InWorld(input, _overlay)) return input;
            var pick = input.PickedObjectId;
            if (!input.SafeModeOverride && ClickedPassage(scene, space, pick) is { } passage)
            {
                var extend = buttons.HasFlag(WalkButtons.Run);
                StartTrip(space, scene, focus, passage, extend ? MaxPassages : 1, extend);
            }
            else if (pick == ScenePick.None || (ScenePick.IsBspModel(pick) && ScenePick.ModelOf(pick) == 0) ||
                (focus.Room is null && !input.SafeModeOverride && IsSceneryTree(scene, pick)))
            {
                if (drawing.GroundAt(_view, pixel, size) is not { } point) return input;
                WalkBeyond(space, scene, focus, point, input.SafeModeOverride ? 0 : MaxPassages);
            }
            else
            {
                if (input.SafeModeOverride || StrategicTarget.Find(scene, pick) is not { } target) return input;
                _target = target;
                Begin(space, scene, focus, target.At);
            }
            input = input with
            {
                PressedButtons = 0,
                Pointer = input.Pointer & ~(PointerButtons.LeftPressed | PointerButtons.LeftHeld),
            };
        }
        return Advance(input, space, scene, focus);
    }

    // The renderer may pick a trunk in front of the clicked patch of grass.
    // Keep objects with a real action on the interaction path.
    private static bool IsSceneryTree(in SceneFrame scene, int pick)
    {
        foreach (ref readonly var obj in scene.ObjectSpan)
        {
            if (obj.Id.Value == pick)
                return obj.Visible && obj.IsTree && obj.PropClearance > 0 && obj.Interaction.Action == SceneAction.None;
        }
        return false;
    }

    private void Begin(CameraSpace space, in SceneFrame scene, StrategicFocus focus, Vector3 point)
    {
        _route ??= new StrategicRoute();
        var accepted = false;
        if (_target is { } target)
        {
            accepted = target.Visible(scene, focus, space) &&
                (target.Use.Ready || target.Approach(_route, space, scene, focus.Room, _feet));
        }
        else
        {
            space.ScanWalk(scene, focus.Room, _feet, point, _route.Surface);
            accepted = _route.Plan(focus.Room, scene.Water, point);
        }
        _goal = accepted && _target is not { Use.Ready: true } ? _route.Destination : point;
        _pursuitStart = _feet;
        _hasApproach = accepted && _target is { Enemy: true, Use.Ready: false };
        _blockedMs = accepted ? 0u : 500u;
        _consumed |= PointerButtons.LeftHeld;
        _previous = Horizontal(_feet);
        _best = float.PositiveInfinity;
        _stalled = _sinceCheck = _elapsed = _coasting = 0;
    }

    private FrameInput Advance(FrameInput input, CameraSpace space, in SceneFrame scene, StrategicFocus focus)
    {
        if (!_goal.HasValue || _route is null) return input;
        if (_blockedMs > 0)
        {
            _blockedMs -= Math.Min(_blockedMs, input.ElapsedMilliseconds);
            if (_blockedMs == 0) Cancel();
            return input;
        }

        _elapsed += input.ElapsedMilliseconds;
        if (_elapsed > 300)
        {
            Cancel();
            return input;
        }
        // A guest may draw the same network frame several times during an orbit.
        if (!_fresh) return input;
        _fresh = false;
        if (_trip is { } trip && ContinueTrip(trip, space, scene, focus, input) is { } command)
        {
            _elapsed = 0;
            return command;
        }
        if (_target is { } selected && Interact(selected, input, space, scene, focus) is { } action) return action;
        var goal = _goal.Value;
        _sinceCheck += _elapsed;
        var next = _route.Next;
        if (_sinceCheck >= 160 || _route.AtTurn(_feet))
        {
            _sinceCheck = 0;
            space.ScanWalk(scene, focus.Room, _feet, goal, _route.Surface);
            if (!_route.Check(focus.Room, scene.Water, goal))
            {
                _blockedMs = 500;
                return input;
            }
            if (_route.Next != next) _best = float.PositiveInfinity;
        }
        var move = Steer(_route.Next, _forward);
        // In the original movement rules a pitched forward step can go
        // almost straight up. Use the normal centre-view control first.
        if (_levelView && move != WalkButtons.None) move = WalkButtons.CenterView;
        _elapsed = 0;
        return move == WalkButtons.None ? input
            : input with { PressedButtons = (ushort)move, Commands = WalkCommands.StrategicStep };
    }

    private FrameInput? Interact(StrategicTarget selected, FrameInput input, CameraSpace space, in SceneFrame scene, StrategicFocus focus)
    {
        if (StrategicTarget.Find(scene, selected.Pick) is not { } current || !selected.Matches(current) ||
            !current.Visible(scene, focus, space) || (!selected.Enemy && selected.Use.Ready && !current.Use.Ready))
        {
            Cancel();
            return input;
        }
        if (current.Enemy) return Fight(selected, current, input, space, scene, focus);
        if (!current.Use.Ready) return null;

        // The game's steering clears a new pickup or lever order while
        // the member is still coasting. Release movement before handing off.
        if (_moving)
        {
            _coasting += _elapsed;
            _elapsed = 0;
            if (_coasting > 1000) Cancel();
            return input;
        }
        Cancel();
        return input with { PickedObjectId = selected.Pick, Commands = WalkCommands.Interact, PickSource = PickSource.Tactical };
    }

    private static bool InWorld(FrameInput input, WalkOverlay overlay)
    {
        // The skin maps window pixels back to the classic 640 by 480 layout.
        var bottom = overlay.DialogWindow == 1 ? 289 : 374;
        if (input.MouseX is < 100 or >= 540 || input.MouseY < 0 || input.MouseY >= bottom ||
            overlay.Pointer is "Item" or "Give" or "Look" or "Walk") return false;
        foreach (var e in overlay.Interface)
        {
            if (input.MouseX >= e.Left && input.MouseX <= e.Right &&
                input.MouseY >= e.Top && input.MouseY <= e.Bottom) return false;
        }
        return true;
    }

    private WalkButtons Steer(Vector3 goal, Vector2 forward)
    {
        var here = Horizontal(_feet);
        var remaining = Horizontal(goal) - here;
        var distance = remaining.Length();
        if (distance + 32 < _best)
        {
            _best = distance;
            _stalled = 0;
        }
        else _stalled += _elapsed;
        var coast = (here - _previous) * (210f / Math.Max(12, _elapsed));
        _previous = here;
        if (_stalled > 1000)
        {
            _blockedMs = 500;
            return WalkButtons.None;
        }
        var tolerance = _route is { Turning: true } ? 64 : Arrival;
        if (distance <= tolerance && coast.LengthSquared() < tolerance * tolerance)
        {
            var reach = _view.Subject?.Strategy?.Room is null ? WalkSurface.Step : WalkSurface.StairReach;
            if (Math.Abs(_feet.Y - goal.Y) > reach || (_target.HasValue && _route is { Turning: false })) _blockedMs = 500;
            else if (_route is { Turning: false })
            {
                if (_trip is { } trip) trip.Arrived = true;
                else Cancel();
            }
            return WalkButtons.None;
        }

        // Walking has inertia. Release the keys early, then correct from the
        // next measured position if the character still falls short.
        var aim = remaining - coast;
        if (aim.LengthSquared() <= tolerance * tolerance || Vector2.Dot(aim, remaining) <= 0) return WalkButtons.None;
        var threshold = 0.38f * aim.Length();
        var ahead = Vector2.Dot(aim, forward);
        var side = Vector2.Dot(aim, new Vector2(forward.Y, -forward.X));
        var move = WalkButtons.None;
        if (Math.Abs(ahead) > threshold) move |= ahead > 0 ? WalkButtons.Forward : WalkButtons.Back;
        if (Math.Abs(side) > threshold) move |= side > 0 ? WalkButtons.StepRight : WalkButtons.StepLeft;
        return move;
    }

    private static Vector2 Horizontal(Vector3 point) => new(point.X, point.Z);
}
