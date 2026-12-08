using WW.TestSupport;
using WW.Content.Saves;
using WW.Runner.Replay;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The town hall and its bank played over the scripted hall tour through the product's
/// town: every recorded turn of the inn, the hall, the bank and its deposit and withdrawal screens is compared where the product's screen reads its input
/// (field tables, the building's state with the steered member's account and the bank's list, every party record's hash, the guildmaster's reply lock).
/// </summary>
public sealed class TownHallReplayTests
{
    private const string TourFolder = "hall-tour-20261115", CreationRoster = "creation-tour-20261115";

    [Fact]
    public void TheHallTourHoldsEveryTurn()
    {
        if (WalkGameTests.GameFolder() is not { } game || SessionReplayTests.ScreenTurns(TourFolder) is not { } turns)
        {
            Console.WriteLine("NOT RUN: no game folder or no hall tour recording");
            return;
        }
        var recordings = Path.GetFullPath(Path.Combine(game, "..", "..", "recordings"));
        var start = File.ReadAllBytes(Path.Combine(recordings, CreationRoster, GameArchive.RosterFile));
        var town = TownGame.Open(new FolderGameFiles(game), start, _ => { }, 1);
        var result = TownReplay.Run(turns, town);
        var lines = result.Screens.SelectMany(s => s.Parts.Select(p => $"{s.Screen} {p.Part}: {p.Equal}/{s.Turns} held {p.Held} {p.FirstDifference}"));
        Console.WriteLine(string.Join(Environment.NewLine, lines));
        if (Environment.GetEnvironmentVariable("WW_REPLAY_DUMP") is { Length: > 0 } dump)
        {
            File.WriteAllLines(dump, lines);
        }
        Console.WriteLine($"reseeded {result.Reseeded}, hub skipped {result.HubSkipped}, asked {string.Join(", ", result.Asked)}");
        Assert.Contains(result.Screens, s => s.Screen == "town hall");
        Assert.All(result.Screens, s => Assert.True(s.AllHeld, string.Join(Environment.NewLine, lines)));
    }
}
