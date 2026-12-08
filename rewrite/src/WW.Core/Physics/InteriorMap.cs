namespace WW.Core.Physics;

/// <summary>A rectangle in world units on the ground plane: x and z.</summary>
/// <param name="MinX">Smallest x.</param>
/// <param name="MinZ">Smallest z.</param>
/// <param name="MaxX">Largest x.</param>
/// <param name="MaxZ">Largest z.</param>
// orig: Terrain_BSPLoad_ (terrain.c); what it writes at BSPFILE +0x118DC (bspfile.h unk_0118dc): four floats x0 z0 x1 z1
public readonly record struct WorldRect(float MinX, float MinZ, float MaxX, float MaxZ);

/// <summary>
/// One BSP placed in a level, as the interior lookups read it: its tile rectangle, its world box and its origin.
/// </summary>
/// <param name="Name">The BSP file's name without extension, as the level names it.</param>
/// <param name="Tiles">The tiles it claims (<c>bspBounds</c>).</param>
/// <param name="Box">Its footprint in world units with a two-tile margin (BSPFILE +0x118DC).</param>
/// <param name="Origin">Where the BSP's origin lies in the world (BSPFILE +0x118EC).</param>
/// <param name="OnTerrain">True for a building of the outdoor map (the loader's last argument): it is in the map's own list and in its tile BSP.</param>
// orig: Terrain_BSPLoad_ (terrain.c); what it writes to bspBounds and the BSPFILE besides loading the file
public sealed record PlacedInterior(string Name, TileRect Tiles, WorldRect Box, Vec3 Origin, bool OnTerrain)
{
    private const double TileSize = 1024.0;
    private const int BoxMargin = 2;

    /// <summary>The name the placeholder entry carries.</summary>
    public const string NullName = "BSPNULL.$$$";

    /// <summary>A placeholder entry: a name, an empty tile rectangle and no BSP file (so no box or origin). Dungeon spokes put one in front of their levels.</summary>
    // orig: Terrain_BSPNull_ (terrain.c); as the original behaves: bspBounds all 0, bspList's entry NULL, the name
    public static PlacedInterior Null() => new(NullName, default, default, default, false);

    /// <summary>
    /// The placement from the loader's arguments: the footprint's corner tile, its size in tiles, the tile the model's own origin lies on and its height,
    /// and an offset of the claimed rectangle.
    /// </summary>
    // orig: Terrain_BSPLoad_ (terrain.c); as the original behaves; tests: InteriorMapTests, ExeTablesTests
    // C: the tile values are ints; each world value is fild, fmul by the double 1024.0, fstp to a float (exact); the height is negated with fchs first, so 0 gives -0.0
    public static PlacedInterior Place(string name, int footprintX, int footprintZ, int tilesWide, int tilesHigh, int modelTileX, int modelHeightTiles, int modelTileZ,
        int offsetX, int offsetZ, bool onTerrain)
    {
        var west = footprintX + offsetX - modelTileX;
        var north = footprintZ + offsetZ - modelTileZ;
        return new PlacedInterior(
            name,
            new TileRect(west, north, west + tilesWide, north + tilesHigh),
            new WorldRect(
                (float)((footprintX - BoxMargin) * TileSize),
                (float)((footprintZ - BoxMargin) * TileSize),
                (float)((footprintX + tilesWide + BoxMargin) * TileSize),
                (float)((footprintZ + tilesHigh + BoxMargin) * TileSize)),
            new Vec3((float)((footprintX - modelTileX) * TileSize), (float)(-(double)modelHeightTiles * TileSize), (float)((footprintZ - modelTileZ) * TileSize)),
            onTerrain);
    }
}

/// <summary>
/// Which BSP of a level holds a point: the level's placed BSPs (the outdoor map's buildings first, then the rest) and the map's tile BSP. Static once the level is
/// loaded; the three lookups below are the original's.
/// </summary>
// orig: InBSPArea_ (collisio.c); what the lookups read: bspListN, bspBounds, gTerrain +0 width, +4 height, +0x20 list, +0x24 count, and the tile BSP
public sealed class InteriorMap
{
    private const double WorldToTile = 1.0 / 1024.0;   // the float 0x3A800000 the lookups read (see InBSPOnly_ below)

    /// <summary>The map's width in tiles (x).</summary>
    public int TilesWide { get; }

    /// <summary>The map's height in tiles (z).</summary>
    public int TilesHigh { get; }

    /// <summary>Every placed BSP by its number in the level's list.</summary>
    public IReadOnlyList<PlacedInterior> Interiors { get; }

    /// <summary>How many of <see cref="Interiors"/> are the map's buildings: they come first (the loader insists).</summary>
    public int TerrainCount { get; }

    /// <summary>The tile BSP over the map's buildings.</summary>
    public TileBsp Tiles { get; }

    /// <summary>Makes the map and its tile BSP. The map's buildings must come first in the list, as the loader requires.</summary>
    // orig: Terrain_BSPLoad_ (terrain.c), Terrain_LockLevel_ (terrain.c); the order check is the loader's D6Err_
    public InteriorMap(int tilesWide, int tilesHigh, IReadOnlyList<PlacedInterior> interiors)
    {
        TilesWide = tilesWide;
        TilesHigh = tilesHigh;
        Interiors = interiors;
        TerrainCount = interiors.TakeWhile(i => i.OnTerrain).Count();
        if (interiors.Skip(TerrainCount).Any(i => i.OnTerrain))
        {
            throw new ArgumentException("a building of the map after a BSP that is not on it", nameof(interiors));
        }
        Tiles = TileBsp.Build(tilesWide, tilesHigh, interiors.Take(TerrainCount).Select(i => i.Tiles).ToList());
    }

    /// <summary>The first BSP not on the map whose tile rectangle holds the point's tile, or -1.</summary>
    // orig: InBSPOnly_ (collisio.c); as the original behaves; tests: WorldMoveOracleTests, InteriorMapTests
    // C: x and z times the float 1/1024 (exact), each cut with __CHP and stored with fistp: NaN and out of range give 0x80000000, a point just west of 0 gives tile 0
    public int InteriorAt(Vec3 position)
    {
        var (x, z) = TileOf(position);
        for (var i = TerrainCount; i < Interiors.Count; i++)
        {
            if (Interiors[i].Tiles.Holds(x, z))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>The BSP holding a point: one not on the map by its rectangle, else the map's building by the tile BSP, else -1.</summary>
    // orig: InBSPArea_ (collisio.c); as the original behaves; tests: WorldMoveOracleTests, InteriorMapTests
    // C: the tile again as InBSPOnly_ makes it; off the map (x < 0, x >= width, z < 0, z >= height) is -1; the leaf's +0x10
    public int AreaAt(Vec3 position)
    {
        var area = InteriorAt(position);
        if (area != -1)
        {
            return area;
        }
        var (x, z) = TileOf(position);
        if (x < 0 || x >= TilesWide || z < 0 || z >= TilesHigh)
        {
            return -1;
        }
        return Tiles.Leaves[Tiles.LeafAt(x, z)].Interior;
    }

    /// <summary>The first of the map's buildings whose world box holds the point strictly inside, or -1; -1 too off the map or for NaN.</summary>
    // orig: InBSPBounds_ (collisio.c); as the original behaves; tests: WorldMoveOracleTests, InteriorMapTests
    // C: 0 > x, (float)(width << 10) <= x, the same for z: each fcomp then ja or jbe, so NaN is off; then x > x0, x < x1, z > z0, z < z1 with jbe, jae, jbe, jb
    public int TerrainInteriorAt(Vec3 position)
    {
        if (X87.Above(0, position.X) || X87.BelowOrEqual(TilesWide << TerrainTiles.TileShift, position.X)
            || X87.Above(0, position.Z) || X87.BelowOrEqual(TilesHigh << TerrainTiles.TileShift, position.Z))
        {
            return -1;
        }
        for (var i = 0; i < TerrainCount; i++)
        {
            var box = Interiors[i].Box;
            if (!X87.BelowOrEqual(position.X, box.MinX) && !X87.AboveOrEqual(position.X, box.MaxX)
                && !X87.BelowOrEqual(position.Z, box.MinZ) && X87.Below(position.Z, box.MaxZ))
            {
                return i;
            }
        }
        return -1;
    }

    // orig: InBSPOnly_ (collisio.c); the conversion both lookups make
    private static (int X, int Z) TileOf(Vec3 position) => (X87.Chop(position.X * WorldToTile), X87.Chop(position.Z * WorldToTile));
}
