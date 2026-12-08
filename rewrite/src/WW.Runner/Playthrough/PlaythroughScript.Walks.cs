using WW.Core;
using WW.Core.Atmosphere;
using WW.HostApi;

namespace WW.Runner.Playthrough;

// The playthrough's walks across a level: the party led by the keys a player holds (the up arrow forward, keypad 4 and 6 to turn the view), from waypoint to
// waypoint, as the project's study files walked the crypt.
// new: no original counterpart; the playthrough's player
public sealed partial class PlaythroughScript
{
    // the view's half-angles (radians) past which the leader turns without walking, and below which it walks straight on
    private const double TurnOnly = 0.6, Straight = 0.12;
    private const int StuckFrames = 40, CatchUpFrames = 60, EscapeFrames = 12;
    private int _escapes;
    private const float StuckDistance = 300f;

    // the way from the gate's entry to the crypt's chamber on level 0 (waypoints x, z), and how near the leader comes to each
    private static readonly IReadOnlyList<(float X, float Z)> ToChamber =
    [
        (228864f, 83456f), (238080f, 74240f), (247296f, 75264f), (251392f, 79360f), (250368f, 95744f), (243200f, 102912f), (241152f, 115200f), (241152f, 120320f),
        (245248f, 123392f), (252416f, 125440f), (253440f, 126464f), (252416f, 138752f), (251392f, 139776f), (249344f, 143872f), (249344f, 147968f), (250368f, 148992f),
        (265000f, 150270f),
    ];

    // from the crypt's outer double door (opened by its lever, switch 6: world state 1, trigger 1) down the corridor, through the inner double door
    // (bound area 5: world state 4, trigger 6) into the chamber
    // (the stair winds down once round a pillar: south, east, north, west and south again, below its own start)
    private static readonly IReadOnlyList<(float X, float Z)> IntoTheChamber =
    [
        (270000f, 150270f), (272376f, 150294f), (274241f, 150181f), (275400f, 150300f),
        .. Arc(275400f, 152700f, 2250f, -75f, 225f),
        (274453f, 150566f), (275795f, 150212f), (277669f, 150288f), (278500f, 150270f),
        (283000f, 149500f), // the chamber (firstvisit_save.txt's D6PLAT_TEST_SPOKE place): bound area 4 of trigger 8, below the lever
    ];
    private const float StairNear = 150f;

    // the stair's turn: points of a circle every 7.5 degrees from one angle to another (degrees from the x axis toward z)
    private static IEnumerable<(float X, float Z)> Arc(float x, float z, float radius, float from, float to)
    {
        for (var a = from; a <= to; a += 7.5f)
        {
            yield return (x + (radius * MathF.Cos(a * MathF.PI / 180f)), z + (radius * MathF.Sin(a * MathF.PI / 180f)));
        }
    }


    // level 0's gate's box (bound area 49, no trigger, sets world state 34 while a member stands in it: NewGameTests' place) from the way out of the valleys
    private static readonly IReadOnlyList<(float X, float Z)> ToTheGate = [(223580f, 83459f), (212000f, 83456f)];

    // a route walked backwards
    private static (float X, float Z)[] Back(IEnumerable<(float X, float Z)> route) => [.. route.Reverse()];

    // a route of one floor from the waypoint nearest the leader on
    private (float X, float Z)[] FromNearest(IReadOnlyList<(float X, float Z)> route)
    {
        var leader = Leader();
        var nearest = Enumerable.Range(0, route.Count).MinBy(i => Distance(new Vec3(route[i].X, 0f, route[i].Z), leader));
        return [.. route.Skip(nearest)];
    }

    /// <summary>The frames each walk took, by step (the log's).</summary>
    private int _walked;

    // a walk through waypoints: at each, the view turned toward the next and the party walked forward until the leader is within `near` of it; a break when the
    // leader stops making way (stuck on a wall) or the walk takes more than `most` frames; then frames for the members behind to catch up. With `stand`, a
    // party held by the level's creatures stands until they are gone or it is wiped out (the way back), else it steps aside as from a wall
    private IEnumerable<FrameInput> WalkThrough(IReadOnlyList<(float X, float Z)> waypoints, float near, int most = 6000, bool stand = false)
    {
        var start = _frame;
        foreach (var (x, z) in waypoints)
        {
            var to = new Vec3(x, Leader().Y, z);
            var (mark, markAt) = (Leader(), _frame);
            while (Distance(Leader(), to) > near)
            {
                if (_view.Town?.Graves is not null)
                {
                    // the party wiped out: the walk ends at the temple's graveyard (the step after it reads it)
                    Note(Step, $"the walk ended at the graveyard, on the way to {x:F0}, {z:F0}");
                    yield break;
                }
                if (Walk.Question is { } question)
                {
                    // a question the level asks on the way (a trigger's): read and answered by its right button, as the walk goes on
                    Note(Step, $"the question \"{question.Text}\" at {Leader().X:F0}, {Leader().Z:F0}");
                    foreach (var t in Press("Right"))
                    {
                        yield return t;
                    }
                    continue;
                }
                if (_frame - start > most)
                {
                    throw Break($"the walk to {x:F0}, {z:F0} took more than {most} frames (the leader at {Leader().X:F0}, {Leader().Z:F0})");
                }
                if (_frame - markAt > StuckFrames)
                {
                    if (stand && Distance(Leader(), mark) < StuckDistance && Foe() is { } foe)
                    {
                        // held by the level's creatures (a member down, the rest fighting): the party stands, its members fight on their own, until the
                        // creatures are gone or the party is wiped out
                        Note(Step, $"held at {Leader().X:F0}, {Leader().Z:F0} by creature {foe} ({Walk.World.Creatures[foe].Type?.Name}): the party stands");
                        foreach (var t in Stand())
                        {
                            yield return t;
                        }
                        start = _frame;
                    }
                    else if (Distance(Leader(), mark) < StuckDistance)
                    {
                        // stuck on a tree or a wall: a step back and aside, the side changing each time
                        Note(Step, $"stuck at {Leader().X:F0}, {Leader().Y:F0}, {Leader().Z:F0} on the way to {x:F0}, {z:F0} (members {string.Join(" ", Walk.World.World.Party.Select(m => $"{Walk.World.Creatures[m].Position.X:F0},{Walk.World.Creatures[m].Position.Y:F0},{Walk.World.Creatures[m].Position.Z:F0}"))}): a step back and to the {(_escapes % 2 == 0 ? "right" : "left")}");
                        foreach (var t in Hold(WalkButtons.Back, EscapeFrames).Concat(Hold(_escapes++ % 2 == 0 ? WalkButtons.StepRight : WalkButtons.StepLeft, EscapeFrames * 2)))
                        {
                            yield return t;
                        }
                    }
                    (mark, markAt) = (Leader(), _frame);
                }
                yield return At(_x, _y, PointerButtons.None, held: Steer(to));
            }
        }
        foreach (var t in Hold(WalkButtons.None, CatchUpFrames))
        {
            yield return t;
        }
        _walked = (int)(_frame - start);
        Note(Step, $"walked through {waypoints.Count} waypoints in {_walked} frames to {Leader().X:F0}, {Leader().Y:F0}, {Leader().Z:F0}");
    }

    private const int StandFrames = 4000;

    // the party stands until the creatures that hold it are gone or it is wiped out: the wipe's warning answered, the graveyard reached
    private IEnumerable<FrameInput> Stand()
    {
        for (var n = 0; _view.Town?.Graves is null && (_view.Walk is null || Walk.Question is not null || Foe() is not null); n++)
        {
            if (n >= StandFrames)
            {
                throw Break($"the fight in the way not over in {StandFrames} turns");
            }
            if (_view.Walk?.Question is not null)
            {
                foreach (var t in Press("Right"))
                {
                    yield return t;
                }
                continue;
            }
            yield return Idle();
        }
    }
    private const float FoeRange = 2500f;

    // the nearest living creature of the level (not a member, not an NPC) within reach of the leader, or null
    private int? Foe()
    {
        var world = Walk.World;
        var foes = Enumerable.Range(FirstCreature, Math.Max(0, world.Creatures.Count - FirstCreature)).Where(c => !world.World.Party.Contains(c)
            && world.Creatures[c] is { InUse: not 0, DeathState: 0, HitPoints: > 0, Mind: null } && Distance(world.Creatures[c].Position, Leader()) < FoeRange).ToList();
        return foes.Count == 0 ? null : foes.MinBy(c => Distance(world.Creatures[c].Position, Leader()));
    }

    // the keys toward a place: the view's angle to it (its place in the view's space), turned toward it, forward unless it lies well aside
    private WalkButtons Steer(Vec3 to)
    {
        var v = Rain.ToView(Walk.World.Camera, to);
        var angle = Math.Atan2(v.X, v.Z);
        var turn = angle > Straight ? WalkButtons.TurnRight : angle < -Straight ? WalkButtons.TurnLeft : WalkButtons.None;
        return Math.Abs(angle) > TurnOnly ? turn : turn | WalkButtons.Forward;
    }
}
