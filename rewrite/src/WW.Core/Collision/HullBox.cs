namespace WW.Core.Collision;

/// <summary>An axis-aligned box in hull space, corner to corner.</summary>
/// <param name="Mins">Smallest corner.</param>
/// <param name="Maxs">Largest corner.</param>
// orig: cliphull_size (bsp_phys.c)
public readonly record struct HullBox(Vec3 Mins, Vec3 Maxs);

/// <summary>The collision hull sizes and the padding of a move's bounding box.</summary>
/// <param name="PointHull">Hull 0, the point hull (all zero).</param>
/// <param name="StandingHull">Hull 1, used for creatures (BSP clipnodes hull 1).</param>
/// <param name="TallHull">Hull 2, used for large things (BSP clipnodes hull 2).</param>
/// <param name="MovePadding">Added to a move's bounds: the minimum corner is padding.Mins, the maximum padding.Maxs.</param>
// orig: cliphull_size (bsp_phys.c), cliphull_pad (bsp_phys.c), ep_SetMoveBounds_ (bsp_phys.c)
public sealed record ClipHullSizes(HullBox PointHull, HullBox StandingHull, HullBox TallHull, HullBox MovePadding)
{
    /// <summary>The size of a hull by its number, 0 to 2.</summary>
    public HullBox this[int hull] => hull switch
    {
        0 => PointHull,
        1 => StandingHull,
        2 => TallHull,
        _ => throw new ArgumentOutOfRangeException(nameof(hull), hull, "the hull tables hold 0 to 2"),
    };
}
