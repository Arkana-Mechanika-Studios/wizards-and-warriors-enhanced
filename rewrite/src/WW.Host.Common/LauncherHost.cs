using Microsoft.Win32;
using WW.Launcher;
using WW.Runner.Menus;
using WW.Runner.Mods;

namespace WW.Host.Common;

// new: the launcher in the SDL window: what it is given from this program and the saving of what the player changed, after Darklands Restoration's LauncherHost.cs
/// <summary>
/// Shows the launcher (<see cref="Launcher"/>) before the game when <see cref="LauncherPlan"/> says so, and settles the settings the game starts with: the
/// settings file's values, the launcher's changes saved into the file (never a flag's value), the command line's flags laid over for the run, the game
/// folder resolved to the folder that holds the game. Any <see cref="ILauncher"/> fits here.
/// </summary>
internal static class LauncherHost
{
    // the flags of the scripted and picture runs (tests and tools): they never show a launcher
    private static readonly IReadOnlyList<string> ScriptedFlags = ["--menu-keys", "--menu-clicks", "--playthrough", "--profile-tour", "--menu-pictures", "--launcher-pictures"];

    /// <summary>
    /// What the search reads from this machine: files (found whatever their case: <see cref="CaseInsensitivePaths"/>), the registry and the fixed drives
    /// (Windows), the home folder's places (elsewhere: <see cref="LinuxPlaces"/>), a folder's subfolders (the program's: a game in a folder beside it).
    /// </summary>
    public static GameFolderProbes Probes { get; } = new(path => CaseInsensitivePaths.Disk.FindFile(path) is not null, RegistryValue, ReadText,
        OperatingSystem.IsWindows() ? FixedDrives() : [], OperatingSystem.IsWindows() ? null : LinuxPlacesHere(), SubFolders);

    /// <summary>
    /// The settings to start the game with, or null when the player left the launcher. Without a reason the launcher does not show and the settings are the
    /// file's with the flags over; <paramref name="problem"/> (the game could not start) shows it as <see cref="LauncherReason.StartFailed"/>.
    /// The host gives the launcher's window (<paramref name="openSurface"/>, needed only when the launcher shows) and whether Shift is held now (<paramref name="shiftHeld"/>).
    /// </summary>
    public static GameSettings? Prepare(string settingsPath, GameSettings file, Func<string, string?> option, string[] arguments, string? problem = null, string? notice = null,
        Func<ILauncherSurface>? openSurface = null, Func<bool>? shiftHeld = null)
    {
        var shown = SettingsFile.WithFlags(file, option, arguments);
        var fixedRows = new Dictionary<string, string>(SettingNames.Fixed(option, arguments), StringComparer.Ordinal);
        // a folder whose deep6.exe is refused shows the launcher, which says why (ExeRefusal), rather than a game that cannot begin
        var holdsGame = GameFolders.GameFolderIn(shown.Paths.GameFolder, Probes) is { } game && ExeRefusal(game) is null;
        if (!holdsGame)
        {
            // a folder named on the command line that holds no game is not fixed: the player chooses another (else the launcher could never start the game)
            fixedRows.Remove(SettingNames.GameFolder);
        }
        var reason = problem is not null ? LauncherReason.StartFailed
            : LauncherPlan.Reason(NoLauncher(option, arguments), arguments.Contains("--setup"), shiftHeld?.Invoke() ?? false, holdsGame,
                settingsFileExisted: File.Exists(settingsPath) || option("--game") is not null);
        if (reason is not { } why)
        {
            return Resolved(shown, settingsPath);
        }
        var result = Show(why, problem, shown, fixedRows, settingsPath, notice, openSurface ?? throw new InvalidOperationException("the launcher is to be shown but the host gave no surface for it"));
        Save(settingsPath, file, result, fixedRows);
        return result.Choice == LauncherChoice.Play ? Resolved(AfterLauncher(result.Settings, option, arguments, fixedRows), settingsPath) : null;
    }

    /// <summary>
    /// The launcher's result with the command line's flags laid over again for this run, but only the flags whose rows stayed fixed: a <c>--game</c> that held
    /// no game was un-fixed so the player could choose another, and must not come back over that choice.
    /// </summary>
    public static GameSettings AfterLauncher(GameSettings chosen, Func<string, string?> option, string[] arguments, IReadOnlyDictionary<string, string> fixedRows)
    {
        var over = SettingsFile.WithFlags(chosen, option, arguments);
        return fixedRows.ContainsKey(SettingNames.GameFolder) ? over : over with { Paths = over.Paths with { GameFolder = chosen.Paths.GameFolder } };
    }

    /// <summary>The launcher is never shown: <c>--no-launcher</c>, <c>WW_NO_LAUNCHER</c>, the scripted flags, or a video driver that shows nothing.</summary>
    public static bool NoLauncher(Func<string, string?> option, string[] arguments) =>
        arguments.Contains("--no-launcher") || Environment.GetEnvironmentVariable("WW_NO_LAUNCHER") is { Length: > 0 }
        || IsScripted(option, arguments)
        || string.Equals(Environment.GetEnvironmentVariable("SDL_VIDEODRIVER"), "dummy", StringComparison.OrdinalIgnoreCase);

    /// <summary>A scripted or picture run of the tests and tools (<c>--menu-keys</c>, <c>--playthrough</c>, ...).</summary>
    public static bool IsScripted(Func<string, string?> option, string[] arguments) => ScriptedFlags.Any(f => option(f) is not null || arguments.Contains(f));

    /// <summary>
    /// The settings with the game folder resolved to the folder that holds the game; a saves folder inside it refused (the product never writes there), except
    /// the original's own saves folder (<see cref="GameFolders.OriginalSaves"/>), the one place written, which holds only the saves. With
    /// <see cref="PathSettings.SavesInGameFolder"/> and no saves folder named, the saves folder becomes that one; where it cannot be written (a game under
    /// Program Files) the saves stay beside the program and a line says so. <paramref name="writable"/> tells whether a folder can be written (default: probed).
    /// </summary>
    public static GameSettings Resolved(GameSettings settings, string settingsPath, Func<string, bool>? writable = null)
    {
        writable ??= SettingsFile.FolderWritable;
        var game = GameFolders.GameFolderIn(settings.Paths.GameFolder, Probes);
        var paths = game is null ? settings.Paths : settings.Paths with { GameFolder = game };
        var saves = paths.SaveFolder;
        if (game is not null && saves.Length > 0 && GameFolders.IsRefused(saves, game))
        {
            Console.WriteLine($"settings: the saves folder {saves} is inside the game folder; the product writes only the original's own saves folder there, so {SettingsFile.DefaultSaveFolder(settingsPath)} is used");
            paths = paths with { SaveFolder = "" };
        }
        if (paths.SaveFolder.Length == 0 && paths.SavesInGameFolder)
        {
            if (game is not null && writable(OriginalSaves(game)))
            {
                paths = paths with { SaveFolder = OriginalSaves(game) };
            }
            else
            {
                var why = game is null ? "there is no game folder" : $"{OriginalSaves(game)} cannot be written";
                Console.WriteLine($"settings: the saves are to be kept in the game's own saves folder, but {why}; {SettingsFile.DefaultSaveFolder(settingsPath)} is used");
            }
        }
        return settings with { Paths = paths };
    }

    /// <summary>The game folder's original saves folder when it can be written, else null (what the launcher shows for "in the game folder").</summary>
    public static string? WritableOriginalSaves(string gameFolder, Func<string, bool>? writable = null) =>
        (writable ?? SettingsFile.FolderWritable)(OriginalSaves(gameFolder)) ? OriginalSaves(gameFolder) : null;

    /// <summary>The game folder's original saves folder as it is on the disk, whatever its case (<c>SAVE</c> on Linux), else as the original names it.</summary>
    public static string OriginalSaves(string gameFolder) =>
        CaseInsensitivePaths.Disk.FindFolder(GameFolders.OriginalSaves(gameFolder)) ?? GameFolders.OriginalSaves(gameFolder);

    /// <summary>
    /// Why the game folder's deep6.exe is not supported (<see cref="WW.Runner.Screens.NewGame.ExeRefusal"/>) in the given words, or null: supported, missing (the
    /// folder check says so) or unreadable (the game's own reading says why).
    /// </summary>
    public static Func<MenuTexts, string>? ExeRefusal(string gameFolder)
    {
        try
        {
            return WW.Runner.Screens.NewGame.ExeRefusal(new DirectoryGameFiles(gameFolder));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// The mods installed beside the program as the launcher's Mods page lists them (each usable one, a look mod marked, then each refused one with why, then
    /// each other folder or zip of the packs folders <paramref name="catalog"/> found that is not a pack the program uses: one without a manifest, a refused
    /// language pack), and the clashes of mods chosen together, each pair with its sentence.
    /// </summary>
    public static (IReadOnlyList<LauncherMod> Mods, Func<IReadOnlyList<string>, IReadOnlyList<LauncherModClash>> Clashes) ModsFor(ModShelf shelf, Packs.PackCatalog? catalog = null)
    {
        List<LauncherMod> mods = [.. shelf.Mods.Select(m => new LauncherMod(m.Id, m.Name, m.Version) { Look = m.IsLook }),
            .. shelf.Refused.Select(r => new LauncherMod(r.Key, r.Key, "", r.Value)),
            .. (catalog?.Packs ?? []).Where(p => !p.Usable && p.Kind != Packs.PackKind.Mod).Select(NotAPack)];
        return (mods, chosen =>
        {
            var played = chosen.Select(shelf.Find).OfType<InstalledMod>().ToList();
            return [.. played.SelectMany((a, i) => played.Skip(i + 1).SelectMany(b => ModShelf.Clashes([a, b]).Select(text => new LauncherModClash(a.Id, b.Id, text))))];
        });
    }

    // a folder or zip of the packs folders that is not a pack the program uses (a mod pack's refusal is the shelf's): why, in the launcher's words
    private static LauncherMod NotAPack(Packs.Pack pack)
    {
        var name = Path.GetFileName(pack.Path);
        var folder = Path.GetFileName(Path.GetDirectoryName(pack.Path)) ?? "";
        var why = pack.Problems.First(p => p.Refuses).Text;
        var key = !pack.HasNoManifest ? "launcher.refused.other"
            : folder == Packs.PackCatalog.SubfolderOf(Packs.PackKind.Language) ? "launcher.refused.noPackJson" : "launcher.refused.noModJson";
        return new LauncherMod($"{folder}/{name}", name, "", why) { Why = t => t.Of(key, name, why) };
    }

    private static LauncherResult Show(LauncherReason reason, string? problem, GameSettings shown, IReadOnlyDictionary<string, string> fixedRows, string settingsPath, string? notice, Func<ILauncherSurface> openSurface)
    {
        var catalog = Packs.PackCatalog.Find(Packs.PackCatalog.Roots(AppContext.BaseDirectory, settingsPath), ProductVersion.Text);
        var game = Directory.Exists(shown.Paths.GameFolder) ? new DirectoryGameFiles(shown.Paths.GameFolder) : null;
        var mods = ModsFor(Packs.ModPacks.Shelf(catalog).Checked(game), catalog);      // the models against the game's, as at start
        var context = new LauncherContext(
            shown,
            fixedRows,
            Version(),
            reason,
            problem,
            folder => GameFolders.GameFolderIn(folder, Probes),
            () => GameFolders.Found(AppContext.BaseDirectory, Probes),
            Path.GetFullPath(settingsPath),
            SettingsFile.DefaultSaveFolder(settingsPath),
            game => WritableOriginalSaves(game),
            notice,
            () => GameFolders.GogListedGone(Probes),
            () => ReportMaker.MakeFromLauncher(settingsPath),
            ExeRefusal,
            mods.Mods,
            mods.Clashes,
            Languages.LanguageChoice.Installed(catalog),
            TextsIn(catalog, settingsPath));
        var surface = openSurface();
        using var disposable = surface as IDisposable;
        return new Launcher.Launcher().Run(context, surface);
    }

    /// <summary>
    /// The launcher's words in a language pack (by its id; empty: English): the pack's <c>ww:</c> texts over the player's <c>translation.json</c> beside the
    /// settings (the pack wins, as in the game), read once a language.
    /// </summary>
    public static Func<string, MenuTexts> TextsIn(Packs.PackCatalog catalog, string settingsPath)
    {
        var translation = Translation.Read(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsPath)) ?? "", Translation.FileName), Console.WriteLine).Texts;
        var read = new Dictionary<string, MenuTexts>(StringComparer.Ordinal);
        return id =>
        {
            if (!read.TryGetValue(id, out var texts))
            {
                var pack = catalog.Language(id, out _) is { } found ? Languages.OwnTexts.Read(found, Console.WriteLine) : null;
                read[id] = texts = pack is null ? translation : translation.Over(Languages.OwnTexts.Translated(pack.Localizer));
            }
            return texts;
        };
    }

    // the settings file gets the launcher's changes (never a flag's value); a first start writes it even unchanged, so the launcher does not show again
    private static void Save(string settingsPath, GameSettings file, LauncherResult result, IReadOnlyDictionary<string, string> fixedRows)
    {
        var toSave = SettingNames.ForFile(result.Settings, file, fixedRows);
        if (toSave == file && (result.Choice == LauncherChoice.Quit || File.Exists(settingsPath)))
        {
            return;
        }
        try
        {
            SettingsFile.Write(settingsPath, toSave);
            Console.WriteLine($"settings: saved to {settingsPath}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"settings: {settingsPath} could not be written ({e.Message}); the changes last until the program ends");
        }
    }

    // the program's version: Directory.Build.props' Version, as --version prints it (ProductVersion.cs)
    private static string Version() => ProductVersion.Text;

    // a registry value of the machine's, else the user's, key; null where there is no registry or the value is absent
    private static string? RegistryValue(string key, string name)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }
        foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            try
            {
                using var opened = root.OpenSubKey(key);
                if (opened?.GetValue(name) as string is { Length: > 0 } value)
                {
                    return value;
                }
            }
            catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                // a key that cannot be read is absent
            }
        }
        return null;
    }

    private static string? ReadText(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // the Linux places of the search: the home folder, the environment, a folder's subfolders, the mount roots of external disks
    private static LinuxPlaces LinuxPlacesHere() => new(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetEnvironmentVariable,
        SubFolders,
        ["/run/media", "/media", "/mnt"]);

    private static IReadOnlyList<string> SubFolders(string folder)
    {
        try
        {
            return Directory.Exists(folder) ? Directory.GetDirectories(folder) : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static IReadOnlyList<string> FixedDrives()
    {
        try
        {
            return [.. DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed).Select(d => d.RootDirectory.FullName)];
        }
        catch (IOException)
        {
            return [];
        }
    }
}
