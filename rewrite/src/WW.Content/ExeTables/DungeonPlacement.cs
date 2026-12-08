using WW.Core;
using WW.Core.Physics;

namespace WW.Content.ExeTables;

/// <summary>
/// Where one dungeon level (a BSP file) sits in its spoke's world. The numbers are the arguments of the original's
/// <c>Terrain_BSPLoad_</c> call for it; the dungeon spokes have no terrain, so the game hard-codes them.
/// </summary>
/// <param name="Spoke">Spoke number (the world is split into spokes 0..12; terrain spokes 0, 3 and 11 have no entries here).</param>
/// <param name="BspName">The level's file name without extension (CRYPTA, MINESC ...).</param>
/// <param name="FootprintTileX">West edge of the footprint, in terrain tiles.</param>
/// <param name="FootprintTileY">North edge of the footprint, in terrain tiles.</param>
/// <param name="FootprintTilesWide">Footprint width in tiles.</param>
/// <param name="FootprintTilesHigh">Footprint depth in tiles.</param>
/// <param name="ModelTileX">The tile the model's own origin lies on, x (subtracted from <see cref="FootprintTileX"/> to place the model).</param>
/// <param name="ModelHeightTiles">Height of the model's origin above the ground, in tiles.</param>
/// <param name="ModelTileY">The tile the model's own origin lies on, y.</param>
/// <param name="BoundsOffsetX">Extra x offset of the streaming footprint (UNCERTAIN: the original only adds it).</param>
/// <param name="BoundsOffsetY">Extra y offset of the streaming footprint.</param>
/// <param name="Streamed">True when the level is completed lazily as the party nears it; false = loaded at once (every dungeon entry).</param>
// orig: Terrain_BSPLoad_ (terrain.c); parameter names from the readable version, UNCERTAIN for the two bounds offsets
public sealed record DungeonPlacement(
    int Spoke,
    string BspName,
    int FootprintTileX,
    int FootprintTileY,
    int FootprintTilesWide,
    int FootprintTilesHigh,
    int ModelTileX,
    int ModelHeightTiles,
    int ModelTileY,
    int BoundsOffsetX,
    int BoundsOffsetY,
    bool Streamed)
{
    /// <summary>World units per terrain tile.</summary>
    public const float TileSize = TerrainTiles.TileSize;

    /// <summary>What the loader makes of these arguments: the claimed tiles, the world box and the origin.</summary>
    // orig: Terrain_BSPLoad_ (terrain.c); PlacedInterior.Place
    public PlacedInterior ToPlacedInterior() => PlacedInterior.Place(BspName, FootprintTileX, FootprintTileY, FootprintTilesWide, FootprintTilesHigh,
        ModelTileX, ModelHeightTiles, ModelTileY, BoundsOffsetX, BoundsOffsetY, Streamed);

    /// <summary>The level's origin in world units: x, minus the height, z (the .bsp file itself has no world position).</summary>
    // orig: Terrain_BSPLoad_ (terrain.c) bsp->origin
    public Vec3 WorldOrigin => ToPlacedInterior().Origin;

    /// <summary>The streaming footprint in tiles: west, north, east, south edges.</summary>
    // orig: Terrain_BSPLoad_ (terrain.c) bspBounds
    public (int West, int North, int East, int South) StreamingBounds
    {
        get
        {
            var t = ToPlacedInterior().Tiles;
            return (t.West, t.North, t.East, t.South);
        }
    }
}
