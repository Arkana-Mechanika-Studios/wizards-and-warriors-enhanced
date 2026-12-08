using System.Text;
using WW.Content.Bsp;
using WW.Content.Tests;
using WW.Core;
using WW.Core.Collision;

namespace WW.Core.Tests;

/// <summary>
/// The C# hull queries against the original's own functions on real BSP data (corpus: d6plat/colloracle.c, run on the game copy). Limits, fixed
/// before the first comparison (float-policy.md): integers exact, always; floats exact bit by bit on inputs with no NaN or infinity; with such inputs a NaN
/// may meet any NaN (their payload is counted, not judged). "Near" (at most 2 units in the last place) is reported and still fails this test: the
/// policy claims exactness here. Reported "NOT RUN" without the corpus or the game copy.
/// </summary>
public sealed class CollisionOracleTests
{
    private const int GameWord = 0;

    internal static bool IsEdge(params uint[][] values) =>
        values.Any(v => v.Any(bits => !float.IsFinite(BitConverter.UInt32BitsToSingle(bits))));

    // the file's plane bytes (20 each), node bytes (8 each) and head nodes (16 per model), hashed as the oracle hashes the game's memory
    private static uint HashOf(BspLevel level)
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

    /// <summary>The corpus files: the session's, and those of other levels when they exist.</summary>
    private static string[] CorpusFiles() =>
        System.IO.Directory.Exists(RepoScratch.Folder) ? System.IO.Directory.GetFiles(RepoScratch.Folder, "corpus-*.bin") : [];

    internal static void NotRun(string test)
    {
        var message = $"NOT RUN: {test} needs a corpus in {RepoScratch.Folder} (d6plat/colloracle.c, float-policy.md) and the game copy";
        Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", message);
        Console.WriteLine(message);
    }

    /// <summary>Every result of the original, against the C#, from the data the Content reader gives.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheChainMatchesTheOriginalBitForBit()
    {
        var files = CorpusFiles();
        if (files.Length == 0 || GameFiles.Directory is null)
        {
            NotRun(nameof(TheChainMatchesTheOriginalBitForBit));
            return;
        }
        var byHash = new Dictionary<uint, BspLevel>();
        var names = new Dictionary<uint, string>();
        foreach (var path in GameFiles.Find("*.bsp"))
        {
            var level = BspLevel.Parse(File.ReadAllBytes(path));
            var hash = HashOf(level);
            byHash[hash] = level;
            names[hash] = Path.GetFileNameWithoutExtension(path);
        }
        var usedLevels = new SortedSet<string>();
        var coverage = new SortedDictionary<string, long>();

        var report = new StringBuilder();
        var failures = new List<string>();
        var table = new SortedDictionary<string, Tally>();
        Tally Row(string name) => table.TryGetValue(name, out var t) ? t : table[name] = new Tally();
        var sensitivity = new SortedDictionary<string, long>();
        var maxPieces = 0;

        foreach (var file in files)
        {
            var corpus = CollisionCorpus.Read(file);
            var hulls = new Dictionary<int, CollisionHull>();
            foreach (var bsp in corpus.Bsps)
            {
                Assert.True(byHash.TryGetValue(bsp.Hash, out var level),
                    $"{Path.GetFileName(file)}: BSP {bsp.Index} ({bsp.Planes} planes, {bsp.Nodes} nodes) in the game's memory matches no level the reader gives");
                hulls[bsp.Index] = level!.ToCollisionHull();
                usedLevels.Add(names[bsp.Hash]);
            }
            var trace = new SegmentTrace();

            foreach (var c in corpus.Segments)
            {
                var edge = IsEdge(c.A, c.B);
                var row = Row($"segment {(c.Real ? "real" : "generated")}{(edge ? " edge" : "")}");
                row.Cases++;
                var want = c.Words[GameWord];
                maxPieces = Math.Max(maxPieces, want.PieceCount);
                if (want.PieceCount > 1024)
                {
                    row.Over1024++;
                    continue;
                }
                CompareSegment(hulls[c.Bsp], c, want, trace, row);
                NoteCoverage(c, want, coverage);
                NoteWordDifferences(c, sensitivity);
            }
            foreach (var c in corpus.Splits)
            {
                var kind = c.Source == 2 ? "split at the limits" : "split";
                var row = Row($"{kind}{(IsEdge(c.P1, c.P2, c.Plane) ? " edge" : "")}");
                row.Cases++;
                var plane = new HullPlane(CollisionCorpus.Point(c.Plane), BitConverter.UInt32BitsToSingle(c.Plane[3]));
                var result = HullQueries.Split(CollisionCorpus.Point(c.P1), CollisionCorpus.Point(c.P2), plane, out var cut);
                row.Integer(c.Result[GameWord], (int)result, "split result");
                Count(coverage, $"{kind} result {result}", true);
                var bits = CollisionCorpus.Bits(cut);
                for (var i = 0; i < 3; i++)
                {
                    row.Float(c.Mid[GameWord][i], bits[i], $"split cut {i}, inputs {Hex(c.P1)} {Hex(c.P2)} {Hex(c.Plane)}");
                }
                for (var w = 1; w < 3; w++)
                {
                    Count(sensitivity, $"{kind} word {w}: result differs", c.Result[w] != c.Result[GameWord]);
                    Count(sensitivity, $"{kind} word {w}: cut differs", !c.Mid[w].SequenceEqual(c.Mid[GameWord]));
                    Count(sensitivity, $"{kind} word {w}: cases", true);
                }
            }
            foreach (var (p, planeBits, inFront) in corpus.Classifies)
            {
                var row = Row($"classify{(IsEdge(p, planeBits) ? " edge" : "")}");
                row.Cases++;
                var plane = new HullPlane(CollisionCorpus.Point(planeBits), BitConverter.UInt32BitsToSingle(planeBits[3]));
                row.Integer(inFront ? 1 : 0, HullQueries.IsInFront(CollisionCorpus.Point(p), plane) ? 1 : 0, "classify");
            }
            foreach (var c in corpus.Points)
            {
                var row = Row($"point {(c.Real ? "real" : "generated")}{(IsEdge(c.P) ? " edge" : "")}");
                row.Cases++;
                var hull = hulls[c.Bsp];
                var point = CollisionCorpus.Point(c.P);
                row.Integer(c.Valid[GameWord] ? 1 : 0, HullQueries.IsValidPoint(hull, c.Model, point) ? 1 : 0, "ValidBSPPoint");
                row.Integer(c.Contents[GameWord], HullQueries.ContentsAt(hull, hull.HeadNodes[c.Model][1], point), "ValidBSPPoint contents");
                row.Integer(c.ValidInHull[GameWord] ? 1 : 0, HullQueries.IsValidPointInHull(hull, c.Model, c.Hull, point) ? 1 : 0, "collide_BSPvalidpoint");
                for (var w = 1; w < 3; w++)
                {
                    Count(sensitivity, $"point word {w}: contents differ", c.Contents[w] != c.Contents[GameWord]);
                    Count(sensitivity, $"point word {w}: cases", true);
                }
            }
        }

        foreach (var (name, tally) in table)
        {
            report.AppendLine($"{name,-26} {tally}");
            if (tally.Different != 0)
            {
                failures.Add($"{name}: {tally}");
                failures.AddRange(tally.First.Take(5));
            }
            foreach (var line in tally.First)
            {
                report.AppendLine("    " + line);
            }
        }
        report.AppendLine($"largest work stack: {maxPieces} pieces (the original has room for 1024)");
        report.AppendLine($"levels, by file contents ({usedLevels.Count}): {string.Join(' ', usedLevels)}");
        report.AppendLine().AppendLine("what the segments and splits reached");
        foreach (var (name, count) in coverage)
        {
            report.AppendLine($"  {name,-44} {count}");
        }
        report.AppendLine().AppendLine("the original against itself: another control word (word 1 = 64-bit, word 2 = 24-bit)");
        foreach (var (name, count) in sensitivity)
        {
            report.AppendLine($"  {name,-44} {count}");
        }
        if (System.IO.Directory.Exists(RepoScratch.Folder))
        {
            File.WriteAllText(Path.Combine(RepoScratch.Folder, "collision-report.txt"), report.ToString());
        }
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    /// <summary>
    /// The game's sine and cosine tables, against <see cref="X87.Sin"/> and <see cref="X87.Cos"/> stored as floats: the rules' rotations read these tables, not
    /// fsin. The two factors are read from the game; only the arithmetic is the C#'s.
    /// </summary>
    [Fact]
    public void TheTrigTablesFollowFromTheDoor()
    {
        var trig = CorpusFiles().Select(CollisionCorpus.Read).Select(c => c.Trig).FirstOrDefault(t => t is not null);
        if (trig is not { } tables)
        {
            NotRun(nameof(TheTrigTablesFollowFromTheDoor));
            return;
        }
        var different = new List<string>();
        for (var i = 0; i < 1024; i++)
        {
            // C: BuildTrigTables_: fild, fmul by the double at the lower address, then by the other: the order rounds
            var angle = (double)i * tables.First * tables.Second;
            var sine = BitConverter.SingleToUInt32Bits((float)X87.Sin(angle));
            var cosine = BitConverter.SingleToUInt32Bits((float)X87.Cos(angle));
            if (sine != tables.Sines[i] || cosine != tables.Cosines[i])
            {
                different.Add($"{i}: sine {tables.Sines[i]:X8} C# {sine:X8}, cosine {tables.Cosines[i]:X8} C# {cosine:X8}");
            }
        }
        File.WriteAllText(Path.Combine(RepoScratch.Folder, "trig-report.txt"), $"factors {tables.First:R} {tables.Second:R}; {different.Count} of 1024 steps differ{Environment.NewLine}{string.Join(Environment.NewLine, different)}{Environment.NewLine}");
        Assert.True(different.Count == 0, string.Join(Environment.NewLine, different.Take(10)));
    }

    private static void CompareSegment(CollisionHull hull, SegmentCase c, SegmentResult want, SegmentTrace trace, Tally row)
    {
        var inputs = $"bsp {c.Bsp} model {c.Model} {Hex(c.A)} -> {Hex(c.B)}";
        var start = CollisionCorpus.Point(c.A);
        var end = CollisionCorpus.Point(c.B);
        var stopped = HullQueries.StopAtCollision(hull, c.Model, start, ref end, trace);
        row.Integer(want.Stopped ? 1 : 0, stopped ? 1 : 0, $"stopped, {inputs}");
        row.Integer(want.Hit ? 1 : 0, trace.Hit ? 1 : 0, $"hit, {inputs}");
        if (want.Hit)
        {
            row.Integer(want.Plane, trace.HitPlane, $"hit plane, {inputs}");
        }
        row.Integer(want.PieceCount, trace.PieceCount, $"pieces, {inputs}");
        var bits = CollisionCorpus.Bits(end);
        for (var i = 0; i < 3; i++)
        {
            row.Float(want.End[i], bits[i], $"end {i}, {inputs}");
        }
        if (trace.PieceCount == want.PieceCount)
        {
            var pieces = trace.Pieces;
            for (var p = 0; p < pieces.Length; p++)
            {
                var s = CollisionCorpus.Bits(pieces[p].Start);
                var e = CollisionCorpus.Bits(pieces[p].End);
                for (var i = 0; i < 3; i++)
                {
                    row.Float(want.PieceFloats[p * 6 + i], s[i], $"piece {p} start {i}, {inputs}");
                    row.Float(want.PieceFloats[p * 6 + 3 + i], e[i], $"piece {p} end {i}, {inputs}");
                }
                row.Integer(want.PiecePlanes[p * 2], pieces[p].StartPlane, $"piece {p} start plane, {inputs}");
                row.Integer(want.PiecePlanes[p * 2 + 1], pieces[p].EndPlane, $"piece {p} end plane, {inputs}");
            }
        }
        var distance = HullQueries.ModelCollisionDistance(hull, c.Model, start, CollisionCorpus.Point(c.B), trace, out var distanceHit);
        row.Integer(want.DistanceHit ? 1 : 0, distanceHit ? 1 : 0, $"distance hit, {inputs}");
        row.Float(want.Distance, BitConverter.SingleToUInt32Bits(distance), $"distance, {inputs}");
    }

    private static void NoteCoverage(SegmentCase c, SegmentResult want, SortedDictionary<string, long> counts)
    {
        var source = c.Real ? "real" : "generated";
        Count(counts, $"segment {source}: stopped at a wall", want.Stopped);
        Count(counts, $"segment {source}: reached solid, entered at the start (plane -1)", want.Hit && want.Plane < 0);
        Count(counts, $"segment {source}: free, cut at least once", !want.Hit && want.PieceCount > 0);
        Count(counts, $"segment {source}: free, never cut", !want.Hit && want.PieceCount == 0);
        Count(counts, $"segment {source}: model above 0", c.Model > 0);
    }

    private static void NoteWordDifferences(SegmentCase c, SortedDictionary<string, long> counts)
    {
        var game = c.Words[GameWord];
        var source = c.Real ? "real" : "generated";
        for (var w = 1; w < 3; w++)
        {
            var other = c.Words[w];
            Count(counts, $"segment {source} word {w}: cases", true);
            Count(counts, $"segment {source} word {w}: hit, plane or piece count differs",
                other.Stopped != game.Stopped || other.Hit != game.Hit || (game.Hit && other.Plane != game.Plane) || other.PieceCount != game.PieceCount);
            Count(counts, $"segment {source} word {w}: end point differs", !other.End.SequenceEqual(game.End));
            Count(counts, $"segment {source} word {w}: distance differs", other.Distance != game.Distance);
        }
    }

    private static void Count(SortedDictionary<string, long> counts, string name, bool condition)
    {
        counts.TryGetValue(name, out var n);
        counts[name] = condition ? n + 1 : n;
    }

    private static string Hex(uint[] bits) => string.Join(' ', bits.Select(b => b.ToString("X8")));
}
