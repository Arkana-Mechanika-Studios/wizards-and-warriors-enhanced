using WW.HostApi;

namespace WW.Runner.Walk;

// new: no original counterpart; the walk's own checks of what it draws, for replays and scripted runs
public sealed partial class WalkGame
{
    /// <summary>
    /// Set (a list) to check every scene the walk builds: each creature drawn once, with its current kind's model (<see cref="WalkScene.CreatureProblems"/>).
    /// What is wrong is added with its frame's clock; null (the default) checks nothing.
    /// </summary>
    public List<string>? CreatureDrawProblems { get; set; }

    /// <summary>While checked: how many times a creature slot was seen taken by another creature (made again in play, of the same kind or another), so a run shows it reused slots.</summary>
    public int CreatureSlotsRemade { get; private set; }

    // while checked: each made slot's body as last seen in the world checked, to count a slot taken again
    private readonly Dictionary<int, object?> _seenMade = [];
    private object? _seenWorld;

    // a scene built, and checked when asked
    private SceneFrame SceneOf(WalkScene scene)
    {
        RememberTargets();
        var frame = scene.Build(_clockMs, SeatSteered);
        scene.OfferInteractions(SeatSteered, frame.ObjectCount, Interface.Screen.Talk is { CanResumeFight: true });
        if (CreatureDrawProblems is { } problems)
        {
            problems.AddRange(scene.CreatureProblems(frame).Select(p => $"at {_clockMs} ms: {p}"));
            if (_seenWorld != _world)
            {
                _seenWorld = _world;
                _seenMade.Clear();
            }
            // a slot made again: a new body where another was seen, or a slot the level loaded with a creature, made in play
            foreach (var slot in _world.MadeCreatures)
            {
                var body = _world.World.CreatureObjects.GetValueOrDefault(slot);
                if (_seenMade.TryGetValue(slot, out var before) ? body is not null && before != body : _walkStart.CreatureModels.ContainsKey(slot))
                {
                    CreatureSlotsRemade++;
                }
                _seenMade[slot] = body;
            }
        }
        return frame;
    }
}
