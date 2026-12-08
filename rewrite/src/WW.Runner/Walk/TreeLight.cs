using WW.Core.Physics;

namespace WW.Runner.Walk;

/// <summary>
/// The light a tree is drawn with each frame: the software renderer, drawing a tile, sets each tree filed on it to minus
/// the mean of the tile's four corner lights (each plus the light adjustment), at least 1 and at most 31. A negative light is a fixed row (Part_Draw_): the
/// tree is not moved by its point light. Other objects keep the light their tile gave them as they were filed on it (Terrain_SetAmbient_).
/// </summary>
// orig: RenderTile_ (tnew.c); its corner lights (tile +6, +9, +12, +18, each plus g_tlightadj, as floats) summed, cut (_CHP) and shifted right by 2,
// C: then its loop over the tile's objects: an object of kind 1 (+108, a tree) takes that, through terrain_lightfade_ (nothing with per-pixel
// colouring), at least 1, at most 31, negated
// C: the 3D card's path divides the mean by 8 first (its corner lights are 8 times larger): not followed (the software path)
// C: the corner lights then hold the frame's dynamic lights (terlight_add_ before the tiles are drawn, terlight_cleanup_ after); ours are the level's own:
// the host lights the scene's lights itself (LightSources)
public static class TreeLight
{
    private const int Darkest = 1, Brightest = 31;

    /// <summary>The light (negative: a fixed row) of a tree on tile (<paramref name="x"/>, <paramref name="z"/>); 0 for a tree filed on no tile.</summary>
    /// <param name="tiles">The level's terrain: four corner lights a tile.</param>
    /// <param name="x">The tile's column (the tree's filed tile x; -1 when not filed).</param>
    /// <param name="z">The tile's row.</param>
    /// <param name="adjust">The light adjustment (g_tlightadj).</param>
    public static sbyte Of(TerrainTiles tiles, int x, int z, int adjust)
    {
        if (x < 0 || z < 0 || x >= tiles.Width || z >= tiles.Height || tiles.CornerLights.Length == 0)
        {
            return 0;
        }
        var at = 4 * ((z * tiles.Width) + x);
        var lights = tiles.CornerLights;
        var sum = (float)(lights[at] + adjust) + (float)(lights[at + 1] + adjust) + (float)(lights[at + 2] + adjust) + (float)(lights[at + 3] + adjust);
        var mean = (int)sum >> 2;
        return (sbyte)-Math.Clamp(mean, Darkest, Brightest);
    }
}
