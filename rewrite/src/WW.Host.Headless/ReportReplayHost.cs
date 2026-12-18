using WW.Recording;
using WW.Recording.Marks;

namespace WW.Host.Headless;

/// <summary>
/// The headless host's replay of a problem report's input recording: the recorded walks are played again frame by frame
/// and the outputs' hashes are compared at the recorded checkpoints. Exit code 0: every checkpoint held, or the game failed where it failed; 3: it differs, or the
/// recording is refused.
/// </summary>
// new: not in the original; after Darklands Restoration's headless replay of a report (the user's own code, GPL-3): rewrite/PROVENANCE.md
internal static class ReportReplayHost
{
    /// <summary>
    /// Plays <c>--replay-report FILE --game DIR [--any-build] [--packs DIR] [--any-packs] [--mods ID,...] [--mark N]</c>; the FILE is a <c>recording.wwrec</c> or a
    /// report zip holding one. <c>--packs DIR</c> (folders holding packs as the game's <c>packs/</c>, joined by the system's path separator) installs the mods
    /// the recording played (<see cref="WW.Host.Common.Packs.PackRecords"/>); <c>--mods</c> names them for a recording made before 1.1.1. With <c>--mark N</c>
    /// it plays to the frame of glitch mark N, checks that the game is the marked one and says what the player wrote and what the mark found under its points
    /// (the SDL host draws it).
    /// </summary>
    public static int Run(Func<string, string?> option, string version, string commit)
    {
        var file = option("--replay-report") ?? throw new ArgumentException("--replay-report FILE is required");
        var game = option("--game") ?? throw new ArgumentException("--game DIR is required");
        var report = ReportFile.Read(file);
        var recording = report.Recording;
        // a recording is played only by the build that made it (a build with no commit stamp, "unknown", is taken for any)
        var header = recording.Header;
        var sameBuild = header.Program == version && (header.Commit == commit || header.Commit == "unknown" || commit == "unknown");
        if (!sameBuild && !Environment.GetCommandLineArgs().Contains("--any-build"))
        {
            Console.WriteLine($"replay refused: the recording was made by {header.Program} ({header.Commit}); this is {version} ({commit}); --any-build plays it anyway");
            return 3;
        }
        var arguments = Environment.GetCommandLineArgs();
        var replayFiles = WW.Host.Common.Packs.PackRecords.ForReplay(header, new WW.Host.Common.DirectoryGameFiles(game),
            option("--packs")?.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries) ?? [], option("--mods")?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [],
            arguments.Contains("--any-packs"));
        foreach (var line in replayFiles.Lines)
        {
            Console.WriteLine(line);
        }
        if (replayFiles.Refusal is { } refusal)
        {
            Console.WriteLine(refusal);
            return 3;
        }
        var files = replayFiles.Files;
        if (option("--mark") is { } markNumber)
        {
            using var reached = MarkReplay.Run(recording, report.Marks, files, int.Parse(markNumber, System.Globalization.CultureInfo.InvariantCulture));
            Console.WriteLine(reached.Message);
            Console.WriteLine($"note: {reached.Mark.Note}; camera: {reached.Mark.Camera}");
            foreach (var spot in reached.Mark.Spots)
            {
                Console.WriteLine($"spot at screen {spot.ScreenX},{spot.ScreenY}: " + string.Join(" | ", spot.Facts.Lines()));
            }
            return reached.SameGame ? 0 : 3;
        }
        // --check-creatures: every scene is checked, each creature drawn once with its current kind's model (issue #4)
        var checks = Environment.GetCommandLineArgs().Contains("--check-creatures") ? new List<string>() : null;
        var result = ReportReplay.Run(recording, files, checks);
        Console.WriteLine($"report replay: {result.Walks} walk(s), {result.Frames} frames; {result.Message}");
        if (checks is not null)
        {
            Console.WriteLine($"creature draws checked: {checks.Count} problems");
            foreach (var problem in checks.Take(200))
            {
                Console.WriteLine($"  {problem}");
            }
        }
        if (result.Failure.Length > 0)
        {
            Console.WriteLine(result.Failure);
        }
        Console.WriteLine(result.Same ? "replay: same" : "replay: different");
        return result.Same ? 0 : 3;
    }
}
