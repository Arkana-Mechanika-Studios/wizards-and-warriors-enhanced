namespace WW.Core.Physics;

/// <summary>
/// The level's ground: the floor under a place, raised by a lift. One service for every rule that asks; a rule's seam interface hands it out as its
/// <c>Ground</c>. The walk's is <see cref="WorldMover"/>.
/// </summary>
// new: one face of D6_AdjustBase_ (deep6.c), in place of the per-caller seams that forwarded to it
public interface IGround
{
    /// <summary>The floor under a place (a clip straight down from it), raised by <paramref name="lift"/>.</summary>
    // orig: D6_AdjustBase_ (deep6.c)
    Vec3 AdjustBase(Vec3 at, float lift);
}
