namespace WW.Core.Physics;

/// <summary>
/// The outdoor map as the movement rules read it: per tile the wall flags, the ground height and the two triangle planes the loader builds. Static level data:
/// the planes come from <c>Terrain_CalcPagePlanes_</c> at load time, which is not ported, so the oracle records them (stateful-chain.md, second round).
/// </summary>
/// <param name="Width">Tiles across (x).</param>
/// <param name="Height">Tiles down (z).</param>
/// <param name="WallFlags">Tile byte +26, row-major: which walls stand on it; bits 2 and 8 also say which way its diagonal runs.</param>
/// <param name="Heights">Tile word +2, row-major: the ground height the wall tests use.</param>
/// <param name="Planes">Ten floats per tile, row-major: two planes (a, b, c, d and an unused fifth float), the first triangle's then the second's.</param>
// orig: Terrain_AdjustBase_ (terrain.c); what it reads of the map: width +0, height +4, tiles +8 (28 bytes each), planes +0x48 (40 bytes each)
public sealed record TerrainTiles(int Width, int Height, byte[] WallFlags, short[] Heights, float[] Planes)
{
    /// <summary>One side of a tile in world units.</summary>
    public const int TileSize = 1024;

    /// <summary>A world coordinate shifted right by this is its tile's column or row (<see cref="TileSize"/> is 1 &lt;&lt; 10).</summary>
    public const int TileShift = 10;

    /// <summary>Four corner light bytes per tile, row-major (tile bytes +6, +9, +12, +18: what <c>Terrain_SetAmbient_</c> adds); empty when not given.</summary>
    // orig: Terrain_SetAmbient_ (terrain.c); TILE light[0], light[3], light[6], light[12]
    public byte[] CornerLights { get; init; } = [];

    /// <summary>Tile byte +27 per tile, row-major: 1 where the tile has a texture (not void); empty when not given (the room test reads it).</summary>
    // orig: Terrain_LoadPage_ (terrain.c); its byte +27, set to the texture index's being non-zero
    public byte[] Textured { get; init; } = [];

    private const int FloatsPerTile = 10;
    private const int FloatsPerPlane = 5;
    private const byte DiagonalOtherWay = 0x02 | 0x08;

    /// <summary>
    /// Stands a point on the ground: with <paramref name="force"/> it takes the ground's height, otherwise only when it is below it. Null when the point is off the
    /// map: the original then leaves <c>tadjb_value</c> as it was. Otherwise whether the height was set.
    /// </summary>
    // orig: Terrain_AdjustBase_ (terrain.c); checked against the original; tests: WorldMoveOracleTests
    // C: x and z are cut with __CHP and shifted arithmetically, so a negative x stays negative and is off the map
    public bool? AdjustBase(ref Vec3 point, bool force)
    {
        var x = X87.Chop(point.X) >> TileShift;
        var z = X87.Chop(point.Z) >> TileShift;
        if (x < 0 || z < 0 || x >= Width || z >= Height)
        {
            return null;
        }
        var tile = z * Width + x;
        var plane = tile * FloatsPerTile;
        double across, down;
        if ((WallFlags[tile] & DiagonalOtherWay) != 0)
        {
            across = (float)((double)point.X - (x << TileShift));
            down = (float)((double)point.Z - (z << TileShift));
        }
        else
        {
            across = (float)X87.Abs((double)point.X - ((x + 1) << TileShift));
            down = (float)((double)point.Z - (z << TileShift));
        }
        // C: fcomp, jbe: only a strictly larger z offset takes the second triangle
        if (X87.Above(down, across))
        {
            plane += FloatsPerPlane;
        }
        // C: the whole expression stays in the register; only the result is stored
        var ground = (float)(((double)Planes[plane + 3] - (double)Planes[plane] * point.X - (double)Planes[plane + 2] * point.Z) / Planes[plane + 1]);
        // C: fcomp, jae skips the set: a NaN height is set
        if (!force && X87.AboveOrEqual(point.Y, ground))
        {
            return false;
        }
        point = point with { Y = ground };
        return true;
    }

    /// <summary>Keeps a point on the map, x and z alike, by the map's width: the original uses the width for both.</summary>
    // orig: collide_seg2world_ (collide.c); its clamp before Terrain_AdjustBase_, as the original behaves
    // C: fldz, fcomp, jbe: a NaN is not below zero; then fild, fcomp, ja: a NaN is not inside, and takes the last unit
    public Vec3 KeepOnMap(Vec3 point)
    {
        var limit = Width << TileShift;
        return point with { X = KeepOnMap(point.X, limit), Z = KeepOnMap(point.Z, limit) };
    }

    /// <summary>
    /// Whether a place outside the interiors stands on a tile with a wall or tree (its byte +26 set). A place in an interior, or in an interior's map rectangle,
    /// meets none; a tile off the map counts as none.
    /// </summary>
    // orig: SM_TreeWall_Collide_ (smcoll.c); as the original behaves: InBSPArea_, then InBSPBounds_, then Terrain_XYToTile_ (terrain.c)
    // of x and z chopped and shifted right by 10, and the tile's byte +0x1A
    // C: off the map the original reads next to the map's tiles; those bytes are never set as walls
    public static bool TreeWallHit(ILevelAreas areas, TerrainTiles? tiles, Vec3 at)
    {
        if (areas.AreaOrBoundsAt(at) != -1 || tiles is null)
        {
            return false;
        }
        var x = X87.Chop(at.X) >> TileShift;
        var z = X87.Chop(at.Z) >> TileShift;
        return x >= 0 && z >= 0 && x < tiles.Width && z < tiles.Height && tiles.WallFlags[z * tiles.Width + x] != 0;
    }

    private static float KeepOnMap(float value, int limit)
    {
        if (X87.Above(0.0, value))
        {
            return 0f;
        }
        return X87.Above(limit, value) ? value : limit - 1;
    }
}
