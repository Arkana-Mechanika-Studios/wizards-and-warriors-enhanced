using System.Collections.Immutable;

namespace WW.Content.Movies;

/// <summary>
/// A Bink picture's planes as colours, the way the game's player fills a 32-bit screen: each pixel from its brightness and the colour sample of its
/// 2 x 2 group (no smoothing between colour samples), each term a table of whole numbers rounded toward zero, the sum limited to 0..255.
/// </summary>
// orig: NextBinkFrame_ (BinkVid.c); the C: has RAD's player copy the picture to the screen (BinkCopyToBuffer); the five tables are the
// C: player's (YUV_init: 15-bit fixed point), checked against its 32-bit pictures; the game's own screens were 16-bit, the same colours cut to 5/6/5
public static class BinkColour
{
    private const int Black = 16, Middle = 128;
    private static readonly ImmutableArray<int> Brightness = Table(i => Math.Max(i - Black, 0) * 38154);
    private static readonly ImmutableArray<int> RedFromRed = Table(i => (i - Middle) * 52299);
    private static readonly ImmutableArray<int> BlueFromBlue = Table(i => (i - Middle) * 66101);
    private static readonly ImmutableArray<int> GreenFromBlue = Table(i => (Middle - i) * 12837);
    private static readonly ImmutableArray<int> GreenFromRed = Table(i => (Middle - i) * 26639);

    /// <summary>
    /// Fills <paramref name="rgba"/> (width x height x 4 bytes: red, green, blue, 255; rows top down) with the picture <paramref name="video"/> last decoded.
    /// </summary>
    public static void ToRgba(BinkVideo video, Span<byte> rgba)
    {
        var (luma, blue, red) = (video.Planes[0], video.Planes[1], video.Planes[2]);
        for (var y = 0; y < luma.Height; y++)
        {
            var row = luma.Samples.AsSpan(y * luma.Stride, luma.Width);
            var blues = blue.Samples.AsSpan((y / 2) * blue.Stride, blue.Width);
            var reds = red.Samples.AsSpan((y / 2) * red.Stride, red.Width);
            var pixels = rgba.Slice(y * luma.Width * 4, luma.Width * 4);
            for (var x = 0; x < row.Length; x++)
            {
                var (bright, u, v) = (Brightness[row[x]], blues[x / 2], reds[x / 2]);
                pixels[x * 4] = Limit(bright + RedFromRed[v]);
                pixels[(x * 4) + 1] = Limit(bright + GreenFromBlue[u] + GreenFromRed[v]);
                pixels[(x * 4) + 2] = Limit(bright + BlueFromBlue[u]);
                pixels[(x * 4) + 3] = 255;
            }
        }
    }

    private static byte Limit(int value) => (byte)Math.Clamp(value, 0, 255);

    // a term's 256 values: the 15-bit fixed-point product, rounded toward zero
    private static ImmutableArray<int> Table(Func<int, int> product) => [.. Enumerable.Range(0, 256).Select(i => product(i) / 32768)];
}
