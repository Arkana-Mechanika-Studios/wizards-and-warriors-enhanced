using WW.Runner.Menus;

namespace WW.Launcher;

// new: the settings being edited, after Darklands Restoration's LauncherModel.cs; here the display, sound and game rows are WW.Runner's SettingRows, not a copy of them
/// <summary>
/// The settings being edited on the launcher, the folders it checks, and what a row shows and does. The rows of the display and sound pages are
/// <see cref="SettingRows"/>'s, the same the in-game settings menu steps, so the two cannot disagree (the display page's GPU driver is the launcher's only,
/// under "Advanced"); the Files page has the three the menu leaves to the command line and the file: the game folder, the saves folder and (shown only) the
/// settings file.
/// </summary>
internal sealed class LauncherModel
{
    /// <summary>The page of the folders.</summary>
    public const string FilesPage = "Files";

    /// <summary>The pages in order: the folders, then the pages of <see cref="SettingRows"/> the launcher offers.</summary>
    public static IReadOnlyList<string> Pages { get; } = [FilesPage, "Display", "Sound"];

    /// <summary>The Files page's rows before its settings row: the game folder, the saves folder, the saves kept, the settings file.</summary>
    public const int FileRows = 4;

    /// <summary>
    /// The Files page's one settings row after the folders: the rules of new games (Fixed or Classic), the game's own Gameplay row, so the two write the same
    /// <c>rules</c>. The game's other options stay in its options book and settings, not on the launcher.
    /// </summary>
    public static SettingRow NewGameRules { get; } = SettingRows.All.Single(r => r.Label == SettingRows.RulesForNewGames);

    private readonly LauncherContext _context;

    /// <summary>Starts from the settings the host gave; a game folder named there (or on the command line) or found in the usual places is taken.</summary>
    public LauncherModel(LauncherContext context)
    {
        _context = context;
        Settings = context.Settings;
        Found = context.FoundGameFolders();
        // the saves folder is read first, so SetGameFolder's check drops one that lies inside the game folder
        SaveFolder = context.Settings.Paths.SaveFolder.Length > 0 ? context.Settings.Paths.SaveFolder : null;
        var named = context.Settings.Paths.GameFolder;
        SetGameFolder(named.Length > 0 ? named : null);
        if (GameFolderChecked is null && Found.Count > 0)
        {
            SetGameFolder(Found[0].Folder, Found[0].Source);
        }
    }

    /// <summary>The settings as edited (every value of the file, the launcher's rows over it).</summary>
    public GameSettings Settings { get; private set; }

    /// <summary>The game folders found in the usual places.</summary>
    public IReadOnlyList<(string Folder, string Source)> Found { get; }

    /// <summary>The game folder as the player named it (or as it was found); null: none.</summary>
    public string? GameFolder { get; private set; }

    /// <summary>The folder with the game in <see cref="GameFolder"/> (it or its Wizards and Warriors subfolder); null when it holds none.</summary>
    public string? GameFolderChecked { get; private set; }

    /// <summary>Where the game folder came from ("GOG's registration"), or null when the player named it.</summary>
    public string? GameFolderSource { get; private set; }

    /// <summary>The saves folder the player chose; null: the default (<see cref="LauncherContext.DefaultSaveFolder"/>).</summary>
    public string? SaveFolder { get; private set; }

    /// <summary>The saves folder in use: the chosen one, else the default.</summary>
    public string SaveFolderShown => SaveFolder ?? InGameSaves ?? _context.DefaultSaveFolder;

    /// <summary>The saves are to be kept in the original's saves folder (the choice, whether or not that folder can be used).</summary>
    public bool SavesInGameFolder => Settings.Paths.SavesInGameFolder;

    /// <summary>The original's saves folder in the game folder when it is chosen and can be written; null otherwise.</summary>
    public string? InGameSaves => SavesInGameFolder && GameFolderChecked is { } game ? _context.GameSaves?.Invoke(game) : null;

    /// <summary>The choice is "in the game folder" but cannot be kept: there is no game folder yet, or it cannot be written.</summary>
    public bool InGameSavesUnavailable => SavesInGameFolder && InGameSaves is null;

    /// <summary>Flips beside the program / in the game folder; a folder the player typed is dropped (the choice names the place).</summary>
    public void ToggleSavesKept()
    {
        Settings = Settings with { Paths = Settings.Paths with { SavesInGameFolder = !SavesInGameFolder } };
        SaveFolder = null;
    }

    /// <summary>Why the game folder's deep6.exe is not supported, or null (no game folder, or its deep6.exe is supported).</summary>
    public string? ExeRefusal { get; private set; }

    /// <summary>The name of the mod the game folder holds ("Ludmeister mod v1.1"), or null: none.</summary>
    public string? ModName { get; private set; }

    /// <summary>The game can start: the game folder holds the game and its deep6.exe is supported.</summary>
    public bool CanPlay => GameFolderChecked is not null && ExeRefusal is null;

    /// <summary>The rows of a page of <see cref="SettingRows"/>: the shown ones, then the advanced ones (none for the Files page).</summary>
    public static IReadOnlyList<SettingRow> RowsOf(string page) => SettingRows.OnLauncher(page);

    /// <summary>What fixes a row (its flag), or null when the row is free.</summary>
    public string? FixedBy(string label) => _context.FixedKeys.TryGetValue(label, out var by) ? by : null;

    /// <summary>Steps a settings row (+1 or -1); a row the command line fixes does not change. Returns whether it changed.</summary>
    public bool Step(SettingRow row, int direction)
    {
        if (FixedBy(row.Label) is not null)
        {
            return false;
        }
        Settings = row.Step(Settings, direction);
        return true;
    }

    /// <summary>The game folder the player named, checked (a folder that holds no game leaves <see cref="CanPlay"/> false).</summary>
    public void SetGameFolder(string? folder, string? source = null)
    {
        GameFolder = folder is null ? null : FullPath(folder);
        GameFolderChecked = GameFolder is null ? null : _context.CheckGameFolder(GameFolder);
        ExeRefusal = GameFolderChecked is { } checkedGame ? _context.ExeRefusal?.Invoke(checkedGame) : null;
        ModName = GameFolderChecked is { } modGame && ExeRefusal is null ? _context.ModName?.Invoke(modGame) : null;
        GameFolderSource = GameFolderChecked is null ? null : source;
        if (SaveFolder is { } saves && GameFolderChecked is { } game && GameFolders.IsRefused(saves, game))
        {
            SaveFolder = null;
        }
    }

    /// <summary>The next (or, with -1, the previous) of the folders found, after the current one.</summary>
    public void CycleFoundFolder(int step)
    {
        if (Found.Count == 0)
        {
            return;
        }
        var at = Found.ToList().FindIndex(f => f.Folder == GameFolder);
        at = at < 0 ? 0 : (at + step + Found.Count) % Found.Count;
        SetGameFolder(Found[at].Folder, Found[at].Source);
    }

    /// <summary>
    /// The saves folder the player named; empty or null returns to the default. A folder in the game folder is refused (false): the product never writes there.
    /// </summary>
    public bool SetSaveFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            SaveFolder = null;
            return true;
        }
        var full = FullPath(folder);
        if (GameFolderChecked is { } game && GameFolders.IsRefused(full, game))
        {
            return false;
        }
        SaveFolder = full;
        return true;
    }

    // a typed or picked folder is stored whole: a relative one would be resolved against whatever folder the program is started from
    private static string FullPath(string folder)
    {
        try
        {
            return Path.GetFullPath(folder);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return folder;
        }
    }

    /// <summary>The settings to run with and to save: the edited ones with the folders. A game folder that holds no game is not kept.</summary>
    public GameSettings Result() => Settings with
    {
        Paths = Settings.Paths with { GameFolder = GameFolderChecked ?? Settings.Paths.GameFolder, SaveFolder = SaveFolder ?? "" },
    };
}
