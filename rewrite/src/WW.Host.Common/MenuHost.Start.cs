using WW.Launcher;
using WW.Runner.Menus;
namespace WW.Host.Common;

// new: the program's start without a scene: the launcher when it is needed, then the menus (the host's own start-up; the original's WinMain opens its window at once)
internal sealed partial class MenuHost
{
    /// <summary>
    /// A settings file read once from the older place is written beside the program at once; a first start where no launcher will show (a video driver that
    /// shows nothing, <c>--no-launcher</c>) writes the defaults there, so the file exists to edit. Not for <c>--settings</c>, <c>WW_SETTINGS</c> or the
    /// scripted runs.
    /// </summary>
    private static void WriteFirstSettings(SettingsPlace place, Func<string, string?> option, string[] arguments)
    {
        try
        {
            if (place.ReadFrom is { } older)
            {
                SettingsFile.Write(place.Path, SettingsFile.Read(older));
                Console.WriteLine($"settings: read from {older} and saved to {place.Path}");
                return;
            }
            var own = option("--settings") is not null || Environment.GetEnvironmentVariable("WW_SETTINGS") is { Length: > 0 };
            if (!own && place.Notice is null && !File.Exists(place.Path) && LauncherHost.NoLauncher(option, arguments) && !LauncherHost.IsScripted(option, arguments))
            {
                SettingsFile.Write(place.Path, new GameSettings());
                Console.WriteLine($"settings: first start, the defaults are saved to {place.Path}");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"settings: {place.Path} could not be written ({e.Message})");
        }
    }

    /// <summary>The packs installed and what the settings choose among them, in the run's log, when it is to be logged.</summary>
    private static void LogPacks(bool logged, string settingsPath, Runner.Menus.PackSettings chosen)
    {
        if (!logged)
        {
            return;
        }
        var catalog = Packs.PackCatalog.Find(Packs.PackCatalog.Roots(AppContext.BaseDirectory, settingsPath), ProductVersion.Text);
        var problems = new List<string>();
        _ = catalog.Language(chosen.Language, out var language);
        _ = Packs.ModPacks.Shelf(catalog).Choose(chosen.Mods, problems, problems);
        foreach (var line in catalog.Lines().Concat(new[] { language }.OfType<string>().Concat(problems).Select(p => "packs: " + p)))
        {
            Console.WriteLine(line);
        }
    }

    /// <summary>What the launcher says after a crash: the error, and where to go from here (the link below it makes the problem report).</summary>
    internal static string CrashProblem(Exception e) =>
        MenuTexts.English.Of(LauncherTexts.ProblemSection + "crash", e.GetType().Name, e.Message);

    // the host's run; an exception keeps the session's recording beside the logs before the host closes (the report after a crash packs it)
    private static void RunKeepingItsRecordingOnACrash(MenuHost host)
    {
        try
        {
            host.Run();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            host.KeepCrashRecording();
            throw;
        }
    }

    /// <summary>
    /// The program without a scene, a walk or the prototype: the original's front end (our plain menus with <c>--plain-menus</c>), over the settings file
    /// (<see cref="SettingsFile.PathOf"/>) with the flags laid over.
    /// <c>--menu-pictures DIR</c> instead draws each menu into a PNG file of that folder, without a window.
    /// </summary>
    public static void Start(Func<IHostBackend> newBackend, Func<string, string?> option, string[] arguments)
    {
        var place = SettingsFile.PlaceOf(option);
        var path = place.Path;
        // the run's log beside the settings (not for the scripted and picture runs of the tests and tools)
        using var log = LauncherHost.IsScripted(option, arguments) ? null : RunLog.Start(RunLog.FolderBeside(path), ProductVersion.Line + " (commit " + ProductVersion.Commit + ")");
        WriteFirstSettings(place, option, arguments);
        string? problem = null;
        // the launcher shows first when it is needed (LauncherHost); a game that cannot start brings it back with the reason, up to three times
        for (var attempt = 0; ; attempt++)
        {
            // one backend for this attempt: the launcher's window, then the host's (which disposes it)
            using var backend = newBackend();
            var settings = LauncherHost.Prepare(path, SettingsFile.Read(path), option, arguments, problem, place.Notice,
                () => backend.OpenLauncher("Wizards & Warriors Enhanced"), backend.ShiftHeld);
            if (settings is null)
            {
                return;
            }
            var layout = SettingsFile.ReadLayout(option("--menu-layout"));
            // --profile-tour N: the tour's screens shown in a window N frames each and timed (TourProfile; --profile-csv FILE every frame; --only NAME,... those stops)
            if (int.TryParse(option("--profile-tour"), out var framesEach))
            {
                backend.ProfileTour(settings, layout, option("--skin"), option("--save"), option("--tour")?.Split(',') ?? [], framesEach, option("--profile-csv"),
                    option("--only")?.Split(',') ?? []);
                return;
            }
            if (option("--menu-pictures") is { } folder)
            {
                backend.TourPictures(settings, layout, folder, option("--skin"), option("--save"), option("--tour")?.Split(',') ?? [], gpu: arguments.Contains("--gpu-pictures"));
                return;
            }
            // --launcher-pictures DIR [--launcher-size WIDTHxHEIGHT]: the launcher's pages drawn to PNG files (1280x720 unless sized), without a window
            if (option("--launcher-pictures") is { } launcherFolder)
            {
                var size = option("--launcher-size")?.Split('x').Select(int.Parse).ToArray() is { Length: 2 } given ? given : [LauncherPictures.Width, LauncherPictures.Height];
                foreach (var file in LauncherPictures.Draw(launcherFolder, settings, path, LauncherHost.Probes, size[0], size[1]))
                {
                    Console.WriteLine($"launcher -> {file}");
                }
                return;
            }
            LogPacks(attempt == 0 && log is not null, path, settings.Packs);
            MenuHost host;
            try
            {
                host = new MenuHost(backend, settings, path, (settings.Display.Width, settings.Display.Height), endWithWalk: false, layout, option("--menu-keys"), option("--skin"),
                    plainMenus: arguments.Contains("--plain-menus"), clickScript: option("--menu-clicks"),
                    playthrough: arguments.Contains("--playthrough") ? int.TryParse(option("--playthrough-members"), out var members) ? members : 6 : 0,
                    languagePack: option("--language-pack"))
                {
                    Times = arguments.Contains("--profile") ? new FrameTimes() : null,
                    ReportAt = option("--report-at") is { } at && uint.TryParse(at.TrimStart('t'), out var reportAt) ? (reportAt, at.StartsWith('t')) : null,
                    MarkAt = ParseMarkAt(option("--mark-at")),
                    MarkPictureFolder = option("--mark-pictures"),
                    MaxTurns = long.TryParse(option("--frames"), out var turns) ? turns : long.MaxValue,
                    UntranslatedLog = log?.UntranslatedPath,
                };
            }
            catch (Exception e) when (attempt < 3 && !LauncherHost.NoLauncher(option, arguments) && e is InvalidOperationException or IOException)
            {
                problem = MenuTexts.English.Of(LauncherTexts.ProblemSection + "cannotStart", MenuTexts.English.Why(e));
                continue;
            }
            try
            {
                using (host)
                {
                    RunKeepingItsRecordingOnACrash(host);
                }
                return;
            }
            catch (Exception e) when (attempt < 3 && !LauncherHost.NoLauncher(option, arguments) && e is not OutOfMemoryException)
            {
                // a crash: the log has the exception; the launcher comes back with the reason, and its link makes the problem report
                log?.Crash(e);
                problem = CrashProblem(e);
            }
        }
    }

    // --mark-at FRAME:X,Y:NOTE, or tTURN:X,Y:NOTE outside the walk (the note may hold colons)
    private static (uint Frame, int X, int Y, string Note, bool Turns)? ParseMarkAt(string? text)
    {
        var parts = text?.Split(':', 3);
        var turns = parts is { Length: 3 } && parts[0].StartsWith('t');
        return parts is { Length: 3 } && uint.TryParse(turns ? parts[0][1..] : parts[0], out var frame) && parts[1].Split(',') is [var x, var y] && int.TryParse(x, out var px) && int.TryParse(y, out var py)
            ? (frame, px, py, parts[2], turns) : null;
    }
}
