using WW.Core.Collision;

namespace WW.Core.Physics;

/// <summary>
/// "Move this from here to there through the world": the original's <c>collide_seg2world_</c>. Indoors the segment goes through the interior's BSP
/// (<see cref="BspMover"/>), outdoors the end is kept on the map and stood on the ground. The globals the original leaves behind are fields here, because the
/// physics reads them later and the original only writes some of them on some paths: they are state across calls, not results.
/// </summary>
// new: holds collide_seg2world_ and the globals it and the BSP movers leave (g_floorType, g_floorBSP, g_floorVec, g_floorDist, g_vSpecialDir, g_clipflags,
// tadjb_value); tests: WorldMoveOracleTests
public sealed class WorldClip(IClipLevel level)
{
    /// <summary>The body-sized hull, which the world clip always uses.</summary>
    public const int Hull = 1;
    private const int VisibleHull = 0;
    // orig: Collide_BspWaterY_ (collide.c); the double, as the original behaves
    private const double SurfaceSearch = 10000.0;
    private const int StaticWorldModel = 0;
    private const byte GaveUp = 1;
    private const int GroundAdjusted = 2;
    private const int ReturnedInArea = 1, ReturnedInBounds = 2, ReturnedBlocked = 4, ReturnedWall = 8;

    /// <summary><c>g_floorType</c>, <c>g_floorVec</c>, <c>g_floorDist</c>: the last floor a BSP move hit, here or anywhere else in the game.</summary>
    public FloorContact Floor { get; set; }

    /// <summary><c>g_floorBSP</c>: the interior of the last clip that went through one.</summary>
    public int FloorBsp { get; set; }

    /// <summary><c>g_vSpecialDir</c>: which way the last special move says to push off.</summary>
    public Vec3 SpecialDirection { get; set; }

    /// <summary><c>g_clipflags</c>.</summary>
    public int ClipFlags { get; set; }

    /// <summary><c>tadjb_value</c>: whether the last ground adjustment on the map changed the height.</summary>
    public bool GroundChanged { get; set; }

    /// <summary><c>ep_skipmodel</c>: a model every BSP move passes through, or -1.</summary>
    public int SkippedModel { get; set; } = -1;

    /// <summary><c>g_collRecord</c>: while set, every plane a BSP move or the ground line meets is kept in <see cref="MetNormal"/>.</summary>
    // orig: _g_collRecord (collide.c); set around CameraHit_ by the bouncing effects and particles
    public bool RecordsNormal { get; set; }

    /// <summary><c>g_collNorm</c>: the normal of the plane last met while <see cref="RecordsNormal"/> was set (facing the mover); kept when nothing is met.</summary>
    // orig: _g_collNorm (collide.c); written by ep_Move_, ep_Move_f_, ep_Move_Special_ (bsp_phys.c) and CameraTerrainHit_ (collide.c)
    public Vec3 MetNormal { get; set; }

    /// <summary>Keeps a plane's normal in <see cref="MetNormal"/> while <see cref="RecordsNormal"/> is set.</summary>
    // orig: ep_Move_ (bsp_phys.c), CameraTerrainHit_ (collide.c); their tests of _g_collRecord before writing _g_collNorm
    public void Met(Vec3 normal)
    {
        if (RecordsNormal)
        {
            MetNormal = normal;
        }
    }

    /// <summary>
    /// Clips the segment <paramref name="from"/> to <paramref name="to"/>. <paramref name="stepUp"/> first lifts the start, stopped by a ceiling, so that low steps
    /// do not block; <paramref name="slides"/> slides along what stops it; <paramref name="forceGround"/> puts an outdoor end on the ground whatever its height.
    /// </summary>
    // orig: collide_seg2world_ (collide.c); checked against the original; tests: WorldMoveOracleTests
    // DIVERGENCE(not-ported): ep_Move_f_'s contact list (numpp, ppflag), which this function resets, is not kept: nothing in the movement reads it
    public ClipResult Clip(Vec3 from, Vec3 to, bool slides, float stepUp, ClipOptions options, bool forceGround = false)
    {
        var start = from;
        Floor = Floor with { Type = 0 };
        ClipFlags = 0;
        var inArea = false;
        var inBounds = false;
        byte flags = 0;
        Vec3? bspStop = null;
        // C: the step-up is tested on its bits without the sign, so a minus zero does not lift
        var lifts = stepUp != 0f;
        if (level.HasInteriors)
        {
            var area = level.AreaAt(start);
            inArea = area != -1;
            if (!inArea)
            {
                area = level.AreaBoundsAt(to);
                inBounds = area != -1;
            }
            if (inArea || inBounds)
            {
                FloorBsp = area;
                var bsp = level.Area(area);
                Vec3 bspStart;
                if (lifts)
                {
                    var bspFrom = bsp.ToBsp(from);
                    start = start with { Y = (float)((double)start.Y + stepUp) };
                    bspStart = Move(bsp, bspFrom, bsp.ToBsp(start)).End;
                }
                else
                {
                    bspStart = bsp.ToBsp(start);
                }
                to = ThroughInterior(bsp, area, from, bspStart, bsp.ToBsp(to), to, slides, options, ref flags);
                if (inBounds && flags != 0)
                {
                    bspStop = to;
                }
            }
            if (level.PassTurningObjects(this, from, start, to, stepUp, slides, flags, Rules(options)) is { } pass)
            {
                to = pass.End;
                flags = pass.Flags;
                Floor = pass.Floor;
            }
            ClipFlags = flags;
        }
        if (level.HasTerrain && !inArea)
        {
            to = OnTheGround(from, to, forceGround, bspStop);
        }
        var returned = (inArea ? ReturnedInArea : 0) | (inBounds ? ReturnedInBounds : 0) | (flags != 0 ? ReturnedBlocked : 0) | ((flags & 1) != 0 ? ReturnedWall : 0);
        return new ClipResult(returned, to, ClipFlags, Floor.Type, FloorBsp, Floor.Distance, Floor.Normal, SpecialDirection);
    }

    // orig: collide_seg2world_ (collide.c); its interior part, as the original behaves
    // C: the flags are a byte: each mover's result is OR-ed in by its low byte
    private Vec3 ThroughInterior(BspArea bsp, int area, Vec3 from, Vec3 bspStart, Vec3 bspEnd, Vec3 to, bool slides, ClipOptions options, ref byte flags)
    {
        if (VectorMath.IsAboutZero(VectorMath.Delta(bspStart, bspEnd)))
        {
            return to;
        }
        var wanted = bspEnd;
        flags |= (byte)MoveAny(bsp, area, ref bspStart, ref bspEnd, slides, options);
        if (HullQueries.IsValidPoint(bsp.Mover.Hull, StaticWorldModel, bspEnd))
        {
            return bsp.ToWorld(bspEnd);
        }
        // C: fcomp, je: a level move, or a NaN height, gives up at once
        if (X87.Equal(wanted.Y, bspStart.Y))
        {
            flags = GaveUp;
            return BackToStart(from);
        }
        // the end lies in solid: try once straight up or down to the wanted height
        bspEnd = bspStart with { Y = wanted.Y };
        flags |= (byte)MoveAny(bsp, area, ref bspStart, ref bspEnd, slides, options);
        if (HullQueries.IsValidPoint(bsp.Mover.Hull, StaticWorldModel, bspEnd))
        {
            return bsp.ToWorld(bspEnd);
        }
        flags = GaveUp;
        return BackToStart(from);
    }

    /// <summary>The clip's give-up: the end is the segment's start again.</summary>
    // orig: collide_seg2world_ (collide.c); its give-up, as the original behaves
    // C: x goes through fld and fstp, which quiets a signalling NaN; y and z are copied as integers
    public static Vec3 BackToStart(Vec3 start) => start with { X = X87.LoadStore(start.X) };

    // orig: collide_seg2world_ (collide.c); which mover: ep_Move_ when not sliding, ep_Move_Special_ under g_bSpecialHit, ep_Move_f_ otherwise
    private int MoveAny(BspArea bsp, int area, ref Vec3 from, ref Vec3 to, bool slides, ClipOptions options)
    {
        if (!slides)
        {
            var moved = Move(bsp, from, to);
            to = moved.End;
            return (int)moved.Flags;
        }
        if (options.SpecialHit)
        {
            var special = level.MoveSpecial(area, from, to, Hull, new SlideRules(SkippedModel, options.SlopeCorrect, false));
            to = special.To;
            SpecialDirection = special.Direction ?? SpecialDirection;
            if (special.FloorPlane >= 0)
            {
                NoteFloor(bsp.Mover.Hull.Planes[special.FloorPlane]);
            }
            return (int)special.Flags;
        }
        var slid = SlideIn(bsp.Mover, from, to, Rules(options));
        from = slid.From;
        to = slid.To;
        return (int)slid.Flags;
    }

    // orig: ep_Move_f_ (bsp_phys.c); the globals it reads: ep_skipmodel, g_SlopeCorrect, the fake-plane flag
    private SlideRules Rules(ClipOptions options) => new(SkippedModel, options.SlopeCorrect, options.FakePlane);

    /// <summary>A slide (hull 1 unless told) through any BSP (an interior, a turning object's model), noting a floor it meets in the floor globals.</summary>
    // orig: ep_Move_f_ (bsp_phys.c); as collide_seg2world_ and CameraHit_ call it, and the floor globals it writes
    public SlideResult SlideIn(BspMover mover, Vec3 from, Vec3 to, SlideRules rules, int hull = Hull)
    {
        var slid = mover.Slide(from, to, hull, rules);
        if (slid.FloorPlane >= 0)
        {
            NoteFloor(mover.Hull.Planes[slid.FloorPlane]);
        }
        if (slid.HitPlane >= 0)
        {
            Met(slid.Normal);
        }
        return slid;
    }

    /// <summary>
    /// The height of the liquid's surface over a point in an interior: where a move straight up from it first meets open air or rock. 0 outside every
    /// interior. Reads <see cref="SkippedModel"/>, as every BSP move does, and writes none of the clip's globals.
    /// </summary>
    // orig: Collide_BspWaterY_ (collide.c); stub, as the original behaves; tests: WorldMoveOracleTests
    // C: ep_Move_ with hull 0 and gbsp_HitType 2, set before and cleared after; the interior goes through s_bsp, which nothing in the chain reads
    public float WaterSurface(Vec3 point)
    {
        var area = level.AreaAt(point);
        if (area == -1)
        {
            return 0f;
        }
        var bsp = level.Area(area);
        var above = point with { Y = (float)(point.Y + SurfaceSearch) };
        var end = bsp.Mover.Move(bsp.ToBsp(point), bsp.ToBsp(above), VisibleHull, SkippedModel, stop: HullStop.AirOrSolid).End;
        return bsp.ToWorld(end).Y;
    }

    // orig: ep_Move_ (bsp_phys.c); as collide_seg2world_ calls it on an interior
    private MoveResult Move(BspArea bsp, Vec3 from, Vec3 to) => MoveIn(bsp.Mover, from, to);

    /// <summary>A move (hull 1 unless told) through any BSP (an interior, a turning object's model), noting a floor it meets in the floor globals.</summary>
    // orig: ep_Move_ (bsp_phys.c); as collide_seg2world_, RotObjectLadder_ and CameraHit_ call it, and the floor globals it writes
    public MoveResult MoveIn(BspMover mover, Vec3 from, Vec3 to, int hull = Hull, HullStop stop = HullStop.Solid)
    {
        var moved = mover.Move(from, to, hull, SkippedModel, stop: stop);
        if (moved.Flags.HasFlag(Collision.MoveFlags.Floor))
        {
            NoteFloor(mover.Hull.Planes[moved.HitPlane]);
        }
        if (moved.HitPlane >= 0)
        {
            Met(moved.Normal);
        }
        return moved;
    }

    private void NoteFloor(HullPlane plane) => Floor = new FloorContact(1, plane.Normal, plane.Distance);

    // orig: collide_seg2world_ (collide.c); its outdoor part, as the original behaves
    private Vec3 OnTheGround(Vec3 from, Vec3 to, bool forceGround, Vec3? bspStop)
    {
        var terrain = level.Terrain!;
        to = terrain.KeepOnMap(to);
        if (terrain.AdjustBase(ref to, forceGround) is { } changed)
        {
            GroundChanged = changed;
        }
        if (GroundChanged || forceGround)
        {
            ClipFlags = GroundAdjusted;
        }
        if (bspStop is not { } stop)
        {
            return to;
        }
        // both the interior and the ground gave an end: the nearer to the start wins. C: the first length is stored as a float, the second compared unrounded; jbe
        var toStop = (float)VectorMath.Magnitude(VectorMath.Delta(from, stop));
        return X87.Above(VectorMath.Magnitude(VectorMath.Delta(from, to)), toStop) ? stop : to;
    }
}
