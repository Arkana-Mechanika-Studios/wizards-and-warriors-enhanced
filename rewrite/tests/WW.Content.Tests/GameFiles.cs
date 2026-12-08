using System.Runtime.CompilerServices;
using WW.TestSupport;

namespace WW.Content.Tests;

/// <summary>
/// Finds the player's game files for tests. The folder comes from the WW_GAME_DIR variable or from the one-line local file
/// local/rewrite-game-dir.txt (never committed); tests use a copy of the game, never the install. Without a game
/// folder a test reports "not run" (printed and counted in not-run.txt next to the test assembly) instead of passing silently;
/// with WW_REQUIRE_GAME=1 it fails.
/// </summary>
// new: replaces nothing in the original; test support. Tests compute from the player's files, no game bytes are committed
internal static class GameFiles
{
    /// <summary>The game folder, or null when none is configured.</summary>
    public static string? Directory { get; } = TestSettings.ExistingGameFolder();

    /// <summary>
    /// Every file under the game folder whose name matches <paramref name="pattern"/> (searched recursively when
    /// <paramref name="recursive"/>), sorted. Empty with a "not run" report when there is no game; a configured game with no such file fails.
    /// </summary>
    public static IReadOnlyList<string> Find(string pattern, bool recursive = false, [CallerMemberName] string test = "")
    {
        if (Directory is null)
        {
            ReportNotRun(test, pattern);
            return [];
        }
        var option = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        var files = System.IO.Directory.EnumerateFiles(Directory, pattern, option).Order(StringComparer.OrdinalIgnoreCase).ToList();
        Assert.True(files.Count > 0, $"the game folder {Directory} has no file matching {pattern}");
        return files;
    }

    /// <summary>The recorded scene file: WW_SCENE_FILE or local/rewrite-scene-file.txt; null when neither names a file.</summary>
    public static string? SceneFile() => TestSettings.SceneFile();

    internal static void ReportNotRun(string test, string pattern)
    {
        TestSettings.NotRun($"NOT RUN: {test} needs the game files ({pattern}); set WW_GAME_DIR or local/rewrite-game-dir.txt");
    }
}
