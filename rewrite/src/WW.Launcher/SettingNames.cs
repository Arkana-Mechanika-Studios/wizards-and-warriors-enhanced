using WW.Runner.Menus;

namespace WW.Launcher;

// new: what the command line and the environment fix, after Darklands Restoration's CommandLineOptions.Overrides (which named settings-file keys); here the names are the rows' labels
/// <summary>
/// The names the launcher shows its rows by, and which row each command-line flag or environment variable fixes. A fixed row is shown with what fixes
/// it and is not edited: the flag wins over the file at every start, so a change would never show.
/// </summary>
public static class SettingNames
{
    /// <summary>The game folder row.</summary>
    public const string GameFolder = "Game folder";

    /// <summary>The saves folder row.</summary>
    public const string SaveFolder = "Saves folder";

    /// <summary>The row that chooses beside the program or the original's saves folder.</summary>
    public const string SavesKept = "Saves kept";

    /// <summary>The settings file's line (not a row that edits: the file's place is the environment's or the command line's).</summary>
    public const string SettingsFile = "Settings file";

    /// <summary>The key of a Files page row's name in <see cref="MenuTexts"/> (the names above are the rows' English, which the fixed rows are kept by).</summary>
    public static string TextKey(string row) => row switch
    {
        GameFolder => "launcher.row.gameFolder",
        SaveFolder => "launcher.row.saveFolder",
        SavesKept => "launcher.row.savesKept",
        _ => "launcher.row.settingsFile",
    };

    // flag → the row it fixes (the labels are the rows' of WW.Runner's SettingRows; a hidden row's too, so its flag never reaches the file either)
    private static readonly IReadOnlyList<(string Flag, string Row)> Flags =
    [
        ("--game", GameFolder), ("--saves", SaveFolder), ("--saves", SavesKept), ("--size", "Window size"), ("--vsync", "Vertical sync"), ("--msaa", "Anti-aliasing"),
        ("--gpu-driver", "GPU driver"), ("--renderer", "Renderer"), ("--gamma", "Brightness"), ("--ui-scale", "Interface scaling"), ("--text", "Interface text"),
        ("--camera", "Start view"), ("--debug-views", "Debug views"),
    ];

    /// <summary>
    /// The rows the command line fixes (a flag with its value; <c>--fullscreen</c> alone), each with the flag that fixes it. <paramref name="option"/>
    /// reads a flag's value (null when the flag is absent).
    /// </summary>
    public static IReadOnlyDictionary<string, string> Fixed(Func<string, string?> option, IReadOnlyList<string> arguments)
    {
        var fixedRows = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (flag, row) in Flags)
        {
            if (option(flag) is not null)
            {
                fixedRows[row] = flag;
            }
        }
        if (arguments.Contains("--fullscreen"))
        {
            fixedRows["Full screen"] = "--fullscreen";
        }
        return fixedRows;
    }

    /// <summary>
    /// The settings to save: <paramref name="edited"/> (what the launcher returned, the flags' values shown in the fixed rows) with every fixed row put back to
    /// what <paramref name="file"/> holds, so a flag never reaches the file. A game folder the file names none of is the one exception: the flag's folder is
    /// kept, so the next start finds the game.
    /// </summary>
    public static GameSettings ForFile(GameSettings edited, GameSettings file, IReadOnlyDictionary<string, string> fixedRows)
    {
        var saved = edited;
        foreach (var row in fixedRows.Keys)
        {
            saved = row switch
            {
                GameFolder when file.Paths.GameFolder.Length > 0 => saved with { Paths = saved.Paths with { GameFolder = file.Paths.GameFolder } },
                SaveFolder => saved with { Paths = saved.Paths with { SaveFolder = file.Paths.SaveFolder } },
                SavesKept => saved with { Paths = saved.Paths with { SavesInGameFolder = file.Paths.SavesInGameFolder } },
                // every other row restores its own fields (SettingRow.Restore)
                _ => SettingRows.All.FirstOrDefault(r => r.Label == row)?.Restore(saved, file) ?? saved,
            };
        }
        return saved;
    }
}
