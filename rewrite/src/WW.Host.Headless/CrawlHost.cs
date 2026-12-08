using WW.Runner.Crawl;

namespace WW.Host.Headless;

/// <summary>
/// The headless host's crawl (<c>--crawl FILE</c>): writes the differential crawl's input script for one village building (<see cref="BuildingCrawl"/>).
/// Options: <c>--game DIR</c>, <c>--roster FILE</c> (the roster the original's run starts from) or <c>--save FILE</c> (Brimloch Roon's buildings from the brimloch fixture's save), <c>--building NAME</c> (a game stage's name, or <c>Sheet</c>: the member's sheet from the inn, or <c>World</c>: the world's screens over the save, found by the original in <c>--slot N</c>, default 1; or <c>Playthrough</c>: the playthrough's whole path, <c>--seed S</c>, <c>--original DIR</c> an earlier recording of it, <c>--save-at-line N</c> the first recording's save in the world, the scripted player's log in FILE.log).
/// </summary>
// new: the headless host's crawl; no original counterpart
internal static class CrawlHost
{
    // the playthrough's clock where none is given (PlaythroughTests' and the headless playthrough's)
    private const uint PlaythroughSeed = 0x00ABCDEF;

    /// <summary>Writes the script and prints its length.</summary>
    public static void Run(Func<string, string?> option)
    {
        var file = option("--crawl") ?? throw new ArgumentException("--crawl FILE is required");
        var gamePath = option("--game") ?? throw new ArgumentException("--game DIR is required");
        var roster = option("--roster") is { } rosterPath ? File.ReadAllBytes(rosterPath) : null;
        var save = option("--save") is { } savePath ? File.ReadAllBytes(savePath) : null;
        var building = option("--building") ?? throw new ArgumentException("--building NAME is required");
        var slot = option("--slot") is { } n ? int.Parse(n, System.Globalization.CultureInfo.InvariantCulture) : 1;
        IReadOnlyList<string> script;
        if (building == "Playthrough")
        {
            // the playthrough's path; --original DIR: an earlier recording of it (its saved game and state trace) whose party and seed the world part takes
            var original = option("--original") is { } dir
                ? PlaythroughOriginal.Read(new WalkHost.GameFolderFiles(gamePath), File.ReadAllBytes(Path.Combine(dir, "saved", "game00.sav")),
                    File.ReadAllLines(Path.Combine(dir, "baseline-state-v3.tsv")),
                    WW.Runner.Replay.RecordedScreens.Load(name => File.Exists(Path.Combine(dir, name)) ? File.ReadAllLines(Path.Combine(dir, name)) : null))
                : null;
            var seed = option("--seed") is { } s ? uint.Parse(s, System.Globalization.CultureInfo.InvariantCulture) : PlaythroughSeed;
            var saveAt = option("--save-at-line") is { } at ? int.Parse(at, System.Globalization.CultureInfo.InvariantCulture) : (int?)null;
            var (lines, log) = PlaythroughCrawl.Write(new WalkHost.GameFolderFiles(gamePath), seed, original, saveAt);
            File.WriteAllLines(file + ".log", log);
            script = lines;
        }
        else
        {
            script = BuildingCrawl.ScriptFor(new WalkHost.GameFolderFiles(gamePath), building, roster, save, slot);
        }
        File.WriteAllLines(file, script);
        Console.WriteLine($"{script.Count(l => l.StartsWith("click", StringComparison.Ordinal))} clicks, "
            + $"{script.Where(l => l.StartsWith("wait", StringComparison.Ordinal)).Sum(l => int.Parse(l[5..], System.Globalization.CultureInfo.InvariantCulture)) / 1000} s of game time");
    }
}
