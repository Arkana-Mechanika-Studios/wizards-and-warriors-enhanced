namespace WW.TestSupport;

/// <summary>
/// Where the tests find the player's game copy, the recorded scene file and the fixture save, and what a test does when one is missing.
/// Each comes from a variable (WW_GAME_DIR, WW_SCENE_FILE, WW_SAVE_FILE) or from a one-line file local/rewrite-*.txt found by walking up from
/// the test assembly (never committed). Without it a test reports "NOT RUN" (printed and appended to not-run.txt next to the test assembly);
/// with WW_REQUIRE_GAME=1 it fails.
/// </summary>
// new: replaces nothing in the original; test support. The lookups the test projects wrote once each, now written once
public static class TestSettings
{
    private static readonly object Gate = new();

    /// <summary>
    /// The value of <paramref name="variable"/>, or the first non-blank content of <paramref name="file"/> under a local folder above the test assembly;
    /// null when neither gives one. Unchecked: the value may name nothing.
    /// </summary>
    public static string? Raw(string variable, string file)
    {
        var value = Environment.GetEnvironmentVariable(variable);
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); string.IsNullOrWhiteSpace(value) && dir is not null; dir = dir.Parent)
        {
            var config = Path.Combine(dir.FullName, "local", file);
            value = File.Exists(config) ? File.ReadAllText(config).Trim() : null;
        }
        return value;
    }

    /// <summary><see cref="Raw"/> when it names an existing file or folder, else null.</summary>
    public static string? Setting(string variable, string file) =>
        Raw(variable, file) is { } value && !string.IsNullOrWhiteSpace(value) && (File.Exists(value) || Directory.Exists(value)) ? value : null;

    /// <summary>The game folder (WW_GAME_DIR or rewrite-game-dir.txt) when it is an existing folder, else null. A variable naming no folder ends the lookup.</summary>
    public static string? GameFolder() =>
        Raw("WW_GAME_DIR", "rewrite-game-dir.txt") is { } game && !string.IsNullOrWhiteSpace(game) && Directory.Exists(game) ? game : null;

    /// <summary>
    /// The game folder as the content tests find it: a variable naming no folder is skipped and the local files are tried; a local file naming
    /// no folder is skipped and the next one above is tried. Null when none is found.
    /// </summary>
    public static string? ExistingGameFolder()
    {
        var fromEnv = Environment.GetEnvironmentVariable("WW_GAME_DIR");
        if (!string.IsNullOrWhiteSpace(fromEnv) && Directory.Exists(fromEnv))
        {
            return fromEnv;
        }
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var config = Path.Combine(dir.FullName, "local", "rewrite-game-dir.txt");
            if (File.Exists(config) && File.ReadAllText(config).Trim() is { Length: > 0 } path && Directory.Exists(path))
            {
                return path;
            }
        }
        return null;
    }

    /// <summary>The recorded scene file: WW_SCENE_FILE or rewrite-scene-file.txt; null when neither names an existing file.</summary>
    public static string? SceneFile() =>
        Raw("WW_SCENE_FILE", "rewrite-scene-file.txt") is { } scene && !string.IsNullOrWhiteSpace(scene) && File.Exists(scene) ? scene : null;

    /// <summary>
    /// The fixture save: WW_SAVE_FILE as given (not checked), else save100-game00.sav in the fixtures folder beside the game copy
    /// (<c>&lt;game&gt;/../../fixtures</c>) when that file exists, else null.
    /// </summary>
    public static string? SaveFile(string? game)
    {
        if (Environment.GetEnvironmentVariable("WW_SAVE_FILE") is { Length: > 0 } named)
        {
            return named;
        }
        if (game is null)
        {
            return null;
        }
        var beside = Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        return File.Exists(beside) ? beside : null;
    }

    /// <summary>
    /// Ludmeister's mod v1.1's files (the developer's copy, never committed): WW_LUDMEISTER_DIR, else the project's study files beside the game copy
    /// (<c>&lt;game&gt;/../../rewrite/cdmod/mod</c>); null when the folder has no deep6.exe. Tests that need it print "NOT RUN" without it, even with
    /// WW_REQUIRE_GAME=1: the mod is not part of the game.
    /// </summary>
    public static string? LudmeisterModFolder(string? game)
    {
        var folder = Environment.GetEnvironmentVariable("WW_LUDMEISTER_DIR") is { Length: > 0 } named ? named
            : game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "rewrite", "cdmod", "mod"));
        return folder is not null && File.Exists(Path.Combine(folder, "deep6.exe")) ? folder : null;
    }

    /// <summary>
    /// The keyboard-coded Russian translation of GitHub issue #1 (third-party test input, never committed): its letter table <c>Comparisons2.txt</c> and its
    /// files <c>W.W_RU.zip</c> in WW_KEYBOARD_TRANSLATION_DIR, else in the project's study files beside the game copy (<c>&lt;game&gt;/../../v11/ru-fonts</c>);
    /// null when the folder lacks either. Tests that need it print "NOT RUN" without it, even with WW_REQUIRE_GAME=1: it is not part of the game.
    /// </summary>
    public static string? KeyboardTranslationFolder(string? game)
    {
        var folder = Environment.GetEnvironmentVariable("WW_KEYBOARD_TRANSLATION_DIR") is { Length: > 0 } named ? named
            : game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "v11", "ru-fonts"));
        return folder is not null && File.Exists(Path.Combine(folder, "Comparisons2.txt")) && File.Exists(Path.Combine(folder, "W.W_RU.zip")) ? folder : null;
    }

    /// <summary>The fixture save beside the game copy found by <see cref="GameFolder"/>; see <see cref="SaveFile(string?)"/>.</summary>
    public static string? SaveFile() => SaveFile(GameFolder());

    /// <summary>
    /// A test that cannot run for want of the game files: with WW_REQUIRE_GAME=1 it fails with <paramref name="message"/>, else the message is
    /// printed and appended to not-run.txt next to the test assembly. The caller returns afterwards.
    /// </summary>
    public static void NotRun(string message)
    {
        if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
        {
            Assert.Fail(message);
        }
        Console.WriteLine(message);
        lock (Gate)
        {
            File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "not-run.txt"), message + Environment.NewLine);
        }
    }
}
