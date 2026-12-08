using WW.Runner.Replay;

namespace WW.Runner.Tests;

/// <summary>
/// The world screen's interface and the member's sheet against the original's recorded turns, in the user's session and in
/// the scripted sheet tour.
/// </summary>
public sealed class SheetReplayTests
{
    private const string TourFolder = "sheet-tour-20261115";

    /// <summary>
    /// The session played whole: every recorded book turn of its sheet (1,038: the inventory, the item box, the statistics, the spell book) equals the original's
    /// in its pick, field table, member, ready modes, held item and book; the ready modes hold up to the talk mode's keyword request at 6,173 (the requests'
    /// batch), the world screen's field table up to the NPC's reply (the NPCs' talk after the random sequence parted).
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheSessionsSheetAndInterfaceHold()
    {
        if (SessionReplayTests.Load() is not { } loaded || SessionReplayTests.ScreenTurns() is not { } turns || !turns.Any(t => t.Hook == RecordedScreens.FirstBook))
        {
            return;
        }
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns);
        var results = replay.Run(loaded.Session.Frames.Count, stopWhenAllDiffer: false);
        Assert.Equal(1038, replay.SheetTurns);
        Assert.All(replay.SheetResults, part => Assert.True(part.Equal == 1038, $"{part.Part}: {part.FirstDifference}"));
        Assert.True(results.Single(r => r.Column == "rdy").Held >= 6298, replay.Summary());
        // with the v3 screen trace the talk's 126 turns are world turns too (InputKeyStr_ runs the world loop's turn while the member talks)
        Assert.Equal(turns.Any(t => t.Hook == 8) ? 5722 : 5596, replay.WorldTurns);
        var world = replay.WorldResults.ToDictionary(p => p.Part);
        Assert.True(world["layout"].Held >= 1096, world["layout"].FirstDifference);
        Assert.True(world["ready"].Held >= 4943, world["ready"].FirstDifference);
    }

    /// <summary>
    /// The scripted sheet tour (every mode ball, the step and scroll buttons, the inventory's moves, a giving, every book): every world turn and every book turn
    /// equals the original's, and the member records, the ready modes, the clock and the camera hold all its frames.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheSheetTourHoldsEveryTurn()
    {
        if (SessionReplayTests.Load(TourFolder) is not { } loaded || SessionReplayTests.ScreenTurns(TourFolder) is not { } turns)
        {
            return;
        }
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns);
        var results = replay.Run(loaded.Session.Frames.Count, stopWhenAllDiffer: false);
        foreach (var column in new[] { "pc", "rdy", "clk", "cam", "gs", "tgt" })
        {
            Assert.True(results.Single(r => r.Column == column).Held == loaded.Session.Frames.Count, $"{column}: " + replay.Summary());
        }
        Assert.Equal(706, replay.WorldTurns);
        Assert.All(replay.WorldResults, part => Assert.True(part.Equal == 706, $"{part.Part}: {part.FirstDifference}"));
        Assert.Equal(1121, replay.SheetTurns);
        Assert.All(replay.SheetResults, part => Assert.True(part.Equal == 1121, $"{part.Part}: {part.FirstDifference}"));
    }
}
