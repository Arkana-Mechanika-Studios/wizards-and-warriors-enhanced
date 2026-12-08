using WW.Content.Saves;
using WW.Runner.Replay;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The talk's text request, the requests and the save/load screen against the original's recorded turns, in the user's
/// session and in the scripted requests tour; the product's save against the save the
/// original wrote at the same turn.
/// </summary>
public sealed class RequestsReplayTests
{
    private const string TourFolder = "requests-tour-20261115";

    // the session's save as the game's slot 0, as the oracle's run has it; what the game saves is kept in memory
    private static (SessionReplay Replay, MemorySaveFolder Saves, int Frames)? Replay(string folder, RecordedMouse? mouse = null)
    {
        if (SessionReplayTests.Load(folder) is not { } loaded || SessionReplayTests.ScreenTurns(folder) is not { } turns
            || !turns.Any(t => t.Hook == 13) || WalkGameTests.GameFolder() is not { } game)
        {
            return null;
        }
        var bytes = File.ReadAllBytes(Environment.GetEnvironmentVariable("WW_SAVE_FILE") is { Length: > 0 } named ? named
            : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav")));
        var saves = new MemorySaveFolder(new Dictionary<int, byte[]> { [0] = bytes }, new DateTime(2026, 11, 15, 3, 16, 0, DateTimeKind.Local));
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start with { SaveBytes = bytes }, null, turns) { SaveFolder = saves, Mouse = mouse };
        return (replay, saves, loaded.Session.Frames.Count);
    }

    /// <summary>
    /// The session played whole: the talk's 126 turns (the keyword hovered, the talk ended by a portrait) and the 1,041 turns of its save screens, questions
    /// and description (two saves, a quit refused, the hub's load of the game) equal the original's in every part; the clock and the ready modes hold all
    /// 6,979 frames, as do the random sequence and the member's taught words (the session's mouse played).
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheSessionsTalkAndRequestsHold()
    {
        // with the session's mouse: the screens' draws and the load are the product's own (no reseed from the recording), so the seed holds only with it
        if (SessionReplayTests.Mouse() is not { } mouse || Replay(SessionReplayTests.SessionFolder, mouse) is not var (replay, saves, frames))
        {
            return;
        }
        var results = replay.Run(frames, stopWhenAllDiffer: false);
        foreach (var column in new[] { "seed", "clk", "rdy", "gs", "tgt" })
        {
            Assert.True(results.Single(r => r.Column == column).Held == frames, $"{column}: " + replay.Summary());
        }
        Assert.Equal(126, replay.TalkComparison.Turns);
        Assert.All(replay.TalkComparison.Results, p => Assert.True(p.Equal == 126, $"{p.Part}: {p.FirstDifference}"));
        Assert.Equal(1041, replay.RequestComparison.Turns);
        Assert.All(replay.RequestComparison.Results, p => Assert.True(p.Equal == 1041, $"{p.Part}: {p.FirstDifference}"));
        Assert.Equal(1, replay.ProductLoads);
        Assert.Equal(0, replay.Seams.GetValueOrDefault("reload (the save loaded again from the menus)"));
        Assert.True(saves.Written.ContainsKey(1));
    }

    /// <summary>
    /// The session played whole with its mouse (every column holds): the journals its NPC talk wrote (NPC 1's lines with the member's "Yes..." cached, NPC
    /// 105's, in each member's journal), flushed by the save of frame 6,946, are the original's save's byte for byte.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheSessionsSaveHoldsTheJournalsAsTheOriginals()
    {
        var original = WalkGameTests.GameFolder() is { } game
            ? Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", SessionReplayTests.SessionFolder, "saved", "game01.sav")) : "";
        if (SessionReplayTests.Mouse() is not { } mouse || !File.Exists(original) || Replay(SessionReplayTests.SessionFolder, mouse) is not var (replay, saves, frames))
        {
            Console.WriteLine("NOT RUN: the session's mouse motion and the original's save (recordings/<session>/saved/game01.sav)");
            return;
        }
        replay.Run(frames, stopWhenAllDiffer: false);
        var (theirs, mine) = (GameArchive.OfSave(File.ReadAllBytes(original)), GameArchive.OfSave(saves.Written[1]));
        foreach (var name in Enumerable.Range(0, GameArchive.Journals).Select(GameArchive.JournalFile))
        {
            Assert.True(theirs.File(name).AsSpan().SequenceEqual(mine.File(name)), name);
        }
    }

    /// <summary>
    /// The scripted tour: every world, talk and request turn equals the original's (the talk's panel flags but on 4 of 355 turns: the dialog window's own
    /// drawing sets gLexiClear), and every column but the random sequence holds all its frames; the save the product wrote equals the original's in what the
    /// save's reader reads: the description, the steered member, the clock, the ready modes, data and targets, the members' records and places.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheRequestsTourHoldsAndSavesAsTheOriginal()
    {
        if (Replay(TourFolder) is not var (replay, saves, frames))
        {
            return;
        }
        var results = replay.Run(frames, stopWhenAllDiffer: false);
        foreach (var column in new[] { "nmon", "pc", "clk", "gs", "rdy", "tgt", "efx", "cam" })
        {
            Assert.True(results.Single(r => r.Column == column).Held == frames, $"{column}: " + replay.Summary());
        }
        Assert.All(replay.WorldResults, p => Assert.True(p.Equal == replay.WorldTurns, $"{p.Part}: {p.FirstDifference}"));
        Assert.Equal(355, replay.TalkComparison.Turns);
        Assert.All(replay.TalkComparison.Results.Where(p => p.Part != "panel"), p => Assert.True(p.Equal == 355, $"{p.Part}: {p.FirstDifference}"));
        Assert.True(replay.TalkComparison.Results.Single(p => p.Part == "panel").Equal >= 351);
        Assert.Equal(902, replay.RequestComparison.Turns);
        Assert.All(replay.RequestComparison.Results, p => Assert.True(p.Equal == 902, $"{p.Part}: {p.FirstDifference}"));

        var original = WalkGameTests.GameFolder() is { } game ? Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", TourFolder, "saved", "game01.sav")) : "";
        if (!File.Exists(original))
        {
            Console.WriteLine("NOT RUN: the original's save of the tour (recordings/requests-tour-20261115/saved/game01.sav)");
            return;
        }
        var theirs = SaveGameReader.Parse(File.ReadAllBytes(original));
        var mine = SaveGameReader.Parse(saves.Written[1]);
        Assert.Equal((theirs.Description, theirs.Steered, theirs.WorldClockSeconds), (mine.Description, mine.Steered, mine.WorldClockSeconds));
        Assert.Equal(theirs.ReadyModes, mine.ReadyModes);
        Assert.Equal(theirs.ReadyData, mine.ReadyData);
        Assert.Equal(theirs.ReadyTargets, mine.ReadyTargets);
        Assert.Equal(theirs.WorldStates, mine.WorldStates);
        foreach (var (a, b) in theirs.Members.Zip(mine.Members))
        {
            Assert.Equal(a.Record, b.Record);
            Assert.Equal((a.Position, a.Angles, a.AiFlags, a.WalkGoal, a.Target), (b.Position, b.Angles, b.AiFlags, b.WalkGoal, b.Target));
            Assert.Equal(a.Man!.HitPoints, b.Man!.HitPoints);
        }
        Assert.Equal(theirs.Segment!.Npcs.Count, mine.Segment!.Npcs.Count);
        Assert.Equal(theirs.Segment.Creatures.Count, mine.Segment.Creatures.Count);
    }
}
