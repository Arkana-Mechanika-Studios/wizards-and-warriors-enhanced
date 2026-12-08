using WW.Core.Creatures;
using System.Text;
using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.World;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// The first stateful chain against the original: world_move_ calls recorded by the project's study files, replayed two ways. Per call: each call starts from the
/// original's state. Free-running: the C# keeps its own objects from call to call and takes only the seam inputs from the recording, which here means what the seams answer and what code outside the
/// chain wrote between two calls, found by comparing the original's state after one call with its state before the next. A seam argument that differs, or a call the original did not make, counts as a difference.
/// </summary>
// new: replaces nothing in the original; the oracle test of WW.Core.Physics
public sealed partial class WorldMoveOracleTests
{
    private const int FreeRunSegments = 10;
    private const int MonsterSize = 680, PartyRecordSize = 10232;
    private const byte SSkill = 23, SClimbArea = 24;
    private const byte RecordEnter = 1, RecordExit = 2, RecordCall = 3, RecordBack = 4, RecordBuiltEnter = 5, RecordBuiltExit = 6, RecordForcedEnter = 7, RecordForcedExit = 8;
    private const byte SClip = 1, SObjects = 2, SPush = 3, SLadder = 4, SClimb = 5, SAdjust = 6, SArea = 7, SLeaf = 8, SWater = 9, SUnderwater = 10, SToModel = 11, SToWorld = 12, SGridOut = 13, SGridIn = 14, STile = 15, STurning = 16;

    private sealed class Mismatch(string what) : Exception(what);

    private sealed class Snapshot
    {
        public required WorldObject Object;
        public uint PushList;
        /// <summary>The turning object's flag byte the record gives (the object's own <see cref="WorldObject.Turning"/> comes from the journal).</summary>
        public byte TurningMode;
    }

    /// <summary>The recorded stream, read in order, with the differences found so far.</summary>
    private sealed class Stream(byte[] data, LevelRecords levels, Journal journal)
    {
        public int At = 8;

        /// <summary>The stream's version: 2 first; 3 adds (the clip inside D6_AdjustBase_, the interior lookup inside Collide_BspWaterY_, the wave phase, the terrain's water);
        /// 4 adds (the climb's MONSTER and interior lookup, the template's mass, the party members' climbing fields); 5 adds (the level layout R_LEVEL,
        /// the direct interior lookups R_LOOKUP); 6 adds (the turning objects in the journal, R_TURNMODEL, s_nCorners at each entry, the turning body's
        /// own move and its seams); 7 adds (the tile and leaf registry: its fields and lists in the journal, the lighting globals at each entry, the
        /// registry call's object record at its back, R_REGISTRY); 8 adds (the party's steering, body and marching order); 9 adds (the party's
        /// orders: R_ORDER, R_FOLLOW, R_GIVE, R_OSEAM); 10 adds (the walking AI: R_WALK and its nested boundaries, R_WSEAM, R_NAV); 11 adds (the target search: R_SEARCH); 12 adds (the view camera and the straight line: R_CAMERA, R_LINE); 13 adds (the world frame: R_PUMP, R_TURN, R_FRAME, R_FSEAM, R_FROSTER, R_NAVLINKS).</summary>
        public uint Version => BitConverter.ToUInt32(data, 4);
        public bool AtEnd => Peek == 0 && At >= data.Length;

        /// <summary>The next record's kind, after taking in the static level records in front of it.</summary>
        public byte Peek
        {
            get
            {
                while (At < data.Length && data[At] is RecordCType or RecordArea or RecordModels or RecordTerrain or RecordLevel or RecordTurnModel or RecordCell or RecordObject or RecordParty or RecordMember or RecordTileList or RecordLeafList or RecordNav or RecordNavDoor or RecordNavLinks or RecordFRoster)
                {
                    var kind = data[At++];
                    if (kind <= RecordTerrain || kind == RecordLevel || kind == RecordTurnModel)
                    {
                        levels.Read(this, kind);
                    }
                    else if (kind is RecordNav or RecordNavDoor)
                    {
                        journal.ReadNav(this, kind);
                    }
                    else if (kind == RecordNavLinks)
                    {
                        journal.ReadLinks(this);
                    }
                    else if (kind == RecordFRoster)
                    {
                        journal.ReadRosterDelta(this);
                    }
                    else if (kind == RecordCType)
                    {
                        journal.ReadType(this);
                    }
                    else
                    {
                        journal.Read(this, kind);
                    }
                }
                return At < data.Length ? data[At] : (byte)0;
            }
        }

        public uint FrameAhead => BitConverter.ToUInt32(data, At + 1);
        public byte U8() => data[At++];
        public byte Raw(int at) => data[at];
        public byte[] Bytes(int n) { At += n; return data[(At - n)..At]; }
        public short S16() { At += 2; return BitConverter.ToInt16(data, At - 2); }
        public ushort U16() { At += 2; return BitConverter.ToUInt16(data, At - 2); }
        public int S32() { At += 4; return BitConverter.ToInt32(data, At - 4); }
        public uint U32() { At += 4; return BitConverter.ToUInt32(data, At - 4); }
        public float F32() { At += 4; return BitConverter.ToSingle(data, At - 4); }
        public double F64() { At += 8; return BitConverter.ToDouble(data, At - 8); }
        public Vec3 V() => new(F32(), F32(), F32());

        public Snapshot State()
        {
            var o = new WorldObject { Position = V(), CollisionBase = V(), ObjectTag = U32(), ObjectFlags = U8(), State = (PhysicsState)U8(), TileX = S16(), FallTime = F32(), ModelLift = F32(), PropFloats = U8() != 0 };
            var turningMode = U8();
            o.ModelRadius = F32();
            U8();
            var list = U32();
            if ((o.ObjectTag & 0x20000000) != 0)
            {
                var c = new Creature { Position = V(), WaterY = F32(), Height = F32(), Action = U16(), DeathState = S16(), Afflictions = { [Affliction.Asleep] = S32(), [Affliction.Paralyzed] = S32() }, ImpulseDirection = V(), ImpulseSpeed = F32(), SinkTime = S32(), Flags = (MoveFlags)U8(), Flags2 = (MoveFlags2)U8() };
                var hasType = U8() != 0;
                var type = new CreatureType(U8(), U8(), S16(), S16(), Version >= 4 ? S16() : (short)0);
                c.Type = hasType ? type : null;
                o.Creature = c;
            }
            return new Snapshot { Object = o, PushList = list, TurningMode = turningMode };
        }

        /// <summary>Reads past one record of any kind; false at the end of a cut file.</summary>
        private readonly Queue<(int, byte, byte)> _skipped = new();

        public void SkipRecord()
        {
            _ = Peek;
            _skipped.Enqueue((At, data[At], data[At + 1]));
            if (_skipped.Count > 8)
            {
                _skipped.Dequeue();
            }
            switch (U8())
            {
                case RecordEnter or RecordBuiltEnter or RecordForcedEnter: At += 8 + 44; State(); At += 16 + (Version >= 6 ? 8 : 0) + (Version >= 7 ? 8 : 0); break;
                case RecordExit or RecordBuiltExit or RecordForcedExit: At += 44; State(); break;
                case RecordCall: SkipArguments(U8()); break;
                case RecordWorldBegin: At += 1; break;
                case RecordWorldEnd: break;
                case RecordLookup: At += 1 + 12 + 12; break;
                case RecordBack: SkipResults(U8()); break;
                default: throw new InvalidDataException("not a record at " + At + "; the records skipped before it (at, kind, seam): " + string.Join(" ", _skipped));
            }
        }

        private void SkipArguments(byte seam)
        {
            if (seam == SPush)
            {
                At += 12;
                State();
                return;
            }
            At += ArgumentSize(seam);
        }

        private int ArgumentSize(byte seam) => seam switch
        {
            SClip => 92, SObjects => 62, SStop => 61, SMount => 8, SAdjust => 16, SClimb => Version >= 4 ? 8 : 4, SSkill => 8, SClimbArea => 16, SLadder => 0, STurning => Version >= 6 ? 1 : 0, SRotate or SFace => 8, STurnPass => 42, SSpecial => 24,
            SWater or SUnderwater => Version >= 3 ? 16 : 12, STile => Version >= 7 ? 13 : 12, _ => 12,
        };

        private void SkipResults(byte seam)
        {
            switch (seam)
            {
                case SClip: At += 60; break;
                case SInArea or SInBounds or SSkill or SClimbArea: At += 4; break;
                case STurnPass: At += 33; break;
                case SSpecial: At += 60; break;
                case SObjects: At += 28; break;
                case SStop: At += 24; break;
                case SMount or SRotate: break;
                case SFace: At += 4; break;
                case SPush or STurning: State(); break;
                case SLadder or SUnderwater: At += 8; break;
                case SClimb or SArea or SLeaf: At += 4; break;
                case SAdjust or SToModel or SToWorld: At += 12; break;
                case SWater: At += 8; break;
                case STile: At += 2 + (Version >= 7 ? ObjectRecordSizeV7 : 0); break;
            }
        }
    }

    /// <summary>One replay of a corpus.</summary>
    private sealed partial class Replay : IWorldSeams
    {
        private readonly WorldClip _clip;
        private readonly Stream _in;
        private readonly bool _free;
        private readonly WorldMover _mover;
        private readonly Dictionary<uint, WorldObject> _own = [];
        private readonly Dictionary<uint, Snapshot> _lastAfter = [];
        private readonly Dictionary<uint, long> _trackStart = [];
        private uint _lastListAfter;
        private bool _haveList;
        private readonly int _segments;
        private readonly Dictionary<WorldObject, uint> _lastIdOf = [];
        private bool _forcedNow;

        public Tally Tally { get; } = new();
        public SortedDictionary<string, long> Coverage { get; } = [];
        public SortedDictionary<string, long> OutsideWrites { get; } = [];
        public SortedDictionary<string, long> DifferingFields { get; } = [];
        public SortedDictionary<string, (long Count, string? First)> Mismatches { get; } = [];
        public List<long> TrackHolds { get; } = [];
        public long BuiltCalls, BuiltDifferences, Calls, Frames, FirstFrame = -1, CurrentFrame, FirstDifferenceFrame = -1, Differences;
        public long[] SegmentHold = new long[FreeRunSegments];
        public bool[] SegmentBroken = new bool[FreeRunSegments];
        public long LastFrame;

        public Replay(byte[] data, bool free, long lastFrame, int segments = FreeRunSegments)
        {
            _in = new Stream(data, _levels, _journal);
            _free = free;
            _mover = new WorldMover(this);
            _clip = new WorldClip(this);
            LastFrame = lastFrame;
            _segments = segments;
            MakePartyRecords();
        }

        private void Count(string name) => Coverage[name] = Coverage.GetValueOrDefault(name) + 1;

        private void Field(string name) => DifferingFields[name] = DifferingFields.GetValueOrDefault(name) + 1;

        private int Segment(long frame) => LastFrame <= FirstFrame ? 0 : (int)Math.Min(_segments - 1, (frame - FirstFrame) * _segments / (LastFrame - FirstFrame + 1));

        public void Run()
        {
            try
            {
                while (!_in.AtEnd)
                {
                    DispatchOne();
                }
            }
            catch (InvalidDataException) when (_in.AtEnd) { /* a file cut inside a record: reading on past its end looks like an unknown record */ }
            catch (ArgumentOutOfRangeException) { /* a file cut in the middle of a record: the corpus for the gate is a prefix */ }
            catch (ArgumentException) { }
            catch (IndexOutOfRangeException) { }
            EndTracks();
        }

        private readonly Queue<(int At, byte Kind)> _dispatched = new();

        /// <summary>One record at the top level, or between two seams of a frame.</summary>
        // a built state of another chain (a move, a walk, a path, an order, the camera, the line, the body, the steering): the hook puts back what it wrote in the game
        private bool AtBuiltState() => _in.Peek is RecordWorldBegin or RecordBuiltEnter or RecordForcedEnter or RecordCameraBuilt or RecordLineBuilt or RecordBodyBuilt or RecordSteerBuilt or RecordPathAi
            || (_in.Peek is RecordWalk or RecordOrder or RecordFollow or RecordGive && _in.Raw(_in.At + 1) != 0);

        private void DispatchOne()
        {
            // per call, the C#'s table is put back after another chain's built state too; the built turn states used to take the whole table afterwards, and with
            // the fight wired none is recorded
            if (!_free && AtBuiltState())
            {
                var keep = TableCopy();
                DispatchRecord();
                TableBack(keep);
                return;
            }
            DispatchRecord();
        }

        private void DispatchRecord()
        {
            _dispatched.Enqueue((_in.At, _in.Peek));
            if (_dispatched.Count > 14)
            {
                _dispatched.Dequeue();
            }
            if (_in.Peek == RecordFSeam && _inStep == 0 && _in.Raw(_in.At + 1) == (byte)FS.RestUp)
            {
                RampByCaller();
                return;
            }
            if (_in.Peek == RecordPump)
            {
                PumpCall();
                return;
            }
            if (_in.Peek == RecordTurn)
            {
                TurnCall();
                return;
            }
            if (_in.Peek == RecordCWrite)
            {
                CWrite();
                return;
            }
            if (_in.Peek == RecordCTable)
            {
                ReadImage();
                return;
            }
            if (AtFightCallee)
            {
                // a call of the original's fight no C# call took: a fight that ran where the C#'s did not
                Outside("fight: callee outside a C# call " + CalleeNameAt());
                if (Environment.GetEnvironmentVariable("WW_FIGHT_DEBUG") is not null)
                {
                    Console.WriteLine($"fight callee outside a C# call at {_in.At}, frame {CurrentFrame}: {CalleeNameAt()}; dispatched before: {string.Join(" ", _dispatched.Select(d => $"{d.At}:{d.Kind}"))}");
                }
                ReadMSeam();
                return;
            }
            if (_in.Peek == RecordCBuilt)
            {
                BuiltTurnCall();
                return;
            }
            if (_in.Peek == RecordFrame)
            {
                FrameCall();
                return;
            }
            if (_in.Peek == RecordFBuilt)
            {
                BuiltFrameCall();
                return;
            }
            Watch("before record " + _in.Peek);
            if (_in.Peek == RecordLookup)
            {
                Lookup();
                return;
            }
            if (_in.Peek == RecordRegistry)
            {
                RegistryState();
                return;
            }
            if (_in.Peek == RecordWorldBegin)
            {
                WorldState();
                return;
            }
            if (_in.Peek is RecordBuiltEnter or RecordForcedEnter)
            {
                // a built state has no frame before or after it: it runs once, per call, and free-running passes over it
                if (_free)
                {
                    SkipBuilt();
                }
                else
                {
                    OneCall();
                }
                return;
            }
            if (_in.Peek is RecordCamera or RecordCameraBuilt)
            {
                CameraCall();
                return;
            }
            if (_in.Peek is RecordLine or RecordLineBuilt)
            {
                LineCall();
                return;
            }
            if (_in.Peek is RecordBody or RecordBodyBuilt)
            {
                BodyCall();
                return;
            }
            if (_in.Peek is RecordSteer or RecordSteerBuilt)
            {
                SteerCall();
                return;
            }
            if (_in.Peek == RecordMarch)
            {
                MarchCall();
                return;
            }
            if (_in.Peek is RecordOrder or RecordFollow or RecordGive)
            {
                OrderCall();
                return;
            }
            if (_in.Peek == RecordWalk)
            {
                WalkCall();
                return;
            }
            if (_in.Peek == RecordPathAi)
            {
                BuiltPathCall();
                return;
            }
            if (_in.Peek == RecordSearch)
            {
                BuiltSearchCall();
                return;
            }
            if (_in.Peek != RecordEnter)
            {
                throw new InvalidDataException("the stream is out of step at " + _in.At + ", record " + _in.Peek + "; before it: " + string.Join(" ", _dispatched));
            }
            if (_free)
            {
                // each segment starts again from the original's state
                SegmentCheck(_in.FrameAhead);
            }
            OneCall();
        }

        private void EndTracks()
        {
            foreach (var start in _trackStart.Values)
            {
                TrackHolds.Add(CurrentFrame - start + 1);
            }
            _trackStart.Clear();
        }

        private void SkipBuilt()
        {
            while (_in.Peek is not (RecordBuiltExit or RecordForcedExit))
            {
                _in.SkipRecord();
            }
            _in.SkipRecord();
        }

        private void OneCall()
        {
            var start = _in.At;
            var kind = _in.U8();
            var built = kind != RecordEnter;
            var physicsOnly = kind == RecordBuiltEnter;
            _forcedNow = kind == RecordForcedEnter;
            var frame = _in.U32();
            CurrentFrame = frame;
            if (FirstFrame < 0)
            {
                FirstFrame = frame;
            }
            Frames = frame - FirstFrame + 1;
            var id = _in.U32();
            var old = _in.V();
            _in.U32();
            var radius = _in.F32();
            var mode = _in.U8();
            _in.At += 3;
            var push = _in.V();
            var wall = _in.S32();
            var hitObject = _in.S32();
            var enter = _in.State();
            EnterFlags = enter.Object.ObjectFlags;
            var physics = new PhysicsFrame(_in.F32(), _in.F32(), _in.F32(), _in.F32());
            if (_in.Version >= 6)
            {
                BowCornersAtEntry(_in.S32(), _in.S32());
            }
            if (_in.Version >= 7)
            {
                var card = _in.S32();
                _lighting = new RegistryLighting(_in.S32(), card != 0);
            }
            Calls++;
            Tally.Cases++;
            CountEnter(enter, mode);
            // the steering's move compares the C#'s wanted place before anything is taken
            var steered = _steerRequest is not null && _depth == 0 && !built;
            var walked = WalkIsNext && _depth == 0 && !built;
            var steerOk = walked ? WalkEntry(frame, id, enter, old, radius, mode) : !steered || SteerEntry(frame, id, enter, old, radius, mode);
            steered |= walked;
            if (built)
            {
                Count(physicsOnly ? "built: physics with real seams" : "built: whole move with forced seams");
            }
            if (_arrangement != 0)
            {
                Count("built: object world, " + ArrangementName(_arrangement));
            }

            var outermost = _depth == 0 && !built;
            if (_depth == 0)
            {
                // a built state reads the world as it stands too
                WorldBefore(old, enter.Object.CollisionBase, enter.Object.Creature is { } wantedBy && (enter.Object.ObjectTag & 0x20000000) != 0 ? wantedBy.Position : enter.Object.Position);
            }
            _builtCall = built;
            var moving = built ? enter.Object : _free ? OwnObject(id, enter, steered) : Active(id, enter);
            if (!_free || !_haveList)
            {
                SetPushList(enter.PushList);
            }
            else if (_lastListAfter != enter.PushList)
            {
                SetPushList(enter.PushList);
                Outside("push_list");
            }
            _lastIdOf[moving] = id;
            var request = new MoveRequest { Object = moving, OldPosition = old, Radius = radius, Mode = mode, PushVector = push, WallHit = wall, HitObject = hitObject };
            if (steered)
            {
                _lastMoveRequest = request;
            }
            var ok = steerOk;
            _depth++;
            try
            {
                if (_in.Version < 6 && enter.TurningMode != 0)
                {
                    // before version 6 the record gives only the flag byte: the stand-in carries it
                    (moving.Turning ??= new TurningObject { Model = UnknownModel, Body = moving }).Flags = enter.TurningMode;
                }
                if (_in.Version >= 6 && enter.TurningMode != moving.TurningMode)
                {
                    throw new Mismatch($"harness: the mover's turning object flags {enter.TurningMode}, the C#'s object has {moving.TurningMode}");
                }
                if (physicsOnly)
                {
                    _mover.ApplyPhysics(request, physics);
                }
                else
                {
                    _mover.Move(request, physics);
                }
                if (_in.Peek != (physicsOnly ? RecordBuiltExit : built ? RecordForcedExit : RecordExit))
                {
                    throw new Mismatch("the original called a seam the C# did not: record " + _in.Peek + (_in.Peek == RecordCall ? " seam " + _in.Peek : ""));
                }
            }
            catch (Exception m) when (m is Mismatch or KeyNotFoundException or InvalidOperationException or NullReferenceException)
            {
                // anything but a Mismatch is the harness's: the C# met a state the stream did not give it
                ok = false;
                Tally.WrongIntegers++;
                Tally.Note($"frame {frame} tag {enter.Object.ObjectTag:X8}{(_arrangement != 0 ? " (" + ArrangementName(_arrangement) + ")" : "")}: {m.Message}, original 1, C# 0");
                var kindOf = (built ? "built: " : _arrangement != 0 ? "object world: " : "real: ") + (m is Mismatch ? "" : "harness " + m.GetType().Name + ": ") + m.Message.Split(':')[0];
                Mismatches[kindOf] = (Mismatches.GetValueOrDefault(kindOf).Count + 1, Mismatches.GetValueOrDefault(kindOf).First ?? $"frame {frame} tag {enter.Object.ObjectTag:X8}: {m.Message}");
                Field("seam call");
                SkipToExit(start);
            }
            _depth--;
            _in.U8();
            _in.At += 36;
            var wallAfter = _in.S32();
            var hitAfter = _in.S32();
            var after = _in.State();
            ok &= CompareAfter(frame, moving, after, request, wallAfter, hitAfter);
            if (outermost)
            {
                ok &= WorldAfter(frame, old, after.Object.CollisionBase, id);
            }
            CountExit(enter.Object, after.Object);
            if (built || _arrangement != 0)
            {
                BuiltCalls++;
                BuiltDifferences += ok ? 0 : 1;
            }
            _lastAfter[id] = after;
            if (!ok)
            {
                Differences++;
                if (FirstDifferenceFrame < 0)
                {
                    FirstDifferenceFrame = frame;
                }
                if (_free)
                {
                    EndTrack(id);
                    Adopt(id, after.Object);
                }
            }
            if (_free)
            {
                var segment = Segment(frame);
                if (!SegmentBroken[segment])
                {
                    SegmentHold[segment] = ok ? SegmentHold[segment] + (frame != _segmentLastFrame ? 1 : 0) : SegmentHold[segment];
                    SegmentBroken[segment] = !ok;
                }
                _segmentLastFrame = frame;
                _lastListAfter = after.PushList;
                _haveList = true;
                if (!ok)
                {
                    SetPushList(after.PushList);
                }
            }
        }

        private long _segmentLastFrame = -1;
        public byte EnterFlags;
        private int _depth;

        private void EndTrack(uint id)
        {
            if (_trackStart.Remove(id, out var start))
            {
                TrackHolds.Add(CurrentFrame - start + 1);
            }
            _trackStart[id] = CurrentFrame;
        }

        // After a difference the stream is found again by counting nested calls from the start of this one.
        private void SkipToExit(int start)
        {
            _in.At = start;
            _in.SkipRecord();
            var depth = 0;
            while (depth > 0 || _in.Peek is not (RecordExit or RecordBuiltExit or RecordForcedExit))
            {
                if (_in.Peek == RecordEnter)
                {
                    depth++;
                }
                else if (_in.Peek == RecordExit)
                {
                    depth--;
                }
                _in.SkipRecord();
            }
        }

        // Per call: a nested call on an object already moving is the same object, set to the state the original gave that call.
        private WorldObject Active(uint id, Snapshot enter)
        {
            if (_own.TryGetValue(id, out var outer) && _depth > 0)
            {
                outer.Position = enter.Object.Position;
                outer.CollisionBase = enter.Object.CollisionBase;
                outer.ObjectFlags = enter.Object.ObjectFlags;
                outer.State = enter.Object.State;
                outer.FallTime = enter.Object.FallTime;
                outer.TileX = enter.Object.TileX;
                if (outer.Creature is { } c && enter.Object.Creature is { } e)
                {
                    c.Position = e.Position;
                    c.ImpulseDirection = e.ImpulseDirection;
                    c.ImpulseSpeed = e.ImpulseSpeed;
                    c.SinkTime = e.SinkTime;
                    c.Flags = e.Flags;
                    c.Flags2 = e.Flags2;
                }
                return outer;
            }
            return Adopt(id, enter.Object);
        }

        private WorldObject OwnObject(uint id, Snapshot enter, bool steered = false)
        {
            if (!_own.TryGetValue(id, out var own) || !_lastAfter.TryGetValue(id, out var before) || before.Object.ObjectTag != enter.Object.ObjectTag)
            {
                // first seen in this segment, or the slot now holds another object
                var adopted = Adopt(id, enter.Object);
                EndTrack(id);
                return adopted;
            }
            ApplyOutside(own, before.Object, enter.Object, steered);
            return own;
        }

        // The mover is the world's object for its address: the snapshot's fields go into it, the fields only the journal has stay
        private WorldObject Adopt(uint id, WorldObject snapshot)
        {
            if (!_own.TryGetValue(id, out var w) || w == snapshot)
            {
                _own[id] = snapshot;
                _addressOf[snapshot] = id;
                return snapshot;
            }
            w.Position = snapshot.Position;
            w.CollisionBase = snapshot.CollisionBase;
            w.ObjectTag = snapshot.ObjectTag;
            w.ObjectFlags = snapshot.ObjectFlags;
            w.State = snapshot.State;
            w.TileX = snapshot.TileX;
            w.FallTime = snapshot.FallTime;
            w.ModelLift = snapshot.ModelLift;
            w.PropFloats = snapshot.PropFloats;
            w.ModelRadius = snapshot.ModelRadius;
            if (snapshot.Creature is not { } s)
            {
                w.Creature = null;
                return w;
            }
            var c = w.Creature ??= new Creature();
            c.Position = s.Position;
            c.WaterY = s.WaterY;
            c.Height = s.Height;
            c.Action = s.Action;
            c.DeathState = s.DeathState;
            c.Afflictions[Affliction.Asleep] = s.Afflictions[Affliction.Asleep];
            c.Afflictions[Affliction.Paralyzed] = s.Afflictions[Affliction.Paralyzed];
            c.ImpulseDirection = s.ImpulseDirection;
            c.ImpulseSpeed = s.ImpulseSpeed;
            c.SinkTime = s.SinkTime;
            c.Flags = s.Flags;
            c.Flags2 = s.Flags2;
            c.Type ??= s.Type;
            return w;
        }

        private void Outside(string field) => OutsideWrites[field] = OutsideWrites.GetValueOrDefault(field) + 1;

        // What changed between the original's state after its last call and before this one was written by code outside the chain: a seam input.
        // Changed bits are set, not toggled: the world journal may have applied the same write already
        private void ApplyOutside(WorldObject own, WorldObject was, WorldObject now, bool steered = false)
        {
            if (Bits(was.Position) != Bits(now.Position)) { own.Position = now.Position; Outside("position"); }
            if (Bits(was.CollisionBase) != Bits(now.CollisionBase)) { own.CollisionBase = now.CollisionBase; Outside("collision_base"); }
            if (was.ObjectFlags != now.ObjectFlags) { own.ObjectFlags = (byte)((own.ObjectFlags & ~(was.ObjectFlags ^ now.ObjectFlags)) | (now.ObjectFlags & (was.ObjectFlags ^ now.ObjectFlags))); Outside("object_flags"); }
            if (was.State != now.State && steered) { Count("party: physics_state the C#'s own"); }
            else if (was.State != now.State) { own.State = (own.State & ~(was.State ^ now.State)) | (now.State & (was.State ^ now.State)); Outside("physics_state"); }
            if (was.TileX != now.TileX) { own.TileX = now.TileX; Outside("tile_x"); }
            if (Bits(was.FallTime) != Bits(now.FallTime)) { own.FallTime = now.FallTime; Outside("fall_time"); }
            own.ModelLift = now.ModelLift;
            own.PropFloats = now.PropFloats;
            if (now.Creature is not { } n || was.Creature is not { } w)
            {
                return;
            }
            var c = own.Creature!;
            if (steered)
            {
                // the steering made the wanted place and the flags it hands over (compared in SteerEntry): not taken
                c.Action = n.Action;
                c.DeathState = n.DeathState;
                c.Afflictions[Affliction.Asleep] = n.Afflictions[Affliction.Asleep];
                c.Afflictions[Affliction.Paralyzed] = n.Afflictions[Affliction.Paralyzed];
                c.Type ??= n.Type;
                c.Height = n.Height;
                if (Bits(w.ImpulseDirection) != Bits(n.ImpulseDirection) || Bits(w.ImpulseSpeed) != Bits(n.ImpulseSpeed)) { Count("party: impulse the C#'s own"); }
                if (w.SinkTime != n.SinkTime) { c.SinkTime = n.SinkTime; Outside("sink_time"); }
                return;
            }
            if (Bits(w.Position) != Bits(n.Position)) { c.Position = n.Position; Outside("creature pos (the caller's wanted place)"); }
            c.WaterY = n.WaterY;
            c.Height = n.Height;
            c.Action = n.Action;
            c.DeathState = n.DeathState;
            c.Afflictions[Affliction.Asleep] = n.Afflictions[Affliction.Asleep];
            c.Afflictions[Affliction.Paralyzed] = n.Afflictions[Affliction.Paralyzed];
            c.Type ??= n.Type;
            if (Bits(w.ImpulseDirection) != Bits(n.ImpulseDirection)) { c.ImpulseDirection = n.ImpulseDirection; Outside("impulse_direction"); }
            if (Bits(w.ImpulseSpeed) != Bits(n.ImpulseSpeed)) { c.ImpulseSpeed = n.ImpulseSpeed; Outside("impulse_speed"); }
            if (w.SinkTime != n.SinkTime) { c.SinkTime = n.SinkTime; Outside("sink_time"); }
            if (w.Flags != n.Flags) { c.Flags = (c.Flags & ~(w.Flags ^ n.Flags)) | (n.Flags & (w.Flags ^ n.Flags)); Outside("move_flags"); }
            if (w.Flags2 != n.Flags2) { c.Flags2 = (c.Flags2 & ~(w.Flags2 ^ n.Flags2)) | (n.Flags2 & (w.Flags2 ^ n.Flags2)); Outside("move_flags2"); }
        }

        private static (uint, uint, uint) Bits(Vec3 v) => (Bits(v.X), Bits(v.Y), Bits(v.Z));
        private static uint Bits(float f) => BitConverter.SingleToUInt32Bits(f);

        private bool CompareAfter(uint frame, WorldObject mine, Snapshot after, MoveRequest? request, int wall, int hit)
        {
            _moveAnswer = request is null || !_free ? (wall, hit) : (request.WallHit, request.HitObject);
            var o = after.Object;
            var tag = $"frame {frame} tag {o.ObjectTag:X8}";
            var ok = true;
            ok &= SameV(o.Position, mine.Position, "position", tag);
            ok &= SameV(o.CollisionBase, mine.CollisionBase, "collision_base", tag);
            ok &= SameF(o.FallTime, mine.FallTime, "fall_time", tag);
            ok &= SameI(o.ObjectFlags, mine.ObjectFlags, "object_flags", tag);
            ok &= SameI((long)o.State, (long)mine.State, "physics_state", tag);
            ok &= SameI(o.TileX, mine.TileX, "tile_x", tag);
            ok &= SameI(after.PushList, PushHead(), "push_list", tag);
            if (request is not null)
            {
                ok &= SameI(wall, request.WallHit, "wall_hit", tag);
                ok &= SameI(hit, request.HitObject, "hit_object", tag);
            }
            if (o.Creature is { } c)
            {
                var m = mine.Creature!;
                ok &= SameV(c.Position, m.Position, "creature pos", tag);
                ok &= SameV(c.ImpulseDirection, m.ImpulseDirection, "impulse_direction", tag);
                ok &= SameF(c.ImpulseSpeed, m.ImpulseSpeed, "impulse_speed", tag);
                ok &= SameI(c.SinkTime, m.SinkTime, "sink_time", tag);
                ok &= SameI((long)c.Flags, (long)m.Flags, "move_flags", tag);
                ok &= SameI((long)c.Flags2, (long)m.Flags2, "move_flags2", tag);
            }
            return ok;
        }

        private bool SameV(Vec3 a, Vec3 b, string name, string tag) => SameF(a.X, b.X, name + ".x", tag) & SameF(a.Y, b.Y, name + ".y", tag) & SameF(a.Z, b.Z, name + ".z", tag);

        private bool SameF(float a, float b, string name, string tag)
        {
            var before = Tally.Different;
            Tally.Float(Bits(a), Bits(b), tag + " " + name);
            if (Tally.Different == before)
            {
                return true;
            }
            Field(name);
            return false;
        }

        private bool SameI(long a, long b, string name, string tag)
        {
            if (a == b)
            {
                return true;
            }
            Tally.Integer(a, b, tag + " " + name);
            Field(name);
            return false;
        }

        private void CountEnter(Snapshot enter, byte mode)
        {
            var o = enter.Object;
            Count("kind " + o.Kind);
            Count($"mode {mode:X2}");
            if (o.FallTime != 0f)
            {
                Count("entered falling");
            }
            if (o.Creature is { } c)
            {
                Count(o.Slot < 6 ? "party member" : "monster");
                foreach (var bit in Enum.GetValues<MoveFlags>())
                {
                    if (bit != 0 && (c.Flags & bit) != 0) { Count("move_flags " + bit); }
                }
                foreach (var bit in Enum.GetValues<MoveFlags2>())
                {
                    if (bit != 0 && (c.Flags2 & bit) != 0) { Count("move_flags2 " + bit); }
                }
                if (c.Afflictions[Affliction.Asleep] != 0 || c.Afflictions[Affliction.Paralyzed] != 0 || c.DeathState != 0) { Count("held or dead"); }
            }
            foreach (var bit in Enum.GetValues<PhysicsState>())
            {
                if (bit != 0 && (o.State & bit) != 0) { Count("state " + bit); }
            }
        }

        private void CountExit(WorldObject before, WorldObject after)
        {
            if (after.FallTime > before.FallTime) { Count("fall time grew"); }
            if (after.FallTime == 0f && before.FallTime != 0f) { Count("landed"); }
        }

        // ---- the seams: compare what the C# passes, answer from the recording ----

        private readonly Queue<string> _recentSeams = new();

        private void Open(byte seam, string name)
        {
            Count("seam " + name);
            _recentSeams.Enqueue(name + "@" + _in.At);
            if (_recentSeams.Count > 12)
            {
                _recentSeams.Dequeue();
            }
            // nested world_move_ calls of an earlier push have been run by Push; anything else here is a call order difference
            if (_in.Peek != RecordCall)
            {
                throw new Mismatch($"the C# called {name} where the original has record {_in.Peek} (at {_in.At})");
            }
            if (_in.At + 1 >= 0 && PeekSeam() != seam)
            {
                throw new Mismatch($"the C# called {name} where the original called seam {PeekSeam()}");
            }
            _in.At += 2;
        }

        // the byte after a call record's kind, read as it is: a seam number may equal a static record's kind
        private byte PeekSeam() => _in.Raw(_in.At + 1);

        private void Back(byte seam)
        {
            if (_in.Peek != RecordBack || _in.U8() != RecordBack || _in.U8() != seam)
            {
                throw new Mismatch("the stream's answer is not for seam " + seam);
            }
        }

        // float-policy.md section 2: any NaN equals any NaN, the payload counted apart
        private bool SameBits(float theirs, float mine)
        {
            if (float.IsNaN(theirs) && float.IsNaN(mine))
            {
                if (Bits(theirs) != Bits(mine))
                {
                    Count("NaN payload differs in a seam argument");
                }
                return true;
            }
            return Bits(theirs) == Bits(mine);
        }

        private void Arg(Vec3 mine, string name)
        {
            var theirs = _in.V();
            if (!SameBits(theirs.X, mine.X) || !SameBits(theirs.Y, mine.Y) || !SameBits(theirs.Z, mine.Z))
            {
                throw new Mismatch($"{name}: original {theirs}, C# {mine}");
            }
        }

        private void Arg(float mine, string name)
        {
            var theirs = _in.F32();
            if (!SameBits(theirs, mine))
            {
                throw new Mismatch($"{name}: original {theirs}, C# {mine}");
            }
        }

        private void ArgInt(long mine, long theirs, string name)
        {
            if (theirs != mine)
            {
                throw new Mismatch($"{name}: original {theirs}, C# {mine}");
            }
        }

        public bool CanClimbWall(MoveRequest request, float yAfterSlope)
        {
            Open(SClimb, "can climb");
            Arg(yAfterSlope, "can climb y");
            if (_in.Version < 4)
            {
                // a version 3 stream has no record of the climb's interior lookup, and forced its answer in forced states
                Count("can climb: not compared, version 3 stream");
                Back(SClimb);
                return _in.S32() != 0;
            }
            // the original reads s_pmonster: it must be the mover's own MONSTER
            var slot = request.Object.Slot;
            ArgInt(slot * MonsterSize, _in.S32(), "can climb: the MONSTER s_pmonster names (offset)");
            var party = ClimbingParty();
            // SkillLevel_ at its boundary: the original calls it only past the direction test, so its record is there or not
            var skilled = _in.Peek == RecordCall && PeekSeam() == SSkill;
            if (skilled)
            {
                Open(SSkill, "climbing skill");
                ArgInt(slot * PartyRecordSize, _in.S32(), "SkillLevel_: the record (offset)");
                ArgInt((int)Skill.Athletics, _in.S32(), "SkillLevel_: the skill");
                Back(SSkill);
                var level = _in.S32();
                var member = slot < Party.Size ? party[slot] : null;
                ArgInt(member?.SkillLevel(Skill.Athletics) ?? -1, level, "SkillLevel_");
                Count("climbing skill level " + level);
            }
            ClimbCheck mine;
            _climb = (request, party);
            try
            {
                mine = WallClimb.Check(request, yAfterSlope, party, this);
            }
            finally
            {
                _climb = null;
            }
            if (skilled && mine == ClimbCheck.NoDirection)
            {
                throw new Mismatch("CanClimbWall_: the original went past the direction test, the C# found no direction");
            }
            Back(SClimb);
            var theirs = _in.S32() != 0;
            Count("can climb: " + mine + (request.Object.Slot < Party.Size ? ", party member" : ", monster"));
            if ((request.Object.State & PhysicsState.OnGround) != 0 && mine is not (ClimbCheck.NoDirection or ClimbCheck.Outdoors))
            {
                Count(yAfterSlope == request.OldPosition.Y ? "climb hold: from the old height" : "climb hold: from another height");
            }
            return theirs == (mine == ClimbCheck.Climbs) ? theirs : throw new Mismatch($"CanClimbWall_: original {theirs}, C# {mine}");
        }

        // the climb running now: its InBSPArea_ is recorded with the reach as the original has it then (stream version 4)
        private (MoveRequest Request, Party Party)? _climb;

        // orig: CanClimbWall_ (wcoll.c); its InBSPArea_, with the reach compared bit for bit
        private int ClimbArea(Vec3 position, MoveRequest request, Party party)
        {
            Open(SClimbArea, "climb: interior");
            Arg(position, "climb interior point");
            var body = request.Object;
            var reach = WallClimb.Reach(body, body.Creature!, party);
            Arg(reach, "climb reach");
            Count(BitConverter.SingleToUInt32Bits(reach) switch
            {
                0x44400000 => "climb reach: 768 (least)",
                0x44DAC000 => "climb reach: 1750 (most)",
                _ when reach == body.ModelLift => "climb reach: the model's lift",
                _ when (double)reach == (float)((double)body.Creature!.Height + 256.0) => "climb reach: height + 256",
                _ => "climb reach: within the limits",
            });
            Back(SClimbArea);
            return AreaAnswer(position, "climb interior");
        }

        // the party's records as the journal last gave them (R_MEMBER): only the fields the climb reads
        private Party ClimbingParty()
        {
            var party = new Party();
            for (var slot = 0; slot < Party.Size; slot++)
            {
                if (_journal.Members[slot] is not { } r)
                {
                    continue;
                }
                var member = new PartyMember { Race = BitConverter.ToInt16(r, 0), BodySize = BitConverter.ToInt16(r, 4) };
                member.Abilities[(int)Ability.Strength] = BitConverter.ToInt16(r, 2);
                member.SkillPoints[(int)Skill.Athletics] = BitConverter.ToInt16(r, 6);
                member.TraitWords[0] = BitConverter.ToUInt32(r, 8);
                party[slot] = member;
            }
            return party;
        }

        public Vec3 AdjustBase(Vec3 position, float height, WorldMover mover)
        {
            Open(SAdjust, "adjust base");
            Arg(position, "adjust base position");
            Arg(height, "adjust base height");
            if (_in.Version < 3)
            {
                // a version 2 stream has no record of the clip inside D6_AdjustBase_, so the C# cannot run it
                Count("adjust base: not compared, version 2 stream");
                Back(SAdjust);
                return _in.V();
            }
            var mine = mover.AdjustBase(position, height);
            Back(SAdjust);
            var theirs = _in.V();
            return SameVector(theirs, mine) ? mine : throw new Mismatch($"D6_AdjustBase_: original {theirs}, C# {mine}");
        }

        public int AreaAt(Vec3 position)
        {
            Open(SArea, "area");
            Arg(position, "area position");
            Back(SArea);
            return AreaAnswer(position, "area");
        }

        public int LeafContents(int area, Vec3 point)
        {
            Open(SLeaf, "leaf");
            Arg(point, "leaf point");
            Back(SLeaf);
            var theirs = _in.S32();
            if (OldForcedAnswer() || _in.Version < 3 && !_levels.Areas.ContainsKey(area))
            {
                // a version 2 stream forced the leaf in its forced states, and gave an interior only when a clip looked it up
                Count("leaf: not compared, version 2 stream");
                return theirs;
            }
            var mine = Area(area).ContentsAt(point);
            Count("leaf contents " + mine);
            return theirs == mine ? mine : throw new Mismatch($"bsp_getleafcontents_: original {theirs}, C# {mine}");
        }

        public double BspWaterY(Vec3 point)
        {
            Open(SWater, "water y");
            Arg(point, "water y point");
            if (_in.Version < 3)
            {
                // a version 2 stream has no record of the interior lookup inside Collide_BspWaterY_
                Count("water y: not compared, version 2 stream");
                Back(SWater);
                return _in.F64();
            }
            _clip.SkippedModel = _in.S32();
            var mine = _clip.WaterSurface(point);
            Back(SWater);
            var theirs = _in.F64();
            Count(mine == 0f ? "water y: no interior" : "water y: a surface");
            return BitConverter.DoubleToInt64Bits(theirs) == BitConverter.DoubleToInt64Bits(mine) ? mine : throw new Mismatch($"Collide_BspWaterY_: original {theirs}, C# {mine}");
        }

        public bool IsUnderTerrainWater(Vec3 point, out float surface)
        {
            Open(SUnderwater, "terrain water");
            Arg(point, "terrain water point");
            if (_in.Version < 3)
            {
                Count("terrain water: not compared, version 2 stream");
                Back(SUnderwater);
                var recorded = _in.S32() != 0;
                surface = _in.F32();
                return recorded;
            }
            var phase = _in.S32();
            var water = _levels.Water ?? throw new Mismatch("harness: the terrain water query before the stream gave the map's water");
            var mine = water.IsUnderwater(point, phase, out surface);
            Back(SUnderwater);
            var under = _in.S32() != 0;
            var theirSurface = _in.F32();
            Count(mine ? "terrain water: under" : surface == 0f ? "terrain water: dry or off the map" : "terrain water: over");
            if (under != mine) { throw new Mismatch($"Terrain_IsUnderwater_: original {under}, C# {mine}"); }
            return SameBits(theirSurface, surface) ? mine : throw new Mismatch($"Terrain_IsUnderwater_ surface: original {theirSurface}, C# {surface}");
        }

        // a version 2 stream answered the leaf and special move seams itself in its forced states, with chosen values the C# does not compute
        private bool OldForcedAnswer() => _in.Version < 3 && _forcedNow;

    }

    private static long LastFrameOf(byte[] data)
    {
        // the frame of the last complete record is found by the first pass; a cut file is fine
        var pass = new Replay(data, false, long.MaxValue);
        pass.Run();
        return pass.CurrentFrame;
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheMoveStepHoldsBitForBitPerCallAndFreeRunning()
    {
        // WW_PHYS_CORPUS names another folder of phys-*.bin streams (a recording in progress, a full session); the gate reads the corpora in RepoScratch.Folder's phys17
        // (stream version 17 in a folder of its own, so that a checkout still on version 15 keeps reading the older corpora beside it; version 18;
        // version 19; version 20, with the scripted talk's corpus beside the session, crypt and orders)
        var folder = Environment.GetEnvironmentVariable("WW_PHYS_CORPUS") is { Length: > 0 } other ? other : Path.Combine(RepoScratch.Folder, "phys20");
        var files = System.IO.Directory.Exists(folder) ? System.IO.Directory.GetFiles(folder, "phys-*.bin") : [];
        if (files.Length == 0)
        {
            Assert.True(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") != "1", "NOT RUN: no phys-*.bin in " + folder + " (stateful-chain.md says how to record one)");
            return;
        }
        var report = new StringBuilder();
        var different = 0L;
        var failures = new StringBuilder();
        foreach (var file in files)
        {
            var data = File.ReadAllBytes(file);
            // version 20 composes the script machines and numbers the callees in 16 bits; version 19 still reads, with the scripts as frame seams
            Assert.True(BitConverter.ToUInt32(data, 4) is 19 or 20, file + ": a stream of version " + BitConverter.ToUInt32(data, 4) + ", this test reads versions 19 and 20");
            if (GameLevels.Value is null)
            {
                Assert.True(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") != "1", "NOT RUN: the ported clip needs the game copy's BSP files");
                return;
            }
            if (Environment.GetEnvironmentVariable("WW_WALK") is { Length: > 0 } walk)
            {
                var w = walk.Split(':');
                File.WriteAllText(Path.Combine(folder, "walk.txt"), new Replay(data, false, long.MaxValue).Walk(int.Parse(w[0]), int.Parse(w[1])));
                return;
            }
            if (Environment.GetEnvironmentVariable("WW_FREE_ONLY") == "1")
            {
                // a diagnosis: only the free-running replay from the first frame, never restarted
                var only = new Replay(data, true, long.MaxValue, 1);
                only.Run();
                Write(report, Path.GetFileName(file) + " free-running from the first frame, never restarted", only);
                File.WriteAllLines(Path.Combine(folder, "watch.txt"), only.WatchLog);
                File.WriteAllText(Path.Combine(folder, "stateful-report.txt"), report.ToString());
                return;
            }
            var perCall = new Replay(data, false, long.MaxValue);
            try
            {
                perCall.Run();
            }
            catch (InvalidDataException e)
            {
                // the first differences say more than the place the stream was lost at
                throw new InvalidDataException(e.Message + "; at frame " + perCall.CurrentFrame + "; first notes: " + string.Join(" | ", perCall.Tally.First.Take(6)) + "; built: " + perCall.BuiltTrouble, e);
            }
            var free = new Replay(data, true, perCall.CurrentFrame);
            free.Run();
            Write(report, Path.GetFileName(file) + " per call", perCall);
            report.AppendLine("level layouts checked: " + string.Join(", ", perCall.LayoutChecked.Select(p => $"{p.Key} {p.Value}")));
            foreach (var line in perCall.LayoutDifferences)
            {
                different++;
                failures.AppendLine("level layout: " + line);
            }
            Write(report, Path.GetFileName(file) + " free-running", free);
            var whole = new Replay(data, true, perCall.CurrentFrame, 1);
            whole.Run();
            Write(report, Path.GetFileName(file) + " free-running from the first frame, never restarted", whole);
            foreach (var (name, replay) in new[] { ("per call", perCall), ("free-running", free), ("free-running", whole) })
            {
                different += replay.Differences;
                if (replay.Differences > 0)
                {
                    // which comparison saw it: real calls per call, built (forced) states per call, or only free-running
                    failures.AppendLine($"{name} {Path.GetFileName(file)}: calls that differ {replay.Differences}, of them built {replay.BuiltDifferences}, first at frame {replay.FirstDifferenceFrame}");
                }
                foreach (var line in replay.Tally.First.Take(8))
                {
                    failures.AppendLine($"{name}: {line}");
                }
            }
        }
        File.WriteAllText(Path.Combine(folder, "stateful-report.txt"), report.ToString());
        Assert.True(different == 0, different + " calls differ\n" + failures);
    }

    private static void Write(StringBuilder s, string title, Replay r)
    {
        s.AppendLine($"== {title}: calls {r.Calls} (the party's code {r.PartyCalls}, built {r.PartyBuilt}), frames {r.Frames}, first frame {r.FirstFrame}, calls that differ {r.Differences} (built {r.BuiltCalls}, of them differ {r.BuiltDifferences}), first difference at frame {r.FirstDifferenceFrame}");
        s.AppendLine(r.Tally.ToString());
        s.AppendLine("differing fields: " + string.Join(", ", r.DifferingFields.Select(p => $"{p.Key} {p.Value}")));
        s.AppendLine("outside writes (seam inputs): " + string.Join(", ", r.OutsideWrites.Select(p => $"{p.Key} {p.Value}")));
        s.AppendLine($"world frames run {r.FramesRun}, that differ {r.FrameDifferences}, first at {r.FirstFrameDifference}; pump differences {r.PumpDifferences}; built frame states {r.BuiltFrameStates}, that differ {r.BuiltFrameDifferences}; crossings run {r.CrossingsRun}; draw blocks that moved the generator {r.DrawMovedGenerator}");
        s.AppendLine($"creature turns run {r.TurnsRun}, that differ {r.TurnDifferences}; table comparisons that differ {r.TableDifferences}, first at frame {r.FirstTableDifference}; built turn states {r.CBuiltStates}, that differ {r.CBuiltDifferences}");
        s.AppendLine($"fight: C# calls {r.FightCalls}, the original's callees taken {r.FightCalleesTaken}; fight comparisons that differ {r.FightDifferences}, first at frame {r.FirstFightDifference}");
        s.AppendLine($"scripts: composed calls {r.ScriptCalls}, fields {r.ScriptFieldCount} and NPC records' {r.MindFieldCount} (bound, all bindings); reached: " + string.Join(", ", r.ScriptReached.Select(p => $"{p.Key} {p.Value}")));
        s.AppendLine("table writes from the recording, by code and field: " + string.Join(", ", r.WritesBySeam.Select(p => $"{p.Key} {p.Value}")));
        s.AppendLine("frames held per segment (of " + FreeRunSegments + "): " + string.Join(" ", r.SegmentHold.Select((h, i) => h + (r.SegmentBroken[i] ? "!" : ""))));
        if (r.TrackHolds.Count > 0)
        {
            var holds = r.TrackHolds.Order().ToList();
            s.AppendLine($"object tracks {holds.Count}: min {holds[0]}, median {holds[holds.Count / 2]}, max {holds[^1]} frames");
        }
        foreach (var (kind, (count, first)) in r.Mismatches)
        {
            s.AppendLine($"mismatch {kind}: {count}, first {first}");
        }
        s.AppendLine("coverage: " + string.Join(", ", r.Coverage.Select(p => $"{p.Key} {p.Value}")));
        foreach (var line in r.Tally.First)
        {
            s.AppendLine("  " + line);
        }
    }
}
