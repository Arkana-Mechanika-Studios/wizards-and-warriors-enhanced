namespace WW.HostApi;

/// <summary>The shade tables a <see cref="SceneBitmap"/>'s colour indices are read through.</summary>
// orig: InitPlasma_ (spelleff.c); g_plasma_palettes[0] and [1], loaded from efxgfx/smoke.p16 and efxgfx/blood.p16
public enum SceneBitmapShades
{
    /// <summary>efxgfx/smoke.p16 (a smoke plasma's).</summary>
    Smoke = 0,

    /// <summary>efxgfx/blood.p16 (a blood plasma's).</summary>
    Blood = 1,
}

/// <summary>
/// A small picture whose pixels the game changes every frame (a plasma's bitmap: <c>g_plasma_bitmaps</c>), drawn by a sprite whose item is
/// <see cref="SceneSprite.Bitmap"/>: 32 by 32 colour indices, a row after the other, index 0 see-through. Presentation only: not part of the frame the game's rules know.
/// </summary>
// orig: InitPlasma_ (spelleff.c): every bitmap 32 by 32; Plasma_Draw_ (spelleff.c) draws one with drawSprite_
// new: carries a plasma's pixels of the frame to a host, with no game types
public unsafe struct SceneBitmap
{
    /// <summary>Its width and height in pixels.</summary>
    public const int Side = 32;

    /// <summary>The shade table its indices are read through.</summary>
    public SceneBitmapShades Shades;

    /// <summary>The colour indices, <see cref="Side"/> rows of <see cref="Side"/>.</summary>
    public fixed byte Pixels[Side * Side];
}
