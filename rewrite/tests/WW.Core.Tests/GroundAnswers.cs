using WW.Core;
using WW.Core.Physics;

namespace WW.Core.Tests;

/// <summary>An <see cref="IGround"/> that answers with the given function: a hand-written seam class keeps its own answer for the ground.</summary>
// new: lets a hand-written seam class keep its own answers for D6_AdjustBase_
internal sealed class GroundAnswers(Func<Vec3, float, Vec3> adjustBase) : IGround
{
    public Vec3 AdjustBase(Vec3 at, float lift) => adjustBase(at, lift);
}
