using System.Globalization;
using System.Text.Json;
using WW.Recording;
using WW.Runner.Menus;

namespace WW.Host.Common;

/// <summary>Where the settings are: the file written, the older file read once instead (or null), and a line for the player (or null).</summary>
// new: where the settings live (no original counterpart; the original keeps gameopt.dat in its own folder)
internal sealed record SettingsPlace(string Path, string? ReadFrom, string? Notice);

/// <summary>
/// The settings file: <see cref="GameSettings"/> as indented JSON, read at start and written when the settings menu applies. Where it is: <c>--settings
/// FILE</c>, else the environment variable <c>WW_SETTINGS</c>, else <c>settings.json</c> beside the program, with the saves beside it (<see cref="PlaceOf(Func{string, string?}, string?, string, string, Func{string, bool}, Func{string, bool})"/>).
/// A missing file gives the defaults; a value out of range is replaced by its default and reported. The menu layout file (<see cref="MenuLayout"/>) is read the same way.
/// </summary>
// new: replaces the original's gameopt.dat (ConfigOptions_Load_, ConfigOptions_Write_, config.c), which holds its option sets as raw bytes
// orig: ConfigOptions_Write_, ConfigGamma_Load_ (config.c); replaced, not ported: the graphics page's values are kept, not applied
internal static class SettingsFile
{
    private static JsonSerializerOptions Json => GameSettingsJson.Options;

    /// <summary>The settings file's place: the command line's, the environment's, or beside the program (<see cref="PlaceOf(Func{string, string?})"/>).</summary>
    public static string PathOf(Func<string, string?> option) => PlaceOf(option).Path;

    /// <summary>The settings file's name, beside the program or in the application data folder.</summary>
    public const string FileName = "settings.json";

    /// <summary>The folder name under the user's application data folder where an earlier start (or an unwritable program folder) keeps the settings.</summary>
    public const string AppDataName = "WizardsAndWarriorsEnhanced";

    /// <summary>Where the settings are for this machine: the program's folder, the user's application data folder, the real file system.</summary>
    public static SettingsPlace PlaceOf(Func<string, string?> option) =>
        PlaceOf(option, Environment.GetEnvironmentVariable("WW_SETTINGS"), AppContext.BaseDirectory,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppDataName), File.Exists, FolderWritable);

    /// <summary>
    /// The settings file's place. <c>--settings</c> and <c>WW_SETTINGS</c> win; else <c>settings.json</c> beside the program (the saves are beside it:
    /// copying the program's folder carries both). A file an earlier start left in the application data folder is read once when none is beside the program
    /// (<see cref="SettingsPlace.ReadFrom"/>) and the settings are then written beside it; a program folder that cannot be written (Program Files) keeps the
    /// settings and the saves in the application data folder, with a notice.
    /// </summary>
    // new: the original keeps its options in gameopt.dat in its own folder; this product keeps them beside the program, so the folder is the whole install
    public static SettingsPlace PlaceOf(Func<string, string?> option, string? environment, string programFolder, string appDataFolder,
        Func<string, bool> exists, Func<string, bool> writable)
    {
        if ((option("--settings") ?? environment) is { Length: > 0 } given)
        {
            return new SettingsPlace(given, null, null);
        }
        var beside = Path.Combine(programFolder, FileName);
        var legacy = Path.Combine(appDataFolder, FileName);
        if (exists(beside))
        {
            return new SettingsPlace(beside, null, null);
        }
        if (!writable(programFolder))
        {
            return new SettingsPlace(legacy, null, $"The program's folder cannot be written: settings and saves are in {appDataFolder}.");
        }
        return exists(legacy)
            ? new SettingsPlace(beside, legacy, $"Settings read once from {legacy}; from now on they are kept beside the program.")
            : new SettingsPlace(beside, null, null);
    }

    /// <summary>A folder where a file can be made (probed with a temporary file that is removed at once).</summary>
    public static bool FolderWritable(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            using var probe = new FileStream(Path.Combine(folder, $".write-test-{Environment.ProcessId}"), FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    /// <summary>Where the saves go when the settings name no folder: <c>saves</c> beside the settings file.</summary>
    public static string DefaultSaveFolder(string settingsPath) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsPath)) ?? ".", "saves");

    /// <summary>
    /// The settings in a file, validated (the defaults where it does not exist); the problems found are written to the console. A file that cannot be read (torn
    /// by a crash or a kill during an older write, or not JSON) is said, and its backup (<c>settings.json.bak</c>, the file before the last write) is read
    /// instead; without a readable backup, the defaults.
    /// </summary>
    public static GameSettings Read(string path)
    {
        if (!File.Exists(path))
        {
            return new GameSettings();
        }
        if (Parsed(path, out var problem) is { } read)
        {
            return Validated(read);
        }
        var backup = path + SafeFile.BackupSuffix;
        if (File.Exists(backup) && Parsed(backup, out _) is { } kept)
        {
            Console.WriteLine($"settings: {path} is not readable ({problem}); the backup {backup} is used");
            return Validated(kept);
        }
        Console.WriteLine($"settings: {path} is not readable ({problem}); the defaults are used");
        return new GameSettings();
    }

    // a settings file's contents, or null with the reason when it cannot be read or is not the settings' JSON (an empty or torn file)
    private static GameSettings? Parsed(string path, out string problem)
    {
        problem = "";
        try
        {
            return JsonSerializer.Deserialize<GameSettings>(File.ReadAllText(path), Json) ?? throw new JsonException("the file holds no settings");
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            problem = e.Message;
            return null;
        }
    }

    // the settings read, validated; the problems found written to the console
    private static GameSettings Validated(GameSettings read)
    {
        var valid = read.Validated(out var problems);
        foreach (var problem in problems)
        {
            Console.WriteLine($"settings: {problem}");
        }
        return valid;
    }

    /// <summary>
    /// Writes the settings to a file (its folder made if needed) safely: through a temporary file and a move (<see cref="SafeFile"/>), the file it replaces kept
    /// as <c>settings.json.bak</c> when it was readable (a torn file does not take the place of the last good backup).
    /// </summary>
    public static void Write(string path, GameSettings settings) =>
        SafeFile.Write(path, System.Text.Encoding.UTF8.GetBytes(ToJson(settings)), backup: true, keepOld: old => Parsed(old, out _) is not null);

    /// <summary>The settings as the file's text.</summary>
    public static string ToJson(GameSettings settings) => GameSettingsJson.ToJson(settings);

    /// <summary>The settings of a file's text, validated, with the problems found.</summary>
    public static GameSettings FromJson(string text, out IReadOnlyList<string> problems) => GameSettingsJson.FromJson(text, out problems);

    /// <summary>A menu layout file (the default layout where none is given).</summary>
    public static MenuLayout ReadLayout(string? path) =>
        path is null || !File.Exists(path) ? new MenuLayout() : JsonSerializer.Deserialize<MenuLayout>(File.ReadAllText(path), Json) ?? new MenuLayout();

    /// <summary>A menu layout as a file's text (to start a redesign from the default's numbers).</summary>
    public static string LayoutJson(MenuLayout layout) => JsonSerializer.Serialize(layout, Json);

    /// <summary>
    /// The settings with the command line's flags laid over: <c>--size WxH</c>, <c>--fullscreen</c>, <c>--vsync on|off</c>, <c>--msaa N</c>, <c>--gpu-driver D</c>,
    /// <c>--renderer gpu|cpu</c>, <c>--gamma G</c>, <c>--ui-scale S</c>, <c>--text hd|hdOriginal|original</c>, <c>--camera party|overhead|behind</c>, <c>--debug-views on|off</c>, <c>--game DIR</c>, <c>--saves DIR</c>, <c>--new-game FILE</c>. Flags win over
    /// the file, for tests and scripts.
    /// </summary>
    public static GameSettings WithFlags(GameSettings s, Func<string, string?> option, IReadOnlyList<string> arguments)
    {
        var display = s.Display;
        if (option("--size") is { } size && size.Split('x') is [var w, var h] && int.TryParse(w, out var width) && int.TryParse(h, out var height))
        {
            display = display with { Width = width, Height = height };
        }
        display = display with
        {
            Fullscreen = display.Fullscreen || arguments.Contains("--fullscreen"),
            Vsync = option("--vsync") is { } vsync ? vsync != "off" : display.Vsync,
            Msaa = int.TryParse(option("--msaa"), out var msaa) ? msaa : display.Msaa,
            GpuDriver = option("--gpu-driver") ?? display.GpuDriver,
            Renderer = option("--renderer") ?? display.Renderer,
            Gamma = float.TryParse(option("--gamma"), NumberStyles.Float, CultureInfo.InvariantCulture, out var gamma) ? gamma : display.Gamma,
            UiScaling = option("--ui-scale") ?? display.UiScaling,
            Text = option("--text") ?? display.Text,
        };
        return s with
        {
            Display = display,
            Camera = s.Camera with
            {
                StartView = option("--camera") ?? s.Camera.StartView,
                DebugViews = option("--debug-views") is { } debug ? debug != "off" : s.Camera.DebugViews,
            },
            Paths = s.Paths with
            {
                GameFolder = option("--game") ?? s.Paths.GameFolder,
                SaveFolder = option("--saves") ?? s.Paths.SaveFolder,
                NewGameSave = option("--new-game") ?? s.Paths.NewGameSave,
            },
        };
    }
}
