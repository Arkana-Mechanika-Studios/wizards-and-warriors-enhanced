namespace WW.Core.Collision;

/// <summary>What a move through an indoor model met.</summary>
// new: names the bits ep_Move_ returns (bsp_phys.c)
[Flags]
public enum MoveFlags
{
    /// <summary>Nothing: the way was free, or the move too short to count.</summary>
    None = 0,

    /// <summary>The plane hit is vertical (its normal's height is zero).</summary>
    Wall = 1,

    /// <summary>The plane hit faces up toward the mover: it is a floor.</summary>
    Floor = 2,

    /// <summary>The move started inside solid and did not happen.</summary>
    StartedInSolid = 8,

    /// <summary>A slide up a slope was turned along the slope instead (only <see cref="BspMover.Slide"/>).</summary>
    SlideHeldDown = 0x10,

    /// <summary>A plane stopped the move.</summary>
    Hit = 0x20,

    /// <summary>The floor hit is too steep to stand on, and the rules asked to correct for slopes (only <see cref="BspMover.Slide"/>).</summary>
    Steep = 0x40,

    /// <summary>The model hit is one that moves or turns (only <see cref="BspMover.Slide"/>).</summary>
    HitMovingModel = 0x80,
}

/// <summary>What a move came to.</summary>
/// <param name="Flags">What it met.</param>
/// <param name="End">Where it ended.</param>
/// <param name="HitPlane">The plane hit, or <see cref="BspMover.NoPlane"/>.</param>
/// <param name="HitModel">The model of that plane, or -1.</param>
/// <param name="FromBehind">The mover reached the plane from behind it.</param>
/// <param name="Normal">The plane's normal facing the mover; zero when no plane was hit.</param>
// new: replaces the globals ep_model, ep_invert, g_collNorm, g_floorVec, g_floorDist and g_floorType (bsp_phys.c), which passed these results by side effect; the floor is the plane hit, when Floor is set
public readonly record struct MoveResult(MoveFlags Flags, Vec3 End, int HitPlane, int HitModel, bool FromBehind, Vec3 Normal);

/// <summary>What a slide came to.</summary>
/// <param name="Flags">All it met, on every pass.</param>
/// <param name="From">Where its last segment started.</param>
/// <param name="To">Where it ended.</param>
/// <param name="HitPlane">The last plane hit, or <see cref="BspMover.NoPlane"/>.</param>
/// <param name="HitModel">The model of that plane, or -1.</param>
/// <param name="FromBehind">The mover reached that plane from behind it.</param>
/// <param name="Normal">That plane's normal facing the mover; zero when no plane was hit.</param>
/// <param name="FloorPlane">The last plane that counted as a floor, or <see cref="BspMover.NoPlane"/>.</param>
/// <param name="Passes">How many passes hit a plane and went on to slide or stop.</param>
// new: replaces the globals ep_model, ep_invert, g_collNorm, g_floorVec, g_floorDist, g_floorType and g_hitslope (bsp_phys.c), which passed these results by side effect; g_hitslope is Flags' Steep
public readonly record struct SlideResult(MoveFlags Flags, Vec3 From, Vec3 To, int HitPlane, int HitModel, bool FromBehind, Vec3 Normal, int FloorPlane, int Passes);

/// <summary>How a slide treats what it meets.</summary>
/// <param name="SkipModel">A model it passes through, or -1.</param>
/// <param name="CorrectSlopes">Don't let it climb steep planes: the original's g_SlopeCorrect.</param>
/// <param name="FlatPlanes">Treat planes that are not level as upright walls: the original's g_fakeplane.</param>
// new: names the globals ep_skipmodel, g_SlopeCorrect and g_fakeplane (bsp_phys.c), which wcoll.c sets around a call
public readonly record struct SlideRules(int SkipModel, bool CorrectSlopes, bool FlatPlanes);

/// <summary>Which leaves stop a hull walk.</summary>
// new: names gbsp_HitType 0 and 2 (bsp_phys.c), as ep_HitBSPModel_'s jump table reads them; 1, 3 and 4 are set only by CameraHit*_ (collide.c)
public enum HullStop
{
    /// <summary>Solid rock only: <c>ep_ClipToHull_r_</c>.</summary>
    Solid,

    /// <summary>Open air or solid rock: <c>ep_ClipToAir_r_</c>, the way up out of a liquid.</summary>
    AirOrSolid,

    /// <summary>Anything but open air (rock or a liquid): <c>ep_ClipToWater_r_</c>, a line that stops at water.</summary>
    NotOpen,
}

/// <summary>What a special move came to.</summary>
/// <param name="Flags">What it met.</param>
/// <param name="To">Where it ended.</param>
/// <param name="Direction">The step it tried, which <c>g_vSpecialDir</c> keeps; null when the step was too short to count and the global keeps its old value.</param>
/// <param name="FloorPlane">The plane hit when it counts as a floor, or <see cref="BspMover.NoPlane"/>.</param>
// new: replaces g_vSpecialDir, g_floorVec, g_floorDist, g_floorType and g_hitslope as ep_Move_Special_ (bsp_phys.c) leaves them; g_hitslope is Flags' Steep
public readonly record struct SpecialMoveResult(MoveFlags Flags, Vec3 To, Vec3? Direction, int FloorPlane);

/// <summary>A model of a level as it stands at this moment. The rules that move and turn models are outside this chain: this is what they leave.</summary>
/// <param name="Mins">Smallest corner of its box, before <paramref name="Origin"/>.</param>
/// <param name="Maxs">Largest corner of its box, before <paramref name="Origin"/>.</param>
/// <param name="Origin">How far it has moved.</param>
/// <param name="Turns">Its entity is of the turning kind (type 2): queries use the pivot and matrix, not the origin.</param>
/// <param name="Pivot">The point it turns about.</param>
/// <param name="Turn">Its rotation.</param>
/// <param name="Moves">Its entity has a kind at all (type above 0): a door, a lift or a turning part.</param>
// new: named form of the BSPMODEL fields mins, maxs, origin and of its BSPENTITY's type, rot and matrix (bspfile.h)
public readonly record struct PlacedModel(Vec3 Mins, Vec3 Maxs, Vec3 Origin, bool Turns, Vec3 Pivot, Mat3 Turn, bool Moves);

/// <summary>Sees every step of a hull walk, in the original's order. The rules never need this: it is the comparison's window on the intermediate floats.</summary>
// new: stands where the oracle's breakpoint stands, at the entry of ep_ClipToHull_r_ (bsp_phys.c)
public interface IHullVisitor
{
    /// <summary>A step: the node, the plane that bounds the start, and the piece of the segment.</summary>
    void Visit(short node, int plane, Vec3 start, Vec3 end);
}

/// <summary>
/// "Move this entity from A toward B inside this indoor model": the original's bsp_phys.c, from <c>ep_Move_</c> down. Rules get results returned, not left in
/// globals; the arithmetic follows the assembly, because where it rounds decides the bits (float-policy.md). The caller owns the models' state: when a door
/// moves, it changes <see cref="Models"/>.
/// </summary>
// new: holds the bsp_phys.c functions cited on each method; tests: MoveOracleTests (bit by bit against the game's own calls and the original's functions)
public sealed class BspMover(CollisionHull hull, PlacedModel[] models, ClipHullSizes sizes)
{
    /// <summary>The move hit no plane.</summary>
    public const int NoPlane = -2;

    /// <summary>The segment started inside solid: the plane a hit reports when no plane was crossed yet.</summary>
    public const int StartPlane = -1;

    /// <summary>What <c>ep_Move_</c> takes for no movement at all, per axis: a double in the original.</summary>
    private const double SmallestStep = 0.04;

    /// <summary>Half the thickness of a plane in this module: a double in the original, ten times thinner than in <see cref="HullQueries"/>.</summary>
    public const double PlaneThickness = 0.0001;

    /// <summary>How far short of a plane a stopped move ends.</summary>
    private const float PlaneStandOff = 0.03125f;

    /// <summary>A floor's height component below this is too steep to stand on: a double in the original.</summary>
    private const double SteepHeight = 0.2;

    /// <summary>A slide's pass from this one on only records what it hit, and the call ends.</summary>
    private const int LastSlidingPass = 1;

    /// <summary>Where a move's box starts before its two ends widen it, on each side.</summary>
    private const float EmptyBoxReach = 99999f;

    /// <summary>The level's collision data.</summary>
    public CollisionHull Hull { get; } = hull;

    /// <summary>The models where they stand now; the caller keeps them up to date.</summary>
    public PlacedModel[] Models { get; } = models;

    /// <summary>
    /// Moves from <paramref name="from"/> toward <paramref name="to"/>: stops short of the nearest plane of any model, and says what it met. Steps of at most 0.04
    /// per axis don't count.
    /// </summary>
    // orig: ep_Move_ (bsp_phys.c); stub, as the original behaves; tests: MoveOracleTests
    // C: gbsp_HitType 1 is HullStop.NotOpen (ep_ClipToWater_r_), 2 HullStop.AirOrSolid; 3 and 4 (ep_ClipToBad_r_, ep_ClipToNonSolid_r_) are set only by the dead
    // CameraHitBad_ and CameraHitNonSolid_ (collide.c)
    // DIVERGENCE(host-state): g_collRecord only decides whether g_collNorm is written: the normal is always in the result, and the caller keeps it or not
    public MoveResult Move(Vec3 from, Vec3 to, int hullNumber, int skipModel = -1, IHullVisitor? visitor = null, HullStop stop = HullStop.Solid)
    {
        var step = IgnoreSmall(VectorMath.Delta(from, to));
        if (step == default)
        {
            return new MoveResult(MoveFlags.None, from, NoPlane, -1, false, default);
        }
        var end = VectorMath.Sum(from, step);
        var plane = HitWorld(from, ref end, hullNumber, skipModel, stop, visitor, out var model, out var fromBehind);
        if (plane == StartPlane)
        {
            return new MoveResult(MoveFlags.StartedInSolid, from, plane, -1, false, default);
        }
        if (plane == NoPlane)
        {
            return new MoveResult(MoveFlags.None, end, plane, -1, false, default);
        }
        var normal = Hull.Planes[plane].Normal;
        var flags = MoveFlags.Hit;
        // C: the two tests differ on NaN: from behind, jbe skips the floor; from in front, jae does not
        if (fromBehind ? X87.Above(0.0, normal.Y) : X87.Below(0.0, normal.Y))
        {
            flags |= MoveFlags.Floor;
        }
        // C: the test is on the bits without the sign, so that minus zero counts too
        if (normal.Y == 0f)
        {
            flags |= MoveFlags.Wall;
        }
        return new MoveResult(flags, end, plane, model, fromBehind, fromBehind ? VectorMath.Negated(normal) : normal);
    }

    /// <summary>
    /// Moves from <paramref name="from"/> toward <paramref name="to"/> and slides on what stops it: along the plane, then along the crease of two planes, then stops.
    /// </summary>
    // orig: ep_Move_f_ (bsp_phys.c); as the original behaves; tests: MoveOracleTests
    // DIVERGENCE(not-ported): gbsp_HitType 1 and 2: no caller slides under them (CameraHitWater_ and CameraHitAir_ are called with slide 0, Collide_BspWaterY_ moves)
    // DIVERGENCE(host-state): g_collRecord only decides whether g_collNorm is written, as in Move
    // C: the original's loop counts to 6, but no pass past the second slides, so it never reaches that count
    public SlideResult Slide(Vec3 from, Vec3 to, int hullNumber, SlideRules rules, IHullVisitor? visitor = null)
    {
        var flags = MoveFlags.None;
        var result = new SlideResult(flags, from, to, NoPlane, -1, false, default, NoPlane, 0);
        var flatPlane = default(Vec3);
        var lastPlane = 0;
        for (var pass = 0; ; pass++)
        {
            var step = IgnoreSmall(VectorMath.Delta(from, to));
            if (step == default)
            {
                return result with { Flags = flags, From = from, To = from };
            }
            to = VectorMath.Sum(from, step);
            var wanted = to;
            var plane = HitWorld(from, ref to, hullNumber, rules.SkipModel, HullStop.Solid, visitor, out var model, out var fromBehind);
            if (plane == StartPlane)
            {
                return result with { Flags = flags | MoveFlags.StartedInSolid, From = from, To = from };
            }
            if (plane == NoPlane)
            {
                return result with { Flags = flags, From = from, To = to };
            }
            var normal = Hull.Planes[plane].Normal;
            flags |= HitFlags(normal, fromBehind, rules.CorrectSlopes, out var steep, out var isFloor);
            if (Models[model].Moves)
            {
                flags |= MoveFlags.HitMovingModel;
            }
            result = result with
            {
                HitPlane = plane,
                HitModel = model,
                FromBehind = fromBehind,
                Normal = fromBehind ? VectorMath.Negated(normal) : normal,
                FloorPlane = isFloor ? plane : result.FloorPlane,
                Passes = result.Passes + 1,
            };
            if (pass > LastSlidingPass)
            {
                return result with { Flags = flags, From = from, To = to };
            }
            var placed = Models[model];
            var modelWanted = ToModelSpace(placed, wanted);
            var modelTo = ToModelSpace(placed, to);
            var next = pass == 0
                ? SlideOnPlane(Hull.Planes[plane], modelWanted, modelTo, rules, steep, ref flatPlane, ref flags, ref pass)
                : SlideOnCrease(normal, Hull.Planes[lastPlane].Normal, modelWanted, modelTo, rules, steep, flatPlane, ref flags);
            from = FromModelSpace(placed, modelTo);
            to = FromModelSpace(placed, next);
            lastPlane = plane;
        }
    }

    /// <summary>
    /// A special move: the original's mover for a creature's feet and head at a wall. It takes one step, stops at the first plane, and says which way it
    /// went. Its code goes on to slide like <see cref="Slide"/>, but a test after the first hit always returns first (stateful-chain.md, fourth round).
    /// </summary>
    // orig: ep_Move_Special_ (bsp_phys.c); stub, as the original behaves; tests: WorldMoveOracleTests
    // DIVERGENCE(not-ported): the code after its test of fabs(normal.y) (the model turn, both slide passes, the fake planes): the test wants a high word of 0 and of 0x3FF00000 at once, so it is never reached
    // DIVERGENCE(host-state): g_collRecord only decides whether g_collNorm is written, as in Move
    public SpecialMoveResult MoveSpecial(Vec3 from, Vec3 to, int hullNumber, SlideRules rules)
    {
        var step = IgnoreSmall(VectorMath.Delta(from, to));
        if (step == default)
        {
            return new SpecialMoveResult(MoveFlags.None, from, null, NoPlane);
        }
        to = VectorMath.Sum(from, step);
        // C: the end is stored, then loaded again for the direction, so both are rounded
        var direction = VectorMath.Delta(from, to);
        var plane = HitWorld(from, ref to, hullNumber, rules.SkipModel, HullStop.Solid, null, out _, out var fromBehind);
        if (plane == StartPlane)
        {
            // C: back to the start through fld and fstp, which quiets a signalling NaN
            return new SpecialMoveResult(MoveFlags.StartedInSolid, new Vec3(X87.LoadStore(from.X), X87.LoadStore(from.Y), X87.LoadStore(from.Z)), direction, NoPlane);
        }
        if (plane == NoPlane)
        {
            return new SpecialMoveResult(MoveFlags.None, to, direction, NoPlane);
        }
        var flags = HitFlags(Hull.Planes[plane].Normal, fromBehind, rules.CorrectSlopes, out _, out var isFloor);
        return new SpecialMoveResult(flags, to, direction, isFloor ? plane : NoPlane);
    }

    // orig: ep_Move_f_ (bsp_phys.c); what it notes of each hit but the moving model, as the original behaves
    // orig: ep_Move_Special_ (bsp_phys.c); the same tests, as the original behaves
    // C: as in ep_Move_, the two sides differ on NaN: from behind, jbe skips the floor; from in front, jae does not. The steep tests differ the same way
    private static MoveFlags HitFlags(Vec3 normal, bool fromBehind, bool correctSlopes, out bool steep, out bool isFloor)
    {
        var flags = MoveFlags.Hit;
        steep = false;
        isFloor = fromBehind ? X87.Above(0.0, normal.Y) : X87.Below(0.0, normal.Y);
        if (isFloor)
        {
            flags |= MoveFlags.Floor;
            steep = correctSlopes && (fromBehind ? X87.Above(normal.Y, -SteepHeight) : X87.Below(normal.Y, SteepHeight));
            if (steep)
            {
                flags |= MoveFlags.Steep;
            }
        }
        // C: the test is on the bits without the sign, so that minus zero counts too
        if (normal.Y == 0f)
        {
            flags |= MoveFlags.Wall;
        }
        return flags;
    }

    /// <summary>A slide's first pass, in the model's space: the new end, just off the plane. Going up a steep plane turns it along the plane's level line, and ends the sliding sooner.</summary>
    // orig: ep_Move_f_ (bsp_phys.c); its pass 0, as the original behaves
    private static Vec3 SlideOnPlane(HullPlane plane, Vec3 wanted, Vec3 to, SlideRules rules, bool steep, ref Vec3 flatPlane, ref MoveFlags flags, ref int pass)
    {
        if (rules.FlatPlanes)
        {
            var flat = FlatIfSloped(plane.Normal, plane.Distance, to, out var flatDistance);
            flatPlane = flat;
            return VectorMath.Sum(VectorMath.Scale(flat, PushOff(wanted, flat, flatDistance)), wanted);
        }
        var pushed = VectorMath.Sum(VectorMath.Scale(plane.Normal, PushOff(wanted, plane.Normal, plane.Distance)), wanted);
        // C: fcomp, jbe: a NaN height is not a climb
        if (!steep || !X87.Above(pushed.Y, to.Y))
        {
            return pushed;
        }
        flags |= MoveFlags.SlideHeldDown;
        // C: the original adds 1 to its pass count here, and again at the end of the pass: the next pass is past sliding
        pass++;
        var level = VectorMath.Normalized(WithoutHeight(plane.Normal));
        return AlongLine(VectorMath.Normalized(VectorMath.Cross(plane.Normal, level)), wanted, to);
    }

    /// <summary>A slide's second pass, in the model's space: the new end, along the crease of this plane and the one before.</summary>
    // orig: ep_Move_f_ (bsp_phys.c); its pass 1, as the original behaves
    private static Vec3 SlideOnCrease(Vec3 normal, Vec3 lastNormal, Vec3 wanted, Vec3 to, SlideRules rules, bool steep, Vec3 flatPlane, ref MoveFlags flags)
    {
        if (rules.FlatPlanes)
        {
            var flat = FlatIfSloped(normal, 0f, to, out _);
            var crease = VectorMath.Normalized(VectorMath.Cross(flat, flatPlane));
            // C: the original zeroes the height of the step itself, whatever the crease's direction
            var step = VectorMath.Scale(crease, Along(crease, wanted, to));
            return VectorMath.Sum(to, step with { Y = 0f });
        }
        var direction = VectorMath.Normalized(VectorMath.Cross(normal, lastNormal));
        var along = VectorMath.Scale(direction, Along(direction, wanted, to));
        if (!steep)
        {
            return VectorMath.Sum(to, along);
        }
        var moved = VectorMath.Sum(along, to);
        // C: fcomp, jbe: a NaN height is not a climb
        if (!X87.Above(moved.Y, to.Y))
        {
            return moved;
        }
        flags |= MoveFlags.SlideHeldDown;
        var level = VectorMath.Normalized(WithoutHeight(normal));
        return AlongLine(VectorMath.Normalized(VectorMath.Cross(level, lastNormal)), wanted, to);
    }

    // orig: ep_Move_f_ (bsp_phys.c); its fake-plane step, as the original behaves
    // C: the original tests the height's bits as an integer against 1.0's, then fcomp -1.0, jbe. Together: 1 and above, -1 and below, and any NaN keep the plane
    private static Vec3 FlatIfSloped(Vec3 normal, float distance, Vec3 to, out float flatDistance)
    {
        flatDistance = distance;
        if (X87.AboveOrEqual(normal.Y, 1.0) || !X87.Above(normal.Y, -1.0))
        {
            return normal;
        }
        var flat = VectorMath.Normalized(WithoutHeight(normal));
        flatDistance = (float)VectorMath.Dot(to, flat);
        return flat;
    }

    // orig: ep_Move_f_ (bsp_phys.c); the first step of its level line, as the original behaves
    private static Vec3 WithoutHeight(Vec3 normal) => normal with { Y = 0f };

    // orig: ep_Move_f_ (bsp_phys.c); how far to push a point off a plane, as the original behaves
    // C: the side is rounded to a float, then the stand-off is added and rounded again; fldz, fcomp, jbe: a NaN gets the positive one
    private static float PushOff(Vec3 point, Vec3 normal, float distance)
    {
        var distanceOff = (float)-(VectorMath.Dot(point, normal) - distance);
        return (float)(distanceOff + (X87.Above(0.0, distanceOff) ? -(double)PlaneStandOff : PlaneStandOff));
    }

    // orig: ep_Move_f_ (bsp_phys.c); how far along a line the wanted end lies, as the original behaves
    // C: both dots stay in registers and the difference is rounded once
    private static float Along(Vec3 direction, Vec3 wanted, Vec3 to) => (float)(VectorMath.Dot(wanted, direction) - VectorMath.Dot(to, direction));

    // orig: ep_Move_f_ (bsp_phys.c); the end of its line steps, as the original behaves
    private static Vec3 AlongLine(Vec3 direction, Vec3 wanted, Vec3 to) => VectorMath.Sum(to, VectorMath.Scale(direction, Along(direction, wanted, to)));

    // orig: ep_Move_ (bsp_phys.c); its first loop, as the original behaves
    private static Vec3 IgnoreSmall(Vec3 step) => new(IgnoreSmall(step.X), IgnoreSmall(step.Y), IgnoreSmall(step.Z));

    // orig: ep_Move_ (bsp_phys.c); one pass of its first loop, as the original behaves
    // C: fabs, fcomp qword, ja: not above the limit, NaN included, becomes +0
    private static float IgnoreSmall(float value) => X87.Above(X87.Abs(value), SmallestStep) ? value : 0f;

    /// <summary>The nearest plane any model puts in the way, moving <paramref name="end"/> to just short of it; <see cref="NoPlane"/> or <see cref="StartPlane"/> otherwise.</summary>
    // orig: ep_HitWorld_ (bsp_phys.c); as the original behaves; tests: MoveOracleTests
    // C: gbsp_HitType goes back to 0 after the first model that is hit, so the models after it are walked for solid only
    private int HitWorld(Vec3 from, ref Vec3 end, int hullNumber, int skipModel, HullStop stop, IHullVisitor? visitor, out int hitModel, out bool fromBehind)
    {
        hitModel = -1;
        fromBehind = false;
        var box = MoveBox(from, end, sizes.MovePadding);
        // C: the whole length is rounded when stored: what underflows there is no move at all
        var nearest = (float)VectorMath.LengthSquared(VectorMath.Delta(from, end));
        if (nearest == 0f)
        {
            return NoPlane;
        }
        var nearestPlane = NoPlane;
        for (var m = 0; m < Models.Length; m++)
        {
            if (m == skipModel || !ModelInBox(Models[m], box, sizes[hullNumber]))
            {
                continue;
            }
            var plane = HitModel(m, hullNumber, from, end, out var hit, visitor, stop);
            if (plane == StartPlane)
            {
                return StartPlane;
            }
            if (plane == NoPlane)
            {
                continue;
            }
            stop = HullStop.Solid;
            var distance = VectorMath.LengthSquared(VectorMath.Delta(from, hit));
            // C: the unrounded register meets the stored float; a NaN counts as nearer (fcomp, jae), and the best is kept rounded
            if (X87.Below(distance, nearest))
            {
                nearest = (float)distance;
                hitModel = m;
                nearestPlane = plane;
            }
        }
        if (nearestPlane >= 0)
        {
            end = PlaneHit(hitModel, Hull.Planes[nearestPlane], from, end, out fromBehind);
        }
        return nearestPlane;
    }

    /// <summary>The box a move sweeps, widened by the padding.</summary>
    // orig: ep_SetMoveBounds_ (bsp_phys.c); stub, as the original behaves; tests: MoveOracleTests
    public static HullBox MoveBox(Vec3 from, Vec3 to, HullBox padding)
    {
        var (minX, maxX) = Range(from.X, to.X);
        var (minY, maxY) = Range(from.Y, to.Y);
        var (minZ, maxZ) = Range(from.Z, to.Z);
        return new HullBox(VectorMath.Sum(padding.Mins, new Vec3(minX, minY, minZ)), VectorMath.Sum(padding.Maxs, new Vec3(maxX, maxY, maxZ)));
    }

    // orig: ep_SetMoveBounds_ (bsp_phys.c); one pass of its loop, as the original behaves
    // C: jae then jbe, each end in turn: a NaN replaces the smallest and leaves the largest alone
    private static (float Min, float Max) Range(float a, float b)
    {
        var min = EmptyBoxReach;
        var max = -EmptyBoxReach;
        Widen(a, ref min, ref max);
        Widen(b, ref min, ref max);
        return (min, max);
    }

    // orig: ep_SetMoveBounds_ (bsp_phys.c); the two tests for one end, as the original behaves
    private static void Widen(float value, ref float min, ref float max)
    {
        if (X87.Below(value, min))
        {
            min = value;
        }
        if (X87.Above(value, max))
        {
            max = value;
        }
    }

    /// <summary>Can the move's box reach the model, grown by the hull?</summary>
    // orig: ep_BSPModelInBounds_ (bsp_phys.c); stub, as the original behaves; tests: MoveOracleTests
    public static bool ModelInBox(PlacedModel model, HullBox box, HullBox hullSize)
    {
        var mins = VectorMath.Sum(hullSize.Mins, VectorMath.Sum(model.Mins, model.Origin));
        var maxs = VectorMath.Sum(hullSize.Maxs, VectorMath.Sum(model.Maxs, model.Origin));
        return AxisReaches(mins.X, maxs.X, box.Mins.X, box.Maxs.X)
            && AxisReaches(mins.Y, maxs.Y, box.Mins.Y, box.Maxs.Y)
            && AxisReaches(mins.Z, maxs.Z, box.Mins.Z, box.Maxs.Z);
    }

    // orig: ep_BSPModelInBounds_ (bsp_phys.c); one pass of its loop, as the original behaves
    // C: jae, then jbe: a NaN against the box's small side rules the model out, against its large side does not
    private static bool AxisReaches(float min, float max, float boxMin, float boxMax) => X87.AboveOrEqual(max, boxMin) && X87.BelowOrEqual(min, boxMax);

    /// <summary>Where the hull of one model stops the segment: the plane, or <see cref="NoPlane"/>; <paramref name="hit"/> is back in world space.</summary>
    // orig: ep_HitBSPModel_ (bsp_phys.c); stub, as the original behaves; tests: MoveOracleTests
    public int HitModel(int model, int hullNumber, Vec3 from, Vec3 to, out Vec3 hit, IHullVisitor? visitor = null, HullStop stop = HullStop.Solid)
    {
        var placed = Models[model];
        var walk = default(HullHit);
        // C: hull 0 walks the visible tree, whose leaves carry the contents; the original keeps the head node in 16 bits
        ClipToHull(new HullWalk(hullNumber == 0, stop, visitor), (short)Hull.HeadNodes[model][hullNumber], ToModelSpace(placed, from), ToModelSpace(placed, to), StartPlane, ref walk);
        hit = default;
        if (!walk.Found)
        {
            return NoPlane;
        }
        hit = FromModelSpace(placed, walk.Point);
        return walk.Plane;
    }

    /// <summary>The result of the walk: passed down the recursion, where the original has the globals ep_hitfound, ep_hitplane and ep_hitpoint.</summary>
    // new: replaces ep_hitfound, ep_hitplane, ep_hitpoint (bsp_phys.c)
    private struct HullHit
    {
        public bool Found;
        public int Plane;
        public Vec3 Point;
    }

    /// <summary>How one walk goes: which tree, which leaves stop it, and who watches.</summary>
    // new: the arguments every step of ep_ClipToHull_r_ and ep_ClipToAir_r_ (bsp_phys.c) passes on unchanged; the original has ep_usedrawhull and gbsp_HitType
    private readonly record struct HullWalk(bool DrawTree, HullStop Stop, IHullVisitor? Visitor);

    /// <summary>The recursion: cuts the piece at each node's plane and visits the part nearer the piece's start first, up to the first leaf that stops it.</summary>
    // orig: ep_ClipToHull_r_ (bsp_phys.c); stub, as the original behaves; tests: MoveOracleTests
    // orig: ep_ClipToAir_r_ (bsp_phys.c); the same steps but its leaf test, as the original behaves; tests: WorldMoveOracleTests
    private void ClipToHull(HullWalk walk, short node, Vec3 start, Vec3 end, int plane, ref HullHit hit)
    {
        walk.Visitor?.Visit(node, plane, start, end);
        if (hit.Found)
        {
            return;
        }
        if (node < 0)
        {
            // C: in the visible tree a child -n stands for leaf n - 1
            if (Stops(walk.Stop, walk.DrawTree ? Hull.LeafContents[~node] : node))
            {
                hit = new HullHit { Found = true, Plane = plane, Point = start };
            }
            return;
        }
        var clip = (walk.DrawTree ? Hull.DrawNodes : Hull.Nodes)[node];
        switch (HullQueries.Split(start, end, Hull.Planes[clip.Plane], out var cut, PlaneThickness))
        {
            case SegmentSplit.InFront:
                ClipToHull(walk, clip.Front, start, end, plane, ref hit);
                break;
            case SegmentSplit.Behind:
                ClipToHull(walk, clip.Back, start, end, plane, ref hit);
                break;
            case SegmentSplit.CrossesFromFront:
                ClipToHull(walk, clip.Front, start, cut, plane, ref hit);
                ClipToHull(walk, clip.Back, cut, end, clip.Plane, ref hit);
                break;
            case SegmentSplit.CrossesFromBehind:
                ClipToHull(walk, clip.Back, start, cut, plane, ref hit);
                ClipToHull(walk, clip.Front, cut, end, clip.Plane, ref hit);
                break;
        }
    }

    // orig: ep_ClipToHull_r_, ep_ClipToAir_r_ (bsp_phys.c); their leaf tests, as the original behaves: the only place the walks differ
    // orig: ep_ClipToWater_r_ (bsp_phys.c); its leaf test (any contents but -1, in the clip tree and the drawing tree alike), as the original behaves
    private static bool Stops(HullStop stop, int contents) => stop == HullStop.NotOpen
        ? contents != CollisionHull.Empty
        : contents == CollisionHull.Solid || (stop == HullStop.AirOrSolid && contents == CollisionHull.Empty);

    /// <summary>Where a move stops at a known plane: a fixed distance short of it, measured along the segment; says too from which side it came.</summary>
    // orig: ep_GetPlaneHitPt_ (bsp_phys.c); as the original behaves; tests: MoveOracleTests
    public Vec3 PlaneHit(int model, HullPlane plane, Vec3 from, Vec3 to, out bool fromBehind)
    {
        var placed = Models[model];
        var start = ToModelSpace(placed, from);
        var end = ToModelSpace(placed, to);
        var startDot = VectorMath.Dot(start, plane.Normal);
        // C: the side test sees the unrounded dot; the fraction below uses both dots as stored floats. fldz, fcompp, jb: a NaN side counts as in front
        fromBehind = !X87.Below(0.0, startDot - plane.Distance);
        double startStored = (float)startDot;
        double endStored = (float)VectorMath.Dot(end, plane.Normal);
        var target = (double)plane.Distance + (fromBehind ? -PlaneStandOff : PlaneStandOff);
        // C: the fraction reaches VectorScale_ rounded
        var fraction = (float)((target - startStored) / (endStored - startStored));
        return FromModelSpace(placed, VectorMath.Sum(VectorMath.Scale(VectorMath.Delta(start, end), fraction), start));
    }

    // orig: ep_HitBSPModel_ (bsp_phys.c); ep_GetPlaneHitPt_ (bsp_phys.c); their first steps, as the original behaves
    // C: a turning model ignores its origin here, though its box in ModelInBox does not; ep_Move_f_ repeats these steps inline
    internal static Vec3 ToModelSpace(PlacedModel model, Vec3 point) =>
        model.Turns
            ? VectorMath.Sum(VectorMath.Rotate(VectorMath.Delta(model.Pivot, point), model.Turn.Transposed()), model.Pivot)
            : VectorMath.Delta(model.Origin, point);

    // orig: ep_HitBSPModel_ (bsp_phys.c); ep_GetPlaneHitPt_ (bsp_phys.c); their last steps, as the original behaves
    private static Vec3 FromModelSpace(PlacedModel model, Vec3 point) =>
        model.Turns
            ? VectorMath.Sum(VectorMath.Rotate(VectorMath.Delta(model.Pivot, point), model.Turn), model.Pivot)
            : VectorMath.Sum(model.Origin, point);
}
