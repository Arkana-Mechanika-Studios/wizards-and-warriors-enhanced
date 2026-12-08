using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.PartyMovement;
using WW.Core.Walking;

namespace WW.Core.Tests;

/// <summary>
/// The walking AI is C# (<see cref="CreatureWalker"/>, <see cref="PathFinder"/>, <see cref="PathAvoidance"/>). Stream version 10 (pathoracle.c): R_WALK around the
/// walking part of each creature, nested R_WANDER, R_PATHTO and R_PATHAI, R_WSEAM for the calls outside. Per call every boundary starts from the original's state;
/// free-running the walking fields are the C#'s own and only compared. The wanted place at the following move is compared, not fed.
/// </summary>
public sealed partial class WorldMoveOracleTests
{
    private const byte RecordWalk = 39, RecordWalkExit = 40, RecordWander = 41, RecordWanderExit = 42, RecordPathTo = 43, RecordPathToExit = 44, RecordPathAi = 45, RecordPathAiExit = 46, RecordWalkSeam = 47, RecordNav = 48, RecordNavDoor = 49;

    /// <summary>The seams of R_WSEAM (pathoracle.c's enum wseam).</summary>
    private enum WSeam : byte { Adjust = 1, Area, SeeBsp, SeeHull, Clip, NavPt, Open, Camera, Cross, Water, Find, Anim, Stop, Ready, Sound, Turn, Face, Dstack, Clock, FindPc, Radius, Invuln }

    /// <summary>The walking fields of one creature (pathoracle.c's put_walk).</summary>
    private sealed record WalkRecord(int Slot, Vec3 Way, float Width, Vec3 LastGoal, float LastRadius, Vec3 PathGoal, float GoalRadius, int PathCost, int Wait, short[] Words, Vec3 Goal, Vec3 RadiusSpot, Vec3 Steer,
        int Distance, int TargetFlag, int Target, short Kind, ushort Action, short ActionArg, short Gait, uint Phase, short Anim, short Species, uint Rise, int HoldA, int HoldB, int Confused, int Allegiance,
        int Ai, byte Flags, byte Flags2, short Death, Vec3 Position, float Speed, float Budget, int Locked, byte FlyChance, byte KindFlags, byte KindFlags2, byte GaitFlags, short Class, short Cruise, short TypeId, short Idle, short Growl, int Talking, Vec3 Center)
    {
        public static WalkRecord Read(Stream s)
        {
            var slot = s.S32(); var way = s.V(); var width = s.F32(); var last = s.V(); var lastR = s.F32(); var goal = s.V(); var goalR = s.F32(); var cost = s.S32(); var wait = s.S32();
            var words = new short[6];
            for (var i = 0; i < 6; i++) { words[i] = s.S16(); }
            return new WalkRecord(slot, way, width, last, lastR, goal, goalR, cost, wait, words, s.V(), s.V(), s.V(), s.S32(), s.S32(), s.S32(), s.S16(), s.U16(), s.S16(), s.S16(), s.U32(), s.S16(), s.S16(), s.U32(), s.S32(), s.S32(), s.S32(), s.S32(),
                s.S32(), s.U8(), s.U8(), s.S16(), s.V(), s.F32(), s.F32(), s.S32(), s.U8(), s.U8(), s.U8(), s.U8(), s.S16(), s.S16(), s.S16(), s.S16(), s.S16(), s.S32(), s.V());
        }
    }

    private sealed record WalkSeamRecord(WSeam Seam, int A, int B, Vec3 P1, Vec3 P2, float H, int Result, Vec3 Point, uint Seed, WalkRecord? Mon, WalkRecord? Sub, (short Slot, float Distance)[]? Chain = null);

    private sealed partial class Journal
    {
        public readonly NavTables Nav = new();

        /// <summary>R_NAV and R_NAVDOOR: the level's nav tables and the door bits (the search bits are A*'s).</summary>
        public void ReadNav(Stream s, byte kind)
        {
            if (kind == RecordNav)
            {
                Nav.Terrain = null;
                Nav.Areas.Clear();
                var tables = s.S32();
                for (var t = 0; t < tables; t++)
                {
                    var area = s.S32();
                    var nodes = new NavNode[s.S32()];
                    for (var k = 0; k < nodes.Length; k++)
                    {
                        var n = new NavNode { Position = s.V(), Radius = s.F32() };
                        for (var i = 0; i < NavNode.LinkCount; i++)
                        {
                            n.Links[i] = s.U16();
                        }
                        n.Flags = (NavFlags)s.U8();
                        nodes[k] = n;
                    }
                    if (area == -1) { Nav.Terrain = new NavTable(nodes); } else { Nav.Areas[area] = new NavTable(nodes); }
                }
                return;
            }
            var where = s.S32();
            var index = s.S32();
            var value = (NavFlags)s.U8();
            var table = where == -1 ? Nav.Terrain : Nav.Areas.GetValueOrDefault(where);
            if (table is not null && index < table.Count)
            {
                table.Nodes[index].Flags = (table.Nodes[index].Flags & (NavFlags.InOpen | NavFlags.Closed)) | value;
            }
        }
    }

    /// <summary>The C#'s path finder with a compare at each named boundary.</summary>
    private sealed class ProbedPathFinder(Replay replay, ObjectWorldHolder holder, IWalkSeams seams, GameRandom random, NavTables nav, PathAvoidance avoidance) : PathFinder(holder.World, seams, random, nav, avoidance)
    {
        public override void Wander(int slot) { replay.BoundaryIn(RecordWander, slot); base.Wander(slot); replay.BoundaryOut(RecordWanderExit, slot, null); }

        public override void PathToTarget(int slot, int other, int target)
        {
            replay.BoundaryIn(RecordPathTo, slot);
            replay.CheckPathToArgs(other, target);
            base.PathToTarget(slot, other, target);
            replay.BoundaryOut(RecordPathToExit, slot, null);
        }

        public override int FindWay(WorldObject mover, Creature path, PathExclusion exclusion)
        {
            var slot = (int)(mover.ObjectTag & 0xFFFF);
            replay.BoundaryIn(RecordPathAi, slot);
            exclusion = replay.CheckExclusion(exclusion);
            var r = base.FindWay(mover, path, exclusion);
            replay.CrossingAnswered(mover, path, r);
            replay.BoundaryOut(RecordPathAiExit, slot, r);
            return r;
        }
    }

    /// <summary>The object world behind the replay, for the probe's base constructor.</summary>
    private sealed record ObjectWorldHolder(World.ObjectWorld World);

    private sealed partial class Replay : IWalkSeams
    {
        private readonly GameRandom _walkRandom = new(0);
        private ProbedPathFinder? _paths;
        private PathAvoidance? _avoidance;
        private CreatureWalker? _walker;
        private WalkMove? _walkRequest;
        private readonly WalkVoice _voice = new();
        private int _walkMon, _walkSub;
        private WalkFrame _walkFrame;
        private long _walkers, _walkersBuilt;

        private PathAvoidance Avoidance => _avoidance ??= new PathAvoidance(_world, () => _levels.Terrain, this);

        private ProbedPathFinder Paths => _paths ??= new ProbedPathFinder(this, new ObjectWorldHolder(_world), this, _walkRandom, _journal.Nav, Avoidance);

        private CreatureWalker Walker => _walker ??= new CreatureWalker(_world, Paths, Targets, this, _walkRandom);

        /// <summary>Whether the move that comes next is a walk's: its wanted place is the C#'s.</summary>
        private bool WalkIsNext => _walkRequest is not null;

        private WalkFrame ReadFrame(out uint seed)
        {
            var ms = _in.S32();
            var upd = _in.S32();
            var seconds = _in.F32();
            var crush = _in.U8() != 0;
            var authority = _in.U8() != 0;
            var spoke = _in.S32();
            var aop = _in.S32();
            var order = _in.U8() != 0;
            var ramp = _in.U8() != 0;
            seed = _in.U32();
            return new WalkFrame(ms, upd, seconds, crush, authority, spoke, aop, order, ramp);
        }

        /// <summary>R_WALK: one creature's walking, its nested boundaries, its seams and its exit.</summary>
        private void WalkCall()
        {
            var startAt = _in.At;
            _in.U8();
            var ordered = _in.U8() != 0;
            var frame = _in.U32();
            var mon = _in.S32();
            var sub = _in.S32();
            var physics = _in.S32();
            var look = _in.S32();
            var talking = _in.U8() != 0;
            var f = ReadFrame(out var seed);
            if (!ordered && _walkPhysics is { } mine && mine != physics)
            {
                _in.At = startAt;
                SkipWalk();
                _in.U8();
                _in.At += 5 + 4;
                WalkRecord.Read(_in);
                WalkRecord.Read(_in);
                throw new Mismatch($"GetPhysicsFlags_: the head's water bit changed: original {physics}, C# {mine}");
            }
            _walkPhysics = null;
            var memberMon = MemberRecord.Read(_in);
            var memberSub = MemberRecord.Read(_in);
            var wm = WalkRecord.Read(_in);
            var ws = WalkRecord.Read(_in);
            CurrentFrame = frame;
            if (FirstFrame < 0)
            {
                FirstFrame = frame;
            }
            Frames = frame - FirstFrame + 1;
            _walkRequest = null;
            _walkMon = mon;
            _walkSub = sub;
            _walkFrame = f;
            _orderSeamsSeen.Clear();
            Calls++;
            var tag = $"frame {frame} walk {(ordered ? "order " : "")}{mon}/{sub}";
            WorldBefore(wm.Center, wm.Center, wm.Position);
            var ok = SameWalkFrame(f, tag);
            try
            {
                if (ordered)
                {
                    FirstSeenOrTimer(mon, wm, f);
                    FirstSeenOrTimer(sub, ws, f);
                }
                TakeMember(memberMon, "walker");
                if (sub != mon)
                {
                    TakeMember(memberSub, "walker's mount");
                }
                TakeWalk(wm, "walker");
                if (sub != mon)
                {
                    TakeWalk(ws, "walker's mount");
                }
                CheckOrTakeRandom(seed, "walk entry");
                Count("walk: " + (ordered ? "order walk" : "creature"));
                var voice = Creature(mon).Voice ?? _voice;
                if (ordered || !_free)
                {
                    voice.Idle = wm.Idle;
                    voice.Growl = wm.Growl;
                }
                WalkMove? move;
                if (ordered)
                {
                    // the look-around timer is the C#'s once it runs freely; per call it starts from the recording, as every boundary does
                    var readyLook = _free ? _motion.ReadyLook[mon] : look;
                    move = Walker.UpdateOrdered(mon, sub, f, physics, ref readyLook);
                    _motion.ReadyLook[mon] = readyLook;
                    look = readyLook;
                }
                else
                {
                    move = Walker.UpdateMonster(mon, sub, f, physics, voice, talking);
                }
                if (_in.Peek != RecordWalkExit)
                {
                    throw new Mismatch("the original called something the C# did not: record " + _in.Peek + (_in.Peek == RecordWalkSeam ? " seam " + (WSeam)_in.Raw(_in.At + 1) : ""));
                }
                _walkRequest = move;
            }
            catch (Exception e) when (e is Mismatch or KeyNotFoundException or InvalidOperationException or NullReferenceException or IndexOutOfRangeException)
            {
                ok = false;
                PartyMismatch(frame, "walk", new Mismatch(e.Message + " [the C#'s seams: " + string.Join(", ", _orderSeamsSeen.TakeLast(8)) + "]"));
                _in.At = startAt;
                SkipWalk();
            }
            // the exit
            _in.U8();
            var moved = _in.U8() != 0;
            var seedAfter = _in.U32();
            var lookAfter = _in.S32();
            var wmAfter = WalkRecord.Read(_in);
            var wsAfter = WalkRecord.Read(_in);
            if (ok)
            {
                ok &= SameWalk(wmAfter, Creature(mon), tag + " walker") & (sub == mon || SameWalk(wsAfter, Creature(sub), tag + " mount"));
                ok &= SameI(seedAfter, _walkRandom.Seed, "random seed", tag) & SameI(moved ? 1 : 0, _walkRequest is not null ? 1 : 0, "the walk moves", tag);
                var v = Creature(mon).Voice ?? _voice;
                ok &= SameI(wsAfter.Idle, v.Idle, "idle sound timer", tag) & SameI(wsAfter.Growl, v.Growl, "growl timer", tag);
                if (ordered)
                {
                    ok &= SameI(lookAfter, look, "ready look", tag);
                }
                Count(ok ? "walk: exit equal" : "walk: exit differs");
            }
            if (!ok)
            {
                _walkRequest = null;
                TakeWalk(wmAfter, null);
                if (sub != mon)
                {
                    TakeWalk(wsAfter, null);
                }
            }
            _walkers++;
            PartyOutcome(frame, ok, false);
        }

        /// <summary>A built state: a direct call of PathAI_, per call only.</summary>
        private void BuiltPathCall()
        {
            var start = _in.At;
            var (frame, slot, center) = PeekBuiltHeader();
            if (_free)
            {
                SkipWalkRecords(RecordPathAiExit);
                SkipBuiltExit();
                return;
            }
            var ok = true;
            _walkMon = _walkSub = slot;
            WorldBefore(center, center, center);
            _builtNow = true;
            try
            {
                Paths.Frame = _walkFrame;
                var obj = _world.CreatureObjects.GetValueOrDefault(slot) ?? throw new Mismatch("harness: a built state of a creature never seen");
                Paths.BuiltEntry();
                var r = Paths.FindWay(obj, obj.Creature!, _builtExclusion);
                _ = r;
                Count("walk: built PathAI_ state");
            }
            catch (Exception e) when (e is Mismatch or KeyNotFoundException or InvalidOperationException or NullReferenceException or IndexOutOfRangeException)
            {
                ok = false;
                PartyMismatch(frame, "built path", e);
                _in.At = start;
                SkipWalkRecords(RecordPathAiExit);
                SkipBuiltExit();
            }
            _builtNow = false;
            _walkersBuilt++;
            PartyOutcome(frame, ok, true);
        }

        private void SkipBuiltExit()
        {
            _in.U8();
            _in.At += 8;
            WalkRecord.Read(_in);
        }

        private PathExclusion _builtExclusion;
        private bool _builtNow;

        private (uint Frame, int Slot, Vec3 Center) PeekBuiltHeader()
        {
            var at = _in.At;
            _in.U8();
            _in.U8();
            var frame = _in.U32();
            var slot = _in.S32();
            _in.U32();
            var w = WalkRecord.Read(_in);
            _in.At = at;
            return (frame, slot, w.Center);
        }

        /// <summary>The header and the path state of an inner boundary. Per call the C# takes the original's state; free-running it compares it.</summary>
        public void BoundaryIn(byte kind, int slot)
        {
            if (_in.Peek != kind)
            {
                throw new Mismatch($"the C# entered boundary {kind} where the original has record {_in.Peek}");
            }
            _in.U8();
            var built = _in.U8() != 0;
            var frame = _in.U32();
            var theirs = _in.S32();
            var seed = _in.U32();
            var w = WalkRecord.Read(_in);
            ArgInt(theirs, slot, "boundary " + kind + " slot");
            Count("walk: boundary " + kind);
            if (!_free || built)
            {
                TakeWalk(w, null);
                _walkRandom.Reseed(seed);
            }
            else if (!SameWalk(w, Creature(slot), $"frame {frame} boundary {kind} entry"))
            {
                throw new Mismatch("the state at boundary " + kind + "'s entry differs");
            }
            else if (seed != _walkRandom.Seed)
            {
                throw new Mismatch($"random seed at boundary {kind}'s entry: original {seed:X8}, C# {_walkRandom.Seed:X8}");
            }
            if (kind == RecordPathAi)
            {
                _builtExclusion = (PathExclusion)_in.S32();
                var frameFacts = ReadFrame(out _);
                if (built)
                {
                    _walkFrame = frameFacts;
                }
            }
        }

        public void BoundaryOut(byte kind, int slot, int? result)
        {
            if (_in.Peek != kind)
            {
                throw new Mismatch($"the C# left boundary {kind} where the original has record {_in.Peek}");
            }
            _in.U8();
            var theirResult = _in.S32();
            var seed = _in.U32();
            var w = WalkRecord.Read(_in);
            var tag = $"frame {CurrentFrame} boundary {kind} exit";
            var ok = SameI(seed, _walkRandom.Seed, "random seed", tag) & SameWalk(w, Creature(slot), tag);
            if (result is { } r)
            {
                ok &= SameI(theirResult, r, "path result", tag);
            }
            if (!ok)
            {
                TakeWalk(w, null);
                throw new Mismatch($"boundary {kind} exit differs");
            }
            Count("walk: boundary " + kind + " exit equal");
        }

        public void CheckPathToArgs(int other, int target)
        {
            var theirOther = _in.S32();
            var theirTarget = _in.S32();
            ArgInt(other, theirOther, "PathToTarget other");
            ArgInt(target, theirTarget, "PathToTarget target");
        }

        public PathExclusion CheckExclusion(PathExclusion e)
        {
            if (_builtNow)
            {
                return _builtExclusion;
            }
            ArgInt((int)e, (int)_builtExclusion, "exclusion bits");
            return e;
        }

        private readonly HashSet<int> _walkSeen = [];

        /// <summary>A creature first met here is taken whole, without counting; a creature met before had its path timer counted down by the frame before its walk (the original's code before).</summary>
        private void FirstSeenOrTimer(int slot, WalkRecord w, WalkFrame f)
        {
            if (!_free || !_world.CreatureObjects.ContainsKey(slot) || !_walkSeen.Add(slot))
            {
                if (_free && _world.CreatureObjects.TryGetValue(slot, out var known))
                {
                    var c = known.Creature!;
                    c.PathCost = c.PathCost <= f.FrameMs ? 0 : c.PathCost - f.FrameMs;
                }
                return;
            }
            TakeWalk(w, null);
        }

        private Creature Creature(int slot) => _world.CreatureObjects[slot].Creature!;

        private void CheckOrTakeRandom(uint seed, string where)
        {
            if (_free && seed != _walkRandom.Seed)
            {
                Outside("walk: random seed at " + where);
            }
            _walkRandom.Reseed(seed);
        }

        /// <summary>Puts a walking record into the C#'s creature; <paramref name="who"/> null: no counting (a difference already reported, or a per-call inner boundary).</summary>
        private void TakeWalk(WalkRecord w, string? who)
        {
            var o = _world.CreatureObjects[w.Slot];
            var c = o.Creature!;
            T I<T>(T mine, T theirs, string name) where T : IEquatable<T> => who is null ? theirs : InI(mine, theirs, who + " " + name);
            Vec3 V(Vec3 mine, Vec3 theirs, string name) => who is null ? theirs : In(mine, theirs, who + " " + name);
            float F(float mine, float theirs, string name) => who is null ? theirs : In(mine, theirs, who + " " + name);
            c.Way = V(c.Way, w.Way, "way");
            c.WayWidth = F(c.WayWidth, w.Width, "way width");
            c.LastGoal = V(c.LastGoal, w.LastGoal, "last goal");
            c.LastGoalRadius = F(c.LastGoalRadius, w.LastRadius, "last goal radius");
            c.PathGoal = V(c.PathGoal, w.PathGoal, "path goal");
            c.GoalRadius = F(c.GoalRadius, w.GoalRadius, "goal radius");
            c.PathCost = I(c.PathCost, w.PathCost, "path cost");
            c.PathWait = I(c.PathWait, w.Wait, "path wait");
            for (var i = 0; i < 6; i++)
            {
                c.PathState[i] = I(c.PathState[i], w.Words[i], "path_state");
            }
            c.WalkGoal = V(c.WalkGoal, w.Goal, "goal");
            c.RadiusDest = V(c.RadiusDest, w.RadiusSpot, "radius spot");
            c.SteerPoint = V(c.SteerPoint, w.Steer, "steer point");
            c.WalkDistance = I(c.WalkDistance, w.Distance, "distance");
            c.TargetFlag = I(c.TargetFlag, w.TargetFlag, "target flag");
            c.Target = I(c.Target, w.Target, "target");
            c.Kind = w.Kind;
            c.Action = I(c.Action, w.Action, "action");
            c.ActionArg = I(c.ActionArg, w.ActionArg, "action arg");
            c.Gait = I(c.Gait, w.Gait, "gait");
            c.PhaseClock = I(c.PhaseClock, w.Phase, "phase clock");
            c.AnimSeq = I(c.AnimSeq, w.Anim, "animation");
            c.Species = w.Species;
            c.RiseLimit = BitConverter.UInt32BitsToSingle(w.Rise);
            c.Afflictions[Affliction.Asleep] = w.HoldA;
            c.Afflictions[Affliction.Paralyzed] = w.HoldB;
            c.Afflictions[Affliction.Insane] = w.Confused;
            c.Afflictions[Affliction.Charmed] = w.Allegiance;
            c.AiFlags = I(c.AiFlags, w.Ai, "ai flags");
            c.Flags = (MoveFlags)I((byte)c.Flags, w.Flags, "flags");
            c.Flags2 = (MoveFlags2)I((byte)c.Flags2, w.Flags2, "flags2");
            c.DeathState = I(c.DeathState, w.Death, "death state");
            c.Position = V(c.Position, w.Position, "pos");
            c.WalkSpeed = F(c.WalkSpeed, w.Speed, "walk speed");
            c.MoveBudget = F(c.MoveBudget, w.Budget, "budget");
            c.LockedTarget = I(c.LockedTarget, w.Locked, "locked target");
            if (c.Type is null)
            {
                c.Type = new CreatureType(w.KindFlags, w.KindFlags2, w.Class, w.Cruise, 0) { FlyChance = w.FlyChance, TypeId = w.TypeId, GaitFlags = w.GaitFlags };
            }
            o.CollisionBase = who is null ? w.Center : In(o.CollisionBase, w.Center, who + " center");
        }

        private bool SameWalk(WalkRecord w, Creature c, string tag)
        {
            var ok = SameV(w.Way, c.Way, "way", tag) & SameF(w.Width, c.WayWidth, "way width", tag) & SameV(w.LastGoal, c.LastGoal, "last goal", tag) & SameF(w.LastRadius, c.LastGoalRadius, "last goal radius", tag)
                & SameV(w.PathGoal, c.PathGoal, "path goal", tag) & SameF(w.GoalRadius, c.GoalRadius, "goal radius", tag) & SameI(w.PathCost, c.PathCost, "path cost", tag) & SameI(w.Wait, c.PathWait, "path wait", tag)
                & SameV(w.Goal, c.WalkGoal, "goal", tag) & SameV(w.RadiusSpot, c.RadiusDest, "radius spot", tag) & SameV(w.Steer, c.SteerPoint, "steer point", tag) & SameI(w.Distance, c.WalkDistance, "distance", tag)
                & SameI(w.TargetFlag, c.TargetFlag, "target flag", tag) & SameI(w.Target, c.Target, "target", tag) & SameI(w.Action, c.Action, "action", tag) & SameI(w.ActionArg, c.ActionArg, "action arg", tag)
                & SameI(w.Gait, c.Gait, "gait", tag) & SameI(w.Phase, c.PhaseClock, "phase clock", tag) & SameI(w.Ai, c.AiFlags, "ai flags", tag) & SameI(w.Flags, (byte)c.Flags, "move flags", tag)
                & SameI(w.Flags2, (byte)c.Flags2, "move flags2", tag) & SameV(w.Position, c.Position, "wanted place", tag);
            for (var i = 0; i < 6; i++)
            {
                ok &= SameI(w.Words[i], c.PathState[i], "path_state", tag);
            }
            return ok;
        }

        /// <summary>The move's entry after a walk: the wanted place the C# made, compared and not fed.</summary>
        private bool WalkEntry(uint frame, uint id, Snapshot enter, Vec3 old, float radius, byte mode)
        {
            var req = _walkRequest!.Value;
            _walkRequest = null;
            var tag = $"frame {frame} walk's move";
            var o = Mine(id);
            var ok = SameV(old, req.OldPosition, "request old position", tag) & SameF(radius, req.Radius, "request radius", tag) & SameI(mode, req.Mode, "request mode", tag)
                & SameI(id, _addressOf.GetValueOrDefault(req.Object), "request object", tag);
            if (enter.Object.Creature is { } theirs && o.Creature is { } mine)
            {
                ok &= SameV(theirs.Position, mine.Position, "wanted place", tag) & SameI((long)theirs.Flags, (long)mine.Flags, "move_flags before the move", tag) & SameI((long)theirs.Flags2, (long)mine.Flags2, "move_flags2 before the move", tag);
            }
            Count(ok ? "walk: wanted place the C#'s own" : "walk: wanted place differs");
            return ok;
        }

        // ---- reading and skipping the stream ----

        private WalkSeamRecord ReadSeam()
        {
            _in.U8();
            var seam = (WSeam)_in.U8();
            var a = _in.S32();
            var b = _in.S32();
            var p1 = _in.V();
            var p2 = _in.V();
            var h = _in.F32();
            var result = _in.S32();
            var point = _in.V();
            var seed = _in.U32();
            WalkRecord? mon = null, sub = null;
            if (_in.U8() != 0)
            {
                mon = WalkRecord.Read(_in);
                sub = WalkRecord.Read(_in);
            }
            (short, float)[]? chain = null;
            if (seam == WSeam.Radius)
            {
                chain = new (short, float)[_in.S32()];
                for (var i = 0; i < chain.Length; i++)
                {
                    chain[i] = (_in.S16(), _in.F32());
                }
            }
            return new WalkSeamRecord(seam, a, b, p1, p2, h, result, point, seed, mon, sub, chain);
        }

        private WalkSeamRecord NextSeam(WSeam seam, string name)
        {
            Count("walk seam " + name);
            _orderSeamsSeen.Add(name);
            if (_in.Peek != RecordWalkSeam || (WSeam)_in.Raw(_in.At + 1) != seam)
            {
                throw new Mismatch($"the C# called {name} where the original has record {_in.Peek}" + (_in.Peek == RecordWalkSeam ? " seam " + (WSeam)_in.Raw(_in.At + 1) : ""));
            }
            var r = ReadSeam();
            _walkRandom.Reseed(r.Seed);
            return r;
        }

        /// <summary>A seam of a query that draws no random numbers: the C#'s seed must already equal the record's.</summary>
        private WalkSeamRecord NextSeamPure(WSeam seam, string name)
        {
            Count("walk seam " + name);
            _orderSeamsSeen.Add(name);
            if (_in.Peek != RecordWalkSeam || (WSeam)_in.Raw(_in.At + 1) != seam)
            {
                throw new Mismatch($"the C# called {name} where the original has record {_in.Peek}" + (_in.Peek == RecordWalkSeam ? " seam " + (WSeam)_in.Raw(_in.At + 1) : ""));
            }
            var r = ReadSeam();
            if (r.Seed != _walkRandom.Seed)
            {
                throw new Mismatch($"random seed at {name}: original {r.Seed:X8}, C# {_walkRandom.Seed:X8}");
            }
            return r;
        }

        private void SkipWalk()
        {
            _in.U8();
            _in.U8();
            _in.At += 4 + 4 + 4 + 4 + 4 + 1;
            ReadFrame(out _);
            MemberRecord.Read(_in);
            MemberRecord.Read(_in);
            WalkRecord.Read(_in);
            WalkRecord.Read(_in);
            SkipWalkRecords(RecordWalkExit);
        }

        // skips records up to, not including, the given kind at this depth
        private void SkipWalkRecords(byte until)
        {
            while (_in.Peek != until)
            {
                switch (_in.Peek)
                {
                    case RecordWalkSeam: ReadSeam(); break;
                    case RecordCWrite: CWrite(); break;
                    case RecordSearch: SkipSearchHeader(); break;
                    case RecordWander or RecordPathTo or RecordPathAi:
                        var kind = _in.U8();
                        var built = _in.U8();
                        _ = built;
                        _in.At += 8 + 4;
                        WalkRecord.Read(_in);
                        if (kind == RecordPathTo) { _in.At += 8; }
                        if (kind == RecordPathAi) { _in.At += 4; ReadFrame(out _); }
                        break;
                    case RecordWanderExit or RecordPathToExit or RecordPathAiExit:
                        _in.U8();
                        _in.At += 8;
                        WalkRecord.Read(_in);
                        break;
                    default:
                        throw new InvalidDataException($"harness: unexpected record {_in.Peek} inside a walk at {_in.At}");
                }
            }
        }

        private void SameArg2(Vec3 theirs, Vec3 mine, string name)
        {
            if (Bits(theirs) != Bits(mine))
            {
                throw new Mismatch($"{name}: original {theirs}, C# {mine}");
            }
        }

        // ---- the seams ----

        int IWalkSeams.AreaAt(Vec3 point)
        {
            if (_pureQueries)
            {
                return Interiors.AreaAt(point);
            }
            var r = NextSeamPure(WSeam.Area, "interior");
            SameArg2(r.P1, point, "interior point");
            if (_levels.Layout.Map is { } map)
            {
                ArgInt(r.Result, map.AreaAt(point), "interior");
            }
            return r.Result;
        }

        IGround IWalkSeams.Ground => new GroundAnswers(WalkFloor);

        private Vec3 WalkFloor(Vec3 point, float height)
        {
            var r = NextSeam(WSeam.Adjust, "floor");
            SameArg2(r.P1, point, "floor point");
            Arg2(r.H, height, "floor height");
            return r.Point;
        }

        bool IWalkSeams.CanSeeThrough(int area, Vec3 from, Vec3 to)
        {
            var r = NextSeamPure(WSeam.SeeBsp, "sight (bsp_cansee)");
            ArgInt(area, r.A, "sight area");
            SameArg2(r.P1, from, "sight from");
            SameArg2(r.P2, to, "sight to");
            var theirs = (r.Result & 0xFF) != 0; // the callers test al
            if (!_levels.Areas.TryGetValue(area, out var bsp))
            {
                Count("sight: answered from the record, no BSP");
                return theirs;
            }
            var mine = bsp.CanSee(from, to, new Collision.SegmentTrace());
            ArgInt(theirs ? 1 : 0, mine ? 1 : 0, "bsp_cansee");
            return mine;
        }

        bool IWalkSeams.CanSeeOpen(int area, Vec3 from, Vec3 to)
        {
            if (_pureQueries)
            {
                return InteriorSight.CanSeeOpen(_levels.Areas[area], from, to);
            }
            var r = NextSeamPure(WSeam.SeeHull, "sight (dh_cansee)");
            ArgInt(area, r.A, "hull sight area");
            SameArg2(r.P1, from, "hull sight from");
            SameArg2(r.P2, to, "hull sight to");
            var theirs = (r.Result & 0xFF) != 0; // the callers test al
            if (!_levels.Areas.TryGetValue(area, out var bsp))
            {
                Count("sight: answered from the record, no BSP");
                return theirs;
            }
            var mine = InteriorSight.CanSeeOpen(bsp, from, to);
            ArgInt(theirs ? 1 : 0, mine ? 1 : 0, "dh_cansee");
            Count(mine ? "sight: dh_cansee open" : "sight: dh_cansee blocked");
            return mine;
        }

        Vec3 IWalkSeams.ClipToBounds(int area, Vec3 from, Vec3 to)
        {
            if (_pureQueries)
            {
                return InteriorSight.ClipToBounds(_levels.Layout.Map!.Interiors[area].Tiles, from, to);
            }
            var r = NextSeamPure(WSeam.Clip, "clip to bounds");
            ArgInt(area, r.A, "clip area");
            SameArg2(r.P1, from, "clip from");
            SameArg2(r.P2, to, "clip to");
            if (_levels.Layout.Map is not { } map || area < 0 || area >= map.Interiors.Count)
            {
                Count("clip: answered from the record, no layout");
                return r.Point;
            }
            var mine = InteriorSight.ClipToBounds(map.Interiors[area].Tiles, from, to);
            SameArg2(r.Point, mine, "clip to bounds");
            Count(Bits(mine) == Bits(to) ? "clip: left alone" : "clip: cut");
            return mine;
        }

        int IWalkSeams.NavPointAt(int area, Vec3 point)
        {
            var r = NextSeam(WSeam.NavPt, "nav point");
            ArgInt(area, r.A, "nav area");
            SameArg2(r.P1, point, "nav point");
            return r.Result;
        }

        bool IWalkSeams.IsOpen(int area, Vec3 point) => (NextSeam(WSeam.Open, "open point").Result & 0xFF) != 0;

        int IWalkSeams.StraightLineFlags(Vec3 from, Vec3 to)
        {
            var r = NextSeam(WSeam.Camera, "straight line");
            SameArg2(r.P1, from, "line from");
            SameArg2(r.P2, to, "line to");
            // the C# answers; the record only checks it
            var flags = SeamLine(from, ref to);
            ArgInt(r.Result, flags, "straight line result");
            Count("walk: straight line (C#)");
            return flags;
        }

        bool IWalkSeams.IsWater(Vec3 point, int creature)
        {
            var r = NextSeam(WSeam.Water, "water");
            SameArg2(r.P1, point, "water point");
            return r.Result != 0;
        }

        int IWalkSeams.MapBuildings => _levels.Layout.Map?.TerrainCount ?? 0;

        void IWalkSeams.Animate(int creature, WalkAnimation animation)
        {
            var r = NextSeam(WSeam.Anim, "animation");
            ArgInt(creature, r.A, "animation creature");
            Count("walk: animation " + animation);
            TakeAfter(r);
            WalkAnimWrites();
        }

        void IWalkSeams.LookAround(int member)
        {
            var r = NextSeam(WSeam.Anim, "look around");
            ArgInt(member, r.A, "look-around member");
            TakeAfter(r);
            WalkAnimWrites();
        }

        void IWalkSeams.ReadyAnimation(int creature)
        {
            var r = NextSeam(WSeam.Anim, "ready animation");
            ArgInt(creature, r.A, "ready animation creature");
            TakeAfter(r);
            WalkAnimWrites();
        }

        // what the animation seam wrote that its state record does not carry
        private void WalkAnimWrites()
        {
            if (_in.Peek == RecordCWrite)
            {
                CWrite();
            }
        }

        private void TakeAfter(WalkSeamRecord r)
        {
            TakeWalk(r.Mon!, null);
            if (r.Sub!.Slot != r.Mon!.Slot)
            {
                TakeWalk(r.Sub, null);
            }
        }

        bool IWalkSeams.AnimationDone(short sequence)
        {
            var r = NextSeam(WSeam.Ready, "animation done");
            ArgInt(sequence, (short)r.A, "animation sequence");
            return r.Result != 0;
        }

        void IWalkSeams.Sound(int creature, int kind)
        {
            var r = NextSeam(WSeam.Sound, "sound");
            ArgInt(creature, r.A, "sound creature");
            ArgInt(kind, r.B, "sound kind");
        }

        int IWalkSeams.Turn(int creature, int heading)
        {
            var r = NextSeam(WSeam.Turn, "turn");
            ArgInt(creature, r.A, "turn creature");
            ArgInt(heading, r.B, "turn heading");
            var mine = Turner.Rotate(creature, heading, _walkFrame.FrameMs, _walkFrame.UpdateFrequency, _walkFrame.SteeredMember);
            ArgInt(r.Result, mine, "turn result");
            Count("walk: turn (C#)");
            if (BitConverter.SingleToUInt32Bits(r.H) != BitConverter.SingleToUInt32Bits(Creature(creature).Angles.Y) && _world.CreatureObjects[creature].Turning is null)
            {
                throw new Mismatch($"turn heading: original {r.H}, C# {Creature(creature).Angles.Y}");
            }
            TakeTurnWrites();
            _journal.Take();
            return mine;
        }

        int IWalkSeams.FaceTarget(int creature, int target)
        {
            var r = NextSeam(WSeam.Face, "face target");
            ArgInt(creature, r.A, "face creature");
            ArgInt(target, r.B, "face target");
            var mine = Turner.Face(creature, target, _walkFrame.FrameMs, _walkFrame.UpdateFrequency, _walkFrame.SteeredMember);
            ArgInt(r.Result, mine, "face result");
            Count("walk: face target (C#)");
            if (BitConverter.SingleToUInt32Bits(r.H) != BitConverter.SingleToUInt32Bits(Creature(creature).Angles.Y) && _world.CreatureObjects[creature].Turning is null)
            {
                throw new Mismatch($"face heading: original {r.H}, C# {Creature(creature).Angles.Y}");
            }
            TakeTurnWrites();
            _journal.Take();
            return mine;
        }

        void IWalkSeams.PathDropped(int creature)
        {
            var r = NextSeam(WSeam.Dstack, "path dropped");
            ArgInt(creature, r.A, "dropped creature");
        }

        void IWalkSeams.AdvanceJumpClock(int member) => NextSeam(WSeam.Clock, "jump clock");
    }
}
