using WW.Core.Physics;

namespace WW.Core.World;

/// <summary>
/// The first frames the level's load drew for its objects' animated textures, and the objects they belong to. The draws come in the order the save lists the objects
/// (<see cref="LevelLoadDraws.PropTextures"/>), the objects as the walk places them in the same order; a draw waits until its object is placed, and an object until its draws are made.
/// </summary>
// orig: SetPropAnt_ (events.c), GraphObj_RandomAnimTextures_ (graphobj.c): each object's draws go to its own texture offsets (+0x9C)
// new: pairs the load's draws with the objects the walk places afterwards (the original draws into each object as it loads it)
public sealed class PropTexturePhases
{
    private readonly List<short> _drawn = [];
    private readonly List<WorldObject> _owners = [];
    private int _used, _next;

    /// <summary>Phases drawn, in the order of the objects' textures.</summary>
    public void Drawn(IEnumerable<short> phases)
    {
        _drawn.AddRange(phases);
        Pair();
    }

    /// <summary>An object with animated textures is placed (its <see cref="WorldObject.TextureFrames"/> set).</summary>
    public void Owner(WorldObject body)
    {
        _owners.Add(body);
        Pair();
    }

    private void Pair()
    {
        while (_next < _owners.Count && _drawn.Count - _used >= _owners[_next].TextureFrames.Count)
        {
            var body = _owners[_next++];
            body.TexturePhases = [.. _drawn.Skip(_used).Take(body.TextureFrames.Count)];
            _used += body.TexturePhases.Length;
        }
    }
}
