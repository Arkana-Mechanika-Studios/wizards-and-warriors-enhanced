using WW.Core;

namespace WW.Core.Tests;

/// <summary><see cref="GameRandom"/> against the original: its <c>Random_</c> run in the game (corpus), and the seed sequence of a whole replayed session (state trace).</summary>
public sealed class GameRandomOracleTests
{
    private static void NotRun(string test, string what)
    {
        var message = $"NOT RUN: {test} needs {what} in {RepoScratch.Folder} (float-policy.md)";
        Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", message);
        Console.WriteLine(message);
    }

    /// <summary>A few steps worked by hand from the multiplier, so the type is checked with no game at all.</summary>
    [Fact]
    public void TheGeneratorIsTheMultiplicativeCongruence()
    {
        var random = new GameRandom(1);
        Assert.Equal(0, random.Next(100));              // 0x01DF5E0D: top half 0x01DF = 479; 479 * 100 >> 16 = 0
        Assert.Equal(0x01DF5E0Du, random.Seed);
        var next = unchecked(0x01DF5E0Du * 0x01DF5E0Du);
        Assert.Equal((int)((next >> 16) * 256u >> 16), random.Next(256));
        Assert.Equal(next, random.Seed);
    }

    /// <summary>Every draw of the original's own Random_ in the corpus: result and next seed, for ranges past 16 bits and negative ones too.</summary>
    [Fact]
    public void EveryDrawMatchesTheOriginalsRandom()
    {
        var files = System.IO.Directory.Exists(RepoScratch.Folder) ? System.IO.Directory.GetFiles(RepoScratch.Folder, "corpus-*.bin") : [];
        if (files.Length == 0)
        {
            NotRun(nameof(EveryDrawMatchesTheOriginalsRandom), "a corpus");
            return;
        }
        long draws = 0;
        foreach (var file in files)
        {
            foreach (var (before, range, result, after) in CollisionCorpus.Read(file).Randoms)
            {
                var random = new GameRandom(before);
                Assert.Equal(result, random.Next(range));
                Assert.Equal(after, random.Seed);
                draws++;
            }
        }
        Assert.True(draws > 0, "no draws in the corpus");
    }

    /// <summary>
    /// A whole session (state trace with call counts): from each frame's seed, as many steps as the original called Random_ give the next frame's seed. A
    /// frame whose count does not reach is a failure; the count comes from the original, so a wrong multiplier cannot pass.
    /// </summary>
    [Fact]
    public void TheSessionsSeedSequenceFollowsFromTheCounts()
    {
        var path = Path.Combine(RepoScratch.Folder, "rnd-session", "captures", "state.tsv");
        if (!File.Exists(path))
        {
            NotRun(nameof(TheSessionsSeedSequenceFollowsFromTheCounts), "rnd-session/captures/state.tsv");
            return;
        }
        var lines = File.ReadAllLines(path);
        var columns = lines[0].TrimStart('#').Split('\t');
        var rnd = Array.IndexOf(columns, "rnd");
        var seedColumn = Array.IndexOf(columns, "seed");
        var rows = lines.Skip(1).Select(l => l.Split('\t')).ToList();
        long calls = 0;
        for (var i = 0; i + 1 < rows.Count; i++)
        {
            var random = new GameRandom(Convert.ToUInt32(rows[i][seedColumn], 16));
            // state and count on one line are of the same frame start: the count is of the calls since the line before
            var steps = long.Parse(rows[i + 1][rnd]);
            for (var s = 0; s < steps; s++)
            {
                random.Next(1);
            }
            calls += steps;
            Assert.True(random.Seed == Convert.ToUInt32(rows[i + 1][seedColumn], 16), $"frame {rows[i + 1][0]}: {steps} steps from {rows[i][seedColumn]} do not give {rows[i + 1][seedColumn]}");
        }
        Assert.True(calls > 0, "the trace has no counts");
        File.WriteAllText(Path.Combine(RepoScratch.Folder, "rnd-report.txt"), $"{rows.Count} frames, {calls} calls of Random_: every next seed follows{Environment.NewLine}");
    }
}
