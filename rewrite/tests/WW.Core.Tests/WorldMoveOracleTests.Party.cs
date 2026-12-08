using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.PartyMovement;

namespace WW.Core.Tests;

/// <summary>
/// The party's wanted place is C# (<see cref="BodyInertia"/>, <see cref="PartySteering"/>, <see cref="MarchingOrder"/>). Stream version 8 gives the
/// three boundaries (partyoracle.c): R_BODY around <c>ViewCam_Walking_</c>, R_STEER around <c>D6ProcessMoveIO_</c> (its world queries and its <c>world_move_</c>
/// inside, as chain calls), R_MARCH around the marching-order block of <c>MonsterUpdatePC_</c>. At each entry the C# takes the original's state (free-running it
/// counts every field that differs from its own as an outside write, by name); at each exit every field the code owns is compared bit for bit; at the move inside
/// the steering the wanted place, the request and the move flags are compared before the move runs, and are not taken from the record.
/// </summary>
public sealed partial class WorldMoveOracleTests
{
    private const byte RecordBody = 24, RecordBodyExit = 25, RecordSteer = 26, RecordSteerExit = 27, RecordMarch = 28, RecordMarchExit = 29, RecordBodyBuilt = 30, RecordSteerBuilt = 31;
    private const byte SFace = 26;

    /// <summary>A creature and its object as partyoracle.c's put_member writes them (198 bytes).</summary>
    private sealed class MemberRecord
    {
        public int Slot, Flags, FallStart, PathCost, LockedTarget, Player;
        public uint Object;
        public short InUse, Death, Riding, Mount;
        public ushort Action;
        public Vec3 Position, Angles, LastStep, ImpulseDirection, CollisionBase;
        public Mat3 Orientation;
        public float WaterY, Height, WalkSpeed, MoveBudget, ImpulseSpeed, FallTime, Lift;
        public short[] PathState = new short[6];
        public byte MoveFlags, MoveFlags2, Fade, HasTemplate, Kind, State, Visible, LightFlags, HasTurning, TurningFlags, Group, Follow;
        public uint[] Traits = new uint[3];

        public static MemberRecord Read(Stream s)
        {
            var r = new MemberRecord { Slot = s.S32(), Object = s.U32(), InUse = s.S16(), Flags = s.S32(), Position = s.V(), Angles = s.V() };
            r.Orientation = new Mat3(s.F32(), s.F32(), s.F32(), s.F32(), s.F32(), s.F32(), s.F32(), s.F32(), s.F32());
            r.WaterY = s.F32();
            r.LastStep = s.V();
            r.Height = s.F32();
            r.FallStart = s.S32();
            r.WalkSpeed = s.F32();
            r.MoveBudget = s.F32();
            r.PathCost = s.S32();
            for (var i = 0; i < 6; i++)
            {
                r.PathState[i] = s.S16();
            }
            r.LockedTarget = s.S32();
            r.Action = s.U16();
            r.Death = s.S16();
            r.ImpulseDirection = s.V();
            r.ImpulseSpeed = s.F32();
            r.MoveFlags = s.U8();
            r.MoveFlags2 = s.U8();
            r.Riding = s.S16();
            r.Mount = s.S16();
            r.Fade = s.U8();
            r.HasTemplate = s.U8();
            r.Kind = s.U8();
            r.CollisionBase = s.V();
            r.FallTime = s.F32();
            r.State = s.U8();
            r.Visible = s.U8();
            r.LightFlags = s.U8();
            r.HasTurning = s.U8();
            r.TurningFlags = s.U8();
            r.Lift = s.F32();
            r.Player = s.S32();
            r.Group = s.U8();
            r.Follow = s.U8();
            for (var i = 0; i < 3; i++)
            {
                r.Traits[i] = s.U32();
            }
            return r;
        }
    }

    /// <summary>body.c's globals and the frame's vectors as put_body writes them (108 bytes).</summary>
    private sealed record BodyRecord(int[] Inertia, int BodyMs, int BobMs, MovementKeys Keys, int DoBob, FrameClock Clock, Vec3 Turn, Vec3 Step, Vec3 MouseAdjust, float Roll)
    {
        public static BodyRecord Read(Stream s)
        {
            var it = new int[8];
            for (var i = 0; i < 8; i++)
            {
                it[i] = s.S32();
            }
            var bodyMs = s.S32();
            var bobMs = s.S32();
            var k = s.Bytes(12);
            var keys = new MovementKeys(k[0] != 0, k[1] != 0, k[2] != 0, k[3] != 0, k[4] != 0, k[5] != 0, k[6] != 0, k[7] != 0, k[8] != 0, k[9] != 0, k[10] != 0, k[11] != 0);
            var doBob = s.S32();
            var clock = new FrameClock(s.S32(), s.F32(), s.F32());
            return new BodyRecord(it, bodyMs, bobMs, keys, doBob, clock, s.V(), s.V(), s.V(), s.F32());
        }
    }

    /// <summary>The party-wide state of one member as put_motion writes it.</summary>
    private sealed record MotionRecord(Vec3 Camera, short Order, byte Spoke, float Accum, int Scream, int AutoJump, int PanelDirty, Vec3 Delta, int DoBob, Vec3 Turn, Vec3 Step)
    {
        public static MotionRecord Read(Stream s) =>
            new(s.V(), s.S16(), s.U8(), s.F32(), s.S32(), s.S32(), s.S32(), s.V(), s.S32(), s.V(), s.V());
    }

    private sealed partial class Replay : IPartySeams, IMarchingSeams
    {
        private readonly BodyInertia _body = new();
        private readonly SteeringVectors _vectors = new();
        private readonly PartyMotion _motion = new();
        private readonly Characters.Party _partyRecords = new();

        // the six records, made at the start, each sharing its affliction and mana words with its creature (MemberStatusWords), as the original's memory
        private void MakePartyRecords()
        {
            for (var slot = 0; slot < Characters.Party.Size; slot++)
            {
                var record = new PartyMember();
                _partyRecords[slot] = record;
                _table[slot].ShareMemberRecord(record);
            }
        }
        private PartySteering? _steering;
        private MarchingOrder? _marching;
        private MoveRequest? _steerRequest, _lastMoveRequest;
        private bool _bodySinceSteer;
        private uint _steerFrame;

        /// <summary>The party's code at its boundaries: calls, built ones, and what each met.</summary>
        public long PartyCalls, PartyBuilt;

        /// <summary>A debugging aid (WW_WALK=from:to): the kinds and seams of the records between two offsets.</summary>
        public string Walk(int from, int to)
        {
            var list = new List<string>();
            _in.At = from;
            while (_in.At < to && list.Count < 400)
            {
                var at = _in.At;
                var kind = _in.Peek;
                list.Add($"{at}:{kind}" + (kind is RecordCall or RecordBack ? "/" + _in.Raw(_in.At + 1) : ""));
                try
                {
                    _in.SkipRecord();
                }
                catch (Exception e)
                {
                    list.Add("stop: " + e.Message);
                    break;
                }
            }
            return string.Join(" ", list);
        }

        private PartySteering Steering => _steering ??= new PartySteering(_world, _partyRecords, _motion, _body, this);
        private MarchingOrder Marching => _marching ??= new MarchingOrder(_world, _motion, this);

        // ---- entries: the original's state is taken; free-running a field that differs from the C#'s own was written outside the chain ----

        private float In(float mine, float theirs, string name)
        {
            if (_free && Bits(mine) != Bits(theirs)) { Outside("party: " + name); }
            return theirs;
        }

        private Vec3 In(Vec3 mine, Vec3 theirs, string name)
        {
            if (_free && Bits(mine) != Bits(theirs)) { Outside("party: " + name); }
            return theirs;
        }

        private T InI<T>(T mine, T theirs, string name) where T : IEquatable<T>
        {
            if (_free && !mine.Equals(theirs)) { Outside("party: " + name); }
            return theirs;
        }

        private Mat3 In(Mat3 mine, Mat3 theirs, string name)
        {
            if (_free && !SameMatrixBits(mine, theirs)) { Outside("party: " + name); }
            return theirs;
        }

        private static bool SameMatrixBits(Mat3 a, Mat3 b) =>
            Bits(new Vec3(a.M00, a.M01, a.M02)) == Bits(new Vec3(b.M00, b.M01, b.M02)) && Bits(new Vec3(a.M10, a.M11, a.M12)) == Bits(new Vec3(b.M10, b.M11, b.M12))
            && Bits(new Vec3(a.M20, a.M21, a.M22)) == Bits(new Vec3(b.M20, b.M21, b.M22));

        /// <summary>A member record into the C#'s object of its address, which becomes its slot's creature object.</summary>
        private WorldObject TakeMember(MemberRecord r, string who)
        {
            var o = Mine(r.Object);
            _world.CreatureObjects[r.Slot] = o;
            var c = o.Creature = _table[r.Slot];
            c.InUse = InI(c.InUse, r.InUse, who + " in use");
            c.AiFlags = InI(c.AiFlags, r.Flags, who + " flags");
            c.Position = In(c.Position, r.Position, who + " pos");
            c.Angles = In(c.Angles, r.Angles, who + " angle");
            c.Orientation = In(c.Orientation, r.Orientation, who + " mat");
            c.WaterY = In(c.WaterY, r.WaterY, who + " water_y");
            c.LastStep = In(c.LastStep, r.LastStep, who + " last_displacement");
            c.Height = In(c.Height, r.Height, who + " height");
            c.FallStart = InI(c.FallStart, r.FallStart, who + " fall_start_height");
            c.WalkSpeed = In(c.WalkSpeed, r.WalkSpeed, who + " walk_speed");
            c.MoveBudget = In(c.MoveBudget, r.MoveBudget, who + " budget");
            c.PathCost = InI(c.PathCost, r.PathCost, who + " path cost");
            for (var i = 0; i < 6; i++)
            {
                c.PathState[i] = InI(c.PathState[i], r.PathState[i], who + " path_state");
            }
            c.LockedTarget = InI(c.LockedTarget, r.LockedTarget, who + " previous_target");
            c.Action = InI(c.Action, r.Action, who + " action");
            c.DeathState = InI(c.DeathState, r.Death, who + " death state");
            c.ImpulseDirection = In(c.ImpulseDirection, r.ImpulseDirection, who + " impulse_direction");
            c.ImpulseSpeed = In(c.ImpulseSpeed, r.ImpulseSpeed, who + " impulse_speed");
            c.Flags = (MoveFlags)InI((byte)c.Flags, r.MoveFlags, who + " move_flags");
            c.Flags2 = (MoveFlags2)InI((byte)c.Flags2, r.MoveFlags2, who + " move_flags2");
            c.Riding = InI(c.Riding, r.Riding, who + " riding");
            c.Mount = InI(c.Mount, r.Mount, who + " mount");
            c.FadeLevel = InI(c.FadeLevel, r.Fade, who + " fade level");
            if (r.HasTemplate == 0)
            {
                c.Type = null;
            }
            else if (c.Type is null || c.Type.KindFlags != r.Kind)
            {
                c.Type = c.Type is null ? new CreatureType(r.Kind, 0, 0, 0) : c.Type with { KindFlags = r.Kind };
            }
            o.CollisionBase = In(o.CollisionBase, r.CollisionBase, who + " collision_base");
            o.FallTime = In(o.FallTime, r.FallTime, who + " fall_time");
            o.State = (PhysicsState)InI((byte)o.State, r.State, who + " physics_state");
            o.Visible = InI(o.Visible, r.Visible, who + " visible");
            o.LightFlags = InI(o.LightFlags, r.LightFlags, who + " light flags");
            o.ModelLift = r.Lift;
            if (r.HasTurning == 0)
            {
                o.Turning = null;
            }
            else
            {
                (o.Turning ??= new TurningObject { Model = UnknownModel, Body = o }).Flags = r.TurningFlags;
            }
            if (r.Slot is >= 0 and < Characters.Party.Size)
            {
                c.Player = InI(c.Player, r.Player, who + " player");
                c.Group = InI(c.Group, r.Group, who + " party_group");
                c.PartyFollow = InI(c.PartyFollow, r.Follow, who + " party_follow");
                var member = _partyRecords[r.Slot] ??= new PartyMember();
                r.Traits.CopyTo(member.TraitWords, 0);
            }
            return o;
        }

        // ---- exits: every field the code owns, bit for bit ----

        private bool SameMember(MemberRecord r, string who, string tag, bool march = false)
        {
            var o = Mine(r.Object);
            var c = o.Creature!;
            var ok = SameV(r.Position, c.Position, who + " pos", tag) & SameV(r.Angles, c.Angles, who + " angle", tag)
                & SameMatrix(r.Orientation, c.Orientation, who + " mat", tag) & SameI(r.Flags, c.AiFlags, who + " flags", tag)
                & SameI(r.LockedTarget, c.LockedTarget, who + " previous_target", tag) & SameI(r.MoveFlags2, (byte)c.Flags2, who + " move_flags2", tag)
                & SameF(r.FallTime, o.FallTime, who + " fall_time", tag) & SameV(r.CollisionBase, o.CollisionBase, who + " collision_base", tag)
                & SameI(r.Visible, o.Visible, who + " visible", tag) & SameI(r.LightFlags, o.LightFlags, who + " light flags", tag)
                & SameI(r.PathCost, c.PathCost, who + " path cost", tag);
            if (march)
            {
                return ok & SameI(r.Follow, c.PartyFollow, who + " party_follow", tag);
            }
            ok &= SameV(r.LastStep, c.LastStep, who + " last_displacement", tag) & SameF(r.WaterY, c.WaterY, who + " water_y", tag)
                & SameI(r.FallStart, c.FallStart, who + " fall_start_height", tag) & SameF(r.MoveBudget, c.MoveBudget, who + " budget", tag)
                & SameV(r.ImpulseDirection, c.ImpulseDirection, who + " impulse_direction", tag) & SameF(r.ImpulseSpeed, c.ImpulseSpeed, who + " impulse_speed", tag)
                & SameI(r.MoveFlags, (byte)c.Flags, who + " move_flags", tag) & SameI(r.State, (byte)o.State, who + " physics_state", tag);
            for (var i = 0; i < 6; i++)
            {
                ok &= SameI(r.PathState[i], c.PathState[i], who + " path_state", tag);
            }
            return ok;
        }

        private bool SameMatrix(Mat3 a, Mat3 b, string name, string tag) =>
            SameV(new Vec3(a.M00, a.M01, a.M02), new Vec3(b.M00, b.M01, b.M02), name + "[0]", tag)
            & SameV(new Vec3(a.M10, a.M11, a.M12), new Vec3(b.M10, b.M11, b.M12), name + "[1]", tag)
            & SameV(new Vec3(a.M20, a.M21, a.M22), new Vec3(b.M20, b.M21, b.M22), name + "[2]", tag);

        /// <summary>The outcome of one boundary of the party's code, as <see cref="OneCall"/> keeps it for a move.</summary>
        private void PartyOutcome(uint frame, bool ok, bool built)
        {
            Calls++;
            PartyCalls++;
            CurrentFrame = frame;
            if (FirstFrame < 0)
            {
                FirstFrame = frame;
            }
            Frames = frame - FirstFrame + 1;
            if (built)
            {
                PartyBuilt++;
                BuiltCalls++;
                BuiltDifferences += ok ? 0 : 1;
            }
            if (!ok)
            {
                Differences++;
                if (FirstDifferenceFrame < 0)
                {
                    FirstDifferenceFrame = frame;
                }
            }
            if (_free && !built)
            {
                var segment = Segment(frame);
                if (!SegmentBroken[segment])
                {
                    SegmentHold[segment] = ok ? SegmentHold[segment] + (frame != _segmentLastFrame ? 1 : 0) : SegmentHold[segment];
                    SegmentBroken[segment] = !ok;
                }
                _segmentLastFrame = frame;
            }
        }

        private void PartyMismatch(uint frame, string where, Exception m)
        {
            Tally.WrongIntegers++;
            Tally.Note($"frame {frame} {where}: {m.Message}, original 1, C# 0" + (Environment.GetEnvironmentVariable("WW_EXPLAIN") == "1" ? " (the C#'s last seams: " + string.Join(", ", _recentSeams) + ")" : ""));
            var kind = where + ": " + (m is Mismatch ? "" : "harness " + m.GetType().Name + ": ") + m.Message.Split(':')[0];
            Mismatches[kind] = (Mismatches.GetValueOrDefault(kind).Count + 1, Mismatches.GetValueOrDefault(kind).First ?? $"frame {frame}: {m.Message}");
            Field(where);
        }

        // ---- R_BODY: ViewCam_Walking_ ----

        private void BodyCall()
        {
            var built = _in.U8() == RecordBodyBuilt;
            var frame = _in.U32();
            if (built && _free)
            {
                SkipBodyAfterEntry();
                return;
            }
            var address = _in.U32();
            var g = BodyRecord.Read(_in);
            var slot = _in.S32();
            MemberRecord? m = slot >= 0 ? MemberRecord.Read(_in) : null;
            var mount = m is { Riding: not -1 } ? MemberRecord.Read(_in) : null;
            var ok = true;
            var keep = built ? KeepBody(m) : default;
            try
            {
                var body = m is null ? Mine(address) : TakeMember(m, "camera man");
                if (mount is not null)
                {
                    TakeMember(mount, "camera man's mount");
                }
                TakeBody(g);
                Count(built ? "party: built body state" : "party: body");
                CountKeys(g.Keys);
                _body.Walk(body, g.Keys, g.Clock, _vectors, _world);
                _bodySinceSteer = !built;
                if (!built && _mainCamera is { } view)
                {
                    View.TakeRoll(view, _vectors.ViewRoll);
                }
            }
            catch (Exception e) when (e is Mismatch or KeyNotFoundException or InvalidOperationException or NullReferenceException)
            {
                ok = false;
                PartyMismatch(frame, "body", e);
            }
            if (_in.U8() != RecordBodyExit)
            {
                throw new InvalidDataException("harness: R_BODY without its exit at " + _in.At);
            }
            var after = BodyRecord.Read(_in);
            var slotAfter = _in.S32();
            var tag = $"frame {frame} body{(built ? " (built)" : "")}";
            if (slotAfter >= 0)
            {
                var r = MemberRecord.Read(_in);
                if (ok)
                {
                    var o = Mine(r.Object);
                    ok &= SameI(r.MoveFlags, (byte)o.Creature!.Flags, "camera man move_flags", tag) & SameV(r.ImpulseDirection, o.Creature.ImpulseDirection, "camera man impulse_direction", tag)
                        & SameF(r.ImpulseSpeed, o.Creature.ImpulseSpeed, "camera man impulse_speed", tag) & SameI(r.State, (byte)o.State, "camera man physics_state", tag);
                }
            }
            if (ok)
            {
                ok &= SameBody(after, tag);
            }
            PartyOutcome(frame, ok, built);
            if (built)
            {
                RestoreBody(keep, m);
            }
            else if (!ok && _free)
            {
                TakeBody(after);
            }
        }

        private void SkipBodyAfterEntry()
        {
            _in.U32();
            BodyRecord.Read(_in);
            if (_in.S32() is var slot && slot >= 0)
            {
                var m = MemberRecord.Read(_in);
                if (m.Riding != -1)
                {
                    MemberRecord.Read(_in);
                }
            }
            _in.U8();
            BodyRecord.Read(_in);
            if (_in.S32() >= 0)
            {
                MemberRecord.Read(_in);
            }
        }

        private void CountKeys(MovementKeys k)
        {
            string[] names = ["forward", "back", "move right", "move left", "up", "down", "jump", "look up", "look down", "look right", "look left", "run"];
            bool[] held = [k.Forward, k.Back, k.MoveRight, k.MoveLeft, k.Up, k.Down, k.Jump, k.LookUp, k.LookDown, k.LookRight, k.LookLeft, k.Run];
            for (var i = 0; i < names.Length; i++)
            {
                if (held[i]) { Count("party: key " + names[i]); }
            }
        }

        private void TakeBody(BodyRecord g)
        {
            _body.Forward = InI(_body.Forward, g.Inertia[0], "g_it_forward");
            _body.Back = InI(_body.Back, g.Inertia[1], "g_it_back");
            _body.Right = InI(_body.Right, g.Inertia[2], "g_it_right");
            _body.Left = InI(_body.Left, g.Inertia[3], "g_it_left");
            _body.Up = InI(_body.Up, g.Inertia[4], "g_it_up");
            _body.Down = InI(_body.Down, g.Inertia[5], "g_it_down");
            _body.Bob = InI(_body.Bob, g.Inertia[6], "g_it_bob");
            _body.BodyMs = InI(_body.BodyMs, g.BodyMs, "body_ms_count");
            _body.BobMs = InI(_body.BobMs, g.BobMs, "bob_ms_count");
            _body.DoBob = InI(_body.DoBob, g.DoBob, "vc_dobob");
            // the mouse's share: ProcessMouseIO_ zeroes the vectors and adds it before the keys run (the input seam)
            if (Bits(g.Turn) != (0u, 0u, 0u) || Bits(g.Step) != (0u, 0u, 0u))
            {
                Count("party: input: the mouse's share");
            }
            _vectors.Turn = g.Turn;
            _vectors.Step = g.Step;
            _vectors.MouseAdjust = g.MouseAdjust;
            _vectors.ViewRoll = g.Roll;
        }

        private bool SameBody(BodyRecord g, string tag) =>
            SameI(g.Inertia[0], _body.Forward, "g_it_forward", tag) & SameI(g.Inertia[1], _body.Back, "g_it_back", tag) & SameI(g.Inertia[2], _body.Right, "g_it_right", tag)
            & SameI(g.Inertia[3], _body.Left, "g_it_left", tag) & SameI(g.Inertia[4], _body.Up, "g_it_up", tag) & SameI(g.Inertia[5], _body.Down, "g_it_down", tag)
            & SameI(g.Inertia[6], _body.Bob, "g_it_bob", tag) & SameI(g.BodyMs, _body.BodyMs, "body_ms_count", tag) & SameI(g.BobMs, _body.BobMs, "bob_ms_count", tag)
            & SameV(g.Turn, _vectors.Turn, "gMoveRVec", tag) & SameV(g.Step, _vectors.Step, "gMoveTVec", tag) & SameV(g.MouseAdjust, _vectors.MouseAdjust, "g_CC_MouseAdj", tag)
            & SameF(g.Roll, _vectors.ViewRoll, "gCamera angle[2]", tag);

        private (int[] It, Vec3 Turn, Vec3 Step, Vec3 Adjust, float Roll, MoveFlags Flags, Vec3 Impulse, float Speed, PhysicsState State) KeepBody(MemberRecord? m)
        {
            var c = m is null ? null : _world.CreatureObjects.GetValueOrDefault(m.Slot);
            return ([_body.Forward, _body.Back, _body.Right, _body.Left, _body.Up, _body.Down, _body.Bob, _body.BodyMs, _body.BobMs, _body.DoBob],
                _vectors.Turn, _vectors.Step, _vectors.MouseAdjust, _vectors.ViewRoll,
                c?.Creature?.Flags ?? 0, c?.Creature?.ImpulseDirection ?? default, c?.Creature?.ImpulseSpeed ?? 0f, c?.State ?? 0);
        }

        // a built state leaves the C# as it found it, as the hook leaves the game
        private void RestoreBody((int[] It, Vec3 Turn, Vec3 Step, Vec3 Adjust, float Roll, MoveFlags Flags, Vec3 Impulse, float Speed, PhysicsState State) k, MemberRecord? m)
        {
            if (k.It is null)
            {
                return;
            }
            (_body.Forward, _body.Back, _body.Right, _body.Left, _body.Up, _body.Down, _body.Bob, _body.BodyMs, _body.BobMs, _body.DoBob) =
                (k.It[0], k.It[1], k.It[2], k.It[3], k.It[4], k.It[5], k.It[6], k.It[7], k.It[8], k.It[9]);
            (_vectors.Turn, _vectors.Step, _vectors.MouseAdjust, _vectors.ViewRoll) = (k.Turn, k.Step, k.Adjust, k.Roll);
            if (m is not null && _world.CreatureObjects.TryGetValue(m.Slot, out var o) && o.Creature is { } c)
            {
                (c.Flags, c.ImpulseDirection, c.ImpulseSpeed, o.State) = (k.Flags, k.Impulse, k.Speed, k.State);
            }
        }

        // ---- R_STEER: D6ProcessMoveIO_ ----

        private bool _steerBuiltNow;

        private void SteerCall()
        {
            var steerStart = _in.At;
            var built = _in.U8() == RecordSteerBuilt;
            var frame = _steerFrame = _in.U32();
            var member = _in.S32();
            var clock = new FrameClock(_in.S32(), _in.F32(), _in.F32());
            var ramping = _in.U8() != 0;
            var encounter = _in.S32();
            var spoke = _in.S32();
            var phase = _in.F32();
            var run = _in.U8() != 0;
            var ownCamera = _in.S32() != 0;
            var steered = _in.S32();
            var multi = _in.U8() != 0;
            var motion = MotionRecord.Read(_in);
            var budgets = ReadBudgets();
            var m = MemberRecord.Read(_in);
            var mount = _in.U8() != 0 ? MemberRecord.Read(_in) : null;
            var target = _in.U8() != 0 ? MemberRecord.Read(_in) : null;
            if (built && _free)
            {
                // a built state runs per call only: free-running passes over it
                while (_in.Peek != RecordSteerExit)
                {
                    _in.SkipRecord();
                }
                _in.U8();
                MotionRecord.Read(_in);
                ReadBudgets();
                MemberRecord.Read(_in);
                if (_in.U8() != 0)
                {
                    MemberRecord.Read(_in);
                }
                return;
            }
            var afterEntry = _in.At;
            if (Environment.GetEnvironmentVariable("WW_STEER_OUTSIDE") == "1" && !built)
            {
                // a diagnosis: the steering not run, its move replayed as an outside caller's
                while (_in.Peek != RecordSteerExit)
                {
                    if (_in.Peek == RecordEnter) { OneCall(); } else { _in.SkipRecord(); }
                }
                _in.U8();
                MotionRecord.Read(_in);
                ReadBudgets();
                MemberRecord.Read(_in);
                if (_in.U8() != 0) { MemberRecord.Read(_in); }
                return;
            }
            var ok = true;
            var tag = $"frame {frame} steering member {member}";
            try
            {
                if (multi)
                {
                    throw new Mismatch("harness: a network game is not the single play the C# steers");
                }
                foreach (var (slot, address, flags, walk, budget, player) in budgets)
                {
                    if (slot != member)
                    {
                        var o = Mine(address);
                        _world.CreatureObjects[slot] = o;
                        var c = o.Creature = _table[slot];
                        c.AiFlags = InI(c.AiFlags, flags, "party flags");
                        c.WalkSpeed = In(c.WalkSpeed, walk, "party walk_speed");
                        c.MoveBudget = In(c.MoveBudget, budget, "party budget");
                        c.Player = InI(c.Player, player, "party player");
                    }
                }
                TakeMember(m, "steered");
                if (mount is not null)
                {
                    TakeMember(mount, "steered's mount");
                }
                if (target is not null)
                {
                    TakeMember(target, "locked target");
                }
                TakeMotion(member, motion);
                _world.Party.Clear();
                _world.Party.AddRange(budgets.Select(b => b.Slot));
                Count(built ? "party: built steering state" : "party: steering");
                var frameFacts = new PartyFrame(clock, ramping, encounter, spoke, phase, run, ownCamera, steered);
                _steerBuiltNow = built;
                if (built)
                {
                    // a direct call of MoveInTheWorld_: its move and presentation parts were passed over
                    Steering.MoveInTheWorld(member, _vectors, frameFacts);
                }
                else
                {
                    Steering.ProcessMoveInput(member, _vectors, frameFacts);
                    _bodySinceSteer = false;
                }
                if (_in.Peek != RecordSteerExit)
                {
                    throw new Mismatch("the original called something the C# did not: record " + _in.Peek);
                }
            }
            catch (Exception e) when (e is Mismatch or KeyNotFoundException or InvalidOperationException or NullReferenceException)
            {
                ok = false;
                PartyMismatch(frame, "steering", Environment.GetEnvironmentVariable("WW_EXPLAIN") == "1"
                    ? new Mismatch(e.Message + $" [steering at {steerStart}, locked {m.LockedTarget}, target {(target is null ? "none" : $"{target.Slot} in use {target.InUse} flags {target.Flags:X} object {target.Object:X}")}, action {m.Action}, riding {m.Riding}]") : e);
                // the stream is found again from the end of the entry record, by whole records
                _in.At = afterEntry;
                while (_in.Peek != RecordSteerExit)
                {
                    _in.SkipRecord();
                }
            }
            _steerRequest = null;
            _steerBuiltNow = false;
            _in.U8();
            var motionAfter = MotionRecord.Read(_in);
            var budgetsAfter = ReadBudgets();
            var after = MemberRecord.Read(_in);
            var mountAfter = _in.U8() != 0 ? MemberRecord.Read(_in) : null;
            if (ok)
            {
                if (built)
                {
                    // the move was passed over: the original's result word is an unwritten stack slot, so the bob switch it sets is not compared
                    _body.DoBob = motionAfter.DoBob;
                }
                ok &= SameMember(after, "steered", tag) & SameMotion(member, motionAfter, tag);
                if (mountAfter is not null)
                {
                    ok &= SameMember(mountAfter, "steered's mount", tag);
                }
                foreach (var (slot, _, flags, _, budget, _) in budgetsAfter)
                {
                    var c = _world.CreatureObjects[slot].Creature!;
                    ok &= SameI(flags, c.AiFlags, "party flags", tag) & SameF(budget, c.MoveBudget, "party budget", tag);
                }
            }
            PartyOutcome(frame, ok, built);
            if (!ok)
            {
                // a difference: the C# takes the original's state again
                TakeMotion(member, motionAfter);
                TakeMember(after, "steered");
            }
        }

        private List<(int Slot, uint Address, int Flags, float Walk, float Budget, int Player)> ReadBudgets()
        {
            var n = _in.S32();
            var list = new List<(int, uint, int, float, float, int)>();
            for (var i = 0; i < n && i < 16; i++)
            {
                list.Add((_in.S32(), _in.U32(), _in.S32(), _in.F32(), _in.F32(), _in.S32()));
            }
            return list;
        }

        private void TakeMotion(int member, MotionRecord r)
        {
            _motion.CameraRotation[member] = In(_motion.CameraRotation[member], r.Camera, "PCCamRotation");
            _motion.OrderType[member] = InI(_motion.OrderType[member], r.Order, "gPCOrders type");
            _motion.OrderSpoke[member] = InI(_motion.OrderSpoke[member], r.Spoke, "gPCOrders spoke");
            _motion.MoveAccum = In(_motion.MoveAccum, r.Accum, "gMoveAccum");
            _motion.ScreamFlag = InI(_motion.ScreamFlag, r.Scream, "gScreamFlag");
            _motion.AutoJumpClock = InI(_motion.AutoJumpClock, r.AutoJump, "gAutoJumpClock");
            _motion.PanelDirty[member] = InI(_motion.PanelDirty[member], r.PanelDirty != 0, "gPartyU");
            _motion.DeltaMove[member] = In(_motion.DeltaMove[member], r.Delta, "gPCAOPDeltaMove");
            _body.DoBob = InI(_body.DoBob, r.DoBob, "vc_dobob");
            // the vectors are the body's own when it ran since the last steering; otherwise only the mouse's share (the input seam)
            if (_bodySinceSteer)
            {
                _vectors.Turn = In(_vectors.Turn, r.Turn, "gMoveRVec");
                _vectors.Step = In(_vectors.Step, r.Step, "gMoveTVec");
            }
            else
            {
                _vectors.Turn = r.Turn;
                _vectors.Step = r.Step;
                Count("party: steering with no body run before it");
            }
        }

        private bool SameMotion(int member, MotionRecord r, string tag) =>
            SameV(r.Camera, _motion.CameraRotation[member], "PCCamRotation", tag) & SameI(r.Order, _motion.OrderType[member], "gPCOrders type", tag)
            & SameI(r.Spoke, _motion.OrderSpoke[member], "gPCOrders spoke", tag) & SameF(r.Accum, _motion.MoveAccum, "gMoveAccum", tag)
            & SameI(r.Scream, _motion.ScreamFlag, "gScreamFlag", tag) & SameI(r.AutoJump, _motion.AutoJumpClock, "gAutoJumpClock", tag)
            & SameI(r.PanelDirty != 0 ? 1 : 0, _motion.PanelDirty[member] ? 1 : 0, "gPartyU", tag) & SameV(r.Delta, _motion.DeltaMove[member], "gPCAOPDeltaMove", tag)
            & SameI(r.DoBob, _body.DoBob, "vc_dobob", tag) & SameV(r.Turn, _vectors.Turn, "gMoveRVec", tag) & SameV(r.Step, _vectors.Step, "gMoveTVec", tag);

        /// <summary>The steering's move: its R_ENTER .. R_EXIT, with the wanted place and the request compared before the move runs.</summary>
        void IPartySeams.Move(MoveRequest request)
        {
            if (_steerBuiltNow)
            {
                Count("party: built: the move passed over");
                return;
            }
            if (_in.Peek != RecordEnter)
            {
                throw new Mismatch("the C# moved where the original did not: record " + _in.Peek);
            }
            _steerRequest = request;
            OneCall();
            _steerRequest = null;
            if (_lastMoveRequest is { } done)
            {
                request.WallHit = done.WallHit;
                request.HitObject = done.HitObject;
            }
        }

        /// <summary>At the steering's R_ENTER: the request and the wanted place are the C#'s; free-running they are not taken from the record.</summary>
        private bool SteerEntry(uint frame, uint id, Snapshot enter, Vec3 old, float radius, byte mode)
        {
            var req = _steerRequest!;
            var tag = $"frame {frame} steering's move";
            var o = Mine(id);
            var ok = SameV(old, req.OldPosition, "request old position", tag) & SameF(radius, req.Radius, "request radius", tag) & SameI(mode, req.Mode, "request mode", tag)
                & SameI(id, _addressOf.GetValueOrDefault(req.Object), "request object", tag);
            if (enter.Object.Creature is { } theirs && o.Creature is { } mine)
            {
                ok &= SameV(theirs.Position, mine.Position, "wanted place", tag) & SameI((long)theirs.Flags, (long)mine.Flags, "move_flags before the move", tag)
                    & SameI((long)theirs.Flags2, (long)mine.Flags2, "move_flags2 before the move", tag) & SameF(theirs.WaterY, mine.WaterY, "water_y before the move", tag);
            }
            ok &= SameI((long)enter.Object.State, (long)o.State, "physics_state before the move", tag);
            Count(ok ? "party: wanted place the C#'s own" : "party: wanted place differs");
            return ok;
        }

        int IPartySeams.TurnTowards(int slot, int heading)
        {
            Open(SFace, "steering: the AI turn (MonsterRotate_ of FaceMyTarget_)");
            ArgInt(slot, _in.S32(), "MonsterRotate_ slot");
            ArgInt(heading, _in.S32(), "MonsterRotate_ heading");
            Back(SFace);
            TakeTurnWrites();
            _journal.Take();
            return _in.S32();
        }

        private bool _steerQuery;

        IGround IPartySeams.Ground => new GroundAnswers(SteerFloor);

        private Vec3 SteerFloor(Vec3 position, float height)
        {
            _steerQuery = true;
            try
            {
                return AdjustBase(position, height, _mover);
            }
            finally
            {
                _steerQuery = false;
            }
        }

        void IPartySeams.SteerShip(int host, float heading) => throw new Mismatch("harness: steering a ship is not recorded (WarshipRotate_)");

        void IPartySeams.AfterMove(int member, int host) => Count("party: after the move (seam)");

        void IPartySeams.MovementSound(MovementSoundFacts facts) => Count("party: movement sound (seam)" + (facts.Water != 0 ? ", over water" : ""));

        void IPartySeams.FallSound(int sound, int kind, int member, Vec3? where) => Count("party: fall sound " + sound);

        void IPartySeams.FallDamage(int member, int drop, int area) => Count("party: fall damage (seam)");

        void IPartySeams.RandomEncounter(int member) => Count("party: random encounter roll (seam)");

        void IPartySeams.OrdersCleared(int member) => Count("party: an order cleared");

        void IMarchingSeams.OrdersCleared(int member) => Count("march: orders cleared");

        void IMarchingSeams.SetFade(int member, int direction, sbyte level, sbyte limit, short time)
        {
            // Monster_SetFade_ is C#: the march's own call of it, as the party's turn makes it
            Turn.BeginFade(member, _table[member], _world.CreatureObjects[member], direction, level, limit, time, _turnFrame);
            Count($"march: fade {direction} to {limit}");
        }

        void IMarchingSeams.LatchTold(int member) => Count("march: latch told (seam)");

        // ---- R_MARCH: the marching order ----

        private (MemberRecord M, Vec3 Camera, int Combat, int[] Cc, int Latch, short Order, byte Spoke) ReadMarchSide()
        {
            var m = MemberRecord.Read(_in);
            var camera = _in.V();
            var combat = _in.S32();
            var cc = new int[PartyMotion.CameraControlWords];
            for (var i = 0; i < cc.Length; i++)
            {
                cc[i] = _in.S32();
            }
            return (m, camera, combat, cc, _in.S32(), _in.S16(), _in.U8());
        }

        private void TakeMarchSide((MemberRecord M, Vec3 Camera, int Combat, int[] Cc, int Latch, short Order, byte Spoke) s, string who)
        {
            TakeMember(s.M, who);
            var slot = s.M.Slot;
            _motion.CameraRotation[slot] = In(_motion.CameraRotation[slot], s.Camera, "PCCamRotation");
            _motion.CombatId[slot] = InI(_motion.CombatId[slot], s.Combat, "gPCCombatID");
            if (_free && !_motion.CameraControl[slot].SequenceEqual(s.Cc)) { Outside("party: g_CC_players"); }
            s.Cc.CopyTo(_motion.CameraControl[slot], 0);
            _motion.LatchedProp[slot] = s.Latch;
            _motion.OrderType[slot] = InI(_motion.OrderType[slot], s.Order, "gPCOrders type");
            _motion.OrderSpoke[slot] = InI(_motion.OrderSpoke[slot], s.Spoke, "gPCOrders spoke");
        }

        private bool _marched;

        private void MarchCall()
        {
            _marched = false;
            _in.U8();
            var frame = _in.U32();
            var ownCamera = _in.S32() != 0;
            var steered = _in.S32();
            var me = ReadMarchSide();
            var leader = _in.S32();
            var lead = ReadMarchSide();
            var ok = true;
            var tag = $"frame {frame} march member {me.M.Slot}";
            var old = me.M.Position;
            if (Environment.GetEnvironmentVariable("WW_MARCH_OUTSIDE") == "2")
            {
                // a diagnosis: the march and its journal left to the next move
                _ = _in.Peek;
                _in.U8();
                ReadMarchSide();
                PartyOutcome(frame, true, false);
                return;
            }
            try
            {
                WorldBefore(me.M.Position, me.M.CollisionBase, lead.M.Position);
                TakeMarchSide(lead, "row leader");
                TakeMarchSide(me, "marcher");
                _motion.BannerLeader[me.M.Group] = leader;
                // WW_MARCH_OUTSIDE=1 (a diagnosis): the march is not run, what it wrote arrives as outside writes
                var follows = _marched = Environment.GetEnvironmentVariable("WW_MARCH_OUTSIDE") != "1" && Marching.March(me.M.Slot, new PartyFrame(default, false, 0, 0, 0f, false, ownCamera, steered));
                Count(follows ? "march: follows its row's leader" : me.M.Slot == leader ? "march: the row's leader" : "march: another row");
            }
            catch (Exception e) when (e is Mismatch or KeyNotFoundException or InvalidOperationException or NullReferenceException)
            {
                ok = false;
                PartyMismatch(frame, "march", e);
            }
            if (_in.Peek != RecordMarchExit)
            {
                throw new InvalidDataException("harness: R_MARCH without its exit at " + _in.At);
            }
            _in.U8();
            var after = ReadMarchSide();
            if (Environment.GetEnvironmentVariable("WW_MARCH_OUTSIDE") == "1")
            {
                WorldBefore(after.M.Position, after.M.CollisionBase, after.M.Position);
                TakeMarchSide(after, "marcher");
                PartyOutcome(frame, true, false);
                return;
            }
            if (ok)
            {
                var slot = after.M.Slot;
                ok &= SameMember(after.M, "marcher", tag, march: true) & SameV(after.Camera, _motion.CameraRotation[slot], "PCCamRotation", tag)
                    & SameI(after.Combat, _motion.CombatId[slot], "gPCCombatID", tag) & SameI(after.Order, _motion.OrderType[slot], "gPCOrders type", tag)
                    & SameI(after.Spoke, _motion.OrderSpoke[slot], "gPCOrders spoke", tag)
                    & SameI(after.Cc.SequenceEqual(_motion.CameraControl[slot]) ? 1 : 0, 1, "g_CC_players", tag);
                ok &= WorldAfter(frame, old, after.M.Position, after.M.Object);
            }
            else
            {
                _journal.Take();
            }
            PartyOutcome(frame, ok, false);
            if (!ok)
            {
                TakeMarchSide(after, "marcher");
            }
        }
    }
}
