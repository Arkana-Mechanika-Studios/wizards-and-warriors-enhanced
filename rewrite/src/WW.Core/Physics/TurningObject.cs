using WW.Core.Collision;

namespace WW.Core.Physics;

/// <summary>
/// A turning object (<c>ROTOBJ</c>): an object of the world that carries a model of its own, which turns with the object's heading. Ships and rafts are creatures
/// built this way (<c>LoadMonsterGFX_</c> makes one when the template says so). Its place and heading are its <see cref="Body"/>'s.
/// </summary>
// orig: NewRotObject_ (rotobj.c); the 48-byte ROTOBJ: +0 model, +4 the graphic object, +8 flags, +12 .. +44 below
public sealed class TurningObject
{
    private const float WorldToModel = 0.0625f;
    private const float ModelToWorld = 16f;
    private const int ClippingHull = 1;
    private const int FreeSearchSteps = 16;
    private const int FreeSearchFarthest = 64;
    // orig: s_vFreeDirs (rotobj.c); up, the four sides, four diagonals, down, by x, y, z; each is normalised before use
    private static ReadOnlySpan<float> FreeDirections => [0f, 1f, 0f, 1f, 0f, 0f, -1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, -1f, 1f, 0f, 1f, -1f, 0f, -1f, 1f, 0f, -1f, -1f, 0f, 1f, 0f, -1f, 0f];

    private const uint ShipKind = 2;
    // orig: NewRotObject_ (rotobj.c); the turn it sets
    private const int StartTurnDirection = 1;

    /// <summary>
    /// A new turning object on <paramref name="body"/>: its model and kind; a ship (flag 2) gets its four motion profiles, started, and turns +1 when aground.
    /// </summary>
    // orig: NewRotObject_ (rotobj.c)
    // C: the heave, roll and pitch start 0; the turn wish (+36) and, without flag 2, the turn (+44) are left as malloc_ gave them: 0 here
    public static TurningObject Make(TurningModel model, WorldObject body, uint flags)
    {
        var ship = (flags & ShipKind) != 0;
        return new TurningObject
        {
            Model = model,
            Body = body,
            Flags = flags,
            // C: the profiles at +16, +24, +32 and +40 are started as 0, 2, 1 and 3
            Bodies = ship ? [PhysicsBody.Initial(0), PhysicsBody.Initial(2), PhysicsBody.Initial(1), PhysicsBody.Initial(3)] : null,
            TurnDirection = ship ? StartTurnDirection : 0,
        };
    }

    /// <summary>The state a save keeps of it: the flags, and for a ship the heave, roll, pitch, turn and the first three profiles.</summary>
    // orig: RObj_Write_ (rotobj.c)
    public SavedTurning Saved() => new(Flags, (Flags & ShipKind) == 0 ? null : new ShipMotion(Heave, Roll, Pitch, TurnDirection, Bodies![0].State, Bodies[1].State, Bodies[2].State));

    /// <summary>Takes what a save kept: the flags, and with flag 2 the ship's motion; the fourth profile keeps its start.</summary>
    // orig: RObj_Read_ (rotobj.c)
    // C: the profiles are read into those NewRotObject_ made; a saved ship's record on an object made without them is not in the game's data
    public void Restore(SavedTurning saved)
    {
        Flags = saved.Flags;
        if (saved.Ship is not { } m)
        {
            return;
        }
        var b = Bodies ?? throw new InvalidOperationException("a ship's saved motion on a turning object made without its profiles");
        (Heave, Roll, Pitch, TurnDirection) = (m.Heave, m.Roll, m.Pitch, m.TurnDirection);
        b[0].Take(m.First);
        b[1].Take(m.Second);
        b[2].Take(m.Third);
    }

    /// <summary>+0: its model.</summary>
    public required TurningModel Model { get; init; }

    /// <summary>+4: the object it belongs to, whose position and heading place the model.</summary>
    public required WorldObject Body { get; init; }

    /// <summary>+8: bit 1 the turning kind moved by <c>move_NormalRot_</c>, bit 2 a ship with motion profiles.</summary>
    public uint Flags { get; set; }

    /// <summary>+12: the heave, from the first profile; a warship's height is set to it.</summary>
    public float Heave { get; set; }

    /// <summary>+16, +24, +32, +40: the four motion profiles of a ship (null for the other kind). The third is run twice, the fourth never (see <see cref="SetPhysics"/>).</summary>
    public PhysicsBody[]? Bodies { get; init; }

    /// <summary>+20: the third and fourth profiles' distances added (meaning UNCERTAIN: a roll the renderer reads).</summary>
    public float Roll { get; set; }

    /// <summary>+28: the second profile's distance, copied as bits (meaning UNCERTAIN: a pitch the renderer reads).</summary>
    public float Pitch { get; set; }

    /// <summary>+36: a turn wish (meaning UNCERTAIN), handed to a profile run that ignores it and cleared after.</summary>
    public float TurnWish { get; set; }

    /// <summary>+44: which way a ship that ran aground turns, +1 or -1 (0: it does not).</summary>
    public int TurnDirection { get; set; }

    /// <summary>
    /// The ship's motion this frame: three profiles run on by the frame time, the heave, roll and pitch read from them. The original's fourth call passes the
    /// third profile again with a mode that does nothing, so the fourth profile never moves.
    /// </summary>
    // orig: RotObj_SetPhysics_ (rotobj.c); checked against the original; tests: WorldMoveOracleTests
    // C: the heave goes through fld and fstp, the pitch is copied as an integer
    public void SetPhysics(float frameTime)
    {
        var b = Bodies!;
        b[0].Advance(frameTime, 0);
        b[2].Advance(frameTime, 1);
        b[1].Advance(frameTime, 2);
        b[1].Advance(frameTime, 3);
        Heave = X87.LoadStore(b[0].Distance);
        Pitch = b[2].Distance;
        Roll = (float)((double)b[1].Distance + b[3].Distance);
        TurnWish = 0f;
    }

    /// <summary>A world point in the model's space: the offset from the body, a sixteenth of it, turned back by the heading.</summary>
    // orig: World2RotObjTrans_ (rotobj.c); checked against the original; tests: WorldMoveOracleTests
    // C: the heading is cut to a whole step (__CHP, fistp); the turn back is the transpose of Mat3_RotateY_'s turn
    public Vec3 ToModel(Vec3 world)
    {
        var back = Turn().Transposed();
        return VectorMath.Rotate(VectorMath.Scale(VectorMath.Delta(Body.Position, world), WorldToModel), back);
    }

    /// <summary>A model-space point in the world: turned by the heading, sixteen times, from the body.</summary>
    // orig: RotObj2WorldTrans_ (rotobj.c); checked against the original; tests: WorldMoveOracleTests
    public Vec3 ToWorld(Vec3 model) => VectorMath.Sum(Body.Position, VectorMath.Scale(VectorMath.Rotate(model, Turn()), ModelToWorld));

    /// <summary>Whether a model-space point is not in the model's solid (hull 1).</summary>
    // orig: RObj_IsValidSpace_ (rotobj.c); as the original behaves, inlined in RObj_FindFreeSpace_; tests: WorldMoveOracleTests
    public bool IsFreeAt(Vec3 model) => Model.ContentsAt(model, ClippingHull) != CollisionHull.Solid;

    /// <summary>
    /// A free place near a world point: the point itself, or the first of ten directions at 16, 32, 48 and 64 model units that is not solid. Null when none is;
    /// a found place comes back through the model's space, so it can differ from the point in its last bits.
    /// </summary>
    // orig: RObj_FindFreeSpace_ (rotobj.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the direction is normalised each time (VectorNormalize_), then scaled by the step as a float and added before the point (scaled + point)
    public Vec3? FindFreeSpace(Vec3 world)
    {
        var at = ToModel(world);
        if (IsFreeAt(at))
        {
            return ToWorld(at);
        }
        for (var d = 0; d < FreeDirections.Length; d += 3)
        {
            var unit = VectorMath.Normalized(new Vec3(FreeDirections[d], FreeDirections[d + 1], FreeDirections[d + 2]));
            for (var step = FreeSearchSteps; step <= FreeSearchFarthest; step += FreeSearchSteps)
            {
                var place = VectorMath.Sum(VectorMath.Scale(unit, step), at);
                if (IsFreeAt(place))
                {
                    return ToWorld(place);
                }
            }
        }
        return null;
    }

    /// <summary>
    /// Whether moving the object by a model-space step would make its footprint (the model's x-z rectangle, turned with the object, moved, at the body) touch
    /// <paramref name="other"/>'s: each edge is tried both ways against the four planes around the other's footprint.
    /// </summary>
    // orig: RotObj_MoveCollide_ (rotobj.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the corners run (min x, min z), (min x, max z), (max x, max z), (max x, min z); each is turned, the step added, times 16, the body's place added
    public bool MoveCollides(Vec3 step, TurningObject other)
    {
        var (mins, maxs) = (Model.Mover.Models[0].Mins, Model.Mover.Models[0].Maxs);
        Vec3[] corners = [new(mins.X, 0f, mins.Z), new(mins.X, 0f, maxs.Z), new(maxs.X, 0f, maxs.Z), new(maxs.X, 0f, mins.Z)];
        var turn = Turn();
        for (var i = 0; i < corners.Length; i++)
        {
            corners[i] = InWorld(corners[i], turn, step);
        }
        var around = other.Footprint();
        for (var i = 0; i < corners.Length; i++)
        {
            var next = corners[(i + 1) & 3];
            if (around.Stops(corners[i], next) || around.Stops(next, corners[i]))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Whether the object's footprint, turned to its heading plus <paramref name="angle"/>, would cut into <paramref name="other"/>'s footprint.</summary>
    // orig: RotObj_RotateCollide_ (rotobj.c); as the original behaves: the corners of MoveCollides, each turned, scaled by 16 and put at the body
    // C: the heading and the angle are summed unrounded before the chop
    public bool TurnCollides(float angle, TurningObject other)
    {
        var (mins, maxs) = (Model.Mover.Models[0].Mins, Model.Mover.Models[0].Maxs);
        Vec3[] corners = [new(mins.X, 0f, mins.Z), new(mins.X, 0f, maxs.Z), new(maxs.X, 0f, maxs.Z), new(maxs.X, 0f, mins.Z)];
        var turn = TrigTables.Game.TurnY(X87.Chop((double)Body.Heading + angle));
        for (var i = 0; i < corners.Length; i++)
        {
            corners[i] = VectorMath.Sum(VectorMath.Scale(VectorMath.Rotate(corners[i], turn), ModelToWorld), Body.Position);
        }
        var around = other.Footprint();
        for (var i = 0; i < corners.Length; i++)
        {
            var next = corners[(i + 1) & 3];
            if (around.Stops(corners[i], next) || around.Stops(next, corners[i]))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The four planes around the object's footprint in the world, facing out: ahead, behind, right, left. All four stand at the model's z extent from the
    /// body, and the last two take their distance with the second plane's normal: the original's square footprint, kept.
    /// </summary>
    // orig: RotObj_MakeCollideBSP_ (rotobj.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the extent is |max z x 16.0| rounded to a float; the first, third and fourth planes keep their y and z sums unrounded into the dot
    public Footprint Footprint()
    {
        var turn = Turn();
        var extent = (float)X87.Abs((double)Model.Mover.Models[0].Maxs.Z * FootprintScale);
        var ahead = VectorMath.Rotate(new Vec3(0f, 0f, 1f), turn);
        var behind = VectorMath.Rotate(new Vec3(0f, 0f, -1f), turn);
        var right = VectorMath.Rotate(new Vec3(1f, 0f, 0f), turn);
        var left = VectorMath.Rotate(new Vec3(-1f, 0f, 0f), turn);
        return new Footprint(
        [
            new HullPlane(ahead, OpenDistance(ahead, ahead, extent)),
            new HullPlane(behind, StoredDistance(behind, extent)),
            new HullPlane(right, OpenDistance(right, behind, extent)),
            new HullPlane(left, OpenDistance(left, behind, extent)),
        ]);
    }

    /// <summary>
    /// Whether a ship may move by a model-space step: both bow corners (min x and max x at max z) must lie outside every interior and over water on the map.
    /// Each corner's verdict is written to <paramref name="bowCorners"/> (1 over water, 0 not), except a corner west or north of the map, whose old verdict stays.
    /// </summary>
    // orig: RotObj_MoveIsValid_ (rotobj.c); checked against the original; tests: WorldMoveOracleTests
    // C: the tile is (int)x >> 10, (int)z >> 10 (__CHP), tested only for not negative: the original reads its byte +24 whatever the map's size
    public bool MoveIsValid(Vec3 step, int[] bowCorners, Func<Vec3, int> areaAt, Func<int, int, byte> tileWater)
    {
        var (mins, maxs) = (Model.Mover.Models[0].Mins, Model.Mover.Models[0].Maxs);
        Vec3[] corners = [new(mins.X, 0f, maxs.Z), new(maxs.X, 0f, maxs.Z)];
        var turn = Turn();
        var valid = true;
        for (var i = 0; i < corners.Length; i++)
        {
            var at = InWorld(corners[i], turn, step);
            if (areaAt(at) != NoArea)
            {
                valid = false;
                bowCorners[i] = 0;
                continue;
            }
            var x = X87.Chop(at.X) >> TerrainTiles.TileShift;
            var z = X87.Chop(at.Z) >> TerrainTiles.TileShift;
            if (x >= 0 && z >= 0)
            {
                var overWater = tileWater(x, z) != 0;
                valid &= overWater;
                bowCorners[i] = overWater ? 1 : 0;
            }
        }
        return valid;
    }

    private const double FootprintScale = 16.0;
    private const int NoArea = -1;

    // orig: RotObj_MoveCollide_, RotObj_MoveIsValid_ (rotobj.c); a model-space corner turned, stepped, scaled and placed, each step stored
    private Vec3 InWorld(Vec3 corner, Mat3 turn, Vec3 step) =>
        VectorMath.Sum(VectorMath.Scale(VectorMath.Sum(VectorMath.Rotate(corner, turn), step), ModelToWorld), Body.Position);

    // orig: RotObj_MakeCollideBSP_ (rotobj.c)
    // the first, third and fourth planes: x stored, y and z kept in the register (fst), dotted with dot's normal
    private float OpenDistance(Vec3 normal, Vec3 dot, float extent)
    {
        var p = VectorMath.Scale(normal, extent);
        var x = (float)((double)Body.Position.X + p.X);
        var y = (double)Body.Position.Y + p.Y;
        var z = (double)Body.Position.Z + p.Z;
        return (float)(y * dot.Y + (double)x * dot.X + z * dot.Z);
    }

    // orig: RotObj_MakeCollideBSP_ (rotobj.c); the second plane: the point stored as floats before the dot
    private float StoredDistance(Vec3 normal, float extent) => (float)VectorMath.Dot(VectorMath.Sum(Body.Position, VectorMath.Scale(normal, extent)), normal);

    // orig: World2RotObjTrans_ (rotobj.c); its turn
    private Mat3 Turn() => TrigTables.Game.TurnY(X87.Chop(Body.Heading));
}

/// <summary>A turning object as a save keeps it (<c>RObj_Write_</c>): its flags, and a ship's motion when flag 2 is set.</summary>
/// <param name="Flags">+8.</param>
/// <param name="Ship">The ship's motion; null without flag 2.</param>
// orig: RObj_Write_, RObj_Read_ (rotobj.c); the record after a creature's block (SegWrite_MonsterData_, SegRead_MonsterData_)
public sealed record SavedTurning(uint Flags, ShipMotion? Ship);

/// <summary>A ship's motion as a save keeps it, in the file's order: the heave, the profile at +16, the roll, at +24, the pitch, at +32, the turn.</summary>
/// <param name="Heave">+12.</param>
/// <param name="Roll">+20.</param>
/// <param name="Pitch">+28.</param>
/// <param name="TurnDirection">+44.</param>
/// <param name="First">The profile at +16.</param>
/// <param name="Second">The profile at +24.</param>
/// <param name="Third">The profile at +32.</param>
// orig: RObj_Write_ (rotobj.c); its 100 bytes after the flags
public sealed record ShipMotion(float Heave, float Roll, float Pitch, int TurnDirection, MotionProfile First, MotionProfile Second, MotionProfile Third);
