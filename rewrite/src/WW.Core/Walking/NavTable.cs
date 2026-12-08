namespace WW.Core.Walking;

/// <summary>The bits of a navigation point's flags byte.</summary>
// orig: PathAIi2i_ (pathai.c), AStar_ (pathai.c); the meanings as far as they are known, read from their tests
[Flags]
public enum NavFlags : byte
{
    /// <summary>No bit set.</summary>
    None = 0,
    /// <summary>Closed: a door or rubble. The walker waits at it.</summary>
    Blocked = 0x01,
    /// <summary>A water point: only a creature already in water uses it.</summary>
    Water = 0x02,
    /// <summary>The other kind of point: exclusion bit 2 shuts it out, exclusion bit 1 the normal kind.</summary>
    AltKind = 0x04,
    /// <summary>Not used to see the goal (UNCERTAIN).</summary>
    NoSight = 0x08,
    /// <summary>Not used to see the goal and left out of wandering (UNCERTAIN).</summary>
    NoWander = 0x10,
    /// <summary>Not a wandering destination.</summary>
    NoRoute = 0x20,
    /// <summary>In A*'s open queue.</summary>
    InOpen = 0x40,
    /// <summary>Already expanded by A*.</summary>
    Closed = 0x80,
}

/// <summary>One navigation point as the path code reads it (the file's point after the level has placed it): its place, its width, its links and A*'s scratch.</summary>
// orig: GetNavPntIdx_ (nav_sys.c); the fields of the path finder's search, read from AStar_ (pathai.c)
// the 44-byte PNAV the nav array holds
public sealed class NavNode
{
    /// <summary>Links per point.</summary>
    public const int LinkCount = 6;

    /// <summary>Its place in the world.</summary>
    public Vec3 Position;
    /// <summary>0: no limit; else the widest creature that fits (a float, compared by value).</summary>
    public float Radius;
    /// <summary>The points it leads to, 0 for none (a link list ends at its first 0).</summary>
    public readonly ushort[] Links = new ushort[LinkCount];
    /// <summary>The flags byte; the search bits are A*'s, the rest are the level's and a door's.</summary>
    public NavFlags Flags;
    /// <summary>A*: the cost so far.</summary>
    public float Cost;
    /// <summary>A*: the cost estimate.</summary>
    public float Estimate;
    /// <summary>A*: the point it was reached from; after a reversal, the next point on the way.</summary>
    public ushort Parent;
    /// <summary>A*: the next point of the open queue.</summary>
    public ushort Next;
}

/// <summary>One nav array: index 0 is the queue's head (never a real point); the points are 1 to <see cref="Count"/> - 1.</summary>
/// <param name="Nodes">The points; the array is as long as the count.</param>
// orig: LoadNavSystem_ (nav_sys.c); the array each BSP holds, and TnavPnt for the open terrain
public sealed record NavTable(NavNode[] Nodes)
{
    /// <summary>The number of points, the head included.</summary>
    public int Count => Nodes.Length;
}

/// <summary>The level's nav arrays: the open terrain's and one per interior.</summary>
// new: the path code's view of LoadTerrainNavPnts_ (scenload.c) and the arrays each BSP holds; the test fills it from the recording (R_NAV)
public sealed class NavTables
{
    /// <summary>The open terrain's points, or null where the level has none.</summary>
    public NavTable? Terrain;
    /// <summary>Each interior's points by area number; an interior with none is left out.</summary>
    public Dictionary<int, NavTable> Areas { get; } = [];

    /// <summary>How places link to each other, for the crossing between interiors and the open.</summary>
    public NavLinks Links { get; set; } = new();
}

/// <summary>A link between an interior and the open: nav point <paramref name="RoomPoint"/> of <paramref name="Room"/>, nav point <paramref name="OpenPoint"/> of the open terrain.</summary>
// orig: _gBTNavLink (6 bytes each: room point, open point, room), FindBspLinkNav_ (pathai.c)
public readonly record struct OpenLink(short RoomPoint, short OpenPoint, short Room);

/// <summary>A link between two interiors: <paramref name="PointA"/> of <paramref name="RoomA"/> to <paramref name="PointB"/> of <paramref name="RoomB"/>.</summary>
// orig: _gBBNavLink (8 bytes each: point A, point B, room A, room B), FindBspLinkNav_ (pathai.c)
public readonly record struct RoomLink(short PointA, short PointB, short RoomA, short RoomB);

/// <summary>The level's links between places, as the two crossings read them.</summary>
// orig: _BspLinkList, _gBTNavLink, _gBBNavLink; FindBspLinkNav_ and FindTerrLinkNav_ (pathai.c)
public sealed class NavLinks
{
    private const int Rooms = 17;

    /// <summary>The next-room table of every level kind, row by column (<c>BspLinkList[spoke][17][17]</c>).</summary>
    public sbyte[] Next { get; set; } = [];

    /// <summary>The links between interiors and the open, in file order (<c>gBTNavLink</c>).</summary>
    public IReadOnlyList<OpenLink> ToOpen { get; set; } = [];

    /// <summary>The links between interiors, in file order (<c>gBBNavLink</c>).</summary>
    public IReadOnlyList<RoomLink> BetweenRooms { get; set; } = [];

    /// <summary>The room a place's way leads to next; -1 the open terrain. Row 16 is the open terrain.</summary>
    public int NextRoom(int spoke, int from, int towards) => Next[spoke * Rooms * Rooms + from * Rooms + towards];
}
