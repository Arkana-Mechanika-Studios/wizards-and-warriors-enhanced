using System.Globalization;
using System.Text;
using WW.Content.Saves;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Replay;
using WW.Runner.Walk;
using WW.TestSupport;
using Xunit.Abstractions;

namespace WW.Runner.Tests;

/// <summary>
/// Multiplayer round R0: the size of a frame as the host would send it, at four typical moments (the town's
/// hub, the world walked, a fight, a member's sheet), raw, compressed and as a change against the frame before. Prints a table (and writes it beside the
/// test assembly, frame-sizes.txt); asserts only that a change is smaller than the whole. Needs the game copy, the fixture save and the fight's recording.
/// </summary>
// new: no original counterpart; the measure of R0
public sealed class FrameSizeTests(ITestOutputHelper output)
{
    private const uint Frames = 600, ScreenFrames = 300;
    private const string FightSession = "session11-death-20261127", FightFixture = "armed-game01";

    [Trait("Speed", "Slow")]
    [Fact]
    public void AFramesSizeAtTheTypicalMoments()
    {
        if (WalkGameTests.GameFolder() is not { } folder || TestSettings.SaveFile(folder) is not { } save)
        {
            TestSettings.NotRun("NOT RUN: the frame sizes need the game copy and the fixture save");
            return;
        }
        WalkGame Walk() => new(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(folder)));
        var moments = new List<Moment>();

        // the world walked: the scripted walk (forward, turns, a run, a jump), the world's overlay with each frame
        var walk = Walk();
        moments.Add(Measure("world, walking", Enumerable.Range(0, (int)Frames).Select(n => (walk.Frame(WalkScript.For((uint)n)), (WalkOverlay?)walk.LastOverlay))));

        // the town's hub: its turns with the pointer moving over the view and the portraits
        var town = Walk();
        Assert.True(town.VisitTown(0));
        moments.Add(Measure("town hub", Enumerable.Range(0, (int)ScreenFrames).Select(n =>
            (town.Frame(new FrameInput((uint)n, WalkScript.FrameMs, 0, (short)(100 + (n * 3 % 500)), (short)(150 + (n % 300)), -1)), (WalkOverlay?)null))));

        // a member's sheet (the inventory) with the world running behind it; its pointer moving
        var sheet = Walk();
        sheet.OpenSheet(0, SheetBook.Inventory);
        moments.Add(Measure("sheet (inventory)", Enumerable.Range(0, (int)ScreenFrames).Select(n =>
            (sheet.Frame(new FrameInput((uint)n, WalkScript.FrameMs, 0, (short)(50 + (n * 2 % 500)), (short)(100 + (n % 300)), -1)), (WalkOverlay?)null))));

        // a fight: the eleventh recording (the party fights the Giant Tree Spider in real time until it dies), each line's frame as the replay played it
        if (SessionReplayTests.Load(FightSession, FightFixture) is { } loaded && SessionReplayTests.ScreenTurns(FightSession) is { } turns)
        {
            var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns) { Mouse = SessionReplayTests.Mouse(FightSession) };
            var frames = new List<FrameBytes>();
            replay.LinePlayed = (_, _) => frames.Add(FrameBytes.Of(replay.LastOutput, replay.Game.LastOverlay));
            replay.Run(int.MaxValue, stopWhenAllDiffer: false);
            moments.Add(Measure("fight (session 11)", frames));
        }

        var table = Table(moments);
        output.WriteLine(table);
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "frame-sizes.txt"), table);
        Assert.All(moments, m => Assert.True(m.ChangeMean < m.CompressedMean, $"{m.Name}: a change is no smaller than the whole frame"));
    }

    private sealed record Moment(string Name, int Frames, double RawMean, int RawMax, double CompressedMean, double ChangeMean, int ChangeMax,
        IReadOnlyDictionary<string, double> Sections, int PerLevel, int Images)
    {
        // each section's changed bytes a frame, before compression
        public IReadOnlyDictionary<string, double> Changed { get; init; } = new Dictionary<string, double>();
    }

    private static Moment Measure(string name, IEnumerable<(FrameOutput Output, WalkOverlay? Overlay)> frames) =>
        Measure(name, frames.Select(f => FrameBytes.Of(f.Output, f.Overlay)).ToList());

    private static Moment Measure(string name, IReadOnlyList<FrameBytes> frames)
    {
        var changedBytes = new Dictionary<string, int>();
        var changes = frames.Skip(1).Select((f, i) => f.ChangeCompressed(frames[i], changedBytes)).ToList();
        var sections = frames[0].Sections.Select(s => s.Name).Distinct()
            .ToDictionary(s => s, s => frames.Average(f => f.Sections.Where(x => x.Name == s).Sum(x => x.Bytes.Length)));
        return new Moment(name, frames.Count, frames.Average(f => f.Raw), frames.Max(f => f.Raw), frames.Average(f => f.Compressed()),
            changes.Average(), changes.Max(), sections, frames.Max(f => f.PerLevel.Sum(p => p.Bytes)), frames.Max(f => f.Images))
        {
            Changed = changedBytes.ToDictionary(c => c.Key, c => (double)c.Value / Math.Max(1, changes.Count)),
        };
    }

    private static string Table(IReadOnlyList<Moment> moments)
    {
        var c = CultureInfo.InvariantCulture;
        var text = new StringBuilder();
        text.AppendLine("| moment | frames | raw mean | raw max | compressed mean | change mean | change max | change at 30 fps | at 60 fps | per level, once | overlay images |");
        text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var m in moments)
        {
            text.AppendLine(string.Create(c, $"| {m.Name} | {m.Frames} | {m.RawMean:F0} B | {m.RawMax} B | {m.CompressedMean:F0} B | {m.ChangeMean:F0} B | {m.ChangeMax} B | {m.ChangeMean * 30 / 1024:F1} KB/s | {m.ChangeMean * 60 / 1024:F1} KB/s | {m.PerLevel} B | {m.Images} B |"));
        }
        text.AppendLine();
        text.AppendLine("| moment | " + string.Join(" | ", moments[0].Sections.Keys) + " |");
        text.AppendLine("|---|" + string.Concat(moments[0].Sections.Keys.Select(_ => "---|")));
        foreach (var m in moments)
        {
            text.AppendLine($"| {m.Name} | " + string.Join(" | ", moments[0].Sections.Keys.Select(k => m.Sections.TryGetValue(k, out var v) ? v.ToString("F0", c) : "-")) + " |");
            text.AppendLine($"| (changed a frame) | " + string.Join(" | ", moments[0].Sections.Keys.Select(k => m.Changed.TryGetValue(k, out var v) ? v.ToString("F0", c) : "-")) + " |");
        }
        return text.ToString();
    }
}
