using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>What the move chain calls outside itself, answered by the ported C#: the world clip, the object tests, the push, the grid, the registry and the turning objects.</summary>
// new: the composition the oracle tests make call by call (WorldMoveOracleTests.cs), without a recording
public sealed class WalkMoveSeams : IWorldSeams
{
    private readonly WalkLevel _level;
    private readonly ObjectWorld _world;
    private readonly WorldClip _clip;
    private readonly ObjectCollider _collider;
    private readonly Party _party;
    private readonly WalkLevelData _data;
    private readonly TerrainRegistry _registry;
    private readonly TurningObjects _turning;
    private readonly TurningMover _turningMover;

    /// <summary>The turning objects' own moves and turns.</summary>
    public TurningMover TurningMover => _turningMover;

    /// <summary>The rules the turning objects' moves play with (switch 8.19b-ships).</summary>
    public RuleSets.GameRules GameRules { set => _turningMover.GameRules = value; }
    private readonly Pusher _pusher;

    /// <summary>The push code, which a latched prop's drag also asks for its stack.</summary>
    public Pusher Pusher { get; }
    private readonly Func<int> _wavePhase;

    /// <summary>The seams over one level; <paramref name="wavePhase"/> reads the frame's phase of the water.</summary>
    public WalkMoveSeams(WalkLevel level, ObjectWorld world, WorldClip clip, ObjectCollider collider, Party party, WalkLevelData data, TerrainRegistry registry, TurningObjects turning, Func<int> wavePhase)
    {
        (_level, _world, _clip, _collider, _party, _data, _registry, _turning, _wavePhase) = (level, world, clip, collider, party, data, registry, turning, wavePhase);
        _turningMover = new TurningMover(world, turning, level, this);
        _pusher = new Pusher(world, this);
        Pusher = _pusher;
    }

    /// <inheritdoc />
    public ClipResult Clip(Vec3 from, Vec3 to, bool slides, float stepUp, ClipOptions options, bool forceGround = false) => _clip.Clip(from, to, slides, stepUp, options, forceGround);

    /// <inheritdoc />
    public ObjectHit HitObjects(WorldObject moving, Vec3 baseBefore, bool onTile, bool forgetLanding = false)
    {
        if (forgetLanding)
        {
            _collider.LandedOnTop = false;
        }
        var result = _collider.Slide(moving, baseBefore, onTile);
        return new ObjectHit(result, moving.CollisionBase, _collider.LandedOnTop, _collider.HitFromBelow);
    }

    /// <inheritdoc />
    public void Push(WorldObject moving, Vec3 by, WorldMover mover) => _pusher.Push(moving, by, mover);

    /// <inheritdoc />
    public ObjectHit Stop(WorldObject moving, Vec3 baseBefore, bool onTile)
    {
        var result = _collider.Stop(moving, baseBefore, onTile);
        return new ObjectHit(result, moving.CollisionBase, _collider.LandedOnTop, _collider.HitFromBelow);
    }

    /// <inheritdoc />
    public void MoveFromPush(MoveRequest request, WorldMover mover) => mover.Move(request, mover.Frame);

    /// <summary>The riders of a mount are seated on it (set by the walk once its mount table is built); null: nothing rides.</summary>
    public Action<int, int>? SeatRiders { get; set; }

    /// <summary>A pushed mount's riders are seated where it now stands.</summary>
    // orig: SetMonsterMount_ (monster.c); C# (MountSeating.Seat), as liftpush_r_, rotpush_r_, objpush_r_ and MoveGraphObj_ call it
    public void Mount(int slot, short mount) => SeatRiders?.Invoke(slot, mount);

    /// <inheritdoc />
    public float? LadderSpeed(MoveRequest request) => request.Object.Creature is { } climber ? _turning.LadderSpeed(_clip, climber, request.OldPosition) : null;

    /// <inheritdoc />
    public bool CanClimbWall(MoveRequest request, float yAfterSlope) => WallClimb.CanClimb(request, yAfterSlope, _party, _level);

    /// <inheritdoc />
    public Vec3 AdjustBase(Vec3 position, float height, WorldMover mover) => mover.AdjustBase(position, height);

    /// <inheritdoc />
    public int AreaAt(Vec3 position) => _level.AreaAt(position);

    /// <inheritdoc />
    public int LeafContents(int area, Vec3 point) => _level.LeafContents(area, point);

    /// <inheritdoc />
    public double BspWaterY(Vec3 point) => _clip.WaterSurface(point);

    /// <inheritdoc />
    public bool IsUnderTerrainWater(Vec3 point, out float surface) => _data.Water.IsUnderwater(point, _wavePhase(), out surface);

    /// <inheritdoc />
    public Vec3 ToModel(int bsp, Vec3 point) => _level.Area(bsp).ToBsp(point);

    /// <inheritdoc />
    public Vec3 ToWorld(int bsp, Vec3 point) => _level.Area(bsp).ToWorld(point);

    /// <inheritdoc />
    public void LeaveGrid(WorldObject moving, Vec3 position) => _world.Grid.Remove(moving, position);

    /// <inheritdoc />
    public void EnterGrid(WorldObject moving, Vec3 position) => _world.Grid.Add(moving, position);

    /// <inheritdoc />
    public void MoveOnTerrain(WorldObject moving, Vec3 position) => _registry.Move(moving, position);

    /// <inheritdoc />
    public void MoveTurningBody(MoveRequest request, WorldMover mover) => _turningMover.Move(request, mover.Frame, mover.PushList);

    /// <summary>A creature's turn towards a heading, answering the heading reached (set by the world, the party's own); null: it does not turn.</summary>
    public Func<int, int, int>? Rotate { get; set; }

    /// <inheritdoc />
    /// <remarks>A ship that runs aground turns away (its own turn, <see cref="Creatures.ShipTurning"/>).</remarks>
    // orig: MonsterRotate_ (monster.c); C# (CreatureTurning.Rotate, through Rotate)
    public void TurnCreature(int slot, int heading) => Rotate?.Invoke(slot, heading);
}
