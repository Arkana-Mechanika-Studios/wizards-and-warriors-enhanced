using WW.Core.Collision;

namespace WW.Core.Physics;

/// <summary>
/// The model of a turning object (a ship, a raft): a small BSP of its own, loaded once per kind from <c>models\monster</c> (<c>g_RotObjBSP</c>), in model units of
/// a sixteenth of the world's. Static data read by Content; only <see cref="Origin"/> changes, written when a turning object moves.
/// </summary>
/// <param name="name">The file, as the game names it (WARSHIP.BSP, RAFT.BSP).</param>
/// <param name="mover">Its collision: the hulls and its one model.</param>
// orig: Load_RotObjectBSP_ (bspfile.c) builds it; LoadModelRotObj_ (monster.c) picks the file; the BSPFILE fields read below
public sealed class TurningModel(string name, BspMover mover)
{
    private const int VisibleHull = 0;
    private const int FirstNode = 0;

    /// <summary>The file name.</summary>
    public string Name { get; } = name;

    /// <summary>Its collision.</summary>
    public BspMover Mover { get; } = mover;

    /// <summary>BSPFILE +0x118EC: where the turning object that last moved with this model put it. Nothing in the moves reads it back.</summary>
    public Vec3 Origin { get; set; }

    /// <summary>
    /// A ray from a model-space point along <paramref name="direction"/> against the model's hull <paramref name="hull"/>: 1 when it meets a plane (the point is
    /// moved to just short of it), else 2 when the ray from <paramref name="height"/> higher does (the point is moved there, less the height), -1 when either
    /// ray starts inside solid, 0 when neither meets anything.
    /// </summary>
    // orig: rotobj_hitmodel_ (bsp_phys.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the hull number selects the head node and the clipping tree (ep_usedrawhull is 0 unless it is 0); it is always 1 here, from Move_RotObj_
    public int Hit(ref Vec3 point, Vec3 direction, float height, int hull)
    {
        var start = point;
        var to = VectorMath.Sum(start, direction);
        var plane = Mover.HitModel(Model, hull, start, to, out _);
        if (plane == BspMover.StartPlane)
        {
            return InSolid;
        }
        if (plane >= 0)
        {
            point = Mover.PlaneHit(Model, Mover.Hull.Planes[plane], start, to, out _);
            return HitAtFeet;
        }
        start = start with { Y = (float)((double)start.Y + height) };
        to = VectorMath.Sum(start, direction);
        plane = Mover.HitModel(Model, hull, start, to, out _);
        if (plane == BspMover.StartPlane)
        {
            return InSolid;
        }
        if (plane < 0)
        {
            return Missed;
        }
        var hit = Mover.PlaneHit(Model, Mover.Hull.Planes[plane], start, to, out _);
        point = hit with { Y = (float)((double)hit.Y - height) };
        return HitAtHead;
    }

    /// <summary>The model's entity is made a plain one (type 0), so the hit tests place it by its origin, not as a turning part.</summary>
    // orig: Move_RotObj_ (rotobj.c); its store to the BSPFILE's entity (+0x90 + 92 x the model's entity number) before each rotobj_hitmodel_
    public void StopTurning() => Mover.Models[Model] = Mover.Models[Model] with { Turns = false, Moves = false };

    private const int Model = 0;
    private const int InSolid = -1, Missed = 0, HitAtFeet = 1, HitAtHead = 2;

    /// <summary>
    /// What holds a model-space point: for hull 0 the visible tree's leaf number, for any other hull the contents code of the clipping tree. Both walks start at
    /// node 0, whatever the hull.
    /// </summary>
    // orig: RotObjContents_r_ (rotobj.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the side adds y, x, then z and takes the distance off last; front when it is above zero or NaN (fldz, fcompp, jae); a hull-0 child -n is leaf n - 1
    public int ContentsAt(Vec3 point, int hull) =>
        hull == VisibleHull ? (short)HullQueries.DrawLeafAt(Mover.Hull, point) : HullQueries.ContentsAt(Mover.Hull, FirstNode, point);
}
