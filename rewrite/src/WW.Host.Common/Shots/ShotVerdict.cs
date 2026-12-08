namespace WW.Host.Common.Shots;

/// <summary>A spot's state against its accepted baseline: no baseline yet, unchanged, changed (perhaps closer to the original), or farther from the original.</summary>
// new: no original counterpart; the shots' check
internal enum ShotStatus
{
    New,
    Same,
    Changed,
    Worse,
}

/// <summary>
/// A spot's verdict: how far our picture lies from the original's, how far the baseline lay, how far ours moved from
/// the baseline, and the status. A spot fails when it is <see cref="ShotStatus.Changed"/> or <see cref="ShotStatus.Worse"/>: a change is looked at on the
/// sheet, then accepted (<c>--accept</c>) or fixed. <see cref="Closer"/> says a change came nearer to the original in every band.
/// </summary>
// new: no original counterpart; the shots' check
internal sealed record ShotVerdict(ShotScore ToOriginal, ShotScore? BaselineToOriginal, ShotScore? Moved, ShotStatus Status)
{
    public bool Fails => Status is ShotStatus.Changed or ShotStatus.Worse;

    /// <summary>A change that did not take any band farther from the original.</summary>
    public bool Closer => BaselineToOriginal is { } before && Moved is { } && Status == ShotStatus.Changed && Bands(ToOriginal).Zip(Bands(before)).All(p => p.First <= p.Second);

    /// <summary>
    /// Judges a spot: <paramref name="toOriginal"/> ours against the original; <paramref name="baselineToOriginal"/> the accepted baseline against the
    /// original and <paramref name="moved"/> ours against the baseline (both null without a baseline).
    /// </summary>
    public static ShotVerdict Judge(ShotScore toOriginal, ShotScore? baselineToOriginal, ShotScore? moved, ShotTolerance tolerance)
    {
        if (baselineToOriginal is not { } before || moved is not { } move)
        {
            return new ShotVerdict(toOriginal, null, null, ShotStatus.New);
        }
        var worse = Bands(toOriginal).Zip(Bands(before)).Any(p => p.First - p.Second > tolerance.Worse);
        var status = worse ? ShotStatus.Worse : move.Max > tolerance.Moved ? ShotStatus.Changed : ShotStatus.Same;
        return new ShotVerdict(toOriginal, before, move, status);
    }

    private static double[] Bands(ShotScore s) => [s.Top, s.Middle, s.Bottom];
}
