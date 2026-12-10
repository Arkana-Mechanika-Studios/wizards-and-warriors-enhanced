using WW.Core.Creatures;
using WW.Core.Collision;

namespace WW.Core.Physics;

/// <summary>
/// The movement step of the world: gravity, jumps, climbing, water and blasts, then the clip against the world and the objects, then the object's physics state. This is what
/// carries state across frames (<see cref="WorldObject.FallTime"/>, <see cref="WorldObject.State"/>, the impulse). Arithmetic as float-policy.md decides: in double, in the
/// original's order, rounded where the original stores. What it does not own goes through <see cref="IWorldSeams"/>.
/// </summary>
// orig: world_move_ (wcoll.c), world_physics_ (wcoll.c); checked against the original; tests: WorldMoveOracleTests
public sealed partial class WorldMover(IWorldSeams seams) : IGround
{
    private const int InSecondLiquid = -5;
    private const int InWater = -3;
    private const int OutOfAnyArea = -1;
    private const int ObjectTestPushedOut = -1;
    private const int ObjectTestBlocked = -2;
    private const int ClipWall = 0x01;
    private const int ClipFloor = 0x02;
    private const int ClipCeiling = 0x40;
    private const int ClipSteep = 0x80;
    private const byte ModeWalking = 0x01;
    private const byte ModePhysics = 0x02;
    private const byte ModePushByVector = 0x04;
    private const byte ModeNoPush = 0x08;
    private const byte ModeKeepPushList = 0x10;
    private const int PartySize = 6;
    private const int WaterClimberClass = 11;
    private const short DefaultCruiseHeight = 0x600;
    // orig: D6_AdjustBase_ (deep6.c); its constants -327670.0f and 768.0f, as the original behaves
    private const float GroundSearchDepth = -327670f;
    private const float GroundSearchStepUp = 768f;

    // Set by the physics, read by the clips of the same call. In the original, the global g_SlopeCorrect.
    private bool _slopeCorrect;

    /// <summary><c>g_pushlist</c>: the objects pushed, in the order they were added (the original links them through +0x8C). Cleared by a move unless its mode keeps it.</summary>
    public List<WorldObject> PushList { get; } = [];

    /// <summary>The frame of the move under way: a move the push code makes from inside it reads the same globals.</summary>
    public PhysicsFrame Frame { get; private set; }

    /// <summary>What a world clip made now would read of the globals: <c>g_SlopeCorrect</c> as the physics left it.</summary>
    public ClipOptions ClipOptionsNow => new(_slopeCorrect);

    /// <summary>Moves an object from <see cref="MoveRequest.OldPosition"/> towards the place the caller has put in it.</summary>
    // orig: world_move_ (wcoll.c); checked against the original; tests: WorldMoveOracleTests
    // DIVERGENCE: undefined-memory: for an object of no known kind the original tests the clip flags' stack slot unwritten; here they are 0
    public void Move(MoveRequest request, PhysicsFrame frame)
    {
        var moving = request.Object;
        var kind = moving.Kind;
        Frame = frame;
        _slopeCorrect = false;
        if (kind == ObjectKind.Creature && moving.Creature!.Type is { } type)
        {
            if (type.IsStationary)
            {
                return;
            }
            if (type.HasTurningBody)
            {
                // C: mode bit 2 is the ship, bit 1 the other turning body; either way the seam, and with neither nothing happens
                if ((moving.TurningMode & 3) != 0)
                {
                    seams.MoveTurningBody(request, this);
                }
                return;
            }
        }
        if ((request.Mode & ModePhysics) != 0)
        {
            ApplyPhysics(request, frame);
        }
        seams.LeaveGrid(moving, request.OldPosition);
        ClearPushList(request);

        var clip = kind switch
        {
            ObjectKind.Creature => ClipCreature(request),
            ObjectKind.Prop => ClipProp(request),
            ObjectKind.Item => ClipItem(request),
            _ => 0,
        };
        UpdateState(moving, clip, kind == ObjectKind.Prop, frame);
    }

    private void ClearPushList(MoveRequest request)
    {
        if ((request.Mode & ModeKeepPushList) == 0)
        {
            PushList.Clear();
        }
    }

    private ClipResult Clip(Vec3 from, Vec3 to, bool slides, float stepUp, bool fakePlane = false, bool specialHit = false, bool forceGround = false) =>
        seams.Clip(from, to, slides, stepUp, new ClipOptions(_slopeCorrect, fakePlane, specialHit), forceGround);

    /// <summary>
    /// The floor under a position, raised by <paramref name="height"/>: a clip straight down from it, with no slide and the end stood on the outdoor ground.
    /// Called through <see cref="IWorldSeams.AdjustBase"/>, where the oracle compares it.
    /// </summary>
    // orig: D6_AdjustBase_ (deep6.c); tests: WorldMoveOracleTests
    public Vec3 AdjustBase(Vec3 position, float height)
    {
        var floor = Clip(position, position with { Y = GroundSearchDepth }, false, GroundSearchStepUp, forceGround: true).End;
        return floor with { Y = floor.Y + height };
    }

    private static bool IsWalking(MoveRequest request) => (request.Mode & ModeWalking) != 0;

    // ---- clips: the wanted place against the world and the objects ----

    // orig: world_move_ (wcoll.c); the monster path
    private int ClipCreature(MoveRequest r)
    {
        var moving = r.Object;
        var creature = moving.Creature!;
        var wanted = creature.Position;
        var pushBy = VectorMath.Delta(r.OldPosition, wanted);
        // C: the step-up only counts on the floor and not against a ceiling
        var stepUp = (moving.State & PhysicsState.OnGround) != 0 && (moving.State & PhysicsState.AtCeiling) == 0 ? r.Radius : 0f;
        var first = Clip(r.OldPosition, creature.Position, IsWalking(r), stepUp);
        r.WallHit = first.Returned;
        creature.Position = first.End;
        var clip = first.ClipFlags;

        if (HeadInSolid(creature))
        {
            // C: x and z of the wanted place, y of the old one
            creature.Position = wanted with { Y = r.OldPosition.Y };
            if (!FixWallHang(r, creature))
            {
                moving.State &= ~(PhysicsState.Jumping | PhysicsState.JumpWish);
                MoveAlongWalls(r, creature);
            }
        }

        var baseBefore = moving.CollisionBase;
        moving.SetCollisionBase(creature.Position);
        var offset = VectorMath.Delta(creature.Position, moving.CollisionBase);
        var hit = seams.HitObjects(moving, baseBefore, moving.TileX >= 0, forgetLanding: true);     // C: g_ohit_top is cleared first: only this move's landing counts
        moving.CollisionBase = hit.CollisionBase;
        r.HitObject = hit.Result;
        if (hit.LandedOnTop)
        {
            clip |= ClipFloor;
        }
        if (r.HitObject != 0)
        {
            if (r.HitObject == ObjectTestPushedOut)
            {
                r.HitObject = 0;
            }
            if (r.HitObject == ObjectTestBlocked)
            {
                moving.CollisionBase = baseBefore;
                creature.Position = r.OldPosition;
                r.HitObject = 0;
                seams.EnterGrid(moving, creature.Position);
                ClearPushList(r);
                return clip;
            }
            creature.Position = VectorMath.Delta(offset, moving.CollisionBase);
            var again = Clip(r.OldPosition, creature.Position, false, 0f);
            r.WallHit = again.Returned;
            creature.Position = again.End;
            if (HeadInSolid(creature))
            {
                creature.Position = r.OldPosition;
            }
            moving.CollisionBase = VectorMath.Sum(creature.Position, offset);
        }
        seams.EnterGrid(moving, creature.Position);
        if ((clip & ClipFloor) != 0 && (creature.Flags2 & MoveFlags2.Sinking) != 0)
        {
            creature.Flags2 = (creature.Flags2 | MoveFlags2.Landed) & ~MoveFlags2.Sinking;
        }
        ClearPushList(r);
        PushOthers(r, pushBy);
        return clip;
    }

    private bool HeadInSolid(Creature creature)
    {
        var head = creature.Position with { Y = (float)((double)creature.Position.Y + creature.Height) };
        return Clip(creature.Position, head, false, 0f).EndsInSolid;
    }

    // orig: world_move_ (wcoll.c); its head-height retries after wColl_FixWallHang_ failed
    private void MoveAlongWalls(MoveRequest r, Creature creature)
    {
        var solid = true;
        var end = default(Vec3);
        if ((creature.Flags & MoveFlags.Hover) != 0)
        {
            // a flier first tries the move at head height, with no fake plane
            (solid, end) = TryAtHeadHeight(r, creature, fakePlane: false);
        }
        if (solid)
        {
            (solid, end) = TryAtHeadHeight(r, creature, fakePlane: true);
        }
        creature.Position = solid ? r.OldPosition : end;
    }

    // C: the head's start is rounded to a float, each step is rounded, and their sum is rounded
    private (bool Solid, Vec3 End) TryAtHeadHeight(MoveRequest r, Creature creature, bool fakePlane)
    {
        var start = r.OldPosition with { Y = (float)((double)r.OldPosition.Y + creature.Height) };
        var step = VectorMath.Delta(r.OldPosition, creature.Position);
        var head = Clip(start, VectorMath.Sum(start, step), IsWalking(r), 0f, fakePlane).End;
        // C: the clip rewrites its end, and that rewritten end is the answer
        var down = Clip(head, head with { Y = (float)((double)head.Y - creature.Height) }, false, 0f);
        return (down.EndsInSolid, down.End);
    }

    // orig: wColl_FixWallHang_ (wcoll.c); checked against the original
    private bool FixWallHang(MoveRequest r, Creature creature)
    {
        if (!IsWalking(r))
        {
            return true;
        }
        const float PushOut = 16f;
        var feetOld = r.OldPosition;
        var feetNew = creature.Position;
        var headOld = feetOld with { Y = (float)((double)feetOld.Y + creature.Height) };
        var headNew = feetNew with { Y = (float)((double)feetNew.Y + creature.Height) };

        var feetClip = Clip(feetOld, feetNew, true, 0f, specialHit: true);
        feetNew = feetClip.End;
        var feetLength = (float)VectorMath.Magnitude(VectorMath.Delta(feetOld, feetNew));
        var feetPush = VectorMath.Scale(feetClip.SpecialDirection, PushOut);

        var headClip = Clip(headOld, headNew, true, 0f, specialHit: true);
        headNew = headClip.End;
        var headLength = (float)VectorMath.Magnitude(VectorMath.Delta(headOld, headNew));
        var headPush = VectorMath.Scale(headClip.SpecialDirection, PushOut);

        // C: setbe, so a NaN length takes the feet's side
        if (X87.BelowOrEqual(feetLength, headLength))
        {
            feetNew = Clip(feetNew, VectorMath.Sum(feetNew, feetPush), true, 0f, fakePlane: true).End;
            var head = feetNew with { Y = (float)((double)feetNew.Y + creature.Height) };
            if (Clip(feetNew, head, false, 0f).EndsInSolid)
            {
                return false;
            }
        }
        else
        {
            headNew = Clip(headNew, VectorMath.Sum(headNew, headPush), true, 0f, fakePlane: true).End;
            // C: the clip rewrites its end, and that rewritten end is where the feet go
            var down = Clip(headNew, headNew with { Y = (float)((double)headNew.Y - creature.Height) }, false, 0f);
            if (down.EndsInSolid)
            {
                return false;
            }
            feetNew = down.End;
        }
        creature.Position = feetNew;
        return true;
    }

    // orig: world_move_ (wcoll.c); the prop path
    private int ClipProp(MoveRequest r)
    {
        var moving = r.Object;
        var pushBy = VectorMath.Delta(r.OldPosition, moving.Position);
        var first = Clip(r.OldPosition, moving.Position, IsWalking(r), r.Radius);
        r.WallHit = first.Returned;
        moving.Position = first.End;
        if (SettleAgainstObjects(r))
        {
            PushOthers(r, pushBy);
        }
        return first.ClipFlags;
    }

    // orig: world_move_ (wcoll.c); the item path
    private int ClipItem(MoveRequest r)
    {
        const float ItemClipDrop = 128f;
        var moving = r.Object;
        // C: items are clipped 128 lower than they are drawn: a real change of the position, undone by a second rounded sum
        moving.Position = moving.Position with { Y = (float)((double)moving.Position.Y + -ItemClipDrop) };
        var first = Clip(r.OldPosition, moving.Position, IsWalking(r), r.Radius);
        r.WallHit = first.Returned;
        moving.Position = first.End with { Y = (float)((double)first.End.Y + ItemClipDrop) };
        SettleAgainstObjects(r);
        return first.ClipFlags;
    }

    // Props and items after the clip; false when the object test refused the move outright.
    // orig: world_move_ (wcoll.c); the same block in both paths
    private bool SettleAgainstObjects(MoveRequest r)
    {
        var moving = r.Object;
        var baseBefore = moving.CollisionBase;
        moving.SetCollisionBase(moving.Position);
        var offset = VectorMath.Delta(moving.Position, moving.CollisionBase);
        var hit = seams.HitObjects(moving, baseBefore, moving.TileX >= 0);
        moving.CollisionBase = hit.CollisionBase;
        r.HitObject = hit.Result;
        var refused = false;
        if (r.HitObject != 0)
        {
            if (r.HitObject == ObjectTestPushedOut)
            {
                r.HitObject = 0;
            }
            if (r.HitObject == ObjectTestBlocked)
            {
                moving.CollisionBase = baseBefore;
                moving.Position = r.OldPosition;
                r.HitObject = 0;
                refused = true;
            }
            else
            {
                moving.Position = VectorMath.Delta(offset, moving.CollisionBase);
                var again = Clip(r.OldPosition, moving.Position, false, 0f);
                r.WallHit = again.Returned;
                moving.Position = again.End;
                moving.CollisionBase = VectorMath.Sum(moving.Position, offset);
            }
        }
        seams.MoveOnTerrain(moving, moving.Position);
        seams.EnterGrid(moving, moving.Position);
        ClearPushList(r);
        return !refused;
    }

    private void PushOthers(MoveRequest r, Vec3 pushBy)
    {
        if ((r.Mode & ModePushByVector) != 0)
        {
            seams.Push(r.Object, r.PushVector, this);
        }
        else if (r.HitObject != 0 && (r.Mode & ModeNoPush) == 0)
        {
            seams.Push(r.Object, pushBy, this);
        }
    }

    // ---- the object's state follows what the clip found ----

    // orig: world_move_ (wcoll.c); from the label after the three paths to its end
    private static void UpdateState(WorldObject moving, int clip, bool isProp, PhysicsFrame frame)
    {
        moving.State = (clip & ClipWall) != 0 ? moving.State | PhysicsState.AtWall : moving.State & ~PhysicsState.AtWall;
        if (isProp && moving.IsPropFixed)
        {
            moving.State &= ~(PhysicsState.Steep | PhysicsState.OnGround);
            moving.FallTime = 0f;
            return;
        }
        moving.State = (clip & ClipSteep) != 0 ? moving.State | PhysicsState.Steep : moving.State & ~PhysicsState.Steep;
        if ((clip & ClipFloor) != 0)
        {
            moving.State = (moving.State | PhysicsState.OnGround) & ~(PhysicsState.Jumping | PhysicsState.NoSideways);
            if (!isProp || (moving.State & PhysicsState.InLiquid) == 0)
            {
                moving.FallTime = 0f;
            }
            else
            {
                // a floating prop is not on the ground, and its time goes on
                moving.State &= ~PhysicsState.OnGround;
                moving.FallTime = (float)((double)frame.FrameTime + moving.FallTime);
            }
        }
        else
        {
            moving.State &= ~PhysicsState.OnGround;
            moving.FallTime = (float)((double)frame.FrameTime + moving.FallTime);
        }
        if ((clip & ClipCeiling) == 0)
        {
            moving.State &= ~PhysicsState.AtCeiling;
            return;
        }
        moving.State = (moving.State | PhysicsState.AtCeiling) & ~(PhysicsState.Jumping | PhysicsState.NoSideways | PhysicsState.JumpWish);
        if (isProp && (moving.State & PhysicsState.InLiquid) != 0)
        {
            moving.State &= ~PhysicsState.AtCeiling;
            return;
        }
        moving.FallTime = 0f;
    }

    // ---- physics: what happens to the wanted place before the clip ----

    /// <summary>Only the physics of a move: what happens to the wanted place before the clip.</summary>
    // orig: world_physics_ (wcoll.c); checked against the original; tests: WorldMoveOracleTests
    public void ApplyPhysics(MoveRequest r, PhysicsFrame frame)
    {
        switch (r.Object.Kind)
        {
            case ObjectKind.Prop:
                ApplyPropPhysics(r.Object, frame);
                break;
            case ObjectKind.Item:
                ApplyItemPhysics(r.Object, frame);
                break;
            case ObjectKind.Creature:
                ApplyCreaturePhysics(r, r.Object, r.Object.Creature!, frame);
                break;
        }
    }

    // orig: world_physics_ (wcoll.c); from L_0052A663
    private void ApplyPropPhysics(WorldObject prop, PhysicsFrame frame)
    {
        if (prop.IsPropFixed)
        {
            return;
        }
        prop.State &= ~PhysicsState.InLiquid;
        var at = prop.Position;
        var probe = at with { Y = (float)((double)at.Y + prop.ModelLift) };
        var area = seams.AreaAt(at);
        var surface = 0f;
        if (area != OutOfAnyArea)
        {
            var leaf = seams.LeafContents(area, probe);
            if (leaf == InSecondLiquid || (leaf == InWater && prop.PropFloats))
            {
                prop.State |= PhysicsState.InLiquid;
                surface = (float)((float)seams.BspWaterY(probe) - (double)prop.ModelLift);
            }
        }
        else if (seams.IsUnderTerrainWater(probe, out var terrainSurface) && prop.PropFloats)
        {
            prop.State |= PhysicsState.InLiquid;
            surface = (float)((double)terrainSurface - prop.ModelLift);
        }

        // C: the first fall uses the unrounded product; a running fall uses it rounded to a float
        var pull = (double)frame.Gravity * 100f;
        var pullStored = (float)pull;
        var firstFall = (float)(pull * frame.FrameTime * frame.FrameTime * frame.FrameTime);
        var y = prop.Position.Y;
        if ((prop.State & PhysicsState.InLiquid) != 0)
        {
            y = prop.FallTime != 0f
                ? (float)((double)pullStored * prop.FallTime * prop.FallTime * frame.FrameTime + y)
                : (float)((double)y + firstFall);
            if (X87.Above(y, surface))
            {
                y = surface;
                prop.FallTime = 0f;
            }
        }
        else
        {
            y = prop.FallTime != 0f
                ? (float)(y - (double)pullStored * prop.FallTime * prop.FallTime * frame.FrameTime)
                : (float)((double)y - firstFall);
        }
        prop.Position = prop.Position with { Y = y };
    }

    // orig: world_physics_ (wcoll.c); from L_0052A896
    private void ApplyItemPhysics(WorldObject item, PhysicsFrame frame)
    {
        var at = item.Position;
        var area = seams.AreaAt(at);
        if (area != OutOfAnyArea)
        {
            var probe = at with { Y = (float)((double)at.Y + -32f) };
            if (seams.LeafContents(area, probe) == InSecondLiquid)
            {
                item.Position = at with { Y = (float)(seams.BspWaterY(probe) + 16f) };
                item.State |= PhysicsState.InLiquid;
                item.FallTime = 0f;
                return;
            }
        }
        var pull = (float)((double)frame.Gravity * 100f);
        var fall = item.FallTime != 0f
            ? (double)pull * item.FallTime * item.FallTime * frame.FrameTime
            : (double)pull * frame.FrameTime * frame.FrameTime * frame.FrameTime;
        item.Position = at with { Y = (float)(at.Y - fall) };
    }

    // orig: world_physics_ (wcoll.c); from L_00529F22
    private void ApplyCreaturePhysics(MoveRequest r, WorldObject body, Creature c, PhysicsFrame frame)
    {
        if (body.Slot < PartySize && ClimbLadder(r, body, c, frame))
        {
            return;
        }
        var yBefore = c.Position.Y;
        var fallDirection = new Vec3(0f, -1f, 0f);
        _slopeCorrect = false;
        if ((c.Flags & (MoveFlags.Hover | MoveFlags.Levitate | MoveFlags.HeadUnder)) == 0)
        {
            FollowSlope(r.OldPosition, c, ref fallDirection);
            _slopeCorrect = true;
        }
        var yAfterSlope = c.Position.Y;

        ApplyVerticalRule(body, c, frame, fallDirection, yBefore, yAfterSlope);
        ApplyJump(r, body, c, frame);
        ApplyWallClimb(r, body, c, frame, yBefore, yAfterSlope);
        body.State &= ~PhysicsState.JumpWish;
        ApplyImpulse(c, frame);
    }

    // orig: world_physics_ (wcoll.c); L_00529F22 to L_00529FA4, party members only
    private bool ClimbLadder(MoveRequest r, WorldObject body, Creature c, PhysicsFrame frame)
    {
        float speed;
        if (seams.LadderSpeed(r) is { } onTurning)
        {
            speed = onTurning;
        }
        else if ((c.Flags2 & MoveFlags2.Ladder) != 0)
        {
            speed = LadderSpeed(c, r.OldPosition, GameRules);
            c.Flags2 &= ~MoveFlags2.Ladder;
        }
        else
        {
            return false;
        }
        c.Position = c.Position with { Y = (float)((double)speed * frame.FrameTime + c.Position.Y) };
        body.FallTime = 0f;
        return true;
    }

    // orig: Calc_LadderVelocity_ (wcoll.c); checked against the original
    private static float LadderVelocity(Creature c, Vec3 old)
    {
        var step = VectorMath.Delta(old, c.Position);
        if (VectorMath.IsAboutZero(step))
        {
            return 0f;
        }
        var y = (float)((double)VectorMath.Normalized(step).Y + 0.33f);
        // C: an integer comparison of the bits, so a positive NaN counts as above 1 and a negative one does not
        if (y > 1f || (float.IsNaN(y) && float.IsPositive(y)))
        {
            y = 1f;
        }
        if (X87.AboveOrEqual(0f, y))
        {
            return 0f;
        }
        var speed = (double)y * 16000f;
        return X87.BelowOrEqual(speed, 4000f) ? (float)speed : 4000f;
    }

    // orig: phys_setYmotion_ (wcoll.c); checked against the original
    private void FollowSlope(Vec3 old, Creature c, ref Vec3 fallDirection)
    {
        var wanted = c.Position;
        var length = (float)VectorMath.Magnitude(VectorMath.Delta(old, wanted));
        var floor = Clip(old, old with { Y = (float)((double)old.Y + -32.0) }, false, 0f);
        if (floor.FloorType == 0)
        {
            return;
        }
        var normal = floor.FloorNormal;
        // C: compares the bits with +1 and -1
        if (normal.Y is 1f or -1f)
        {
            c.Position = wanted with { Y = old.Y };
            return;
        }
        var local = seams.ToModel(floor.FloorBsp, wanted);
        // C: -(dot - distance), rounded when pushed as the scale
        var toPlane = (float)-(VectorMath.Dot(local, normal) - floor.FloorDistance);
        local = VectorMath.Sum(local, VectorMath.Scale(normal, toPlane));
        wanted = wanted with { Y = seams.ToWorld(floor.FloorBsp, local).Y };
        var step = VectorMath.Scale(VectorMath.Normalized(VectorMath.Delta(old, wanted)), length);
        c.Position = VectorMath.Sum(old, step);
        // C: jae, so a NaN normal is flipped too
        fallDirection = X87.AboveOrEqual(0f, normal.Y) ? normal : VectorMath.Negated(normal);
    }

    // orig: world_physics_ (wcoll.c); L_00529FE2 to L_0052A447
    private void ApplyVerticalRule(WorldObject body, Creature c, PhysicsFrame frame, Vec3 fallDirection, float yBefore, float yAfterSlope)
    {
        var flying = (c.Flags & (MoveFlags.Hover | MoveFlags.Levitate)) != 0;
        var inLiquid = (body.State & PhysicsState.InLiquid) != 0;
        if (c.Afflictions[Affliction.Asleep] != 0 || c.Afflictions[Affliction.Paralyzed] != 0 || c.DeathState != 0)
        {
            ApplyHeldFall(body, c, frame, inLiquid);
        }
        else if (!flying && (c.Flags & MoveFlags.InWater) == 0)
        {
            ApplyLandFall(body, c, frame, fallDirection, yAfterSlope);
        }
        else if (!flying && !inLiquid)
        {
            ApplySwim(body, c, frame, yBefore);
        }
        else if (!flying)
        {
            body.FallTime = 0f;
            FloatAtSurface(c);
        }
        else if ((c.Flags & MoveFlags.Hover) != 0)
        {
            ApplyHover(body, c, frame, inLiquid);
        }
    }

    // C: jae, so a NaN height is replaced
    private static void FloatAtSurface(Creature c)
    {
        var limit = (float)((double)c.WaterY + 16f);
        if (!X87.AboveOrEqual(c.Position.Y, limit))
        {
            c.Position = c.Position with { Y = limit };
        }
    }

    private static double RunningFall(float pullPerSecond, float fallTime, float frameTime) => (double)pullPerSecond * fallTime * fallTime * frameTime;

    // orig: world_physics_ (wcoll.c); L_0052A00F: held or dead
    private static void ApplyHeldFall(WorldObject body, Creature c, PhysicsFrame frame, bool inLiquid)
    {
        c.SinkTime = 0;
        if (inLiquid)
        {
            body.FallTime = 0f;
            FloatAtSurface(c);
            return;
        }
        var y = c.Position.Y;
        if (body.FallTime == 0f)
        {
            y = (float)((double)y + -8f);
        }
        else if ((c.Flags2 & MoveFlags2.Sinking) != 0)
        {
            y = (float)(y - (double)frame.SwimSink * 2f * frame.FrameTime);
        }
        else
        {
            y = (float)(y - (double)frame.Gravity * 100f * body.FallTime * body.FallTime * frame.FrameTime);
        }
        c.Position = c.Position with { Y = y };
    }

    // orig: world_physics_ (wcoll.c); L_0052A0BD: on land
    private static void ApplyLandFall(WorldObject body, Creature c, PhysicsFrame frame, Vec3 fallDirection, float yAfterSlope)
    {
        float fall = 8f;
        if (body.FallTime != 0f)
        {
            if ((c.Flags2 & MoveFlags2.Sinking) != 0)
            {
                c.Position = c.Position with { Y = (float)(yAfterSlope - (double)frame.SwimSink * 2f * frame.FrameTime) };
                return;
            }
            var pull = (double)frame.Gravity * ((c.Flags & MoveFlags.Impulse) != 0 ? 20f : 100f);
            fall = (float)(pull * body.FallTime * body.FallTime * frame.FrameTime);
        }
        c.Position = VectorMath.Sum(c.Position, VectorMath.Scale(fallDirection, fall));
    }

    // orig: world_physics_ (wcoll.c); L_0052A1D7: swimming
    private static void ApplySwim(WorldObject body, Creature c, PhysicsFrame frame, float yBefore)
    {
        if ((c.Flags2 & MoveFlags2.Moved) == 0)
        {
            c.Position = c.Position with { Y = (float)(c.Position.Y - (double)frame.SwimSink * frame.FrameTime) };
        }
        body.FallTime = 0f;
        if ((c.Flags & MoveFlags.Straight) != 0)
        {
            return;
        }
        // C: chopped to an int, as a float afterwards; the head test uses the unrounded sum
        var depth = (float)X87.Chop((double)c.Height * 0.8);
        if (!X87.Below((double)yBefore + c.Height, c.WaterY))
        {
            var lowest = (float)((double)c.WaterY - depth);
            if (!X87.AboveOrEqual(c.Position.Y, lowest))
            {
                c.Position = c.Position with { Y = lowest };
            }
        }
    }

    // orig: world_physics_ (wcoll.c); L_0052A2ED: flying
    private void ApplyHover(WorldObject body, Creature c, PhysicsFrame frame, bool inLiquid)
    {
        if (inLiquid)
        {
            body.FallTime = 0f;
            FloatAtSurface(c);
            c.SinkTime = 0;
            return;
        }
        if ((c.Flags & MoveFlags.Impulse) != 0)
        {
            return;
        }
        if (c.Action is 0 or 12)
        {
            var cruise = c.Type is { } type ? (int)type.CruiseHeight : 0;
            if (cruise <= 0)
            {
                cruise = DefaultCruiseHeight;
            }
            var floor = seams.AdjustBase(c.Position, cruise, this).Y;
            if (X87.Above(c.Position.Y, floor))
            {
                // C: fst, so the limit test sees the unrounded height
                var y = c.Position.Y - (double)frame.SwimSink * frame.FrameTime;
                c.Position = c.Position with { Y = X87.AboveOrEqual(y, floor) ? (float)y : floor };
            }
        }
        body.FallTime = 0f;
        c.SinkTime = 0;
    }

    // orig: world_physics_ (wcoll.c); L_0052A447
    private static void ApplyJump(MoveRequest r, WorldObject body, Creature c, PhysicsFrame frame)
    {
        if ((c.Flags & (MoveFlags.Hover | MoveFlags.InWater)) != 0)
        {
            return;
        }
        if ((body.State & PhysicsState.Jumping) == 0)
        {
            if ((body.State & PhysicsState.OnGround) == 0 || (body.State & PhysicsState.JumpWish) == 0)
            {
                return;
            }
            if ((body.State & PhysicsState.AtCeiling) != 0)
            {
                body.State |= PhysicsState.NoSideways;
            }
            body.State |= PhysicsState.Jumping;
        }
        c.Position = c.Position with { Y = (float)((double)frame.JumpVelocity * frame.FrameTime + c.Position.Y) };
        if ((body.State & PhysicsState.NoSideways) != 0)
        {
            c.Position = c.Position with { X = r.OldPosition.X, Z = r.OldPosition.Z };
        }
    }

    // orig: world_physics_ (wcoll.c); L_0052A4E2
    private void ApplyWallClimb(MoveRequest r, WorldObject body, Creature c, PhysicsFrame frame, float yBefore, float yAfterSlope)
    {
        if ((c.Flags & MoveFlags.Hover) != 0 || (body.State & PhysicsState.AtWall) == 0 || !seams.CanClimbWall(r, yAfterSlope))
        {
            return;
        }
        var y = (float)((double)frame.FrameTime * 512.0 + yAfterSlope);
        if (c.Type is { Class: WaterClimberClass } && (c.Flags & MoveFlags.InWater) != 0)
        {
            // BUG: the readable C says no truncation; __CHP does cut this to a whole number, it just has no fistp after it. As the original
            var top = (float)((double)c.WaterY - (float)X87.Truncate((double)c.Height * 0.8));
            if (X87.Above(y, top))
            {
                y = top;
            }
            if (!X87.AboveOrEqual(y, yBefore))
            {
                y = yBefore;
            }
        }
        c.Position = c.Position with { Y = y };
    }

    // orig: world_physics_ (wcoll.c); from L_0052A590
    private static void ApplyImpulse(Creature c, PhysicsFrame frame)
    {
        if ((c.Flags & MoveFlags.Impulse) == 0)
        {
            return;
        }
        var travelled = (float)((double)c.ImpulseSpeed * frame.FrameTime);
        c.Position = VectorMath.Sum(c.Position, VectorMath.Scale(c.ImpulseDirection, travelled));
        var speed = c.ImpulseSpeed - (double)travelled * 2f;
        c.ImpulseSpeed = (float)speed;
        // C: fst, jae (a NaN ends it); BUG 1.1.21e (fixed in both modes): a walk frame under 44.5 ms tests the 45 ms travel, else fast displays end it early
        if (!X87.AboveOrEqual(speed * (frame.DesignPace && frame.FrameTime is > 0f and < 0.0445f ? Events.EventWorld.DesignFrameMs / 1000.0 : frame.FrameTime), 16f))
        {
            c.ImpulseSpeed = 0f;
            c.ImpulseDirection = default;
            c.Flags &= ~MoveFlags.Impulse;
        }
    }
}
