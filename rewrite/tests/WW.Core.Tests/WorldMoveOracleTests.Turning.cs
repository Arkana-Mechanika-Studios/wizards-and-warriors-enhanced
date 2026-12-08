using WW.Content.Bsp;
using WW.Content.Tests;
using WW.Core.Collision;
using WW.Core.Physics;

namespace WW.Core.Tests;

/// <summary>
/// The turning objects are C#. The world clip's pass (<see cref="TurningObjects.Pass"/>), the ladder of a turning object
/// (<see cref="TurningObjects.LadderSpeed"/>) and a turning body's own move (<see cref="TurningMover"/>) are compared where the original's seams were; the turning
/// objects' state comes from the journal (stream version 6), their models from the game copy's models\monster files, by the name the game loaded.
/// </summary>
public sealed partial class WorldMoveOracleTests
{
    private const byte RecordTurnModel = 20;
    private const byte SRotate = 25;
    private const int TurningRecordStart = 113, TurningRecordEnd = 254;

    /// <summary>The model of a turning object in a stream before version 6, which does not say which: never moved through (its seams were recorded).</summary>
    private static readonly TurningModel UnknownModel = new("(not recorded before version 6)", null!);

    /// <summary>The game copy's BSP files by name (upper case, no extension): the turning models are looked up by the name the game loaded.</summary>
    private static readonly Lazy<Dictionary<string, BspLevel>?> GameModels = new(() =>
        GameFiles.Directory is null
            ? null
            : GameFiles.Find("*.bsp", recursive: true).GroupBy(p => Path.GetFileNameWithoutExtension(p).ToUpperInvariant())
                .ToDictionary(g => g.Key, g => BspLevel.Parse(File.ReadAllBytes(g.First())), StringComparer.Ordinal));

    /// <summary>R_TURNMODEL: a turning object's model, its own collision by the file the game loaded; null when the game copy has no such file.</summary>
    private static TurningModel? ReadTurningModel(Stream s)
    {
        var name = System.Text.Encoding.ASCII.GetString(s.Bytes(64)).TrimEnd('\0');
        var key = Path.GetFileNameWithoutExtension(name.Replace('\\', '/')).ToUpperInvariant();
        if (GameModels.Value is not { } models || !models.TryGetValue(key, out var level) || GameLevels.Value is not { } game)
        {
            return null;
        }
        return new TurningModel(name, new BspMover(level.ToCollisionHull(), level.ToPlacedModels(), game.Sizes));
    }

    private sealed partial class Replay : ITurningLevel
    {
        private TurningObjects? _turningField;
        private TurningMover? _turningMoverField;

        private TurningObjects Turning => _turningField ??= new TurningObjects(_grid);

        private TurningMover TurningMover => _turningMoverField ??= new TurningMover(_world, Turning, this, this);

        int ITurningLevel.AreaAt(Vec3 position) => Interiors.AreaAt(position);

        byte ITurningLevel.TileWater(int x, int z)
        {
            var water = _levels.Water ?? throw new Mismatch("harness: a ship's bow test before the stream gave the map's water");
            var tile = (long)z * water.Width + x;
            return tile < water.Water.Length ? water.Water[tile] : throw new Mismatch("NOT COMPARED: the bow test read past the map (undefined memory in the original)");
        }

        /// <summary>The object's turning object as the journal gives it (version 6): made once per object and model, its state taken from the record.</summary>
        private void TakeTurning(WorldObject o, ObjectRecord now, ObjectRecord? was)
        {
            if (_in.Version < 6)
            {
                // before version 6 only the flag is known: a stand-in the stream's own answers are used with (the pass, the ladder and the body were recorded)
                o.Turning = now.Turning ? o.Turning ?? new TurningObject { Model = UnknownModel, Body = o } : null;
                return;
            }
            o.Heading = now.Heading;
            o.Flags108 = now.Flags108;
            if (now.TurnModel == 0)
            {
                o.Turning = null;
                return;
            }
            if (was is { } w && w.TurningBytes.SequenceEqual(now.TurningBytes) && o.Turning is not null)
            {
                return;
            }
            var model = _levels.TurningModels.GetValueOrDefault(now.TurnModel)
                ?? throw new Mismatch($"NOT COMPARED: turning model {now.TurnModel:X8} not found in the game copy");
            if (o.Turning is not { } t || t.Model != model)
            {
                t = new TurningObject { Model = model, Body = o, Bodies = now.HasBodies ? [new(), new(), new(), new()] : null };
                o.Turning = t;
            }
            t.Flags = now.TurnFlags;
            t.Heave = now.Heave;
            t.Roll = now.Roll;
            t.Pitch = now.Pitch;
            t.TurnWish = now.TurnWish;
            t.TurnDirection = now.TurnDirection;
            if (t.Bodies is { } bodies)
            {
                for (var b = 0; b < bodies.Length; b++)
                {
                    now.TakeBody(b, bodies[b]);
                }
            }
        }

        /// <summary>The turning object's fields against the journal's, bit for bit, with their names.</summary>
        private bool SameTurning(ObjectRecord r, WorldObject m, string tag)
        {
            if (_in.Version < 6)
            {
                return true;
            }
            var ok = SameF(r.Heading, m.Heading, "neighbour heading", tag);
            if (r.IsCreature && m.Creature is { } c)
            {
                ok &= SameF(r.CreatureAngle, c.Angle, "neighbour creature heading", tag);
            }
            if (m.Turning is not { } t)
            {
                return ok & SameI(r.TurnModel == 0 ? 0 : 1, 0, "neighbour has a turning object", tag);
            }
            ok &= SameI(r.TurnFlags, t.Flags, "turning flags", tag) & SameF(r.Heave, t.Heave, "turning heave", tag) & SameF(r.Roll, t.Roll, "turning roll", tag)
                & SameF(r.Pitch, t.Pitch, "turning pitch", tag) & SameF(r.TurnWish, t.TurnWish, "turning turn wish", tag)
                & SameI(r.TurnDirection, t.TurnDirection, "turning turn direction", tag);
            if (t.Bodies is { } bodies)
            {
                for (var b = 0; b < bodies.Length; b++)
                {
                    var theirs = new PhysicsBody();
                    r.TakeBody(b, theirs);
                    var name = $"turning profile {b} ";
                    ok &= SameF(theirs.From, bodies[b].From, name + "from", tag) & SameF(theirs.To, bodies[b].To, name + "to", tag)
                        & SameF(theirs.Distance, bodies[b].Distance, name + "dist", tag) & SameF(theirs.Acceleration, bodies[b].Acceleration, name + "accel", tag)
                        & SameF(theirs.Time, bodies[b].Time, name + "time", tag) & SameF(theirs.Direction, bodies[b].Direction, name + "dir", tag)
                        & SameF(theirs.Speed, bodies[b].Speed, name + "vel", tag);
                }
            }
            return ok;
        }

        /// <summary>s_nCorners at an entry (version 6): per call the original's; free-running the C#'s own, compared.</summary>
        private void BowCornersAtEntry(int first, int second)
        {
            var mine = TurningMover.BowCorners;
            if (_free && _haveCorners)
            {
                if (mine[0] != first || mine[1] != second)
                {
                    Outside("s_nCorners");
                }
            }
            (mine[0], mine[1]) = (first, second);
            _haveCorners = true;
        }

        private bool _haveCorners;
        private bool _turnedAway;

        public TurningPass? PassTurningObjects(WorldClip clip, Vec3 from, Vec3 start, Vec3 to, float stepUp, bool slides, byte flags, SlideRules rules)
        {
            Open(STurnPass, "clip: turning objects");
            Arg(from, "turning pass from");
            Arg(start, "turning pass start");
            Arg(to, "turning pass end");
            Arg(stepUp, "turning pass step up");
            ArgInt(slides ? 1 : 0, _in.U8(), "turning pass slides");
            ArgInt(flags, _in.U8(), "turning pass flags");
            var floorBefore = clip.Floor;
            var mine = _in.Version >= 6 && !_forcedNow ? Turning.Pass(clip, from, start, to, stepUp, slides, flags, rules) : null;
            Back(STurnPass);
            var end = _in.V();
            var after = _in.U8();
            var floor = new FloorContact(_in.S32(), _in.V(), _in.F32());
            if (_in.Version < 6 || _forcedNow)
            {
                Count(_forcedNow ? "clip: turning objects forced, not compared" : "clip: turning objects, not compared before version 6");
                return new TurningPass(end, after, floor);
            }
            Count(mine is null ? "clip: no turning object near"
                : mine.Value.Flags == 1 && Bits(mine.Value.End) == Bits(WorldClip.BackToStart(from)) ? "clip: a turning object sent it back to the start"
                : mine.Value.Flags == 1 ? "clip: a turning object stopped it (in solid, or a free place found)"
                : Bits(mine.Value.End) != Bits(to) || mine.Value.Flags != flags ? "clip: a turning object stopped it" : "clip: through a turning object");
            var result = mine ?? new TurningPass(to, flags, floorBefore);
            if (!SameVector(end, result.End) || after != result.Flags || floor.Type != result.Floor.Type || !SameVector(floor.Normal, result.Floor.Normal)
                || !SameBits(floor.Distance, result.Floor.Distance))
            {
                throw new Mismatch($"turning pass: original end {end} flags {after:X} floor {floor}, C# end {result.End} flags {result.Flags:X} floor {result.Floor}");
            }
            return mine;
        }

        public float? LadderSpeed(MoveRequest request)
        {
            Open(SLadder, "ladder");
            var mine = _in.Version >= 6 && !_forcedNow && request.Object.Creature is { } climber ? Turning.LadderSpeed(_clip, climber, request.OldPosition) : null;
            Back(SLadder);
            var on = _in.S32() != 0;
            var speed = _in.F32();
            if (_in.Version < 6 || _forcedNow)
            {
                return on ? speed : null;
            }
            Count(mine is null ? "ladder: no turning ladder" : mine == 0f ? "ladder: on a turning ladder, standing" : "ladder: on a turning ladder, climbing");
            if (on != mine.HasValue || (on && !SameBits(speed, mine!.Value)))
            {
                throw new Mismatch($"turning ladder: original {(on ? speed.ToString("R") : "none")}, C# {(mine is { } m ? m.ToString("R") : "none")}");
            }
            return mine;
        }

        public void MoveTurningBody(MoveRequest request, WorldMover mover)
        {
            Open(STurning, "turning body");
            var runs = _in.Version >= 6 && _in.U8() != 0;
            var moving = request.Object;
            if (runs)
            {
                Count("turning body: moved by the C#" + (_arrangement != 0 ? " (built)" : ""));
                _turnedAway = false;
                TurningMover.Move(request, mover.Frame, mover.PushList);
                Count("turning body: " + (_turnedAway ? "aground, turned away" : Bits(moving.Position) == Bits(request.OldPosition) ? "stayed" : "moved") + (_arrangement != 0 ? " (built)" : "")
                    + (mover.PushList.Count > 0 ? $", carried {Math.Min(mover.PushList.Count, 3)}{(mover.PushList.Count >= 3 ? " or more" : "")}" : "")
                    + (moving.Turning is { } kind && (kind.Flags & 2) == 0 ? ", kind 1" : ""));
            }
            Back(STurning);
            var after = _in.State();
            var o = after.Object;
            if (runs)
            {
                var tag = $"frame {CurrentFrame} turning body {moving.ObjectTag:X8}";
                var ok = SameV(o.Position, moving.Position, "turning body position", tag) & SameV(o.CollisionBase, moving.CollisionBase, "turning body collision_base", tag);
                if (o.Creature is { } theirs && moving.Creature is { } c)
                {
                    ok &= SameV(theirs.Position, c.Position, "turning body creature pos", tag);
                }
                if (!ok)
                {
                    throw new Mismatch("turning body: the C# left another place (fields above)");
                }
                return;
            }
            moving.Position = o.Position;
            moving.CollisionBase = o.CollisionBase;
            moving.State = o.State;
            moving.FallTime = o.FallTime;
            moving.TileX = o.TileX;
            if (o.Creature is { } after2)
            {
                var m = moving.Creature!;
                m.Position = after2.Position;
                m.Flags = after2.Flags;
                m.Flags2 = after2.Flags2;
            }
        }

        public void TurnCreature(int slot, int heading)
        {
            Open(SRotate, "turning body: the AI turn (MonsterRotate_)");
            ArgInt(slot, _in.S32(), "MonsterRotate_ slot");
            ArgInt(heading, _in.S32(), "MonsterRotate_ heading");
            Back(SRotate);
            _turnedAway = true;
            TakeTurnWrites();
        }

        /// <summary>
        /// What <c>MonsterRotate_</c> changed (the creature's heading, a ship's model and what it carried, an object out of its grid cell and back in at the head)
        /// came in the journal before its back: outside writes, the objects and the cells both. The steering's turn (<c>FaceMyTarget_</c>) took the
        /// objects only and then cleared the journal, so a cell the turn had reordered was never taken free-running (the session's frames 2917 and 3833).
        /// </summary>
        private void TakeTurnWrites()
        {
            foreach (var (a, was) in _journal.ChangedObjects)
            {
                Take(Mine(a), new ObjectRecord(_journal.Objects[a]), was is null ? null : new ObjectRecord(was));
                Outside("world: MonsterRotate_");
            }
            foreach (var cell in _journal.ChangedCells.OrderBy(c => _journal.CellWritten.GetValueOrDefault(c)))
            {
                TakeCell(cell);
                Outside("world: MonsterRotate_, grid cell");
            }
        }
    }
}
