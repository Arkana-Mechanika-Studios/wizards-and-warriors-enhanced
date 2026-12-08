namespace WW.Host.Common.Gpu;

/// <summary>
/// The original's distance fog, as its software renderer draws it (per-pixel colouring, on in the shipped game: <c>g_PixColor_ACTIVE</c> is 1 and only the 3D card's
/// start turns it off). After the world view is drawn, every pixel with a depth is taken toward the fade colour through one of 16 colour tables: none up to the
/// light's full distance (<c>gLightFullOff</c>), table t = 16 x (depth - full) / (fade - full) between, table 15 past the fade distance (<c>gLightFadeOff</c>);
/// table t mixes in (t + 1) / 16 of the fade percent (<c>gSkyColorPerc</c> / 255). So by day (128) the farthest world keeps half its colour, by night (255) none.
/// The sky, the band and the horizon trees have no depth: no fog. The depth is the camera's (along its forward), not the distance. The GPU's world shader
/// (world.hlsl, FogAmount) does the same sum.
/// </summary>
// orig: Pix_SetPixZTable_, Pix_ChangePixTables_, Pix_NormalChanges_, Pix_MixRGB_ (pixcolor.c)
// orig: D6ProcessSpoke_ (d6spoke.c); its Pix_ChangePixTables_ call each frame with gFadeColor, gSkyColorPerc, gLightFadeOff, gLightFullOff
// C: the depth comes from the 16-bit 1 / z buffer (65,536 steps): ours takes the depth whole. The tables are built a quarter a frame after a change (the new
// colour reaches them within 64 frames): FogTables
public static class PixelFog
{
    /// <summary>The colour tables.</summary>
    public const int Tables = 16;

    /// <summary>
    /// How much of the fade colour a pixel at <paramref name="depth"/> takes, 0 to <paramref name="percent"/> / 255: none at or before <paramref name="full"/>, the
    /// whole percent at or past <paramref name="fade"/>, in 16 steps between.
    /// </summary>
    /// <param name="depth">The pixel's depth from the eye along the camera's forward, in world units.</param>
    /// <param name="full">Where the fog starts (<c>gLightFullOff</c>).</param>
    /// <param name="fade">Where it is whole (<c>gLightFadeOff</c>).</param>
    /// <param name="percent">The fade percent, 0 to 255 (<c>gSkyColorPerc</c>).</param>
    // orig: Pix_SetPixZTable_ (pixcolor.c); the table of a depth
    // orig: Pix_NormalChanges_ (pixcolor.c); table t's share, (t + 1) * perc / 255 / 16
    public static float Amount(float depth, float full, float fade, int percent)
    {
        if (depth <= full)
        {
            return 0f;
        }
        var table = Tables - 1;
        if (depth < fade)
        {
            table = Math.Min((int)((depth - full) / (fade - full) * Tables), Tables - 1);
        }
        return (table + 1) * (percent / 255f) / Tables;
    }
}
