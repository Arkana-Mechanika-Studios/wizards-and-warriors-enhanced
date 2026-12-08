namespace WW.Core.Physics;

/// <summary>
/// The level's areas: which interior holds a point, whose map rectangle holds it, and what a BSP leaf holds. One service for every rule that asks;
/// a rule's seam interface hands it out as its <c>Areas</c>.
/// </summary>
// new: one face of the level's area lookups (collisio.c, bspfile.c), in place of the per-caller seams that forwarded to them
public interface ILevelAreas
{
    /// <summary>The interior holding a point, or -1.</summary>
    // orig: InBSPArea_ (collisio.c)
    int AreaAt(Vec3 position);

    /// <summary>The interior whose map rectangle holds a point, or -1.</summary>
    // orig: InBSPBounds_ (collisio.c)
    int AreaBoundsAt(Vec3 position);

    /// <summary>The contents of the leaf of an interior that holds a point.</summary>
    // orig: bsp_getleafcontents_ (bspfile.c)
    int LeafContents(int area, Vec3 point);
}
