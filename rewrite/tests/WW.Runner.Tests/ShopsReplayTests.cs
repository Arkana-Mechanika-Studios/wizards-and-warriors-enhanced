using WW.TestSupport;
using WW.Content.Saves;
using WW.Runner.Replay;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The magic shop, the temple and the armory of the village played over the scripted shops tour (the project's study files,
/// recordings/shops-tour-20261115) through the product's town: every recorded turn of the inn and of each building's loops (its lists, the enchantment
/// screen, the rites, its guild's menu, training and role screens) is compared where the product's screen reads its input (field tables, the building's
/// state with the lists shown, the offers, the rites' list, every party record's hash, the guildmaster's reply lock); then the stock files the product wrote
/// and its roster against the original's at the end of the run.
/// </summary>
public sealed class ShopsReplayTests
{
    private const string TourFolder = "shops-tour-20261115", CreationRoster = "creation-tour-20261115";

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheShopsTourHoldsEveryTurnAndWritesTheOriginalsFiles()
    {
        if (WalkGameTests.GameFolder() is not { } game || SessionReplayTests.ScreenTurns(TourFolder) is not { } turns)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1" && WalkGameTests.GameFolder() is not null
                && Directory.Exists(Recordings(WalkGameTests.GameFolder()!)), "NOT RUN: no shops tour recording");
            Console.WriteLine("NOT RUN: no game folder or no shops tour recording");
            return;
        }
        var recordings = Recordings(game);
        var start = File.ReadAllBytes(Path.Combine(recordings, CreationRoster, GameArchive.RosterFile));
        var town = TownGame.Open(new FolderGameFiles(game), start, _ => { }, 1);
        var result = TownReplay.Run(turns, town);
        var lines = result.Screens.SelectMany(s => s.Parts.Select(p => $"{s.Screen} {p.Part}: {p.Equal}/{s.Turns} held {p.Held} {p.FirstDifference}")).ToList();
        Console.WriteLine(string.Join(Environment.NewLine, lines));
        if (Environment.GetEnvironmentVariable("WW_REPLAY_DUMP") is { Length: > 0 } dump)
        {
            File.WriteAllLines(dump, lines);
        }
        Console.WriteLine($"reseeded {result.Reseeded}, hub skipped {result.HubSkipped}, asked {string.Join(", ", result.Asked)}");
        Assert.Contains(result.Screens, s => s.Screen == "magic shop");
        Assert.Contains(result.Screens, s => s.Screen == "temple");
        Assert.Contains(result.Screens, s => s.Screen == "armory");
        Assert.All(result.Screens, s => Assert.True(s.AllHeld, string.Join(Environment.NewLine, lines)));

        // the files the run's game folder held at its end: the stock files and the roster, byte for byte
        var files = Path.Combine(recordings, TourFolder, "files");
        foreach (var name in new[] { "D6MAGE00.DAT", "D6SMIT00.DAT" })
        {
            Assert.True(town.ShopFiles.Written.TryGetValue(name, out var written), $"{name} not written");
            Assert.Equal(File.ReadAllBytes(Path.Combine(files, name)), written);
        }
        Assert.Equal(File.ReadAllBytes(Path.Combine(files, GameArchive.RosterFile)), town.Roster.Bytes());
    }

    private static string Recordings(string game) => Path.GetFullPath(Path.Combine(game, "..", "..", "recordings"));
}
