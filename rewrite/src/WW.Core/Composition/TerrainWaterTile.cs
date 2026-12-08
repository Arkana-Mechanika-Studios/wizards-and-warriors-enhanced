using WW.Core.Physics;

namespace WW.Core.Composition;

/// <summary>
/// Whether a place on the outdoor map lies over a water tile, and that water's still level (its wave table's base): the bubbles' depth outdoors
/// (<c>BubbleSet_Create_</c>). Unlike <see cref="TerrainWater.IsUnderwater"/>, the surface does not wave.
/// </summary>
// orig: Terrain_IsWaterTile_ (terrain.c); from the original; tests: WW.FunctionTests Window10Adapters
public static class TerrainWaterTile
{
    private const int FirstSharedTable = 7;
    private const int SharedTable = 1;

    /// <summary>Whether the tile under <paramref name="at"/> holds water; <paramref name="surface"/> gets its base level, or 0 on a dry tile or off the map.</summary>
    // orig: Terrain_IsWaterTile_ (terrain.c)
    // C: x and z are chopped (__CHP) and shifted arithmetically, so a negative one is off the map; the surface is written 0 first; kinds 7 and above share table 1
    public static bool Test(TerrainWater water, Vec3 at, out float surface)
    {
        surface = 0f;
        var x = X87.Chop(at.X) >> TerrainTiles.TileShift;
        var z = X87.Chop(at.Z) >> TerrainTiles.TileShift;
        if (x < 0 || x >= water.Width || z < 0 || z >= water.Height)
        {
            return false;
        }
        int kind = water.Water[water.Width * z + x];
        if (kind == 0)
        {
            return false;
        }
        surface = water.Tables[kind < FirstSharedTable ? kind : SharedTable].Base;
        return true;
    }
}
