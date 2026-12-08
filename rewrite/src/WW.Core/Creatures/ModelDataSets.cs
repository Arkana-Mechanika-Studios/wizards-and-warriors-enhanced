namespace WW.Core.Creatures;

/// <summary>
/// What a body model's reader is asked to keep: the animation data sets (256, by sequence number: 0 not wanted, 1 wanted, 2 wanted at a member's full detail)
/// and the attach points (28). The defaults are every body's; the loader adds a creature's own (<see cref="MonsterModelLoad.DataSets"/>).
/// </summary>
// orig: _gDataSetFlag, _gAttachSetFlag (asets.c)
public sealed class ModelDataSets
{
    /// <summary>The number of data sets (one per sequence).</summary>
    public const int SetCount = 256;

    /// <summary>The number of attach points the reader may keep.</summary>
    public const int AttachCount = 28;

    // the sets every body reads, and those a member reads at full detail (2)
    private static ReadOnlySpan<byte> DefaultSets =>
    [
        1, 2, 3, 4, 6, 8, 9, 11, 17, 20, 25, 26, 31, 35, 41, 44, 48, 49, 51, 52, 54, 56, 57, 59, 60, 63, 70, 75, 80, 85, 90, 93, 94, 100, 102, 103, 105, 115, 119,
        120, 125, 126, 127, 129, 150, 159, 160, 168, 170, 171, 181, 182, 183, 184, 186, 187, 188, 190, 191, 195, 230, 231, 232, 250, 251,
    ];
    private static ReadOnlySpan<byte> DetailSets => [0, 47, 50, 91, 110];
    private static ReadOnlySpan<byte> DefaultPoints => [0, 1, 3, 4, 5, 6, 8, 12, 13, 14];

    /// <summary>The data sets, by sequence number.</summary>
    public byte[] Sets { get; } = new byte[SetCount];

    /// <summary>The attach points, by number (non-zero kept).</summary>
    public byte[] Points { get; } = new byte[AttachCount];

    /// <summary>The defaults: the sets and points every body reads; a member (<paramref name="detail"/>) wants five of the sets at full detail.</summary>
    // orig: SetModelReadDefaults_ (asets.c); checked against the original: both tables cleared, then (eax != 0) + 1 for sets 0, 47, 50, 91 and
    // 110, 1 for the rest (172 and 173 stored as 0), 1 for points 0, 1, 3, 4, 5, 6, 8, 12, 13, 14
    public static ModelDataSets Defaults(bool detail)
    {
        var d = new ModelDataSets();
        foreach (var s in DefaultSets)
        {
            d.Sets[s] = 1;
        }
        foreach (var s in DetailSets)
        {
            d.Sets[s] = (byte)(detail ? 2 : 1);
        }
        foreach (var p in DefaultPoints)
        {
            d.Points[p] = 1;
        }
        return d;
    }
}
