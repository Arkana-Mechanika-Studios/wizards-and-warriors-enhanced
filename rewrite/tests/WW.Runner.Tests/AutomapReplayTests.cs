using WW.Runner.Replay;

namespace WW.Runner.Tests;

/// <summary>
/// The level map against the original's: the user's session replayed (as <see cref="SessionReplayTests"/> plays it past the town) to the frame before a
/// dump of the original's map (<c>baseline-fog-&lt;frame&gt;.bin</c> beside the session, written by d6plat's <c>D6PLAT_TRACE_FOG</c> at the frame's start:
/// the part in use, the viewer's pixel and ray, then each part's blocks' explored masks), and the product's map compared with it whole.
/// Without the dumps the test reports NOT RUN.
/// </summary>
// new: tests LevelAutomap (orig: jhpMap_UpdateMapPos_, jhp_UpdateFogMask_, jhpMap_SetViewerOrientation_) and its wiring (orig: D6ProcessAutomap_)
public sealed class AutomapReplayTests
{
    // two of the eight dumps (449, 1,000, 1,500, 2,000, 2,500, 3,000, 3,500, 3,990: all equal when the full run ran them), for the gate's time
    private static readonly int[] Frames = [1000, 3990];

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheExploredMasksEqualTheOriginalsAlongTheSession()
    {
        if (SessionReplayTests.Load() is not { } loaded || SessionReplayTests.ScreenTurns() is not { } turns || SessionReplayTests.Mouse() is not { } mouse)
        {
            return;
        }
        var game = WalkGameTests.GameFolder()!;
        var folder = Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", SessionReplayTests.SessionFolder));
        // the start with its save's bytes, as a host's load gives it: the working files (the map's among them) are the save's archive
        var start = loaded.Start with { SaveBytes = File.ReadAllBytes(TestSupport.TestSettings.SaveFile(game)!) };
        var compared = 0;
        foreach (var frame in Frames)
        {
            var path = Path.Combine(folder, $"baseline-fog-{frame}.bin");
            if (!File.Exists(path))
            {
                continue;
            }
            var before = loaded.Session.Frames.ToList().FindIndex(l => l.Number == frame);
            var replay = new SessionReplay(loaded.Session, loaded.Save, start, null, turns) { Mouse = mouse };
            replay.Run(before, stopWhenAllDiffer: false);
            var map = replay.Game.World.Automap;
            Assert.NotNull(map);
            var differences = Differences(File.ReadAllBytes(path), map);
            Assert.True(differences.Count == 0, $"frame {frame}: " + string.Join("; ", differences.Take(20)));
            compared++;
        }
        if (compared == 0)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the session folder has no baseline-fog-<frame>.bin");
            Console.WriteLine("NOT RUN: the session folder has no baseline-fog-<frame>.bin");
        }
    }

    // the dump against the map: the viewer, then each block's mask (the count of differing pixels)
    internal static List<string> Differences(byte[] dump, Core.Automap.LevelAutomap map)
    {
        var differences = new List<string>();
        int Int(int at) => BitConverter.ToInt32(dump, at);
        var viewer = (Int(0), Int(4), Int(8), Int(12));
        if (viewer != (map.Current, map.ViewX, map.ViewY, map.Heading))
        {
            differences.Add($"viewer (part, x, y, ray) {viewer}, product's ({map.Current}, {map.ViewX}, {map.ViewY}, {map.Heading})");
        }
        if (Int(16) != map.Parts.Count)
        {
            differences.Add($"parts {Int(16)}, product's {map.Parts.Count}");
            return differences;
        }
        var at = 20;
        for (var p = 0; p < map.Parts.Count; p++)
        {
            var blocks = Int(at) * Int(at + 4);
            at += 8;
            for (var b = 0; b < blocks; b++, at += Core.Automap.AutomapPart.MaskBytes)
            {
                var ours = map.Parts[p].Explored[b];
                var bits = Enumerable.Range(0, ours.Length).Sum(i => System.Numerics.BitOperations.PopCount((uint)(ours[i] ^ dump[at + i])));
                if (bits > 0)
                {
                    differences.Add($"part {p} block {b}: {bits} pixels differ");
                }
            }
        }
        return differences;
    }
}
