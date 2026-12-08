using WW.Launcher;
using WW.Runner.Menus;

namespace WW.Launcher.Tests;

// new: the settings, the probes and the context the launcher tests start from (a game folder is a set of file names, no disk)
internal static class Machines
{
    /// <summary>A game folder in the fake file system.</summary>
    public const string Game = @"C:\Games\Wizards and Warriors";

    /// <summary>The probes of a machine holding exactly these files and registry values.</summary>
    public static GameFolderProbes Machine(IEnumerable<string>? folders = null, IReadOnlyDictionary<string, string>? registry = null,
        IReadOnlyDictionary<string, string>? texts = null, IReadOnlyList<string>? drives = null)
    {
        var files = new HashSet<string>((folders ?? []).SelectMany(f => GameFolders.RequiredFiles.Select(r => Path.Combine(f, r))), StringComparer.OrdinalIgnoreCase);
        return new GameFolderProbes(files.Contains, (key, name) => registry?.GetValueOrDefault(key + "|" + name), p => texts?.GetValueOrDefault(p), drives ?? []);
    }

    /// <summary>A context over the settings, a machine holding the game in <see cref="Game"/>, and the folders found.</summary>
    public static LauncherContext Context(GameSettings? settings = null, IReadOnlyDictionary<string, string>? fixedRows = null, LauncherReason reason = LauncherReason.Asked,
        string? problem = null, IReadOnlyList<string>? found = null, string? gogGone = null)
    {
        found ??= [];
        var probes = Machine([Game, .. found]);
        return new LauncherContext(
            settings ?? new GameSettings(),
            fixedRows ?? new Dictionary<string, string>(),
            "0.9.0",
            reason,
            problem,
            folder => GameFolders.GameFolderIn(folder, probes),
            () => [.. found.Select(f => (f, "a test"))],
            @"X:\AppData\WizardsAndWarriorsEnhanced\settings.json",
            @"X:\AppData\WizardsAndWarriorsEnhanced\saves",
            GogListedGone: () => gogGone);
    }

    /// <summary>Settings naming a game folder.</summary>
    public static GameSettings WithGame(string folder = Game) => new() { Paths = new PathSettings { GameFolder = folder } };
}
