namespace WW.Host.Common;

/// <summary>
/// The light level a model's sprite is drawn with in the software renderer: the object's light faded by the sprite's depth, from full light at the fade's start
/// to none at its end, cut to a whole level of 0 to 31. A full-light object is 31; an object's negative light is its own level, not faded.
/// </summary>
// new: holds SetWorldFadeOff_ and terrain_lightfade_ (wlight.c) and the light level of Part_DrawSprite_ (model.c); tests: the function tests (Faith3Adapters)
public static class SpriteLight
{
    /// <summary>The brightest level.</summary>
    public const int Brightest = 31;

    /// <summary>The fade's start and slope from the distance where it ends and the distance where it starts (<c>g_terrainoffset</c>, <c>g_terrainfadeoff</c>).</summary>
    // orig: SetWorldFadeOff_ (wlight.c); the slope 1 / (farthest - nearest) in double, stored as a float
    public static (float Start, float Slope) Fade(float farthest, float nearest) => (nearest, (float)(1.0 / ((double)farthest - nearest)));

    /// <summary>A light faded by a distance: times 1 less the slope times how far past the start it is (nothing before the start).</summary>
    // orig: terrain_lightfade_ (wlight.c)
    // C: with per-pixel colouring (g_PixColor_ACTIVE) the light is kept; the distance less the start is stored as a float; fcomp, jbe: a NaN stays
    public static float Faded(float light, float distance, float start, float slope, bool perPixel = false)
    {
        if (perPixel)
        {
            return light;
        }
        var past = (float)((double)distance - start);
        if (0f > past)
        {
            past = 0f;
        }
        return (float)((1.0 - ((double)slope * past)) * light);
    }

    /// <summary>
    /// The sprite's level: 31 for a full-light object; the negated light for a negative light; else the light plus the light adjustment, faded by the depth,
    /// chopped, its low byte kept within 0 to 31.
    /// </summary>
    // orig: Part_DrawSprite_ (model.c); its light level
    // C: the negated light is a byte (-128 stays -128, unclamped); the faded light is chopped to an int (__CHP, fistp) and only its low byte read, as signed
    public static int Level(sbyte light, int adjust, bool fullLight, float depth, float start, float slope, bool perPixel = false)
    {
        if (fullLight)
        {
            return Brightest;
        }
        if (light < 0)
        {
            return unchecked((sbyte)-light);
        }
        var faded = unchecked((sbyte)Chop(Faded(adjust + light, depth, start, slope, perPixel)));
        return Math.Clamp((int)faded, 0, Brightest);
    }

    // __CHP then fistp dword: the value cut toward zero; NaN and out of range give the integer indefinite (0x80000000)
    private static int Chop(double value) => double.IsNaN(value) || Math.Truncate(value) is < int.MinValue or > int.MaxValue ? int.MinValue : (int)Math.Truncate(value);
}
