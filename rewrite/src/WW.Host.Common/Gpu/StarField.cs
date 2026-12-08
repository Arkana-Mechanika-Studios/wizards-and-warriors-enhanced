using System.Numerics;
using WW.HostApi;

namespace WW.Host.Common.Gpu;

/// <summary>
/// The night's stars as the original's stars.c makes and draws them. 1,024 stars, each a direction made of two angles
/// of 1,024ths of a turn (<c>RandomSphericalVector_</c>: x = cos a cos b, y = cos a sin b, z = sin a, the y axis up) and a light index of 0 to 31. Each frame
/// every star in front of the camera is projected and set as one pixel of the original's 374-row view, above the star clip (the band's top), in the colour
/// <c>starRGB[light + Random_(4)]</c> (at most 31) of a 32-step gradient from the sky's colour to the sky's colour taken toward white by the stars' brightness
/// (<c>StarsSetColors_</c>, <c>gStarBrite</c>: 0 by day, 1 by night). The sky shader (sky.hlsl, StarsOver) draws them from <see cref="Map"/>: a map of the
/// sky by longitude and latitude (the y axis its pole) whose texel holds a star's place inside it, its light index and a mark.
/// </summary>
// orig: StarsCreate_, RandomSphericalVector_, StarsDraw_, StarsSetColors_ (stars.c)
// new: the stars' angles and lights come from our own generator (seed 1): the original's come from its clock-seeded Random_ and the CRT's rand, so each of its
// runs has other stars; the walk's own draws are made and dropped in Weather.Init, as the original's Random_ count needs
public static class StarField
{
    /// <summary>The stars (_starLoca's entries).</summary>
    public const int Stars = 1024;

    /// <summary>The colours of the stars' gradient (starNumRGB).</summary>
    public const int Colours = 32;

    /// <summary>The map's width (longitude) and height (latitude) in texels.</summary>
    public const int MapWidth = 1024, MapHeight = 512;

    private const int Turn = 1024;                 // the sine table's steps a whole turn (gSin, gCos)

    /// <summary>A star's direction from its two angles in 1,024ths of a turn.</summary>
    // orig: RandomSphericalVector_ (stars.c); gCos[a] * gCos[b], gCos[a] * gSin[b], gSin[a]
    // C: the radius 1.024e10 left out: the camera's place does not move a star
    public static Vector3 Direction(int a, int b)
    {
        var (ta, tb) = (a * MathF.Tau / Turn, b * MathF.Tau / Turn);
        return new Vector3(MathF.Cos(ta) * MathF.Cos(tb), MathF.Cos(ta) * MathF.Sin(tb), MathF.Sin(ta));
    }

    /// <summary>The stars: each one's direction and light index.</summary>
    // orig: StarsCreate_ (stars.c); a star's two angles (Random_(1024) twice) and its light (rand % starNumRGB)
    public static IReadOnlyList<(Vector3 Direction, int Light)> Make(int seed = 1)
    {
        var random = new Random(seed);
        var stars = new (Vector3, int)[Stars];
        for (var i = 0; i < Stars; i++)
        {
            var (a, b) = (random.Next(Turn), random.Next(Turn));
            stars[i] = (Direction(a, b), random.Next(Colours));
        }
        return stars;
    }

    /// <summary>
    /// The stars as an RGBA map of the sky (<see cref="MapWidth"/> x <see cref="MapHeight"/>, longitude atan2(z, x) across from 0, latitude from +90 degrees
    /// down): a star's texel holds its place inside the texel (red across, green down, 0 to 255), its light index (blue) and alpha 255. A star whose texel is
    /// taken already is left out (<paramref name="lost"/>: about one in 1,024).
    /// </summary>
    // new: the original projects every star each frame (StarsDraw_); the shader finds the stars near a pixel's ray in this map instead
    public static byte[] Map(IReadOnlyList<(Vector3 Direction, int Light)> stars, out int lost)
    {
        var rgba = new byte[MapWidth * MapHeight * 4];
        lost = 0;
        foreach (var (direction, light) in stars)
        {
            var (u, v) = MapPlace(direction);
            var (x, y) = ((int)u, Math.Min((int)v, MapHeight - 1));
            var at = ((y * MapWidth) + (x % MapWidth)) * 4;
            if (rgba[at + 3] != 0)
            {
                lost++;
                continue;
            }
            (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = (Inside(u - x), Inside(v - y), (byte)light, 255);
        }
        return rgba;
    }

    // a place inside a texel, 0 to 1, as 256ths (the shader reads the 256th's middle back)
    private static byte Inside(float fraction) => (byte)Math.Min((int)(fraction * 256), 255);

    /// <summary>Where a direction lies on the map, in texels: across by longitude, down by latitude.</summary>
    public static (float U, float V) MapPlace(Vector3 direction)
    {
        var d = Vector3.Normalize(direction);
        var longitude = MathF.Atan2(d.Z, d.X);
        longitude += longitude < 0 ? MathF.Tau : 0;
        var latitude = MathF.Asin(Math.Clamp(d.Y, -1f, 1f));
        return (Math.Min(longitude / MathF.Tau * MapWidth, MapWidth - 0.001f), Math.Clamp(((MathF.PI / 2) - latitude) / MathF.PI * MapHeight, 0f, MapHeight - 0.001f));
    }

    /// <summary>
    /// The brightest star's colour: the sky's colour taken toward the stars' colour (gStarColor: white, never written) by the stars' brightness, each channel
    /// cut to a whole value; the gradient's last entry.
    /// </summary>
    // orig: StarsSetColors_ (stars.c), Color__Midpoint24_ (color.c); (b - a) * t + a a channel, cut
    public static SceneColor Brightest(SceneColor sky, float brightness)
    {
        static byte Mix(byte a, int b, float t) => (byte)(int)(((b - a) * (double)t) + a);
        return new SceneColor(Mix(sky.R, 255, brightness), Mix(sky.G, 255, brightness), Mix(sky.B, 255, brightness));
    }

    /// <summary>
    /// Entry <paramref name="index"/> of the stars' 32-step gradient from <paramref name="sky"/> to <paramref name="brightest"/>: the first is the sky's colour,
    /// the last the brightest, entry k between a + k (b - a) / 32 (in 8.24 fixed point, cut). The sky shader makes the same colours.
    /// </summary>
    // orig: Color__Gradient16_ (color.c); the step (0x1000000 / n) * (b - a) added per entry; entry n - 1 is b itself; the 565 conversion left out
    public static SceneColor Gradient(SceneColor sky, SceneColor brightest, int index)
    {
        if (index >= Colours - 1)
        {
            return brightest;
        }
        static byte Step(byte a, byte b, int k) => (byte)(((a << 24) + (k * (0x1000000 / Colours * (b - a)))) >>> 24);
        return new SceneColor(Step(sky.R, brightest.R, index), Step(sky.G, brightest.G, index), Step(sky.B, brightest.B, index));
    }

    /// <summary>A star's colour index this frame: its light plus the frame's twinkle (0 to 3), at most 31.</summary>
    // orig: StarsDraw_ (stars.c); starLight[i] + Random_(starNumRGB / 8), kept to starNumRGB - 1
    public static int Index(int light, int twinkle) => Math.Min(light + twinkle, Colours - 1);
}
