namespace WW.Core.SpellAnimation;

/// <summary>The kind of a plasma bitmap's hot spots (+0x48).</summary>
// orig: CreatePlasmaBitmap_ (spelleff.c); its type argument, as the original behaves
public enum PlasmaKind
{
    /// <summary>Smoke (the plasma effect's, kind 47).</summary>
    Smoke = 0,

    /// <summary>Blood: its hot spots are added again every tick.</summary>
    Blood = 1,
}

/// <summary>
/// One plasma bitmap of <c>g_plasma_bitmaps[32]</c> (76 bytes): the rule half of it, with its pixels (+0x0C). The palette (+0x10) and texture (+0x18) are
/// presentation's.
/// </summary>
// orig: _g_plasma_bitmaps (spelleff.c); the record
// orig: InitPlasma_, CreatePlasmaBitmap_, Plasma_Animate_ (spelleff.c); read it
public sealed class PlasmaBitmap
{
    /// <summary>The number of bitmaps.</summary>
    public const int Count = 32;

    /// <summary>In use (the byte at +0).</summary>
    public bool InUse;

    /// <summary>Its width in pixels (+4); <c>InitPlasma_</c> makes every bitmap 32 by 32.</summary>
    public int Width = 32;

    /// <summary>Its height in pixels (+8).</summary>
    public int Height = 32;

    /// <summary>How far the plasma rises per filter step, over the width (+0x3C).</summary>
    public float Rise;

    /// <summary>The word at +0x40 (10 from <c>InitPlasma_</c> and the plasma effect): read by the hot spots only.</summary>
    public int Spread = 10;

    /// <summary>Its time left in milliseconds (+0x44); below 0 it ends.</summary>
    public int TimeLeftMs;

    /// <summary>Its hot spots' kind (+0x48).</summary>
    public PlasmaKind Kind;

    /// <summary>The pixels (+0x0C), a row after the other, then a spare byte the filter reads past the last row (see <see cref="PlasmaPixels.Filter"/>).</summary>
    public byte[] Pixels = new byte[32 * 32 + 1];
}

/// <summary>
/// The plasma (effect kind 47): a bitmap of smoke that is filtered every tick of 100 ms. Each step the filter reports, the effect rises (and so the place
/// where its spell lands at its end); when the bitmap's time runs out the effect ends.
/// </summary>
// orig: CreatePlasmaBitmap_, Plasma_Animate_ (spelleff.c); as the original behaves; tests: WW.FunctionTests VmAdaptersE
public sealed class PlasmaEffects(EffectTable effects, IEffectPoolSeams seams)
{
    // orig: Plasma_Animate_ (spelleff.c); the rise's two factors
    private const double RiseShare = 0.35, RiseScale = 7.0;

    /// <summary>A free bitmap takes a kind, a rise, a spread and a time, and gets its hot spots: its number, or -1 when all 32 are in use.</summary>
    // orig: CreatePlasmaBitmap_ (spelleff.c); as the original behaves. Its clearing of the pixels and its palette are presentation's
    // C: a kind other than smoke or blood gets no hot spots
    // orig: memset_ (clears the pixels first)
    public int Create(PlasmaKind kind, float rise, int spread, int timeMs)
    {
        var slot = Array.FindIndex(effects.Plasmas, p => !p.InUse);
        if (slot < 0)
        {
            return -1;
        }
        var p = effects.Plasmas[slot];
        p.InUse = true;
        p.Kind = kind;
        p.Rise = rise;
        p.Spread = spread;
        p.TimeLeftMs = timeMs;
        Array.Clear(p.Pixels, 0, p.Pixels.Length - 1);   // the 1,024 pixels, not the spare byte
        switch (kind)
        {
            case PlasmaKind.Smoke:
                PlasmaPixels.AddSmoke(p, seams.CrtRandom);
                break;
            case PlasmaKind.Blood:
                PlasmaPixels.AddBlood(p, seams.CrtRandom);
                break;
        }
        return slot;
    }

    /// <summary>
    /// The plasma's animate half: for each tick of this frame its bitmap is filtered (a blood bitmap first gets new hot spots) and the effect rises when the
    /// filter reports; its time counts down by the frame and below 0 the effect and the bitmap end. A plasma without a bitmap ends at once.
    /// </summary>
    // orig: Plasma_Animate_ (spelleff.c); as the original behaves. Its copy of the bitmap to the card's texture (CC_CopyBMP2VTEX_) is presentation's
    // orig: memset_ (clears the last row each tick, whatever the filter reports)
    public void Animate(Effect e)
    {
        if (e.Extra < 0)
        {
            e.State = EffectState.Destroy;
            return;
        }
        var bitmap = effects.Plasmas[e.Extra];
        for (var tick = 0; tick < effects.FrameCount; tick++)
        {
            if (bitmap.Kind == PlasmaKind.Blood)
            {
                PlasmaPixels.AddBlood(bitmap, seams.CrtRandom);
            }
            var burns = PlasmaPixels.Filter(bitmap.Pixels, bitmap.Width, bitmap.Height);
            Array.Clear(bitmap.Pixels, (bitmap.Height - 1) * bitmap.Width, bitmap.Width);
            if (burns)
            {
                e.Position = e.Position with { Y = (float)(bitmap.Rise / (double)bitmap.Width * RiseShare * RiseScale + e.Position.Y) };
            }
        }
        bitmap.TimeLeftMs -= effects.FrameMs;
        if (bitmap.TimeLeftMs < 0)
        {
            e.State = EffectState.Destroy;
            bitmap.InUse = false;
        }
    }
}
