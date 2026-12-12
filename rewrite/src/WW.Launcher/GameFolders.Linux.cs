using System.Text.Json;
using WW.Runner.Menus;

namespace WW.Launcher;

// new: the Linux half of the game-folder search, after Darklands Restoration's GameFolderSearch.Linux.cs (the user's own code, GPL-3): rewrite/PROVENANCE.md
public static partial class GameFolders
{
    /// <summary>
    /// Where a Windows installation of the game lies inside a Wine prefix's <c>drive_c</c>: GOG's installer's default, GOG Galaxy's, and the usual folders
    /// (each is also tried with its <c>Wizards and Warriors</c> subfolder by <see cref="GameFolderIn"/>).
    /// </summary>
    private static IReadOnlyList<string> WineInstallFolders { get; } =
    [
        "GOG Games/" + FolderName,
        "Program Files (x86)/GOG Galaxy/Games/" + FolderName,
        "Program Files/GOG Galaxy/Games/" + FolderName,
        "Games/" + FolderName,
        FolderName,
    ];

    /// <summary>
    /// The places to look on Linux, in order (lazily); folders that do not exist cost nothing but a check. The game is sold by GOG for Windows only (not
    /// on Steam), so on Linux it is a GOG install run through Wine: Heroic's list of installed GOG games (it names the folder exactly), Heroic's and
    /// Lutris' usual folders, then Wine prefixes: <c>WINEPREFIX</c>, <c>~/.wine</c>, the prefixes of Lutris (<c>~/Games/*</c>), Heroic, Bottles, and
    /// Steam's Proton prefixes (a GOG copy added to Steam as a non-Steam game, the Steam Deck's way); last the usual folders of a copy kept by hand,
    /// and of external disks (the Deck's SD card). No disk is scanned beyond listing these known folders.
    /// <paramref name="readText"/> reads a file (Heroic's list), null when it cannot.
    /// </summary>
    public static IEnumerable<(string Folder, string Source)> LinuxCandidates(LinuxPlaces places, Func<string, string?> readText)
    {
        var home = places.Home;
        var data = Given(places.Environment("XDG_DATA_HOME")) ?? Path.Combine(home, ".local", "share");
        var config = Given(places.Environment("XDG_CONFIG_HOME")) ?? Path.Combine(home, ".config");
        var flatpak = Path.Combine(home, ".var", "app");
        var volumes = places.MountRoots.SelectMany(m => places.SubFolders(m).SelectMany(v => places.SubFolders(v).Prepend(v))).Distinct().ToList();

        // GOG through Heroic: its list of installed games names the folder exactly (native and Flatpak Heroic)
        foreach (var installed in new[]
        {
            Path.Combine(config, "heroic", "gog_store", "installed.json"),
            Path.Combine(flatpak, "com.heroicgameslauncher.hgl", "config", "heroic", "gog_store", "installed.json"),
        })
        {
            if (readText(installed) is { } text && HeroicInstallPath(text, GogId) is { } path)
            {
                yield return (path, LauncherTexts.Source("heroic"));
            }
        }
        foreach (var usual in new[]
        {
            Path.Combine(home, "Games", "Heroic", FolderName),
            Path.Combine(home, "GOG Games", FolderName),
            Path.Combine(home, "Games", FolderName),
            Path.Combine(home, "Games", "GOG", FolderName),
        })
        {
            yield return (usual, LauncherTexts.Source("linuxUsual"));
        }

        // Wine prefixes: the named one, the default one, then the managers' folders (each child holding a drive_c is a prefix)
        var prefixes = new List<string>();
        if (Given(places.Environment("WINEPREFIX")) is { } named)
        {
            prefixes.Add(named);
        }
        prefixes.Add(Path.Combine(home, ".wine"));
        foreach (var parent in new[]
        {
            Path.Combine(home, "Games"),                                            // Lutris: ~/Games/<game>/drive_c
            Path.Combine(home, "Games", "Heroic", "Prefixes"),
            Path.Combine(home, "Games", "Heroic", "Prefixes", "default"),
            Path.Combine(data, "lutris", "runners", "wine", "prefixes"),
            Path.Combine(data, "bottles", "bottles"),
            Path.Combine(flatpak, "com.usebottles.bottles", "data", "bottles", "bottles"),
        })
        {
            prefixes.AddRange(places.SubFolders(parent));
        }
        foreach (var steam in SteamRootsOnLinux(home, data, flatpak).Concat(volumes))
        {
            // Proton keeps one prefix per Steam app (a non-Steam game added to Steam too), the Windows installation inside pfx
            prefixes.AddRange(places.SubFolders(Path.Combine(steam, "steamapps", "compatdata")).Select(p => Path.Combine(p, "pfx")));
        }
        foreach (var prefix in prefixes.Distinct(StringComparer.Ordinal))
        {
            var driveC = Path.Combine(prefix, "drive_c");
            foreach (var inside in WineInstallFolders)
            {
                yield return (Path.Combine(driveC, inside.Replace('/', Path.DirectorySeparatorChar)), LauncherTexts.Source("winePrefix", prefix));
            }
        }

        // the usual folders of a copy kept by hand, and of external disks
        foreach (var usual in new[] { Path.Combine(home, FolderName), Path.Combine(home, "games", FolderName), "/opt/" + FolderName })
        {
            yield return (usual, LauncherTexts.Source("usual"));
        }
        foreach (var volume in volumes)
        {
            foreach (var inside in new[] { FolderName, "Games/" + FolderName, "GOG Games/" + FolderName })
            {
                yield return (Path.Combine(volume, inside.Replace('/', Path.DirectorySeparatorChar)), LauncherTexts.Source("usual"));
            }
        }
    }

    /// <summary>The install path of the GOG game <paramref name="gogId"/> in Heroic's <c>gog_store/installed.json</c>; null when not listed or unreadable.</summary>
    public static string? HeroicInstallPath(string json, string gogId)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var list = doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("installed", out var installed)
                ? installed
                : doc.RootElement;
            if (list.ValueKind != JsonValueKind.Array)
            {
                return null;
            }
            foreach (var game in list.EnumerateArray())
            {
                if (game.ValueKind == JsonValueKind.Object
                    && game.TryGetProperty("appName", out var name) && name.ValueKind == JsonValueKind.String && name.GetString() == gogId
                    && game.TryGetProperty("install_path", out var path) && path.ValueKind == JsonValueKind.String && path.GetString() is { Length: > 0 } found)
                {
                    return found;
                }
            }
        }
        catch (JsonException)
        {
            // not Heroic's file after all
        }
        return null;
    }

    // Steam's client folders on Linux (native, Flatpak, Snap): only their Proton prefixes are looked in (the game is not sold on Steam)
    private static IEnumerable<string> SteamRootsOnLinux(string home, string data, string flatpak) =>
    [
        Path.Combine(home, ".steam", "steam"),
        Path.Combine(home, ".steam", "root"),
        Path.Combine(data, "Steam"),
        Path.Combine(flatpak, "com.valvesoftware.Steam", ".local", "share", "Steam"),
        Path.Combine(flatpak, "com.valvesoftware.Steam", "data", "Steam"),
        Path.Combine(home, "snap", "steam", "common", ".local", "share", "Steam"),
    ];

    private static string? Given(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
