using System.Diagnostics;
using WW.Host.Common;
using WW.Host.Common.Packs;

namespace WW.Workshop.Text;

/// <summary>
/// The game the Workshop plays with: its program (<c>WizardsAndWarriorsEnhanced</c>, in the folder above the Workshop's in a release, or beside it in a
/// developer's build), its version, its settings' game folder, and the start of a play with a pack ("Play in game"): <c>--language-pack</c> the pack's
/// folder, <c>--saves</c> the pack's own <c>.workshop/saves</c> (a test never touches the player's saves), <c>--no-launcher</c>, and <c>--game</c> the
/// Workshop's game folder. The game has no <c>--start-at</c> (Darklands Restoration's): a play starts at the game's own start.
/// </summary>
// new: Darklands Restoration's WorkshopApp.GameProgram and WorkshopWindow.Launch (the same author's, GPL-3.0; rewrite/PROVENANCE.md), as plain model
public static class GamePlay
{
    /// <summary>The game program's name without its extension.</summary>
    public const string ProgramName = "WizardsAndWarriorsEnhanced";

    /// <summary>The name of the Workshop's folder in a release (inside the game's).</summary>
    public const string WorkshopFolderName = "Workshop";

    /// <summary>The game program's file name on this system.</summary>
    public static string ProgramFile => OperatingSystem.IsWindows() ? ProgramName + ".exe" : ProgramName;

    /// <summary>
    /// The game program's folder for a Workshop in <paramref name="workshopFolder"/>: the folder above it when the program is there (a release), else its
    /// own (a developer's build, the tests).
    /// </summary>
    public static string ProgramFolder(string workshopFolder)
    {
        var own = Path.TrimEndingDirectorySeparator(Path.GetFullPath(workshopFolder));
        return Directory.GetParent(own) is { } parent && HoldsProgram(parent.FullName) ? parent.FullName : own;
    }

    /// <summary>Whether <paramref name="folder"/> holds the game's program (<see cref="ProgramFile"/>).</summary>
    public static bool HoldsProgram(string? folder) => folder is { Length: > 0 } && File.Exists(Path.Combine(folder, ProgramFile));

    /// <summary>Where a pack's play-tests keep their saves: its own <c>.workshop/saves</c> (the program never reads the folder as a pack's).</summary>
    public static string SavesOf(string pack) => Path.Combine(pack, ".workshop", "saves");

    /// <summary>
    /// The game folder the game's own settings name (<c>settings.json</c> beside its program, else in the application data folder: where the launcher keeps
    /// it), when it holds the game; else the launcher's search from the program's folder; null when none is found.
    /// </summary>
    public static string? GameFolder(string programFolder) => GameFolderSearch.OfProgram(programFolder);

    /// <summary>The language packs folders the game reads (its program's <c>packs/languages</c>): where the Workshop lists and makes packs.</summary>
    public static string LanguagesFolder(string programFolder) =>
        Path.Combine(programFolder, PackCatalog.FolderName, PackCatalog.SubfolderOf(PackKind.Language));

    /// <summary>
    /// The start of a play of <paramref name="program"/> with the pack in <paramref name="pack"/>, on the game in <paramref name="game"/> (null: the game's own),
    /// its saves in <paramref name="saves"/> (null: the pack's own, <see cref="SavesOf"/>).
    /// </summary>
    public static ProcessStartInfo Start(string program, string pack, string? game, string? saves = null)
    {
        var start = new ProcessStartInfo(program) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(program) ?? "" };
        foreach (var argument in Arguments(pack, game, saves))
        {
            start.ArgumentList.Add(argument);
        }
        return start;
    }

    /// <summary>The arguments of a play with the pack in <paramref name="pack"/> (<see cref="Start"/>).</summary>
    public static IReadOnlyList<string> Arguments(string pack, string? game, string? saves = null) =>
        ["--language-pack", Path.GetFullPath(pack), "--saves", Path.GetFullPath(saves ?? SavesOf(pack)), "--no-launcher", .. (game is null ? Array.Empty<string>() : new[] { "--game", game })];

    /// <summary>
    /// The version of the game's program, as it says it ("1.1.0"); null when it is not there or cannot say. On Windows the program's file version; elsewhere
    /// what <c>--version</c> prints ("Wizards &amp; Warriors Enhanced 1.1.0").
    /// </summary>
    public static string? Version(string program)
    {
        if (!File.Exists(program))
        {
            return null;
        }
        try
        {
            if (WorkshopVersion.Clean(FileVersionInfo.GetVersionInfo(program).ProductVersion) is { Length: > 0 } version)
            {
                return version;
            }
            using var run = Process.Start(new ProcessStartInfo(program, "--version") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true });
            var said = run?.StandardOutput.ReadLineAsync();
            var line = said is not null && said.Wait(3000) ? said.Result : null;
            if (run is { HasExited: false })
            {
                run.Kill();
            }
            return line is not null && line.LastIndexOf(' ') is var space and >= 0 ? WorkshopVersion.Clean(line[(space + 1)..]) : null;
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
