using WW.Core.Physics;

namespace WW.Core.World;

/// <summary>
/// How objects find each other: 96 x 96 cells of 8,192 world units, each a doubly linked list through the objects (<see cref="WorldObject.GridNext"/>,
/// <see cref="WorldObject.GridPrevious"/>), newest first. The order is behaviour: the object tests take the first object at the least distance.
/// </summary>
// new: replaces oListHead and the links onext, oprev of olist.c; tests: WorldMoveOracleTests
public sealed class ObjectGrid
{
    /// <summary>Cells per side.</summary>
    public const int Size = 96;

    private const float CellSize = 8192f;

    private readonly WorldObject?[] _heads = new WorldObject?[Size * Size];

    /// <summary>The cell of a point.</summary>
    // orig: OListXZ_ (olist.c); tests: WorldMoveOracleTests
    // C: out of the grid the original stops the game (D6Err); here an exception
    public static (int X, int Z) CellOf(Vec3 position)
    {
        var x = X87.Chop(position.X / CellSize);
        var z = X87.Chop(position.Z / CellSize);
        return x is < 0 or >= Size || z is < 0 or >= Size ? throw new InvalidOperationException($"DEEP6: OLISTXZ() BOUND ERROR! at {position}") : (x, z);
    }

    /// <summary>The first object of a cell, or null.</summary>
    // orig: OListHeadXZ_ (olist.c); tests: WorldMoveOracleTests
    public WorldObject? Head(int x, int z) =>
        x is < 0 or >= Size || z is < 0 or >= Size ? throw new InvalidOperationException("DEEP6: OLISTHEADXZ() BOUND ERROR!") : _heads[x * Size + z];

    /// <summary>Empties every cell.</summary>
    // orig: InitOList_ (olist.c)
    public void Clear() => Array.Clear(_heads);

    /// <summary>Sets a cell's first object as the original has it; the links are the objects' own (<see cref="WorldObject.GridNext"/>).</summary>
    // new: the test's way to take a recorded cell; the game sets heads only through Add and Remove
    public void SetHead(int x, int z, WorldObject? head) => _heads[x * Size + z] = head;

    /// <summary>Puts the object first in the cell of <paramref name="position"/>.</summary>
    // orig: AddOList_ (olist.c); tests: WorldMoveOracleTests
    // DIVERGENCE(not-ported): the original's debug message for an object still linked elsewhere is not kept
    public void Add(WorldObject o, Vec3 position)
    {
        var (x, z) = CellOf(position);
        var head = _heads[x * Size + z];
        // BUG (hang, fixed in both modes): an object filed again while still linked (the original only prints a debug message) would point at itself or
        // join two cells' lists, and every walk of the cell would go round for ever: it stays first if it is, else it leaves its neighbours first.
        // Never met in the game's own runs (the oracle's and the recorded sessions')
        if (head == o)
        {
            return;
        }
        if (o.GridPrevious is { } previous)
        {
            previous.GridNext = o.GridNext;
        }
        if (o.GridNext is { } next)
        {
            next.GridPrevious = o.GridPrevious;
        }
        o.GridPrevious = null;
        o.GridNext = head;
        if (head is not null)
        {
            head.GridPrevious = o;
        }
        _heads[x * Size + z] = o;
    }

    /// <summary>Takes the object out of the cell of <paramref name="position"/>.</summary>
    // orig: RemOList_ (olist.c); tests: WorldMoveOracleTests
    // C: the cell is only used to move its head: an object filed in another cell is still unlinked from its neighbours
    public void Remove(WorldObject o, Vec3 position)
    {
        var (x, z) = CellOf(position);
        if (_heads[x * Size + z] == o)
        {
            _heads[x * Size + z] = o.GridNext;
        }
        if (o.GridPrevious is { } previous)
        {
            previous.GridNext = o.GridNext;
        }
        if (o.GridNext is { } next)
        {
            next.GridPrevious = o.GridPrevious;
        }
        o.GridPrevious = null;
        o.GridNext = null;
    }
}
