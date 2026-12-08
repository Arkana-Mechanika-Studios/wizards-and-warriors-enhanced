using WW.TestSupport;
using WW.Content.Saves;
using WW.Runner.Crawl;
using WW.Runner.Replay;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The differential crawl's recordings: a building's input script generated from the product's own screens
/// (<c>WW.Host.Headless --crawl</c>), played in the original with the screen trace on, then played again through the product's town over the original's
/// recorded turns. Every turn of the inn and of the building's loops is compared where the product's screen reads its input (field tables, the building's
/// state, every party record's hash, the keeper's reply lock), and the files the original's run left changed (the stock files and the roster) are compared
/// byte for byte with the product's.
/// </summary>
public sealed class CrawlReplayTests
{
    /// <summary>The crawl recordings under the project's study files, by building.</summary>
    public static TheoryData<string> Crawls => ["crawl-armory-20261130", "crawl-magicshop-20261130", "crawl-temple-20261130", "crawl-dojo-20261130", "crawl-pawnshop-20261130", "crawl-shipyard-20261130", "crawl-sheet-20261130",
        "crawl-templebless-20261130", "crawl-dojoguild-20261130", "crawl-pawnguild-20261130",
        "crawl-enchantmagicshop-20261130", "crawl-uncursetemple-20261130"];

    [Trait("Speed", "Slow")]
    [Theory]
    [MemberData(nameof(Crawls))]
    public void TheCrawlHoldsEveryTurnAndWritesTheOriginalsFiles(string folder)
    {
        if (WalkGameTests.GameFolder() is not { } game || SessionReplayTests.ScreenTurns(folder) is not { } turns)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1" && WalkGameTests.GameFolder() is not null
                && Directory.Exists(Path.Combine(Recordings(WalkGameTests.GameFolder()!), folder)), $"NOT RUN: no {folder} recording");
            Console.WriteLine($"NOT RUN: no game folder or no {folder} recording");
            return;
        }
        var recording = Path.Combine(Recordings(game), folder);
        // a crawl from a new game starts at the village's inn over the start roster; one from a save starts at the hub of the town its party entered
        var save = Path.Combine(recording, "start", "game01.sav");
        var fromSave = File.Exists(save);
        var town = fromSave ? BuildingCrawl.OpenFromSave(new FolderGameFiles(game), File.ReadAllBytes(save), BuildingCrawl.Brimloch, TownReplay.FirstHubSeed(turns))
            : TownGame.Open(new FolderGameFiles(game), File.ReadAllBytes(Path.Combine(recording, "start", GameArchive.RosterFile)), _ => { }, 1);
        var result = fromSave ? TownReplay.RunFromHub(turns, town) : TownReplay.Run(turns, town);
        var lines = result.Screens.SelectMany(s => s.Parts.Select(p => $"{s.Screen} {p.Part}: {p.Equal}/{s.Turns} held {p.Held} {p.FirstDifference}")).ToList();
        Console.WriteLine(string.Join(Environment.NewLine, lines));
        if (Environment.GetEnvironmentVariable("WW_REPLAY_DUMP") is { Length: > 0 } dump)
        {
            File.WriteAllLines(dump, lines);
            File.WriteAllBytes(dump + ".roster", town.Roster.Bytes());
        }
        Console.WriteLine($"reseeded {result.Reseeded}, hub skipped {result.HubSkipped}, asked {string.Join(", ", result.Asked)}");
        Assert.True(result.Screens.Count > (fromSave ? 0 : 1), "the replay reached no building");
        Assert.All(result.Screens, s => Assert.True(s.AllHeld, string.Join(Environment.NewLine, lines)));

        // the files the original's run left changed: the stock files the product wrote, and its roster
        foreach (var file in Directory.GetFiles(Path.Combine(recording, "files")))
        {
            var name = Path.GetFileName(file);
            var written = string.Equals(name, GameArchive.RosterFile, StringComparison.OrdinalIgnoreCase) ? town.Roster.Bytes()
                : town.ShopFiles.Written.TryGetValue(name, out var stock) ? stock : null;
            Assert.True(written is not null, $"{name} not written by the product");
            Assert.True(File.ReadAllBytes(file).AsSpan().SequenceEqual(written), $"{name} differs from the original's");
        }
    }

    private static string Recordings(string game) => Path.GetFullPath(Path.Combine(game, "..", "..", "recordings"));
}
