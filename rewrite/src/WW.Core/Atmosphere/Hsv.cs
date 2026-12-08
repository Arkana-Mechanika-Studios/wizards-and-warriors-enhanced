namespace WW.Core.Atmosphere;

/// <summary>A colour as hue (degrees 0 to 360, -1 for a grey), saturation and value (0 to 1), as the original's palette code keeps it (PMHSV).</summary>
/// <param name="H">Hue in degrees, or <see cref="Hsv.Undefined"/>.</param>
/// <param name="S">Saturation, 0 to 1.</param>
/// <param name="V">Value, 0 to 1.</param>
// orig: RGB_to_HSV_ (palmap.c) writes it; HSV_to_RGB_ (palmap.c) reads it
public readonly record struct HsvColor(float H, float S, float V);

/// <summary>
/// The original's conversions between 8-bit RGB and <see cref="HsvColor"/> (Foley and van Dam's), with its floats: every value stored where the original stores a float,
/// the rest in doubles (the game's 53-bit x87 precision).
/// </summary>
// orig: RGB_to_HSV_ (palmap.c), HSV_to_RGB_ (palmap.c); as the original behaves; tests: SkyAdapters (function tests)
public static class Hsv
{
    /// <summary>The hue of a grey.</summary>
    public const float Undefined = -1f;

    private const float OneOver255 = 1f / 255f;         // the original multiplies by it where the C divides by 255
    private const float OneOver60 = 1f / 60f;           // the original multiplies by it where the C divides by 60
    private const float FullTurn = 360f;
    private const float Sixty = 60f;
    private const float Channel = 255f;

    /// <summary>The colour (<paramref name="r"/>, <paramref name="g"/>, <paramref name="b"/>) as hue, saturation and value.</summary>
    // orig: RGB_to_HSV_ (palmap.c); Maximum_ and Minimum_ inlined with the channels in the order r, b, g
    public static HsvColor FromRgb(byte r, byte g, byte b)
    {
        var red = (float)(r * (double)OneOver255);
        var green = (float)(g * (double)OneOver255);
        var blue = (float)(b * (double)OneOver255);
        var max = red > blue && red > green ? red : blue > green ? blue : green;
        var min = red < blue && red < green ? red : blue < green ? blue : green;
        var s = max != 0 ? (float)((max - (double)min) / max) : 0f;
        if (s == 0)
        {
            return new HsvColor(Undefined, s, max);
        }
        var delta = (float)(max - (double)min);
        var h = 0f;                                     // the original leaves the old hue when no channel equals the maximum, which cannot happen
        if (red == max)
        {
            h = (float)((green - (double)blue) / delta);
        }
        else if (green == max)
        {
            h = (float)(((blue - (double)red) / delta) + 2.0);
        }
        else if (blue == max)
        {
            h = (float)(((red - (double)green) / delta) + 4.0);
        }
        h = (float)(h * (double)Sixty);
        if (h < 0)
        {
            h = (float)(h + (double)FullTurn);
        }
        return new HsvColor(h, s, max);
    }

    /// <summary>The colour as 8-bit red, green and blue, each channel truncated.</summary>
    // orig: HSV_to_RGB_ (palmap.c)
    // a saturation of 0 with a hue other than -1, and a sector past 5, leave the channels unset in the original (here 0): neither
    // can come from FromRgb or from CreateFadeColor_
    public static (byte R, byte G, byte B) ToRgb(HsvColor colour)
    {
        float r = 0f, g = 0f, b = 0f;
        var (h, s, v) = colour;
        if (s == 0)
        {
            if (h == Undefined)
            {
                (r, g, b) = (v, v, v);
            }
        }
        else
        {
            if (h == FullTurn)
            {
                h = 0;
            }
            var sector = h * (double)OneOver60;         // kept on the x87 stack; the original stores h = (float)sector and goes on with the unrounded value
            var i = (float)(int)sector;                 // chopped (__CHP), stored as a float
            var f = sector - i;
            var p = (float)((1.0 - s) * v);
            var q = (float)(v * (1.0 - (s * f)));
            var t = (float)(v * (1.0 - (s * (1.0 - f))));
            (r, g, b) = i switch
            {
                0f => (v, t, p),
                1f => (q, v, p),
                2f => (p, v, t),
                3f => (p, q, v),
                4f => (t, p, v),
                5f => (v, p, q),
                _ => (r, g, b),
            };
        }
        return (Chop(r), Chop(g), Chop(b));
    }

    // a channel times 255, truncated (__CHP, fistp), its low byte kept
    private static byte Chop(float channel) => (byte)(int)(channel * (double)Channel);
}
