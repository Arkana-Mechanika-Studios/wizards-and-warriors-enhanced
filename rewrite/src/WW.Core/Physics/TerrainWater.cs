using WW.Core.Collision;

namespace WW.Core.Physics;

/// <summary>How one kind of water moves: its rest height, how high it waves and how fast along x and z.</summary>
/// <param name="Base">The surface's height at rest.</param>
/// <param name="Amplitude">What the sum of a sine and a cosine is multiplied by.</param>
/// <param name="SpeedX">How fast the wave phase runs along x.</param>
/// <param name="SpeedZ">How fast it runs along z.</param>
// orig: Terrain_IsUnderwater_ (terrain.c)
// orig: _gWaterTables; its 16-byte entries
// +0 and +4 integers, +8 and +12 floats, as the original behaves
public readonly record struct WaveTable(int Base, int Amplitude, float SpeedX, float SpeedZ);

/// <summary>
/// The outdoor map's water: which tiles hold it and how its surface waves. Static level data and tables (the oracle records them once per level; the sine and
/// cosine tables are the game's own, which it builds with the FPU at start-up), and one input that changes every frame, the wave phase.
/// </summary>
/// <param name="Width">Tiles across (x), as <see cref="TerrainTiles"/>.</param>
/// <param name="Height">Tiles down (z).</param>
/// <param name="Water">Tile byte +24, row-major: 0 is dry, otherwise the kind of water; bit 0 says the tile's corner waves.</param>
/// <param name="Tables">The wave tables, by kind of water.</param>
/// <param name="Sine">_gSin, 1024 steps of a turn.</param>
/// <param name="Cosine">_gCos.</param>
// orig: Terrain_IsUnderwater_ (terrain.c); what it reads of the map (width +0, height +4, tiles +8, 28 bytes each) and of the tables
public sealed record TerrainWater(int Width, int Height, byte[] Water, WaveTable[] Tables, float[] Sine, float[] Cosine)
{
    private const int AngleMask = 0x3FF;
    private const int WaveCoordinateShift = 4;
    private const int FirstSharedTable = 7;
    private const int SharedTable = 1;
    private const int FirstTriangleReach = 512;

    /// <summary>
    /// Whether a point is below the water surface of its tile; <paramref name="surface"/> gets the surface's height there, or 0 on a dry tile or off the map.
    /// The surface is the plane through three of the tile's four corners, each waving at its place and the phase.
    /// </summary>
    // orig: Terrain_IsUnderwater_ (terrain.c); checked against the original; tests: WorldMoveOracleTests
    // C: the surface is written 0 before anything else; x and z are cut with __CHP and shifted arithmetically, so a negative one is off the map
    // DIVERGENCE(undefined-memory): on the map's first and last rows the neighbour reads fall outside the tile array and read whatever lies there; here they are dry
    public bool IsUnderwater(Vec3 point, int wavePhase, out float surface)
    {
        surface = 0f;
        var x = X87.Chop(point.X) >> TerrainTiles.TileShift;
        var z = X87.Chop(point.Z) >> TerrainTiles.TileShift;
        if (x < 0 || x >= Width || z < 0 || z >= Height)
        {
            return false;
        }
        var here = WaterAt(x, z);
        if (here == 0)
        {
            return false;
        }
        var ahead = WaterAt(x, z + 1);
        var right = WaterAt(x + 1, z);
        // the corners in the original's order: (x, z + 1), (x + 1, z + 1), (x + 1, z), (x, z)
        bool[] waves = [(ahead & 1) != 0, (WaterAt(x + 1, z + 1) & 1) != 0, (right & 1) != 0, (here & 1) != 0];
        var table = Tables[here >= FirstSharedTable ? SharedTable : here];
        // a corner waves only where every tile that meets there holds water
        if (WaterAt(x - 1, z) == 0)
        {
            waves[3] = waves[0] = false;
        }
        if (WaterAt(x, z - 1) == 0)
        {
            waves[3] = waves[2] = false;
        }
        if (WaterAt(x - 1, z - 1) == 0)
        {
            waves[3] = false;
        }
        if (WaterAt(x + 1, z - 1) == 0)
        {
            waves[2] = false;
        }
        if (WaterAt(x - 1, z + 1) == 0)
        {
            waves[0] = false;
        }
        if (ahead == 0)
        {
            waves[1] = waves[0] = false;
        }
        if (right == 0)
        {
            waves[2] = waves[1] = false;
        }

        float x0 = x << TerrainTiles.TileShift, z0 = z << TerrainTiles.TileShift, x1 = (x << TerrainTiles.TileShift) + TerrainTiles.TileSize, z1 = (z << TerrainTiles.TileShift) + TerrainTiles.TileSize;
        Vec3[] corners = [new(x0, 0f, z1), new(x1, 0f, z1), new(x1, 0f, z0), new(x0, 0f, z0)];
        for (var i = 0; i < corners.Length; i++)
        {
            corners[i] = corners[i] with { Y = waves[i] ? WaveHeight(table, wavePhase, corners[i]) : table.Base };
        }
        // C: the sum of the whole x and z, in world units: only near the map's corner does it pick the first triangle
        var plane = CornerPlane(corners, unchecked(X87.Chop(point.X) + X87.Chop(point.Z)) <= FirstTriangleReach);
        surface = (float)(((plane.Distance - (double)point.X * plane.Normal.X) - (double)point.Z * plane.Normal.Z) / plane.Normal.Y);
        // C: fcomp, jae: a NaN side is under
        return X87.Below(VectorMath.Dot(point, plane.Normal), plane.Distance);
    }

    /// <summary>The water byte of a tile by its row-major place, as the original indexes it: one past a row's end is the next row's first.</summary>
    // orig: Terrain_XYToTile_ (terrain.c); the tile's byte +0x18, as the original behaves
    // UNCERTAIN: past the table's end the original reads whatever lies there; 0 here
    public byte WaterAt(int x, int z)
    {
        var index = (long)z * Width + x;
        return index >= 0 && index < Water.Length ? Water[index] : (byte)0;
    }

    // orig: Terrain_IsUnderwater_ (terrain.c); one pass of its corner loop, as the original behaves
    // C: the indices are whole x and z shifted by 4 plus the cut products of the phase and a speed; the sum of sine and cosine is scaled and raised unrounded
    private float WaveHeight(WaveTable table, int wavePhase, Vec3 corner)
    {
        var along = ((X87.Chop(corner.X) >> WaveCoordinateShift) + X87.Chop((double)wavePhase * table.SpeedX)) & AngleMask;
        var across = ((X87.Chop(corner.Z) >> WaveCoordinateShift) + X87.Chop((double)wavePhase * table.SpeedZ)) & AngleMask;
        return (float)(((double)Sine[along] + Cosine[across]) * table.Amplitude + table.Base);
    }

    /// <summary>The plane through three corners of the tile: corners 3, 2 and 0 for the first triangle, 1, 0 and 2 for the second.</summary>
    // orig: CalcPlane_ (terrain.c); checked against the original; tests: WorldMoveOracleTests
    // C: both edges start at the third corner named; Vec3_CrossProduct_ (the same products as CrossProduct_), Vec3_Normalize_, Vec3_DotProduct_
    private static HullPlane CornerPlane(Vec3[] corners, bool firstTriangle)
    {
        var (a, b, origin) = firstTriangle ? (3, 0, 2) : (1, 2, 0);
        var normal = VectorMath.NormalizedByInverse(VectorMath.Cross(VectorMath.Delta(corners[origin], corners[a]), VectorMath.Delta(corners[origin], corners[b])));
        return new HullPlane(normal, (float)VectorMath.Dot(corners[origin], normal));
    }
}
