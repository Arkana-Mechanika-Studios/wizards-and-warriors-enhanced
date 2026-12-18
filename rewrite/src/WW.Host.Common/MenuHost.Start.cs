using System.Diagnostics;
using System.Globalization;
using WW.Launcher;
using WW.Runner;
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

    /// <summary>
    /// What the launcher says after a crash: the error, and where to go from here (the link below it makes the problem report); after a hang (<see cref="IsHang"/>)
    /// plainly that the game got stuck in a turn and was stopped, and that Play starts the program afresh.
    /// </summary>
    internal static string CrashProblem(Exception e) => IsHang(e)
        ? MenuTexts.English.Of(LauncherTexts.ProblemSection + "hang", GameRunner.DefaultHostTimeout.TotalSeconds.ToString(CultureInfo.InvariantCulture))
        : MenuTexts.English.Of(LauncherTexts.ProblemSection + "crash", e.GetType().Name, e.Message);

    /// <summary>
    /// The game stopped finishing its frames (<see cref="GameRunner.Advance"/>'s time limit): its thread cannot be stopped and still runs, so this process starts no
    /// other game; the launcher shows once, and Play starts the program again as a new process (<see cref="Afresh"/>).
    /// </summary>
    internal static bool IsHang(Exception e) => e is TimeoutException;

    /// <summary>
    /// The program started again as a new process with the same arguments, after a hang: <paramref name="processPath"/> is this process's program, and where
    /// that is the <c>dotnet</c> host, <paramref name="entryAssembly"/> comes first; the launcher's <c>--setup</c> is left out (the launcher was just shown).
    /// </summary>
    internal static ProcessStartInfo Afresh(string processPath, string? entryAssembly, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(processPath) { UseShellExecute = false, WorkingDirectory = Environment.CurrentDirectory };
        if (entryAssembly is not null && Path.GetFileNameWithoutExtension(processPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            start.ArgumentList.Add(entryAssembly);
        }
        foreach (var argument in arguments.Where(a => a != "--setup"))
        {
            start.ArgumentList.Add(argument);
        }
        return start;
    }

    // after a hang the launcher was shown once: Play starts the program afresh (a new process: no game thread spinning in it), and this one ends
    private static void StartAfresh(string[] arguments)
    {
        try
        {
            // the entry assembly's file by the program's folder and its name (Assembly.Location is empty in the single-file release; only the dotnet host needs it)
            var entry = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name is { } name ? Path.Combine(AppContext.BaseDirectory, name + ".dll") : null;
            using var started = Environment.ProcessPath is { } program ? Process.Start(Afresh(program, entry, arguments)) : null;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            Console.Error.WriteLine("launcher: the program could not be started again after the hang: " + e.Message);
        }
    }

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
        var hung = false;                                           // a game hung in this process: its thread still runs, so no other starts here
        // the launcher shows first when it is needed (LauncherHost); a game that cannot start brings it back with the reason, up to three times
        for (var attempt = 0; ; attempt++)
        {
            // one backend for this attempt: the launcher's window, then the host's (which disposes it)
            using var backend = newBackend();
            var settings = LauncherHost.Prepare(path, SettingsFile.Read(path), option, arguments, problem, place.Notice,
                () => backend.OpenLauncher(ProductVersion.Name), backend.ShiftHeld);
            if (settings is null)
            {
                return;
            }
            if (hung)
            {
                StartAfresh(arguments);
                return;
            }
            var layout = SettingsFile.ReadLayout(option("--menu-layout"));
            if (RanATool(backend, settings, layout, path, option, arguments))
            {
                return;
            }
            LogPacks(attempt == 0 && log is not null, path, settings.Packs);
            MenuHost host;
            try
            {
                host = new MenuHost(backend, settings, path, (settings.Display.Width, settings.Display.Height), endWithWalk: false, layout, option("--menu-keys"), option("--skin"),
                    plainMenus: arguments.Contains("--plain-menus"), clickScript: option("--menu-clicks"),
                    playthrough: arguments.Contains("--playthrough") ? int.TryParse(option("--playthrough-members"), out var members) ? members : 6 : 0,
                    languagePack: option("--language-pack"), packsFolder: option("--packs"), multiplayerMenu: arguments.Contains("--mp-menu"))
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
                hung = IsHang(e);
            }
        }
    }

    // the tools' runs instead of a game: true when one ran
    private static bool RanATool(IHostBackend backend, GameSettings settings, MenuLayout layout, string path, Func<string, string?> option, string[] arguments)
    {
        // --profile-tour N: the tour's screens shown in a window N frames each and timed (TourProfile; --profile-csv FILE every frame; --only NAME,... those stops)
        if (int.TryParse(option("--profile-tour"), out var framesEach))
        {
            backend.ProfileTour(settings, layout, option("--skin"), option("--save"), option("--tour")?.Split(',') ?? [], framesEach, option("--profile-csv"),
                option("--only")?.Split(',') ?? []);
            return true;
        }
        if (option("--menu-pictures") is { } folder)
        {
            // the settings' look mods drawn too (from --packs DIR when named), so the pictures show what the player sees (v14c)
            var files = Packs.ModPacks.LookFiles(new DirectoryGameFiles(settings.Paths.GameFolder), settings.Packs, path, option("--packs"),
                Directory.Exists(settings.Paths.GameFolder));
            // and the settings' language pack (--language-pack wins), our words in it over the player's translation, as the menus show them (v14e)
            var language = Languages.LanguageChoice.Load(option("--language-pack") ?? settings.Packs.Language, path, files, Console.WriteLine);
            var translation = Ui.Translation.Read(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)) ?? "", Ui.Translation.FileName), Console.WriteLine).Texts;
            backend.TourPictures(settings, files, layout, folder, option("--skin"), option("--save"), option("--tour")?.Split(',') ?? [], gpu: arguments.Contains("--gpu-pictures"),
                language is null ? null : new TourWords(language, translation.Over(language.OwnWords, language.Said, language.Ours)));
            return true;
        }
        // --launcher-pictures DIR [--launcher-size WIDTHxHEIGHT]: the launcher's pages drawn to PNG files (1280x720 unless sized), without a window
        if (option("--launcher-pictures") is not { } launcherFolder)
        {
            return false;
        }
        var size = option("--launcher-size")?.Split('x').Select(int.Parse).ToArray() is { Length: 2 } given ? given : [LauncherPictures.Width, LauncherPictures.Height];
        foreach (var file in LauncherPictures.Draw(launcherFolder, settings, path, LauncherHost.Probes, size[0], size[1]))
        {
            Console.WriteLine($"launcher -> {file}");
        }
        return true;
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
