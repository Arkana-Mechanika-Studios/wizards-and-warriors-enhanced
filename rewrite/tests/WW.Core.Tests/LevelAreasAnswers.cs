using WW.Core;
using WW.Core.Physics;

namespace WW.Core.Tests;

/// <summary>An <see cref="ILevelAreas"/> that answers with the given functions; a question without one is not the caller's and fails.</summary>
// new: lets a hand-written seam class keep its own answers for the level's areas
internal sealed class LevelAreasAnswers(Func<Vec3, int> areaAt, Func<Vec3, int>? boundsAt = null, Func<int, Vec3, int>? leafContents = null) : ILevelAreas
{
    public int AreaAt(Vec3 position) => areaAt(position);

    public int AreaBoundsAt(Vec3 position) => (boundsAt ?? throw new NotSupportedException("harness: InBSPBounds_ is not this caller's"))(position);

    public int LeafContents(int area, Vec3 point) => (leafContents ?? throw new NotSupportedException("harness: bsp_getleafcontents_ is not this caller's"))(area, point);
}
