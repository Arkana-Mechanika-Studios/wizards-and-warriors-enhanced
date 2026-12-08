using System.Numerics;
using WW.Core;
using WW.Core.Collision;

namespace WW.Content.Bsp;

/// <summary>Hands Core the part of a level that collision reads, as Core's own types; Core never sees a file layout or a Content type.</summary>
// new: replaces the pointers into the loaded BSPFILE that the original's collision code follows (bspfile.h)
public static class BspCollisionData
{
    /// <summary>The planes, hull nodes and head nodes of a level.</summary>
    public static CollisionHull ToCollisionHull(this BspLevel level) => new(
        [.. level.Planes.Select(p => new HullPlane(ToVec3(p.Normal), p.Distance))],
        [.. level.ClipNodes.Select(n => new HullNode(n.PlaneIndex, n.FrontChild, n.BackChild))],
        [.. level.Models.Select(m => m.HeadNodes.ToArray())],
        [.. level.Nodes.Select(n => new HullNode(n.PlaneIndex, n.FrontChild, n.BackChild))],
        [.. level.Leaves.Select(l => (int)l.Contents)]);

    /// <summary>
    /// The level's models as the file has them, none turned. Not yet what a loaded level holds: SetRuntimeEntities_ marks the d6type 2 models as turning and grows
    /// their boxes (float-policy.md section 8); the comparison takes that state from the game, and the walk has to port it.
    /// </summary>
    public static PlacedModel[] ToPlacedModels(this BspLevel level) =>
        [.. level.Models.Select(m => new PlacedModel(ToVec3(m.Mins), ToVec3(m.Maxs), ToVec3(m.Origin), false, default, default, false))];

    private static Vec3 ToVec3(Vector3 v) => new(v.X, v.Y, v.Z);
}
