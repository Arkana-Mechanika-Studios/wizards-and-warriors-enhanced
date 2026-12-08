using WW.TestSupport;
using WW.Content.Saves;
using WW.Runner.Replay;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The inn's review and the tavern played over the scripted town tour through the
/// product's town: every recorded turn of the inn, the member's sheet, the requests and the tavern is compared where the product's screen reads its input
/// (field tables, states, the guildmaster's reply lock), and the roster file at the end is the original's.
/// </summary>
public sealed class InnTavernReplayTests
{
    private const string TourFolder = "town-tour-20261115", CreationRoster = "creation-tour-20261115";

    [Fact]
    public void TheTownTourHoldsEveryTurnAndWritesTheOriginalsRoster()
    {
        if (WalkGameTests.GameFolder() is not { } game || SessionReplayTests.ScreenTurns(TourFolder) is not { } turns)
        {
            Console.WriteLine("NOT RUN: no game folder or no town tour recording");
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
            File.WriteAllLines(dump, result.Screens.SelectMany(s => s.Parts.Select(p => $"{s.Screen} {p.Part}: {p.FirstDifference}")));
        }
        Console.WriteLine($"reseeded {result.Reseeded}, hub skipped {result.HubSkipped}, asked {string.Join(", ", result.Asked)}");
        Assert.All(result.Screens, s => Assert.True(s.AllHeld, string.Join(Environment.NewLine, lines)));
        var original = File.ReadAllBytes(Path.Combine(recordings, TourFolder, GameArchive.RosterFile));
        if (Environment.GetEnvironmentVariable("WW_REPLAY_DUMP") is { Length: > 0 } rosterDump)
        {
            File.WriteAllBytes(rosterDump + ".roster", result.Roster.Bytes());
        }
        Assert.Equal(original, result.Roster.Bytes());
    }
}
