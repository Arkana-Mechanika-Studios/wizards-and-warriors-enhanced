namespace WW.Core.SpellAnimation;

/// <summary>
/// The plasma bitmaps' pixels as the rules see them: the hot spots a smoke or blood bitmap is lit with (random pixels, from the C run time's generator) and the
/// filter that smooths it one step and tells whether anything still burns. The effect rises when it does. The palette and the texture are presentation's.
/// </summary>
// orig: AddSmokeHotSpots_, AddBloodHotSpots_, BiLinearFilter_ (spelleff.c); as the original behaves; tests: Logic1AdaptersE
public static class PlasmaPixels
{
    // orig: AddSmokeHotSpots_ (spelleff.c); the lit pixel's value
    private const byte Lit = 0xFF;

    /// <summary>Lights the smoke bitmap's hot spots: <see cref="PlasmaBitmap.Spread"/> random pixels in the middle half of the bottom quarter.</summary>
    // orig: AddSmokeHotSpots_ (spelleff.c); as the original behaves: per spot x from the first draw, y from the second
    public static void AddSmoke(PlasmaBitmap bitmap, Func<int> rand) => Light(bitmap, rand, bitmap.Height / 4);

    /// <summary>Lights the blood bitmap's hot spots: as the smoke's, in the bottom half.</summary>
    // orig: AddBloodHotSpots_ (spelleff.c); as the original behaves: the smoke's with the half in place of the quarter
    public static void AddBlood(PlasmaBitmap bitmap, Func<int> rand) => Light(bitmap, rand, bitmap.Height / 2);

    // the spots land in the rows below (h - band), the columns from w / 4 over w / 2
    private static void Light(PlasmaBitmap bitmap, Func<int> rand, int band)
    {
        int w = bitmap.Width, across = w / 2, below = bitmap.Height - band, left = w / 4;
        for (var i = 0; i < bitmap.Spread; i++)
        {
            var x = rand() % across;
            var y = rand() % band;
            bitmap.Pixels[(y + below) * w + x + left] = Lit;
        }
    }

    /// <summary>
    /// Smooths the bitmap one step in place: each pixel of the row above the one it reads becomes an eighth of its neighbours' sum (the plasma rises a row), the
    /// last rows with fewer neighbours. When the top row then holds anything the bottom rows are copied up seven rows and the top eight cleared. Whether the top
    /// row held anything.
    /// </summary>
    // orig: BiLinearFilter_ (spelleff.c); as the original behaves, its in-place order kept (a pixel reads the ones just written to its left)
    // C: the last column reads the pixel after the row (the next row's first), the last row's one past the bitmap: the bitmap holds a spare byte there (0; the original
    // reads what follows its allocation); a bitmap under 8 rows would clear past it (as the original; the bitmaps are 32 high)
    public static bool Filter(byte[] a, int w, int h)
    {
        for (var r = 1; r < h - 1; r++)
        {
            int up = (r - 1) * w, row = r * w, down = (r + 1) * w;
            a[up] = (byte)((a[row + 1] + a[up] + a[up + 1] + a[down] + a[down + 1]) >> 3);
            for (var x = 1; x < w - 1; x++)
            {
                a[up + x] = (byte)((a[row + x - 1] + a[row + x + 1] + a[row + x] + a[up + x - 1] + a[up + x + 1] + a[down + x - 1] + a[down + x] + a[down + x + 1]) >> 3);
            }
            a[row - 1] = (byte)((a[row - 1] + a[row + w - 1] + a[row] + a[down + w - 1] + a[down + w]) >> 3);
        }
        // the last two rows have no row below them to read in full
        int last = (h - 1) * w, end = (h - 2) * w;
        a[end] = (byte)((a[last + 1] + a[end] + a[end + 1]) >> 3);
        for (var k = 0; k < w - 1; k++)
        {
            a[end + k] = (byte)((a[last + k - 1] + a[end + k + 1] + a[end + k] + a[end + k - 1] + a[last + k + 1]) >> 3);
        }
        a[last - 1] = (byte)((a[h * w - 2] + a[last - 1] + a[last - 2]) >> 3);
        if (!a.AsSpan(0, w).ContainsAnyExcept((byte)0))
        {
            return false;
        }
        for (var r = h - 8; r >= 0; r--)
        {
            Array.Copy(a, r * w, a, (r + 7) * w, w);
        }
        Array.Clear(a, 0, 8 * w);
        return true;
    }
}
