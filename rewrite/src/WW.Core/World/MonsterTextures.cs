using WW.Core.Physics;

namespace WW.Core.World;

/// <summary>The registered creature bodies with animated model textures. Each body owns its individual frame offsets.</summary>
// orig: SetMonMDLExtend_, UpdateMonAnt_, RemoveMonAnt_ (monant.c)
public sealed class MonsterTextures
{
    private const int Capacity = 128, FrameMs = 62;
    private readonly (int Slot, WorldObject Body, IReadOnlyList<int> Frames)[] _entries = new (int, WorldObject, IReadOnlyList<int>)[Capacity];
    private int _timer;

    /// <summary>The number of entries stepped. The last array element is the original overflow slot.</summary>
    public int Count { get; private set; }

    /// <summary>Read the slot and body stored at an index, including the overflow entry.</summary>
    public (int Slot, WorldObject Body) Entry(int index) => (_entries[index].Slot, _entries[index].Body);

    /// <summary>Randomize and register a creature model carrying an animated extension. A null list denotes no such extension.</summary>
    // orig: SetMonMDLExtend_ (monant.c), GraphObj_RandomAnimTextures_ (graphobj.c)
    public void Register(int slot, WorldObject body, IReadOnlyList<int>? frames, GameRandom random)
    {
        if (frames is null)
        {
            return;
        }
        body.TexturePhases = new short[frames.Count];
        for (var i = 0; i < frames.Count; i++)
        {
            body.TexturePhases[i] = (short)random.Next(frames[i]);
        }
        _entries[Count] = (slot, body, frames);
        Count = Math.Min(Count + 1, Capacity - 1);
    }

    /// <summary>Advance at most one frame per world update, wrapping each texture independently.</summary>
    public void Tick(int elapsedMs)
    {
        if (_timer > elapsedMs)
        {
            _timer -= elapsedMs;
            return;
        }
        _timer = FrameMs;
        for (var n = 0; n < Count; n++)
        {
            var (_, body, frames) = _entries[n];
            for (var i = 0; i < frames.Count; i++)
            {
                var next = (short)(body.TexturePhases[i] + 1);
                body.TexturePhases[i] = next >= frames[i] ? (short)0 : next;
            }
        }
    }

    /// <summary>Remove each reference to a freed graph object, preserving registration order.</summary>
    public void Remove(WorldObject body)
    {
        for (var i = Count - 1; i >= 0; i--)
        {
            if (_entries[i].Body == body)
            {
                Count--;
                Array.Copy(_entries, i + 1, _entries, i, Count - i);
                _entries[Count] = default;
            }
        }
    }
}
