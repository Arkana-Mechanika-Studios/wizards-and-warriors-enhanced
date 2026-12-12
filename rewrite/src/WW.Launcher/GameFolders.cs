using System.Text.RegularExpressions;
using WW.Runner.Menus;

namespace WW.Launcher;

// new: the game-folder check and search, after Darklands Restoration's GameFolderSearch.cs (the user's own code, GPL-3): rewrite/PROVENANCE.md
/// <summary>
/// What a folder must hold to be a copy of Wizards &amp; Warriors, and where to look for one when nothing names it: the program's own folder, the
/// one above it and the folders directly inside it (<see cref="OwnFolders"/> passed over), GOG's registration, the Steam libraries, the default GOG and Steam folders. No disk is scanned. GOG keeps the game in the folder it
/// installs; Steam in <c>steamapps\common\Wizards and Warriors</c>; a folder counts when it, or its <c>Wizards and Warriors</c> subfolder, is the game folder.
/// On Linux (<see cref="GameFolderProbes.Linux"/>) the places are those of a Windows game run there: Heroic's GOG list and folders, Lutris' and the
/// usual Wine prefixes (<see cref="LinuxCandidates"/>).
/// All reading goes through <see cref="GameFolderProbes"/>, so the search is tested without a disk or a registry.
/// </summary>
public static partial class GameFolders
{
    /// <summary>GOG's product id of Wizards &amp; Warriors (its goggame-*.info and its registry key).</summary>
    public const string GogId = "1266995554";

    /// <summary>The folder name GOG and Steam give the game.</summary>
    public const string FolderName = "Wizards and Warriors";

    /// <summary>
    /// The files that make a folder a game folder: the executable the product supports (it is looked for, never run) and the data files the readers
    /// open (WW.Runner.Assets: the archive, the item, monster, NPC, treasure, text and world tables).
    /// </summary>
    public static IReadOnlyList<string> RequiredFiles { get; } =
        ["deep6.exe", "D6ARCHIV.DAT", "D6ITEM.DAT", "D6MONS.DAT", "D6NPC.DAT", "D6STRING.DAT", "D6TREAS.DAT", "D6WORLD.DAT"];

    /// <summary>The required files a folder lacks (all of them when the folder does not exist).</summary>
    public static IReadOnlyList<string> Missing(string folder, GameFolderProbes probes) =>
        [.. RequiredFiles.Where(f => !probes.FileExists(Path.Combine(folder, f)))];

    /// <summary>The folder holds the game.</summary>
    public static bool IsGameFolder(string folder, GameFolderProbes probes) => Missing(folder, probes).Count == 0;

    /// <summary>The folder itself, or its <c>Wizards and Warriors</c> subfolder, when either is the game folder; else null.</summary>
    public static string? GameFolderIn(string? folder, GameFolderProbes probes)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return null;
        }
        if (IsGameFolder(folder, probes))
        {
            return folder;
        }
        var sub = Path.Combine(folder, FolderName);
        return IsGameFolder(sub, probes) ? sub : null;
    }

    /// <summary>
    /// The folder is the game folder or lies inside it. The product never writes into the player's game folder, so a saves folder there is refused
    /// (compared as full paths, case ignored on every system: a false refusal costs nothing, a false acceptance would write into the install). The comparison is of
    /// the names: a junction or symbolic link inside the saves folder that points into the install is not caught.
    /// </summary>
    public static bool IsInside(string folder, string gameFolder)
    {
        var inner = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var outer = Path.GetFullPath(gameFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return inner.Equals(outer, StringComparison.OrdinalIgnoreCase)
            || inner.StartsWith(outer + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || inner.StartsWith(outer + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The name of the original's own saves folder, inside the game folder (<c>save\gameNN.sav</c>).</summary>
    // orig: Load_GameData_, SaveCurrentGame_ (sr_game.c): "save\game%02d.sav"
    public const string OriginalSavesName = "save";

    /// <summary>The original's saves folder in a game folder: the one place in the game folder the product may write, and only its saves there.</summary>
    public static string OriginalSaves(string gameFolder) => Path.Combine(gameFolder, OriginalSavesName);

    /// <summary>
    /// The saves folder is refused: it lies in the game folder (<see cref="IsInside"/>) and is not exactly the original's saves folder
    /// (<see cref="OriginalSaves"/>), the one place the product writes there.
    /// </summary>
    public static bool IsRefused(string folder, string gameFolder) =>
        IsInside(folder, gameFolder) && !SameFolder(folder, OriginalSaves(gameFolder));

    private static bool SameFolder(string a, string b) =>
        Path.GetFullPath(a).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Equals(Path.GetFullPath(b).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The folder GOG's registration lists the game at when neither it nor its <c>Wizards and Warriors</c> subfolder holds the game (the player moved or deleted the
    /// install: the registry keeps the old place); null when GOG lists nothing or lists a folder that holds the game.
    /// </summary>
    public static string? GogListedGone(GameFolderProbes probes) =>
        GogRegistrations(probes).FirstOrDefault(folder => !string.IsNullOrWhiteSpace(folder) && SafeGameFolderIn(folder, probes) is null);

    // the folders GOG's registration lists (the 64-bit key's, then the 32-bit key's)
    private static IEnumerable<string> GogRegistrations(GameFolderProbes probes) =>
        new[] { @"SOFTWARE\WOW6432Node\GOG.com\Games\" + GogId, @"SOFTWARE\GOG.com\Games\" + GogId }.Select(key => probes.RegistryValue(key, "path")).OfType<string>();

    /// <summary>Every candidate that holds the game, with where it was found, each folder once.</summary>
    public static IReadOnlyList<(string Folder, string Source)> Found(string programFolder, GameFolderProbes probes) =>
    [
        .. Candidates(programFolder, probes)
            .Select(c => (Folder: SafeGameFolderIn(c.Folder, probes), c.Source))
            .Where(c => c.Folder is not null)
            .Select(c => (c.Folder!, c.Source))
            .DistinctBy(c => Path.GetFullPath(c.Item1).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparer.OrdinalIgnoreCase),
    ];

    // an unreadable or malformed candidate is skipped
    private static string? SafeGameFolderIn(string folder, GameFolderProbes probes)
    {
        try
        {
            return GameFolderIn(folder, probes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>The program's own folders beside it, never a game folder: they are passed over when the folders inside the program's are looked in.</summary>
    public static IReadOnlyList<string> OwnFolders { get; } = ["packs", "saves", "logs", "reports", "docs", "Workshop"];

    /// <summary>The places to look, in order.</summary>
    public static IEnumerable<(string Folder, string Source)> Candidates(string programFolder, GameFolderProbes probes)
    {
        yield return (programFolder, LauncherTexts.Source("programFolder"));
        if (Directory.GetParent(Path.TrimEndingDirectorySeparator(programFolder)) is { } parent)
        {
            yield return (parent.FullName, LauncherTexts.Source("aboveProgram"));
        }
        // the folders directly inside the program's (a game copied into game\ beside it), by name; one level, our own passed over
        var inside = probes.SubFolders?.Invoke(programFolder) ?? [];
        foreach (var folder in inside.Where(f => !OwnFolders.Contains(Path.GetFileName(Path.TrimEndingDirectorySeparator(f)), StringComparer.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase))
        {
            yield return (folder, LauncherTexts.Source("insideProgram"));
        }
        if (probes.Linux is { } linux)
        {
            foreach (var place in LinuxCandidates(linux, probes.ReadText))
            {
                yield return place;
            }
            yield break;
        }
        foreach (var path in GogRegistrations(probes))
        {
            yield return (path, LauncherTexts.Source("gogRegistration"));
        }
        foreach (var library in SteamLibraryFolders(probes))
        {
            yield return (Path.Combine(library, "steamapps", "common", FolderName), LauncherTexts.Source("steamLibrary"));
        }
        yield return (@"C:\GOG Games\" + FolderName, LauncherTexts.Source("gogDefault"));
        yield return (@"C:\Program Files (x86)\GOG Galaxy\Games\" + FolderName, LauncherTexts.Source("gogDefault"));
        yield return (@"C:\Program Files (x86)\Steam\steamapps\common\" + FolderName, LauncherTexts.Source("steamDefault"));
        foreach (var drive in probes.FixedDrives)
        {
            yield return (Path.Combine(drive, FolderName), LauncherTexts.Source("usual"));
            yield return (Path.Combine(drive, "Games", FolderName), LauncherTexts.Source("usual"));
            yield return (Path.Combine(drive, "GOG Games", FolderName), LauncherTexts.Source("usual"));
        }
    }

    // Steam's own folder, then the libraries its libraryfolders.vdf lists
    private static IEnumerable<string> SteamLibraryFolders(GameFolderProbes probes)
    {
        var steam = probes.RegistryValue(@"Software\Valve\Steam", "SteamPath") ?? probes.RegistryValue(@"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
        if (steam is null)
        {
            return [];
        }
        var libraries = new List<string> { steam };
        if (probes.ReadText(Path.Combine(steam, "steamapps", "libraryfolders.vdf")) is { } vdf)
        {
            libraries.AddRange(SteamLibraries(vdf));
        }
        return libraries.Distinct(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The library folders listed in Steam's libraryfolders.vdf ("path" entries, backslashes doubled).</summary>
    public static IEnumerable<string> SteamLibraries(string vdf) =>
        SteamPath().Matches(vdf).Select(m => m.Groups[1].Value.Replace(@"\\", @"\"));

    [GeneratedRegex(@"""path""\s+""([^""]+)""")]
    private static partial Regex SteamPath();
}

// new: the reading the search needs, passed in so the launcher project does no I/O of its own (after Darklands Restoration's GameFolderSearch, which read directly)
/// <summary>What the game-folder search reads from the machine.</summary>
/// <param name="FileExists">Whether a file exists.</param>
/// <param name="RegistryValue">A value of the machine's or the user's registry (a key path, a value name) → its text, or null (always null where there is no registry).</param>
/// <param name="ReadText">A file's text, or null when it cannot be read.</param>
/// <param name="FixedDrives">The roots of the fixed drives (<c>C:\</c>).</param>
/// <param name="Linux">The places a Linux system has instead of a registry and drives (null on Windows: <see cref="GameFolders.Candidates"/> looks there).</param>
/// <param name="SubFolders">The folders inside a folder (none when it does not exist or cannot be read); null: the folders inside the program's are not looked in.</param>
public sealed record GameFolderProbes(
    Func<string, bool> FileExists,
    Func<string, string, string?> RegistryValue,
    Func<string, string?> ReadText,
    IReadOnlyList<string> FixedDrives,
    LinuxPlaces? Linux = null,
    Func<string, IReadOnlyList<string>>? SubFolders = null);

// new: what the Linux search reads, after Darklands Restoration's GameFolderSearch.Linux.cs (which read the disk directly)
/// <summary>What the game-folder search reads on Linux.</summary>
/// <param name="Home">The user's home folder.</param>
/// <param name="Environment">An environment variable's value, or null (XDG_DATA_HOME, XDG_CONFIG_HOME, WINEPREFIX).</param>
/// <param name="SubFolders">The folders inside a folder (none when it does not exist or cannot be read).</param>
/// <param name="MountRoots">The folders external disks appear under (<c>/run/media</c>, <c>/media</c>, <c>/mnt</c>).</param>
public sealed record LinuxPlaces(string Home, Func<string, string?> Environment, Func<string, IReadOnlyList<string>> SubFolders, IReadOnlyList<string> MountRoots);
