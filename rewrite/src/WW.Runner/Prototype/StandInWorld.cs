using WW.Core;
using WW.HostApi;

namespace WW.Runner.Prototype;

/// <summary>
/// PROTOTYPE. A world that steps each frame, deterministically: a few objects wander, moved by the game's own <see cref="GameRandom"/>,
/// scaled by the frame time as the original scales by <c>time_throttle</c>. It is not the walk's chains and claims nothing about the game.
/// </summary>
// new: stands in for the simulation half of D6ProcessSpoke_ (and its status-screen twin D6PCStatusProcessSpoke_)
public sealed class StandInWorld
{
    /// <summary>Number of wandering objects.</summary>
    public const int ObjectCount = 8;

    private readonly GameRandom _random;
    private readonly int[] _x = new int[ObjectCount];
    private readonly int[] _z = new int[ObjectCount];

    /// <summary>A new world whose wandering starts from <paramref name="seed"/> (nonzero: the generator stays at 0 from 0).</summary>
    public StandInWorld(uint seed) => _random = new GameRandom(seed);

    private StandInWorld(StandInWorld from)
    {
        _random = new GameRandom(from._random.Seed);
        from._x.CopyTo(_x, 0);
        from._z.CopyTo(_z, 0);
        Steps = from.Steps;
        ClockMs = from.ClockMs;
    }

    /// <summary>World steps taken so far.</summary>
    public uint Steps { get; private set; }

    /// <summary>World clock in milliseconds; the pump advances it, as CheckW95Msg_ calls UpdateWorldClock_.</summary>
    public uint ClockMs { get; set; }

    /// <summary>One world step: every object moves up to 20 units on each axis per 45 ms of frame time.</summary>
    public void Step(uint frameMs)
    {
        for (var i = 0; i < ObjectCount; i++)
        {
            _x[i] += (_random.Next(41) - 20) * (int)frameMs / 45;
            _z[i] += (_random.Next(41) - 20) * (int)frameMs / 45;
        }
        Steps++;
    }

    /// <summary>A copy for a save slot: the generator's state goes with it, so a loaded world goes on exactly as the saved one would have.</summary>
    public StandInWorld Copy() => new(this);

    /// <summary>Folds the whole world state into <paramref name="hash"/>.</summary>
    public void AddTo(ref WW.Content.Scenes.Fnv1a64 hash)
    {
        hash.Add(_random.Seed);
        hash.Add(Steps);
        hash.Add(ClockMs);
        for (var i = 0; i < ObjectCount; i++)
        {
            hash.Add(_x[i]);
            hash.Add(_z[i]);
        }
    }

    /// <summary>Writes the objects as scene objects (model 0, no rotation: there is nothing real to draw).</summary>
    public void WriteScene(Span<SceneObject> objects)
    {
        var identity = new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1);
        for (var i = 0; i < ObjectCount; i++)
        {
            objects[i] = new SceneObject(new SceneObjectId(i + 1), SceneObjectKind.Prop, 0, new SceneVec3(_x[i], 0, _z[i]), identity, 0, 0,
                true, 31, 0, SceneObjectId.None, -1);
        }
    }
}
