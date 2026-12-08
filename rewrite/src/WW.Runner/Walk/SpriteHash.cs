namespace WW.Runner.Walk;

/// <summary>
/// A fixed hash of three numbers, the effects' drawing's own pick where the C draws a random number for a picture's look (a trail point's size, a spark's
/// turn): the renderer does not draw the game's random numbers, so the game's sequence stays the original's.
/// </summary>
// new: our own pick in place of Random_ and rand in the effects' drawing
internal static class SpriteHash
{
    /// <summary>The hash of <paramref name="a"/>, <paramref name="b"/> and <paramref name="c"/>.</summary>
    public static uint Of(int a, int b, int c)
    {
        var h = (uint)((a * 73856093) ^ (b * 19349663) ^ (c * 83492791));
        h ^= h >> 13;
        h *= 0x5BD1E995;
        h ^= h >> 15;
        return h;
    }
}
