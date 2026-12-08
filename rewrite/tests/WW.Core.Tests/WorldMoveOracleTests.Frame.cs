using WW.Core.Camera;
using WW.Core.Frame;
using WW.Core.Physics;
using WW.Core.Walking;

namespace WW.Core.Tests;

/// <summary>
/// The world frame is C#. <see cref="Simulation"/> drives the replay: it calls the frame's seams and chains in its own order and each call is compared with the next R_FSEAM of the stream (frameoracle.c), so a seam
/// called out of order fails. Between two seams the records of the code behind the seam are run as the walk rounds run them: the C# chains the frame has entered. Per call each frame starts from the original's state; free-running
/// keeps the C#'s, taking only what code outside the frame changed between two frames.
/// </summary>
public sealed partial class WorldMoveOracleTests
{
    private const byte RecordPump = 57, RecordPumpEnd = 58, RecordTurn = 59, RecordFrame = 60, RecordFrameEnd = 61, RecordFSeam = 62, RecordFBack = 63, RecordFRoster = 64, RecordFBuilt = 65, RecordFBuiltEnd = 66, RecordNavLinks = 67;

    private enum FS : byte
    {
        RestUp = 1, Steer, Find, Roll, Fauna, Prop, Item, Spell, Follow, MonUpdate, Npc, Events, TextQ, TextQu, Dialog, Sfx, Atq, AtqAnim, Missile, PurgeEnc, PurgeItem,
        March, Ant, Award, Mon, Pc, Bye,
        View, Audio, InBsp, Terrain, Sky, Reset, Toll, Color, RPal, Sync, Efx, Particle, Storm, Emit, Check, Weather, NpcMsg, Ambient,
        DrawFirst = 60,
    }

    private enum FB : byte { Clock = 1, SetClock, SetTime, Sky, Terrain, Target, Ramp, Monsters }

    /// <summary>A creature's standing as the hook wrote it (the fields of the frame's loops).</summary>
    private readonly record struct Standing(bool Alive, short DeathState, short Action, uint PhaseClock, short MountSlot, short Species, sbyte TalkingTo, bool KeepsTarget);

    /// <summary>The frame's words the C# owns, in the order the hook writes them.</summary>
    private readonly record struct FrameState(bool Ramping, bool CrushTick, int CrushTimer, bool FletchTick, int FletchTimer, int UpdateRemainder, bool Underwater, int WavePhase, int ResetSky, int SkyType, int Tolls, int LastToll, uint LastTarget, int LastTimer, uint Target, int BspLevel, short NewHour)
    {
        public static FrameState Read(Stream s) => new(s.U8() != 0, s.S32() != 0, s.S32(), s.S32() != 0, s.S32(), s.S32(), s.U8() != 0, s.S32(), s.S32(), s.S32(), s.S32(), s.S32(), s.U32(), s.S32(), s.U32(), s.S32(), s.S16());
    }

    private readonly record struct ClockState(int Speed, uint Seconds, uint Remainder, uint Hhmm, uint Bell, short NewHour, int Moon, int Elapsed)
    {
        public static ClockState Read(Stream s) => new(s.S32(), s.U32(), s.U32(), s.U32(), s.U32(), s.S16(), s.S32(), s.S32());
    }

    private sealed class ObjectWorldStub { public World.ObjectWorld World { get; } = new(); }

    private sealed partial class Journal
    {
        /// <summary>The creatures' standing as the original's loops read it: only compared with the C#'s table now, except in a built state.</summary>
        public List<Standing> Roster = [];

        public static Standing ReadStanding(Stream s) => new(s.U8() != 0, s.S16(), s.S16(), s.U32(), s.S16(), s.S16(), (sbyte)s.U8(), s.U8() != 0);

        public void ReadFullRoster(Stream s)
        {
            Roster.Clear();
            var n = s.S32();
            for (var i = 0; i < n; i++)
            {
                Roster.Add(ReadStanding(s));
            }
        }

        /// <summary>R_FROSTER: the standing of the creatures that changed since the last seam.</summary>
        public void ReadRosterDelta(Stream s)
        {
            var n = s.S32();
            while (Roster.Count < n)
            {
                Roster.Add(default);
            }
            if (Roster.Count > n)
            {
                Roster.RemoveRange(n, Roster.Count - n);
            }
            var changed = s.S32();
            for (var i = 0; i < changed; i++)
            {
                var slot = s.S32();
                Roster[slot] = ReadStanding(s);
            }
        }

        /// <summary>R_NAVLINKS: the links between places.</summary>
        public void ReadLinks(Stream s)
        {
            var spoke = s.S32();
            var row = s.Bytes(17 * 17);
            var next = new sbyte[(spoke + 1) * 17 * 17];
            Buffer.BlockCopy(row, 0, next, spoke * 17 * 17, row.Length);
            var open = new OpenLink[s.S32()];
            for (var i = 0; i < open.Length; i++)
            {
                open[i] = new OpenLink(s.S16(), s.S16(), s.S16());
            }
            var rooms = new RoomLink[s.S32()];
            for (var i = 0; i < rooms.Length; i++)
            {
                rooms[i] = new RoomLink(s.S16(), s.S16(), s.S16(), s.S16());
            }
            Nav.Links = new NavLinks { Next = next, ToOpen = open, BetweenRooms = rooms };
        }
    }

    private sealed partial class Replay : ISimulationChains, ISimulationSeams, IFrameLevel
    {
        // a built state has its own clock, roster and frame: it can come in the middle of a real frame (a present inside a seam)
        private WorldClock _clock = new();
        private Simulation? _builtSimulation;
        private readonly WorldClock _builtClock = new();
        private readonly Creatures.CreatureTable _builtTable = new();
        private readonly CameraState _viewPlaceholder = new();
        private Simulation? _simulation;
        private Simulation Sim => _simulation ??= new Simulation(_world, _table, _clock, this, this, this);
        private Simulation BuiltSim => _builtSimulation ??= new Simulation(new ObjectWorldStub().World, _builtTable, _builtClock, this, this, this);
        private bool _awaitFrame, _simStarted, _clockStarted;
        private bool[] _streamed = [];
        private FrameState _lastEnd;
        private ClockState _lastClock;
        private uint _frameNow;
        private int _inStep;
        private WorldFrameInput _input;
        private Vec3 _viewAt;
        private uint _drawSeed;
        private bool _drawOpen;

        public string BuiltTrouble = "";
        public long FramesRun, FrameDifferences, FirstFrameDifference = -1, BuiltFrameStates, BuiltFrameDifferences, DrawMovedGenerator, PumpDifferences, CrossingsRun;

        // ---- the top: a frame of the movement loop, a frame of another caller, the pump ----

        private (WorldFrameInput Input, int Spoke, int Upd) ReadInput()
        {
            var ms = _in.S32();
            var seconds = _in.F32();
            var multi = _in.U8() != 0;
            var controller = _in.U8() != 0;
            var quiet = _in.U8();
            var steered = _in.S32();
            var spoke = _in.S32();
            var upd = _in.S32();
            return (new WorldFrameInput(ms, seconds, 0, steered, new NetRole(multi, controller), (quiet & 2) != 0), spoke, upd);
        }

        private void StartFrame(uint frame)
        {
            _frameNow = frame;
            CurrentFrame = frame;
            if (FirstFrame < 0)
            {
                FirstFrame = frame;
            }
            Frames = frame - FirstFrame + 1;
        }

        private void SegmentCheck(long frame)
        {
            var next = FirstFrame < 0 ? 0 : Segment(frame);
            if (next == _segment)
            {
                return;
            }
            _segment = next;
            EndTracks();
            _own.Clear();
            _addressOf.Clear();
            _grid.Clear();
            _worldStarted = false;
            _objectsAfter = null;
            _lastAfter.Clear();
            _clipAfter = null;
            _registryField = null;
            _touchedLists.Clear();
            ForgetCameras();
            _simStarted = false;
            _clockStarted = false;
            RelinkObjects();
        }

        private int _segment = -1;

        // GetMonsterRamping_ called by another loop than the movement loop's head (the caller decides the frame's kind; the function is the C#'s)
        private void RampByCaller()
        {
            Sim.CheckFightRamp();
            _rampByCaller = true;
        }

        private bool _rampByCaller;

        // R_TURN: the head of the movement loop
        private void TurnCall()
        {
            _in.U8();
            var frame = _in.U32();
            var (input, spoke, upd) = ReadInput();
            _journal.ReadFullRoster(_in);
            TableAtSegment(frame);
            SameRoster(frame);
            StartFrame(frame);
            _input = input;
            RunFrame(frame, () => Sim.MovementTurn(input, new FrameView(_viewPlaceholder, input.Steered, true)), spoke, upd);
        }

        // R_FRAME: a spoke without the movement loop's head (a screen's loop, the status twin)
        private void FrameCall()
        {
            var (input, view, frame, spoke, upd) = ReadFrameHeader(false);
            RunFrame(frame, () => Sim.Step(input, view), spoke, upd);
        }

        private (WorldFrameInput Input, FrameView View, uint Frame, int Spoke, int Upd) ReadFrameHeader(bool afterTurn)
        {
            _in.U8();
            var frame = _in.U32();
            var status = _in.U8() != 0;
            var member = _in.S32();
            _in.U32();
            var (input, spoke, upd) = ReadInput();
            var streamed = new bool[_in.U8()];
            for (var i = 0; i < streamed.Length; i++)
            {
                streamed[i] = _in.U8() != 0;
            }
            _streamed = streamed;
            var state = FrameState.Read(_in);
            _journal.ReadFullRoster(_in);
            if (!afterTurn)
            {
                TableAtSegment(frame);
            }
            SameRoster(frame);
            if (!afterTurn)
            {
                StartFrame(frame);
            }
            _input = input;
            Sim.Spoke = spoke;
            Sim.UpdateFrequency = upd;
            // a screen's loop that ran GetMonsterRamping_ itself: the flag is the C#'s, compared with the header's
            if (_rampByCaller && SameI(state.Ramping ? 1 : 0, Sim.Ramping ? 1 : 0, "gMonstersRamping of a caller's GetMonsterRamping_", $"frame {frame}") == false)
            {
                Differences++;
                FirstDifferenceFrame = FirstDifferenceFrame < 0 ? frame : FirstDifferenceFrame;
                Sim.Ramping = state.Ramping;
            }
            TakeOrKeep(state, afterTurn || _rampByCaller);
            _rampByCaller = false;
            return (input, new FrameView(_viewPlaceholder, member, !status), frame, spoke, upd);
        }

        // Per call the frame starts from the original's state; free-running it keeps its own, and a word that changed between the last frame's end and this frame's start was written outside the frame.
        private void TakeOrKeep(FrameState s, bool afterTurn)
        {
            var sim = Sim;
            if (!_free || !_simStarted)
            {
                sim.Ramping = afterTurn ? sim.Ramping : s.Ramping;
                (sim.CrushTimer, sim.FletchTimer, sim.UpdateRemainder, sim.Underwater, sim.WavePhase) = (s.CrushTimer, s.FletchTimer, s.UpdateRemainder, s.Underwater, s.WavePhase);
                (sim.ResetSkyFlag, sim.SkyType, sim.Tolls, sim.LastTollTime, sim.LastTarget, sim.LastTargetTimer) = (s.ResetSky != 0, s.SkyType, s.Tolls, s.LastToll, s.LastTarget, s.LastTimer);
                _clock.NewHour = s.NewHour;
                _simStarted = true;
                _lastEnd = s;
            }
            else
            {
                var was = _lastEnd;
                if (s.Ramping != was.Ramping && !afterTurn) { sim.Ramping = s.Ramping; Outside("frame: gMonstersRamping"); }
                if (s.CrushTimer != was.CrushTimer) { sim.CrushTimer = s.CrushTimer; Outside("frame: gCrushTimer"); }
                if (s.FletchTimer != was.FletchTimer) { sim.FletchTimer = s.FletchTimer; Outside("frame: gFletchArrowTimer"); }
                if (s.UpdateRemainder != was.UpdateRemainder) { sim.UpdateRemainder = s.UpdateRemainder; Outside("frame: gUPDTime"); }
                if (s.Underwater != was.Underwater) { sim.Underwater = s.Underwater; Outside("frame: gUnderwater"); }
                if (s.WavePhase != was.WavePhase) { sim.WavePhase = s.WavePhase; Outside("frame: gWavePhase"); }
                if (s.ResetSky != was.ResetSky) { sim.ResetSkyFlag = s.ResetSky != 0; Outside("frame: gResetSkyFlag"); }
                if (s.SkyType != was.SkyType) { sim.SkyType = s.SkyType; Outside("frame: gSkyType"); }
                if (s.Tolls != was.Tolls) { sim.Tolls = s.Tolls; Outside("frame: gNumTolls"); }
                if (s.LastToll != was.LastToll) { sim.LastTollTime = s.LastToll; Outside("frame: gLastTollTime"); }
                if (s.LastTarget != was.LastTarget) { sim.LastTarget = s.LastTarget; Outside("frame: gLastTargetId"); }
                if (s.LastTimer != was.LastTimer) { sim.LastTargetTimer = s.LastTimer; Outside("frame: gLastTargetTimer"); }
                if (s.NewHour != was.NewHour) { _clock.NewHour = s.NewHour; Outside("frame: gNewHour"); }
            }
        }

        // the C#'s table against what the frame's loops read in the original, slot by slot
        private void SameRoster(uint frame)
        {
            var roster = _journal.Roster;
            if (roster.Count != _table.Count)
            {
                Tally.WrongIntegers++;
                Tally.Note($"frame {frame}: gCreaturesN, original {roster.Count}, C# {_table.Count}");
                Field("table: gCreaturesN");
                _table.Count = roster.Count;
            }
            for (var i = 0; i < roster.Count; i++)
            {
                var r = roster[i];
                var c = _table[i];
                var tag = $"frame {frame} roster slot {i}";
                var ok = SameI(r.Alive ? 1 : 0, c.InUse != 0 ? 1 : 0, "roster: in use", tag) & SameI(r.DeathState, c.DeathState, "roster: death state", tag) & SameI(r.Action, (short)c.Action, "roster: action", tag)
                    & SameI(r.PhaseClock, c.PhaseClock, "roster: phase clock", tag) & SameI(r.MountSlot, c.Mount, "roster: mount", tag) & SameI(r.Species, c.Species, "roster: species", tag);
                if (!ok)
                {
                    Differences++;
                    FirstDifferenceFrame = FirstDifferenceFrame < 0 ? frame : FirstDifferenceFrame;
                }
            }
        }

        private void RunFrame(uint frame, Action step, int spoke, int upd)
        {
            var ok = true;
            FramesRun++;
            Sim.Spoke = spoke;
            Sim.UpdateFrequency = upd;
            _inStep++;
            try
            {
                step();
                while (_in.Peek is RecordCWrite or RecordCTable)
                {
                    if (_in.Peek == RecordCWrite)
                    {
                        CWrite();
                    }
                    else
                    {
                        ok &= CompareTable(frame);
                    }
                }
                if (_in.Peek != RecordFrameEnd)
                {
                    throw new Mismatch($"frame order: the frame ended in the C#, the original has record {_in.Peek}" + (_in.Peek == RecordFSeam ? " seam " + (FS)_in.Raw(_in.At + 1) : ""));
                }
            }
            catch (Exception e) when (e is Mismatch or KeyNotFoundException or InvalidOperationException or NullReferenceException)
            {
                ok = false;
                var name = "frame " + (e is Mismatch ? "" : "harness " + e.GetType().Name + ": ") + e.Message.Split(':')[0];
                Mismatches[name] = (Mismatches.GetValueOrDefault(name).Count + 1, Mismatches.GetValueOrDefault(name).First ?? $"frame {frame}: {e.Message}");
                Tally.WrongIntegers++;
                Tally.Note($"frame {frame}: {e.Message}, original 1, C# 0");
                Field("frame order");
                DrainFrame();
                TakeFight();
            }
            _inStep--;
            _in.U8();
            var after = FrameState.Read(_in);
            ok &= SameFrameState(after, $"frame {frame} end");
            _lastEnd = after;
            if (!ok)
            {
                FrameDifferences++;
                Differences++;
                if (FirstFrameDifference < 0)
                {
                    FirstFrameDifference = frame;
                }
                if (FirstDifferenceFrame < 0)
                {
                    FirstDifferenceFrame = frame;
                }
                if (_free)
                {
                    SegmentBroken[Segment(frame)] = true;
                }
                AdoptFrameState(after);
            }
            else if (_free)
            {
                var segment = Segment(frame);
                if (!SegmentBroken[segment] && frame != _segmentLastFrame)
                {
                    SegmentHold[segment]++;
                }
                _segmentLastFrame = frame;
            }
        }

        private void AdoptFrameState(FrameState s)
        {
            var sim = Sim;
            (sim.Ramping, sim.CrushTimer, sim.FletchTimer, sim.UpdateRemainder, sim.Underwater, sim.WavePhase) = (s.Ramping, s.CrushTimer, s.FletchTimer, s.UpdateRemainder, s.Underwater, s.WavePhase);
            (sim.ResetSkyFlag, sim.SkyType, sim.Tolls, sim.LastTollTime, sim.LastTarget, sim.LastTargetTimer) = (s.ResetSky != 0, s.SkyType, s.Tolls, s.LastToll, s.LastTarget, s.LastTimer);
            _clock.NewHour = s.NewHour;
        }

        private bool SameFrameState(FrameState o, string tag)
        {
            var s = Sim;
            var ok = SameI(o.Ramping ? 1 : 0, s.Ramping ? 1 : 0, "gMonstersRamping", tag);
            ok &= SameI(o.CrushTick ? 1 : 0, s.CrushTick ? 1 : 0, "gCrushFlag", tag) & SameI(o.CrushTimer, s.CrushTimer, "gCrushTimer", tag);
            ok &= SameI(o.FletchTick ? 1 : 0, s.FletchTick ? 1 : 0, "gFletchArrowFlag", tag) & SameI(o.FletchTimer, s.FletchTimer, "gFletchArrowTimer", tag);
            ok &= SameI(o.UpdateRemainder, s.UpdateRemainder, "gUPDTime", tag);
            ok &= SameI(o.Underwater ? 1 : 0, s.Underwater ? 1 : 0, "gUnderwater", tag) & SameI(o.WavePhase, s.WavePhase, "gWavePhase", tag);
            ok &= SameI(o.ResetSky != 0 ? 1 : 0, s.ResetSkyFlag ? 1 : 0, "gResetSkyFlag", tag) & SameI(o.SkyType, s.SkyType, "gSkyType", tag);
            ok &= SameI(o.Tolls, s.Tolls, "gNumTolls", tag) & SameI(o.LastToll, s.LastTollTime, "gLastTollTime", tag);
            ok &= SameI(o.LastTarget, s.LastTarget, "gLastTargetId", tag) & SameI(o.LastTimer, s.LastTargetTimer, "gLastTargetTimer", tag);
            ok &= SameI(o.Target, s.Target, "gTargetId", tag) & SameI(o.BspLevel, s.CameraArea, "gBspLevelNum", tag);
            ok &= SameI(o.NewHour, _clock.NewHour, "gNewHour", tag);
            return ok;
        }

        // a frame that differed: its remaining seams are passed over, and what ran behind them is still replayed
        private void DrainFrame()
        {
            while (_in.Peek != RecordFrameEnd)
            {
                if (_in.Peek == RecordFSeam)
                {
                    SkipFSeam();
                }
                else if (_in.Peek == RecordFBack)
                {
                    _in.U8();
                    _in.At += 8;
                }
                else if (_in.Peek == RecordCTable)
                {
                    ReadImage();
                }
                else if (_in.Peek == RecordCWrite)
                {
                    CWrite();
                }
                else if (_in.Peek is RecordMTurn or RecordPTurn)
                {
                    SkipTurn();
                }
                else
                {
                    DispatchOne();
                }
            }
        }

        private void SkipFSeam()
        {
            _in.U8();
            _in.U8();
            _in.At += 12;
        }

        // R_PUMP: one turn of CheckW95Msg_'s clock
        private void PumpCall()
        {
            _in.U8();
            var frame = _in.U32();
            var ms = _in.S32();
            var flag = _in.S32();
            var multi = _in.U8() != 0;
            var controller = _in.U8() != 0;
            var before = ClockState.Read(_in);
            if (!_free || !_clockStarted || before != _lastClock)
            {
                if (_free && _clockStarted)
                {
                    Outside("clock: set outside the pump");
                }
                TakeClock(before);
                _clockStarted = true;
            }
            _clock.PumpTick(ms, flag, new NetRole(multi, controller));
            Count("pump: " + (flag == 1 ? "the clock runs" : "the clock stands"));
            if (_in.U8() != RecordPumpEnd)
            {
                throw new InvalidDataException("the stream is out of step after R_PUMP at " + _in.At);
            }
            var after = ClockState.Read(_in);
            _lastClock = after;
            if (!SameClock(after, $"frame {frame} pump"))
            {
                PumpDifferences++;
                Differences++;
                FirstDifferenceFrame = FirstDifferenceFrame < 0 ? frame : FirstDifferenceFrame;
                TakeClock(after);
            }
            else if (before.Bell != after.Bell)
            {
                Count("clock: a new hour");
            }
        }

        private void TakeClock(ClockState s) => (_clock.Speed, _clock.Seconds, _clock.RemainderMs, _clock.Hhmm, _clock.BellHour, _clock.NewHour, _clock.MoonOrbit, _clock.SecondsElapsed) = (s.Speed, s.Seconds, s.Remainder, s.Hhmm, s.Bell, s.NewHour, s.Moon, s.Elapsed);

        private bool SameClock(ClockState o, string tag) =>
            SameI(o.Seconds, _clock.Seconds, "gWorldClockTime", tag) & SameI(o.Remainder, _clock.RemainderMs, "gWorldClockAccum", tag) & SameI(o.Hhmm, _clock.Hhmm, "gWorldClock", tag) & SameI(o.Bell, _clock.BellHour, "gWorldClockBellHour", tag)
            & SameI(o.NewHour, _clock.NewHour, "gNewHour", tag) & SameI(o.Moon, _clock.MoonOrbit, "gMoonOrbit", tag) & SameI(o.Elapsed, _clock.SecondsElapsed, "gWorldClockSecondsElapsed", tag);

        // ---- the seams ----

        private FS _lastFrameSeam;

        private (int A, int B) Seam(FS seam, string name)
        {
            for (;;)
            {
                if (_in.AtEnd)
                {
                    throw new ArgumentOutOfRangeException(nameof(seam), "the recording ends inside a frame");
                }
                if (_in.Peek == RecordCWrite)
                {
                    CWrite();
                    continue;
                }
                if (_in.Peek != RecordFSeam)
                {
                    throw new Mismatch($"frame order: the C# called {name}, the original has record {_in.Peek}");
                }
                _in.U8();
                var seen = (FS)_in.U8();
                _lastFrameSeam = seen;
                var a = _in.S32();
                var b = _in.S32();
                var seed = _in.U32();
                if (seen >= FS.DrawFirst)
                {
                    _drawSeed = seed;
                    _drawOpen = true;
                    Drain();   // drawing makes CameraHit_ calls of its own (particles), recorded at their boundary
                    continue;
                }
                if (_drawOpen && seed != _drawSeed)
                {
                    DrawMovedGenerator++;
                }
                _drawOpen = false;
                if (seen != seam)
                {
                    throw new Mismatch($"frame order: the C# called {name}, the original called {seen}");
                }
                Count("frame seam " + seam);
                return (a, b);
            }
        }

        private void SameArg(int mine, int theirs, string name)
        {
            if (mine != theirs)
            {
                throw new Mismatch($"frame seam {name}: original {theirs}, C# {mine}");
            }
        }

        private void Drain()
        {
            while (!(_in.AtEnd || _in.Peek is RecordFSeam or RecordFBack or RecordFrameEnd or RecordFBuiltEnd || (_awaitFrame && _in.Peek == RecordFrame)))
            {
                DispatchOne();
            }
            if (_in.AtEnd)
            {
                throw new ArgumentOutOfRangeException(nameof(_in), "the recording ends inside a frame");
            }
        }

        private void Plain(FS seam, string name)
        {
            Seam(seam, name);
            Drain();
        }

        private void OneArg(FS seam, string name, int a)
        {
            var (ra, _) = Seam(seam, name);
            SameArg(a, ra, name);
            Drain();
        }

        void ISimulationChains.Steer(int member)
        {
            var (a, _) = Seam(FS.Steer, "the steering");
            SameArg(member, a, "the steering");
            _awaitFrame = true;
            Drain();
            _awaitFrame = false;
            if (_in.Peek != RecordFrame)
            {
                throw new Mismatch($"frame order: the steering ended, the original has record {_in.Peek}");
            }
            ReadFrameHeader(true);
        }

        void ISimulationChains.MemberTurn(int member, int ticks)
        {
            var (a, b) = Seam(FS.Pc, "a member's turn");
            SameArg(member, a, "a member's turn: the member");
            SameArg(ticks, b, "a member's turn: the ticks");
            if (_in.Peek != RecordPTurn)
            {
                // a built frame jumps over the call: there is no turn to run
                Count("frame: a member's turn jumped over");
                Drain();
                return;
            }
            RunTurn(member, ticks);
            Drain();
        }

        Vec3 ISimulationChains.View(FrameView view)
        {
            Plain(FS.View, "the view");
            return _viewAt;
        }

        void ISimulationSeams.HoldEncounterTimer() => Count("frame: encounter timer held");
        void ISimulationSeams.FindEncounterTarget(int member) => OneArg(FS.Find, "FindATarget_", member);
        void ISimulationSeams.RollRandomEncounter() => Plain(FS.Roll, "RollForRandomEncounter_");
        void ISimulationSeams.CheckFauna(int member) => OneArg(FS.Fauna, "CheckFauna_", member);
        void ISimulationSeams.PropPhysics() => Plain(FS.Prop, "HandlePropPhysics_");
        void ISimulationSeams.ItemPhysics() => Plain(FS.Item, "HandleItemPhysics_");
        void ISimulationSeams.SpellAccumulation() => Plain(FS.Spell, "CheckSpellAccum_");
        void ISimulationSeams.CartSound() => Count("frame: cart sound (no record)");
        void ISimulationSeams.MarchOrder() => Plain(FS.March, "GetPartyMarchOrder_");
        void ISimulationSeams.MonsterAntagonism() => Plain(FS.Ant, "UpdateMonAnt_");
        void ISimulationSeams.AwardExperience() => Plain(FS.Award, "AwardExp_");
        void ISimulationSeams.RampClock(bool ramping) => Count("frame: ramp clock " + ramping);
        void ISimulationSeams.CheckNpcBye() => Plain(FS.Bye, "CheckNpcBye_");
        void ISimulationSeams.RestUp() => Plain(FS.RestUp, "RestUp_");
        // the scripts' writes and the animation's come after the clocks, as the stream gives them; a built frame has no clocks to run
        void ISimulationSeams.NpcUpdate()
        {
            // stream version 20: NpcUpdate_'s second half is C# (the NPCs' scripts); its callees are recorded
            if (ScriptsComposed && !ReferenceEquals(_simulation, _builtSimulation))
            {
                ComposedNpcUpdate();
            }
            Drain();
        }

        void ISimulationChains.NpcTimers(int frameMs)
        {
            Seam(FS.Npc, "NpcUpdate_");
            if (!ReferenceEquals(_simulation, _builtSimulation))
            {
                Timers.Run(frameMs);
                Count("frame: the NPCs' clocks (C#)");
            }
        }
        void ISimulationSeams.CheckEvents()
        {
            if (!ScriptsComposed || ReferenceEquals(_simulation, _builtSimulation))
            {
                Plain(FS.Events, "CheckEvents_");
                return;
            }
            // the events are C# (EventChecks with the 51 instructions)
            Seam(FS.Events, "CheckEvents_");
            ComposedCheckEvents();
            Drain();
        }
        void ISimulationSeams.CheckTextQueue() => Plain(FS.TextQ, "CheckTextQueue_");
        void ISimulationSeams.CheckTextQuestQueue() => Plain(FS.TextQu, "CheckTextQuTxt_");
        void ISimulationSeams.CheckDialogQueue() => Plain(FS.Dialog, "CheckDialogQueue_");
        void ISimulationSeams.CheckSoundQueue() => Plain(FS.Sfx, "CheckSFXQueue_");
        // the attack queue is C#; its effects' calls are the original's recorded callees
        void ISimulationSeams.AttackQueue()
        {
            Seam(FS.Atq, "ATQCheck_");
            Wired(() => Fight.CheckQueue());
            Drain();
        }

        void ISimulationSeams.AttackQueueObjects()
        {
            Seam(FS.AtqAnim, "CheckATQAnimObjects_");
            Wired(() => Fight.Queue.StepSceneAnimations(_input.FrameMs, Sim.UpdateFrequency));
            Drain();
        }
        // the missiles' flight is C# (MissileFlight.Update); its calls out are the original's recorded callees
        void ISimulationSeams.Missiles()
        {
            Seam(FS.Missile, "Missile_Update_");
            Wired(() => Deeds.Launcher!.Flight.Update(_input.FrameMs));
            Drain();
        }

        void ISimulationSeams.PurgeEncounters(int count) => OneArg(FS.PurgeEnc, "PurgeGenEncSlots_", count);
        void ISimulationSeams.PurgeWorldItems(int count) => OneArg(FS.PurgeItem, "PurgeWorldItemList_", count);
        void ISimulationSeams.SoundListener(FrameView view) => Plain(FS.Audio, "Audio__Update_");
        void ISimulationSeams.OutdoorSkyColors() => Plain(FS.Color, "SetSkyColor_");
        void ISimulationSeams.CyclePalette() => Plain(FS.RPal, "RPal__Update_");
        void ISimulationSeams.SyncCreatureObject(int creature) => OneArg(FS.Sync, "SetMonsterGraphObject_", creature);
        void ISimulationSeams.SpellEffects() => Plain(FS.Efx, "HandleSpellEFX_");
        void ISimulationSeams.ParticleEffects(FrameView view) => Plain(FS.Particle, "HandleParticleEffects_");
        void ISimulationSeams.StormSpells() => Plain(FS.Storm, "StormSpell_Handle_");
        void ISimulationSeams.Emitters() => Plain(FS.Emit, "jp_ProcessEmitters_");
        void ISimulationSeams.TurningObjectsDrawn(FrameView view) => Count("frame: turning objects drawn (not recorded)");
        void ISimulationSeams.ParticleEffectsDrawn(FrameView view) => Count("frame: trails drawn (not recorded)");
        void ISimulationSeams.SpellEffectsDrawn(FrameView view) => Count("frame: effects drawn (not recorded)");
        void ISimulationSeams.Weather() => Plain(FS.Weather, "HandleWeather_");
        // the move oracle does not hook D6ProcessAutomap_ (the level map's update changes no state its frames compare)
        void ISimulationSeams.Automap(int member)
        {
        }
        void ISimulationSeams.NpcMessageQueue()
        {
            if (!ScriptsComposed || ReferenceEquals(_simulation, _builtSimulation))
            {
                Plain(FS.NpcMsg, "CheckNpcMsgQueue_");
                return;
            }
            // the NPCs' message queue is C# (NpcMessages)
            Seam(FS.NpcMsg, "CheckNpcMsgQueue_");
            ComposedNpcMessages();
            Drain();
        }
        void ISimulationSeams.Ambients() => Plain(FS.Ambient, "PlayAmbients_");

        void ISimulationSeams.Reached(FrameStep step)
        {
            switch (step)
            {
                case FrameStep.Area: Plain(FS.InBsp, "InBSPOnly_"); break;
                case FrameStep.TerrainState: Plain(FS.Terrain, "Terrain_Update_"); break;
                case FrameStep.Sky: Plain(FS.Sky, "SkyUpdate_"); break;
                case FrameStep.Creatures: Plain(FS.MonUpdate, "MonsterUpdate_"); break;
            }
        }

        int ISimulationSeams.ResetSky(int area)
        {
            OneArg(FS.Reset, "ResetTheSky_", area);
            if (_in.Peek != RecordFBack)
            {
                throw new Mismatch("frame order: no answer of ResetTheSky_ in the stream: record " + _in.Peek);
            }
            _in.U8();
            var type = _in.S32();
            _in.At += 4;
            return type;
        }

        int ISimulationSeams.TollBell(int tolls)
        {
            OneArg(FS.Toll, "TollTheBell_", tolls);
            if (_in.Peek != RecordFBack)
            {
                throw new Mismatch("frame order: no answer of TollTheBell_ in the stream: record " + _in.Peek + (_in.Peek == RecordFSeam ? " seam " + (FS)_in.Raw(_in.At + 1) : ""));
            }
            _in.U8();
            var left = _in.S32();
            Sim.LastTollTime = _in.S32();
            return left;
        }

        uint ISimulationSeams.PickAtCheckTarget(uint inputPick)
        {
            var (_, pick) = Seam(FS.Check, "CheckTarget_");
            Drain();
            return (uint)pick;
        }

        int IFrameLevel.InteriorOnly(Vec3 position) => Interiors.InteriorAt(position);
        int IFrameLevel.AreaAt(Vec3 position) => Interiors.AreaAt(position);
        int IFrameLevel.LeafContents(int area, Vec3 point) => Area(area).ContentsAt(point);
        bool IFrameLevel.AreaStreamed(int area) => area < _streamed.Length && _streamed[area];

        bool IFrameLevel.IsUnderTerrainWater(Vec3 point, int wavePhase)
        {
            if (_levels.Water is not { } water)
            {
                throw new Mismatch("harness: the terrain water query before the stream gave the map's water");
            }
            return water.IsUnderwater(point, wavePhase, out _);
        }

        // ---- R_WALK's frame facts: since this round the C#'s ----

        private bool SameWalkFrame(WalkFrame f, string tag)
        {
            if (_inStep == 0)
            {
                return true;
            }
            return SameI(f.FrameMs, _input.FrameMs, "walk: g_frameMS", tag) & SameF(f.FrameSeconds, _input.FrameSeconds, "walk: g_sysframetime", tag) & SameI(f.UpdateFrequency, Sim.UpdateFrequency, "walk: gUPDFreq", tag)
                & SameI(f.CrushTick ? 1 : 0, Sim.CrushTick ? 1 : 0, "walk: gCrushFlag", tag) & SameI(f.Ramping ? 1 : 0, Sim.Ramping ? 1 : 0, "walk: gMonstersRamping", tag)
                & SameI(f.HereIsAuthority ? 1 : 0, _input.Net.Authority ? 1 : 0, "walk: authority", tag) & SameI(f.Spoke, Sim.Spoke, "walk: gSpokeNumber", tag) & SameI(f.SteeredMember, _input.Steered, "walk: gPCaop", tag);
        }

        // the crossing was asked of the C#; its wrapper record holds what the original answered
        public void CrossingAnswered(WorldObject mover, Creature path, int result)
        {
            if (_in.Peek != RecordWalkSeam || (WSeam)_in.Raw(_in.At + 1) != WSeam.Cross)
            {
                return;
            }
            var r = NextSeam(WSeam.Cross, "crossing");
            Count("walk: crossing (C#)");
            CrossingsRun++;
            ArgInt(result, r.Result, "crossing result");
            if (!SameWalk(r.Sub!, path, $"frame {CurrentFrame} crossing"))
            {
                throw new Mismatch($"crossing: the path state after the C#'s crossing differs at frame {CurrentFrame}");
            }
        }

        // ---- built states ----

        private void BuiltFrameCall()
        {
            _in.U8();
            var kind = (FB)_in.U8();
            var frame = _in.U32();
            var (input, spoke, upd) = ReadInput();
            CurrentFrame = frame;
            BuiltFrameStates++;
            var ok = true;
            var tag = $"frame {frame} built {kind}";
            var realSim = _simulation;
            var realClock = _clock;
            var realInput = _input;
            var realStreamed = _streamed;
            _ = Sim;
            realSim = _simulation;
            _simulation = BuiltSim;
            _clock = _builtClock;
            var sim = Sim;
            sim.Spoke = spoke;
            sim.UpdateFrequency = upd;
            void Run(Action body)
            {
                if (_free)
                {
                    while (_in.Peek != RecordFBuiltEnd)
                    {
                        if (_in.Peek == RecordFBack) { _in.U8(); _in.At += 8; } else { SkipFSeam(); }
                    }
                    return;
                }
                try
                {
                    body();
                    if (_in.Peek != RecordFBuiltEnd)
                    {
                        throw new Mismatch("frame order: the built call ended in the C#, the original has record " + _in.Peek + (_in.Peek == RecordFSeam ? " seam " + (FS)_in.Raw(_in.At + 1) : ""));
                    }
                }
                catch (Exception e) when (e is Mismatch or InvalidOperationException or NullReferenceException or KeyNotFoundException or IndexOutOfRangeException)
                {
                    ok = false;
                    Tally.WrongIntegers++;
                    Tally.Note($"{tag}: {e.Message}, original 1, C# 0");
                    BuiltTrouble = $"{tag}: {e.GetType().Name} {e.Message} (next record {_in.Peek} at {_in.At})";
                    Field("built frame");
                    while (_in.Peek != RecordFBuiltEnd)
                    {
                        if (_in.Peek == RecordFBack) { _in.U8(); _in.At += 8; } else if (_in.Peek == RecordFSeam) { SkipFSeam(); } else { _in.SkipRecord(); }
                    }
                }
            }
            switch (kind)
            {
                case FB.Clock or FB.SetClock or FB.SetTime:
                {
                    var before = ClockState.Read(_in);
                    var value = _in.U32();
                    var saved = _clock.SecondsElapsed;
                    Run(() =>
                    {
                        TakeClock(before);
                        switch (kind)
                        {
                            case FB.Clock: _clock.Update((int)value); break;
                            case FB.SetClock: _clock.SetSeconds(value); break;
                            default: _clock.SetDayHourMinute(value); break;
                        }
                        Count("built frame: clock " + kind);
                    });
                    _in.U8();
                    var after = ClockState.Read(_in);
                    if (!_free)
                    {
                        ok &= SameClock(after, tag);
                    }
                    _ = saved;
                    break;
                }
                case FB.Sky:
                {
                    var area = _in.S32();
                    var before = FrameState.Read(_in);
                    var hhmm = _in.U32();
                    Run(() =>
                    {
                        TakeForBuilt(before);
                        _clock.Hhmm = hhmm;
                        Count(sim.ResetSkyFlag ? "built frame: sky, reset flag" : "built frame: sky");
                        sim.UpdateSky(area);
                    });
                    ok &= BuiltEnd(tag);
                    break;
                }
                case FB.Terrain:
                {
                    var at = _in.V();
                    var streamed = new bool[_in.U8()];
                    for (var i = 0; i < streamed.Length; i++)
                    {
                        streamed[i] = _in.U8() != 0;
                    }
                    var before = FrameState.Read(_in);
                    Run(() =>
                    {
                        TakeForBuilt(before);
                        _streamed = streamed;
                        sim.UpdateTerrainState(at, input.FrameSeconds);
                        Count(sim.Underwater ? "built frame: terrain, under water" : "built frame: terrain, dry");
                    });
                    ok &= BuiltEnd(tag);
                    break;
                }
                case FB.Target:
                {
                    var slot = _in.S32();
                    var standing = Journal.ReadStanding(_in);
                    var before = FrameState.Read(_in);
                    Run(() =>
                    {
                        TakeForBuilt(before);
                        _builtTable.Count = Math.Max(_builtTable.Count, slot + 1);
                        BuiltStanding(_builtTable[slot], standing);
                        sim.CheckTarget(before.Target, input.FrameMs);
                        Count(sim.Target != 0 ? "built frame: target kept" : "built frame: target gone");
                    });
                    ok &= BuiltEnd(tag);
                    break;
                }
                case FB.Ramp:
                {
                    _journal.ReadFullRoster(_in);
                    var before = FrameState.Read(_in);
                    Run(() =>
                    {
                        TakeForBuilt(before);
                        FillBuiltTable();
                        sim.CheckFightRamp();
                        Count(sim.Ramping ? "built frame: ramp on" : "built frame: ramp off");
                    });
                    ok &= BuiltEnd(tag);
                    break;
                }
                case FB.Monsters:
                {
                    var before = FrameState.Read(_in);
                    _journal.ReadFullRoster(_in);
                    Run(() =>
                    {
                        TakeForBuilt(before);
                        FillBuiltTable();
                        sim.Ramping = before.Ramping;
                        _input = input;
                        sim.UpdateCreatures(input);
                        Count("built frame: creatures, ticks " + sim.Ticks);
                    });
                    ok &= BuiltEnd(tag);
                    break;
                }
                default:
                    throw new InvalidDataException("unknown built frame kind " + kind);
            }
            _simulation = realSim;
            _clock = realClock;
            _input = realInput;
            _streamed = realStreamed;
            if (!ok)
            {
                BuiltFrameDifferences++;
                Differences++;
                BuiltDifferences++;
                FirstDifferenceFrame = FirstDifferenceFrame < 0 ? frame : FirstDifferenceFrame;
            }
        }

        private void FillBuiltTable()
        {
            _builtTable.Count = _journal.Roster.Count;
            for (var i = 0; i < _journal.Roster.Count; i++)
            {
                BuiltStanding(_builtTable[i], _journal.Roster[i]);
            }
        }

        private static void BuiltStanding(Creature c, Standing s)
        {
            c.InUse = (short)(s.Alive ? 1 : 0);
            c.DeathState = s.DeathState;
            c.Action = (ushort)s.Action;
            c.PhaseClock = s.PhaseClock;
            c.Mount = s.MountSlot;
            c.Species = s.Species;
            c.Npc = new NpcFacts(s.TalkingTo, 0);
            c.Type = s.KeepsTarget ? new CreatureType(0, 0, 0, 0) { TypeId = 0x12 } : new CreatureType(0, 0, 0, 0);
        }

        private void TakeForBuilt(FrameState s)
        {
            AdoptFrameState(s);
            _clock.NewHour = s.NewHour;
        }

        private bool BuiltEnd(string tag)
        {
            _in.U8();
            var after = FrameState.Read(_in);
            return _free || SameBuiltState(after, tag);
        }

        // what a built call compares: only the words it can change
        private bool SameBuiltState(FrameState o, string tag)
        {
            var s = Sim;
            return SameI(o.Ramping ? 1 : 0, s.Ramping ? 1 : 0, "built: gMonstersRamping", tag) & SameI(o.CrushTimer, s.CrushTimer, "built: gCrushTimer", tag)
                & SameI(o.FletchTimer, s.FletchTimer, "built: gFletchArrowTimer", tag) & SameI(o.UpdateRemainder, s.UpdateRemainder, "built: gUPDTime", tag)
                & SameI(o.Underwater ? 1 : 0, s.Underwater ? 1 : 0, "built: gUnderwater", tag) & SameI(o.WavePhase, s.WavePhase, "built: gWavePhase", tag)
                & SameI(o.ResetSky != 0 ? 1 : 0, s.ResetSkyFlag ? 1 : 0, "built: gResetSkyFlag", tag) & SameI(o.SkyType, s.SkyType, "built: gSkyType", tag)
                & SameI(o.Tolls, s.Tolls, "built: gNumTolls", tag) & SameI(o.LastTarget, s.LastTarget, "built: gLastTargetId", tag) & SameI(o.LastTimer, s.LastTargetTimer, "built: gLastTargetTimer", tag)
                & SameI(o.NewHour, _clock.NewHour, "built: gNewHour", tag);
        }
    }
}
