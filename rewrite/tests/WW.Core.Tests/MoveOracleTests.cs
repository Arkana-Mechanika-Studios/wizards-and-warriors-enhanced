using System.Text;
using WW.Content.Bsp;
using WW.Content.ExeTables;
using WW.Content.Tests;
using WW.Core.Collision;

namespace WW.Core.Tests;

/// <summary>
/// The C# move chain against the game's own ep_Move_ calls, with the state they ran on, and against the original's functions on built inputs (corpus:
/// d6plat/moveoracle.c). Limits, fixed before the first comparison, as in <see cref="CollisionOracleTests"/>: integers exact, always; floats exact bit by bit;
/// where an input holds a NaN or an infinity a NaN may meet any NaN, and the recursion's checksum is not compared. "Near" fails. NOT RUN without the corpus or the
/// game copy.
/// </summary>
public sealed class MoveOracleTests
{
    private const byte KindBsp = 1, KindState = 2, KindMove = 3, KindModelHit = 4, KindSplit = 5, KindRotate = 6, KindPlaneHit = 7, KindSlide = 8;

    private static readonly string[] Sources =
        ["", "real", "step", "sight", "near a plane", "walk", "edge", "delta at the limit", "box at the limit", "moved model", "turned model", "split at the limits", "split on a plane", "aimed at a slope", "slide walk"];

    private static Vec3 V(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    private static uint[] Words(BinaryReader r, int count)
    {
        var words = new uint[count];
        for (var i = 0; i < count; i++)
        {
            words[i] = r.ReadUInt32();
        }
        return words;
    }

    private static Mat3 MatrixOf(uint[] t) => new(
        BitConverter.UInt32BitsToSingle(t[0]), BitConverter.UInt32BitsToSingle(t[1]), BitConverter.UInt32BitsToSingle(t[2]),
        BitConverter.UInt32BitsToSingle(t[3]), BitConverter.UInt32BitsToSingle(t[4]), BitConverter.UInt32BitsToSingle(t[5]),
        BitConverter.UInt32BitsToSingle(t[6]), BitConverter.UInt32BitsToSingle(t[7]), BitConverter.UInt32BitsToSingle(t[8]));

    private static Vec3 ToVec(uint[] w, int at = 0) =>
        new(BitConverter.UInt32BitsToSingle(w[at]), BitConverter.UInt32BitsToSingle(w[at + 1]), BitConverter.UInt32BitsToSingle(w[at + 2]));

    private static void Compare(Tally row, uint[] theirs, int at, Vec3 mine, string what)
    {
        row.Float(theirs[at], BitConverter.SingleToUInt32Bits(mine.X), what + ".x");
        row.Float(theirs[at + 1], BitConverter.SingleToUInt32Bits(mine.Y), what + ".y");
        row.Float(theirs[at + 2], BitConverter.SingleToUInt32Bits(mine.Z), what + ".z");
    }

    internal static uint HashOf(BspLevel level)
    {
        var hash = 2166136261u;
        void Add(ReadOnlySpan<byte> bytes)
        {
            foreach (var b in bytes)
            {
                hash = unchecked((hash ^ b) * 16777619u);
            }
        }
        Span<byte> buffer = stackalloc byte[20];
        foreach (var p in level.Planes)
        {
            BitConverter.TryWriteBytes(buffer, p.Normal.X);
            BitConverter.TryWriteBytes(buffer[4..], p.Normal.Y);
            BitConverter.TryWriteBytes(buffer[8..], p.Normal.Z);
            BitConverter.TryWriteBytes(buffer[12..], p.Distance);
            BitConverter.TryWriteBytes(buffer[16..], p.AxisType);
            Add(buffer[..20]);
        }
        foreach (var n in level.ClipNodes)
        {
            BitConverter.TryWriteBytes(buffer, n.PlaneIndex);
            BitConverter.TryWriteBytes(buffer[4..], n.FrontChild);
            BitConverter.TryWriteBytes(buffer[6..], n.BackChild);
            Add(buffer[..8]);
        }
        foreach (var n in level.Nodes)
        {
            BitConverter.TryWriteBytes(buffer, n.PlaneIndex);
            BitConverter.TryWriteBytes(buffer[4..], n.FrontChild);
            BitConverter.TryWriteBytes(buffer[6..], n.BackChild);
            Add(buffer[..8]);
        }
        foreach (var l in level.Leaves)
        {
            BitConverter.TryWriteBytes(buffer, (int)l.Contents);
            Add(buffer[..4]);
        }
        foreach (var m in level.Models)
        {
            foreach (var h in m.HeadNodes)
            {
                BitConverter.TryWriteBytes(buffer, h);
                Add(buffer[..4]);
            }
        }
        return hash;
    }

    /// <summary>The recursion's steps, as the oracle's breakpoint writes them: a checksum of all, and the first ones held for a look.</summary>
    private sealed class VisitLog : IHullVisitor
    {
        public uint Hash = 2166136261u;
        public uint Count;
        public List<uint[]> Held { get; } = [];
        public bool Hold;

        public void Reset(bool hold)
        {
            Hash = 2166136261u;
            Count = 0;
            Held.Clear();
            Hold = hold;
        }

        public void Visit(short node, int plane, Vec3 start, Vec3 end)
        {
            Span<uint> words =
            [
                unchecked((uint)(int)node), unchecked((uint)plane),
                BitConverter.SingleToUInt32Bits(start.X), BitConverter.SingleToUInt32Bits(start.Y), BitConverter.SingleToUInt32Bits(start.Z),
                BitConverter.SingleToUInt32Bits(end.X), BitConverter.SingleToUInt32Bits(end.Y), BitConverter.SingleToUInt32Bits(end.Z),
            ];
            foreach (var word in words)
            {
                for (var shift = 0; shift < 32; shift += 8)
                {
                    Hash = unchecked((Hash ^ ((word >> shift) & 0xFF)) * 16777619u);
                }
            }
            Count++;
            if (Hold)
            {
                Held.Add(words.ToArray());
            }
        }
    }

    private sealed class Level(string name, BspMover mover)
    {
        public string Name { get; } = name;
        public BspMover Mover { get; } = mover;
        public bool StateChecked { get; set; }
    }

    private sealed class Comparison
    {
        public SortedDictionary<string, Tally> Table { get; } = [];
        public SortedDictionary<string, long> Coverage { get; } = [];
        public Tally Row(string name) => Table.TryGetValue(name, out var t) ? t : Table[name] = new Tally();
        public void Count(string name) => Coverage[name] = Coverage.GetValueOrDefault(name) + 1;
    }

    /// <summary>The game's own calls, at the moment of the call, and the functions alone (rotation, split): all must be exact.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheGamesOwnMovesMatchBitForBit() => CompareRows(name => name.StartsWith("move real", StringComparison.Ordinal) || name.StartsWith("slide real", StringComparison.Ordinal) || name.StartsWith("rotation", StringComparison.Ordinal) || name.StartsWith("split", StringComparison.Ordinal));

    /// <summary>Everything, built inputs too.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheMoveChainMatchesTheOriginalBitForBit() => CompareRows(_ => true);

    private static void CompareRows(Func<string, bool> judged)
    {
        var files = System.IO.Directory.Exists(RepoScratch.Folder) ? System.IO.Directory.GetFiles(RepoScratch.Folder, "move-*.bin") : [];
        if (files.Length == 0 || GameFiles.Directory is null)
        {
            CollisionOracleTests.NotRun(nameof(MoveOracleTests));
            return;
        }
        var byHash = new Dictionary<uint, (BspLevel Level, string Name)>();
        foreach (var path in GameFiles.Find("*.bsp", recursive: true))
        {
            var level = BspLevel.Parse(File.ReadAllBytes(path));
            byHash[HashOf(level)] = (level, Path.GetFileNameWithoutExtension(path));
        }
        var sizes = GameExeTables.Read(File.ReadAllBytes(Path.Combine(GameFiles.Directory, "deep6.exe"))).ClipHulls;
        var result = new Comparison();
        foreach (var file in files)
        {
            ReadCorpus(file, byHash, sizes, result);
        }

        var report = new StringBuilder();
        foreach (var (name, row) in result.Table)
        {
            report.AppendLine($"{name,-36} {row}");
        }
        report.AppendLine();
        foreach (var (name, count) in result.Coverage)
        {
            report.AppendLine($"{name,-36} {count}");
        }
        var failures = result.Table.Where(t => t.Value.Different > 0).ToList();
        var judgedFailures = failures.Where(f => judged(f.Key)).ToList();
        foreach (var (name, row) in failures)
        {
            report.AppendLine();
            report.AppendLine(name + ":");
            foreach (var first in row.First)
            {
                report.AppendLine("  " + first);
            }
        }
        System.IO.Directory.CreateDirectory(RepoScratch.Folder);
        File.WriteAllText(Path.Combine(RepoScratch.Folder, "move-report.txt"), report.ToString());
        Console.WriteLine(report.ToString());
        Assert.True(result.Table.TryGetValue("move real", out var real) && real.Cases > 0, "no real ep_Move_ call in the corpus");
        Assert.False(judgedFailures.Count > 0, judgedFailures.Count > 0 ? string.Join("\n", judgedFailures.Select(f => $"{f.Key}: {string.Join(" | ", f.Value.First.Take(3))}")) : "");
    }

    private static void ReadCorpus(string file, Dictionary<uint, (BspLevel Level, string Name)> byHash, ClipHullSizes sizes, Comparison result)
    {
        using var r = new BinaryReader(new BufferedStream(File.OpenRead(file), 1 << 20));
        Assert.Equal("WWMO"u8.ToArray(), r.ReadBytes(4));
        Assert.Equal(3u, r.ReadUInt32());
        var levels = new Dictionary<int, Level>();
        var log = new VisitLog();
        // a run stopped from outside can end in the middle of a record: what is before it counts
        try
        {
            while (r.BaseStream.Position < r.BaseStream.Length)
            {
                switch (r.ReadByte())
                {
                    case KindBsp:
                        ReadBsp(r, byHash, sizes, levels, result);
                        break;
                    case KindState:
                        ReadState(r, levels, result);
                        break;
                    case KindMove:
                        ReadMove(r, levels, sizes, log, result);
                        break;
                    case KindModelHit:
                        ReadModelHit(r, levels, sizes, result);
                        break;
                    case KindSplit:
                        ReadSplit(r, result);
                        break;
                    case KindRotate:
                        ReadRotate(r, result);
                        break;
                    case KindSlide:
                        ReadSlide(r, levels, log, result);
                        break;
                    case KindPlaneHit:
                        ReadPlaneHit(r, levels, result);
                        break;
                    default:
                        throw new InvalidDataException($"{file}: unknown record at {r.BaseStream.Position}");
                }
            }
        }
        catch (EndOfStreamException)
        {
            result.Count("corpus files cut short");
        }
    }

    private static void ReadBsp(BinaryReader r, Dictionary<uint, (BspLevel Level, string Name)> byHash, ClipHullSizes sizes, Dictionary<int, Level> levels, Comparison result)
    {
        var index = r.ReadByte();
        var counts = Words(r, 5);
        var hash = r.ReadUInt32();
        // what the reader cannot give (a turning object's own collision BSP is not a level file) is not compared: it is counted, in the report, per kind of record
        if (byHash.TryGetValue(hash, out var found))
        {
            levels[index] = new Level(found.Name, new BspMover(found.Level.ToCollisionHull(), found.Level.ToPlacedModels(), sizes));
        }
        else
        {
            result.Count($"NOT COMPARED: BSP of {counts[0]} planes, {counts[1]} clip nodes, {counts[4]} models, not found by the reader");
        }
    }

    // The seam: what moves models is outside the chain, so their state comes from the game, as recorded when it changed
    private static void ReadState(BinaryReader r, Dictionary<int, Level> levels, Comparison result)
    {
        var index = r.ReadByte();
        var known = levels.GetValueOrDefault(index);
        int count = r.ReadUInt16();
        if (known is not { } level || level.Mover.Models.Length != count)
        {
            // a state that does not fit its level: the corpus has lost track of which file this BSP is. Its records are not compared, and the report says so
            if (known is not null)
            {
                levels.Remove(index);
                result.Count("NOT COMPARED: a BSP whose state stopped fitting its level");
            }
            r.BaseStream.Seek(count * 23L * 4, SeekOrigin.Current);
            return;
        }
        for (var m = 0; m < count; m++)
        {
            var mins = V(r);
            var maxs = V(r);
            var origin = V(r);
            var type = r.ReadInt32();
            var pivot = V(r);
            var t = Words(r, 9);
            var entityModel = r.ReadInt32();
            // the hook's own check: a wrong entity size reads another entity's row, and told the C# the wrong state for a whole round (float-policy.md section 8)
            result.Row("model state").Cases++;
            result.Row("model state").Integer(m, entityModel, $"the model its entity names, {level.Name}");
            var placed = new PlacedModel(mins, maxs, origin, type == 2, pivot, MatrixOf(t), type != 0);
            if (!level.StateChecked)
            {
                var file = level.Mover.Models[m];
                result.Count(file.Mins == mins && file.Maxs == maxs ? "models: box as in the file" : $"models: box NOT as in the file ({(type == 2 ? "turning" : "not turning")})");
                result.Count(file.Origin == origin ? "models: origin at first sight as in the file" : "models: origin at first sight moved");
            }
            level.Mover.Models[m] = placed;
            if (type == 2)
            {
                result.Count("states with a turning model");
                result.Coverage[$"turning at some state: {level.Name} model {m}"] = 1;
            }
        }
        level.StateChecked = true;
    }

    private static void ReadMove(BinaryReader r, Dictionary<int, Level> levels, ClipHullSizes sizes, VisitLog log, Comparison result)
    {
        var source = r.ReadByte();
        var known = levels.GetValueOrDefault(r.ReadByte());
        int hull = r.ReadByte();
        var skip = r.ReadInt32();
        var record = r.ReadInt32();
        var hitType = r.ReadInt32();
        var from = Words(r, 3);
        var to = Words(r, 3);
        var before = Words(r, 8);    // floor type, floor vector, floor distance, recorded normal
        var flags = r.ReadInt32();
        var after = Words(r, 3);
        var model = r.ReadInt32();
        var invert = r.ReadInt32();
        var state = Words(r, 8);
        var hitTypeAfter = r.ReadInt32();
        var visits = r.ReadUInt32();
        var visitHash = r.ReadUInt32();
        var held = r.ReadUInt32();
        var heldSteps = new uint[held][];
        for (var i = 0; i < held; i++)
        {
            heldSteps[i] = Words(r, 8);
        }

        if (known is not { } level)
        {
            result.Count($"NOT COMPARED: move {Sources[source]}, BSP not found by the reader");
            return;
        }
        var edge = CollisionOracleTests.IsEdge(from, to);
        var name = $"move {Sources[source]}{(edge ? " edge" : "")}";
        var row = result.Row(name);
        row.Cases++;
        if (hitType != 0)
        {
            // the seam: gbsp_HitType 1 to 4 is the camera's, not ported; a mover reaching it must fail here, not pass unnoticed
            row.Integer(0, hitType, "gbsp_HitType, not in this chain");
            return;
        }
        log.Reset(held > 0);
        var mine = level.Mover.Move(ToVec(from), ToVec(to), hull, skip, log);
        row.Integer(flags, (int)mine.Flags, $"flags, {level.Name} hull {hull}");
        Compare(row, after, 0, mine.End, "end");
        row.Integer(hitTypeAfter, 0, "gbsp_HitType after");
        if (mine.Flags.HasFlag(MoveFlags.Hit))
        {
            row.Integer(model, mine.HitModel, "hit model");
            row.Integer(invert, mine.FromBehind ? 1 : 0, "from behind");
        }
        // what the original left in globals follows from the result
        var plane = mine.Flags.HasFlag(MoveFlags.Hit) ? level.Mover.Hull.Planes[mine.HitPlane] : default;
        if (mine.Flags.HasFlag(MoveFlags.Floor))
        {
            row.Integer(state[0], 1, "floor type");
            Compare(row, state, 1, plane.Normal, "floor vector");
            row.Float(state[4], BitConverter.SingleToUInt32Bits(plane.Distance), "floor distance");
        }
        else
        {
            row.Integer(state[0], before[0], "floor type untouched");
            Compare(row, state, 1, ToVec(before, 1), "floor vector untouched");
            row.Float(state[4], before[4], "floor distance untouched");
        }
        Compare(row, state, 5, record != 0 && mine.Flags.HasFlag(MoveFlags.Hit) ? mine.Normal : ToVec(before, 5), "recorded normal");
        if (!edge)
        {
            row.Integer(visits, log.Count, "recursion steps");
            row.Integer(visitHash, log.Hash, $"recursion checksum, {level.Name} model {model} hull {hull}");
            for (var i = 0; i < held && i < log.Held.Count; i++)
            {
                for (var w = 0; w < 8; w++)
                {
                    if (w < 2)
                    {
                        row.Integer(heldSteps[i][w], log.Held[i][w], $"step {i} node or plane");
                    }
                    else
                    {
                        row.Float(heldSteps[i][w], log.Held[i][w], $"step {i} cut point");
                    }
                }
            }
        }
        NoteCoverage(result, source, level, hull, mine, visits, held, from, to, skip, sizes);
    }

    private static void ReadSlide(BinaryReader r, Dictionary<int, Level> levels, VisitLog log, Comparison result)
    {
        var source = r.ReadByte();
        var known = levels.GetValueOrDefault(r.ReadByte());
        int hull = r.ReadByte();
        var skip = r.ReadInt32();
        var record = r.ReadInt32();
        var hitType = r.ReadInt32();
        var correct = r.ReadInt32();
        var flat = r.ReadInt32();
        var hitSlope = r.ReadInt32();
        var from = Words(r, 3);
        var to = Words(r, 3);
        var before = Words(r, 8);    // floor type, floor vector, floor distance, recorded normal
        var flags = r.ReadInt32();
        var fromAfter = Words(r, 3);
        var toAfter = Words(r, 3);
        var model = r.ReadInt32();
        var invert = r.ReadInt32();
        var state = Words(r, 8);
        var hitTypeAfter = r.ReadInt32();
        var hitSlopeAfter = r.ReadInt32();
        var visits = r.ReadUInt32();
        var visitHash = r.ReadUInt32();
        var held = r.ReadUInt32();
        var heldSteps = new uint[held][];
        for (var i = 0; i < held; i++)
        {
            heldSteps[i] = Words(r, 8);
        }

        if (known is not { } level)
        {
            result.Count($"NOT COMPARED: slide {Sources[source]}, BSP not found by the reader");
            return;
        }
        var edge = CollisionOracleTests.IsEdge(from, to);
        var row = result.Row($"slide {Sources[source]}{(edge ? " edge" : "")}");
        row.Cases++;
        if (hitType != 0)
        {
            row.Integer(0, hitType, "gbsp_HitType, not in this chain");
            return;
        }
        log.Reset(held > 0);
        var mine = level.Mover.Slide(ToVec(from), ToVec(to), hull, new SlideRules(skip, correct != 0, flat != 0), log);
        row.Integer(flags, (int)mine.Flags, $"flags, {level.Name} hull {hull}");
        Compare(row, fromAfter, 0, mine.From, "from");
        Compare(row, toAfter, 0, mine.To, "to");
        row.Integer(hitTypeAfter, 0, "gbsp_HitType after");
        row.Integer(hitSlopeAfter, hitSlope != 0 || mine.Flags.HasFlag(MoveFlags.Steep) ? 1 : 0, "g_hitslope");
        if (mine.HitPlane >= 0)
        {
            row.Integer(model, mine.HitModel, "hit model");
            row.Integer(invert, mine.FromBehind ? 1 : 0, "from behind");
        }
        if (mine.FloorPlane >= 0)
        {
            var floor = level.Mover.Hull.Planes[mine.FloorPlane];
            row.Integer(state[0], 1, "floor type");
            Compare(row, state, 1, floor.Normal, "floor vector");
            row.Float(state[4], BitConverter.SingleToUInt32Bits(floor.Distance), "floor distance");
        }
        else
        {
            row.Integer(state[0], before[0], "floor type untouched");
            Compare(row, state, 1, ToVec(before, 1), "floor vector untouched");
            row.Float(state[4], before[4], "floor distance untouched");
        }
        Compare(row, state, 5, record != 0 && mine.HitPlane >= 0 ? mine.Normal : ToVec(before, 5), "recorded normal");
        if (!edge)
        {
            row.Integer(visits, log.Count, "recursion steps");
            row.Integer(visitHash, log.Hash, $"recursion checksum, {level.Name} model {model} hull {hull}");
            for (var i = 0; i < held && i < log.Held.Count; i++)
            {
                for (var w = 0; w < 8; w++)
                {
                    if (w < 2)
                    {
                        row.Integer(heldSteps[i][w], log.Held[i][w], $"step {i} node or plane");
                    }
                    else
                    {
                        row.Float(heldSteps[i][w], log.Held[i][w], $"step {i} cut point");
                    }
                }
            }
        }
        // a path nothing reached must show as a gap, not as a pass
        var kind = source == 1 ? "real" : "built";
        result.Count($"{kind} slide: hull {hull}");
        result.Count($"{kind} slide: passes {mine.Passes}, rules correct {(correct != 0 ? 1 : 0)} flat {(flat != 0 ? 1 : 0)}, {mine.Flags}");
        if (mine.HitModel > 0)
        {
            result.Count($"{kind} slide: last hit a model above 0");
        }
        if (mine.HitModel >= 0 && level.Mover.Models[mine.HitModel].Turns)
        {
            result.Count($"{kind} slide: last hit a turning model");
        }
    }

    private static void NoteCoverage(Comparison result, byte source, Level level, int hull, MoveResult mine, uint visits, uint held, uint[] from, uint[] to, int skip, ClipHullSizes sizes)
    {
        var kind = source == 1 ? "real" : "built";
        result.Count($"{kind}: hull {hull}");
        result.Count($"{kind}: {(mine.Flags == MoveFlags.None ? "free or too short" : mine.Flags.ToString())}");
        if (mine.HitModel > 0)
        {
            result.Count($"{kind}: hit a model above 0");
        }
        if (mine.FromBehind)
        {
            result.Count($"{kind}: from behind");
        }
        if (mine.HitModel >= 0 && level.Mover.Models[mine.HitModel].Turns)
        {
            result.Count($"{kind}: hit a turning model");
        }
        if (source == 1)
        {
            // a real call that reached a turning model's hull at all, hit or not: the box test decides that
            var box = BspMover.MoveBox(ToVec(from), ToVec(to), sizes.MovePadding);
            for (var m = 0; m < level.Mover.Models.Length; m++)
            {
                if (m != skip && BspMover.ModelInBox(level.Mover.Models[m], box, sizes[hull]))
                {
                    var placed = level.Mover.Models[m];
                    var turned = placed.Turn != new Mat3(1, 0, 0, 0, 1, 0, 0, 0, 1);
                    result.Count(placed.Turns ? (turned ? "real: tested a turning model, turned" : "real: tested a turning model, standing straight") : m > 0 ? "real: tested a fixed model above 0" : "real: tested model 0");
                }
            }
            result.Count($"real level: {level.Name}");
            result.Coverage["real: recursion steps"] = result.Coverage.GetValueOrDefault("real: recursion steps") + visits;
            result.Coverage["real: recursion steps held in full"] = result.Coverage.GetValueOrDefault("real: recursion steps held in full") + held;
        }
    }

    private static void ReadModelHit(BinaryReader r, Dictionary<int, Level> levels, ClipHullSizes sizes, Comparison result)
    {
        var source = r.ReadByte();
        var known = levels.GetValueOrDefault(r.ReadByte());
        int hull = r.ReadByte();
        int model = r.ReadUInt16();
        var from = Words(r, 3);
        var to = Words(r, 3);
        var box = Words(r, 6);
        var inBox = r.ReadByte() != 0;
        var plane = r.ReadInt32();
        var hit = Words(r, 3);
        var invert = r.ReadByte() != 0;
        var end = Words(r, 3);

        if (known is not { } level)
        {
            result.Count($"NOT COMPARED: model parts {Sources[source]}, BSP not found by the reader");
            return;
        }
        var edge = CollisionOracleTests.IsEdge(from, to);
        var row = result.Row($"model parts {Sources[source]}{(edge ? " edge" : "")}");
        row.Cases++;
        var a = ToVec(from);
        var b = ToVec(to);
        var mineBox = BspMover.MoveBox(a, b, sizes.MovePadding);
        Compare(row, box, 0, mineBox.Mins, "move box mins");
        Compare(row, box, 3, mineBox.Maxs, "move box maxs");
        var mineIn = BspMover.ModelInBox(level.Mover.Models[model], mineBox, sizes[hull]);
        row.Integer(inBox ? 1 : 0, mineIn ? 1 : 0, $"model {model} in the box, {level.Name} hull {hull}");
        if (!inBox)
        {
            return;
        }
        var minePlane = level.Mover.HitModel(model, hull, a, b, out var mineHit);
        row.Integer(plane, minePlane, $"model {model} hit plane, {level.Name} hull {hull}");
        if (plane < 0)
        {
            return;
        }
        Compare(row, hit, 0, mineHit, "hit point");
        var mineEnd = level.Mover.PlaneHit(model, level.Mover.Hull.Planes[plane], a, b, out var mineInvert);
        row.Integer(invert ? 1 : 0, mineInvert ? 1 : 0, "from behind");
        Compare(row, end, 0, mineEnd, "end at the plane");
    }

    private static void ReadSplit(BinaryReader r, Comparison result)
    {
        var source = r.ReadByte();
        var p1 = Words(r, 3);
        var p2 = Words(r, 3);
        var plane = Words(r, 4);
        int split = r.ReadByte();
        var mid = Words(r, 3);
        var row = result.Row($"{Sources[source]}{(CollisionOracleTests.IsEdge(p1, p2) ? " edge" : "")}");
        row.Cases++;
        var mine = HullQueries.Split(ToVec(p1), ToVec(p2), new HullPlane(ToVec(plane), BitConverter.UInt32BitsToSingle(plane[3])), out var cut, BspMover.PlaneThickness);
        row.Integer(split, (int)mine, "split result");
        result.Count($"split: {mine}");
        if (mine is SegmentSplit.CrossesFromFront or SegmentSplit.CrossesFromBehind)
        {
            Compare(row, mid, 0, cut, "cut");
        }
    }

    /// <summary>A synthetic plane through <see cref="BspMover.PlaneHit"/>: where the grouping of its fraction shows.</summary>
    private static void ReadPlaneHit(BinaryReader r, Dictionary<int, Level> levels, Comparison result)
    {
        var known = levels.GetValueOrDefault(r.ReadByte());
        var from = Words(r, 3);
        var to = Words(r, 3);
        var plane = Words(r, 4);
        var invert = r.ReadByte() != 0;
        var end = Words(r, 3);
        if (known is not { } level)
        {
            result.Count("NOT COMPARED: plane hit, BSP not found by the reader");
            return;
        }
        var row = result.Row("plane hit, grouping");
        row.Cases++;
        var mine = level.Mover.PlaneHit(0, new HullPlane(ToVec(plane), BitConverter.UInt32BitsToSingle(plane[3])), ToVec(from), ToVec(to), out var mineInvert);
        row.Integer(invert ? 1 : 0, mineInvert ? 1 : 0, "from behind");
        Compare(row, end, 0, mine, "end at the plane");
    }

    private static void ReadRotate(BinaryReader r, Comparison result)
    {
        var v = Words(r, 3);
        var m = Words(r, 9);
        var rotated = Words(r, 3);
        var transposed = Words(r, 9);
        var row = result.Row($"rotation{(CollisionOracleTests.IsEdge(v) ? " edge" : "")}");
        row.Cases++;
        var matrix = new Mat3(
            BitConverter.UInt32BitsToSingle(m[0]), BitConverter.UInt32BitsToSingle(m[1]), BitConverter.UInt32BitsToSingle(m[2]),
            BitConverter.UInt32BitsToSingle(m[3]), BitConverter.UInt32BitsToSingle(m[4]), BitConverter.UInt32BitsToSingle(m[5]),
            BitConverter.UInt32BitsToSingle(m[6]), BitConverter.UInt32BitsToSingle(m[7]), BitConverter.UInt32BitsToSingle(m[8]));
        Compare(row, rotated, 0, VectorMath.Rotate(ToVec(v), matrix), "rotated");
        var t = matrix.Transposed();
        Compare(row, transposed, 0, new Vec3(t.M00, t.M01, t.M02), "transposed row 0");
        Compare(row, transposed, 3, new Vec3(t.M10, t.M11, t.M12), "transposed row 1");
        Compare(row, transposed, 6, new Vec3(t.M20, t.M21, t.M22), "transposed row 2");
    }
}
