using WW.Launcher;

namespace WW.Host.Common;

/// <summary>
/// The launcher's game-folder search on this machine (<see cref="GameFolders"/> with the launcher's probes: the files, the registry, the drives, the
/// Linux places), for a program beside the game that needs the player's game folder too (the W&amp;W Workshop).
/// </summary>
// new: not in the original; the launcher's search (LauncherHost.Probes) offered outside the game
public static class GameFolderSearch
{
    /// <summary>
    /// The game folder: <paramref name="named"/> when it (or its <c>Wizards and Warriors</c> subfolder) holds the game, else the first the launcher's
    /// search finds from <paramref name="programFolder"/> (the game program's folder); null when there is none.
    /// </summary>
    public static string? Find(string? named, string programFolder) =>
        GameFolders.GameFolderIn(named, LauncherHost.Probes) ?? GameFolders.Found(programFolder, LauncherHost.Probes).Select(f => f.Folder).FirstOrDefault();

    /// <summary>
    /// The game folder the game in <paramref name="programFolder"/> plays: the one its settings name (<c>settings.json</c> beside its program, else in the
    /// application data folder, as the game finds it) when it holds the game, else the launcher's search from there; null when none is found.
    /// </summary>
    public static string? OfProgram(string programFolder)
    {
        var settings = SettingsFile.PlaceOf(_ => null, null, programFolder,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), SettingsFile.AppDataName), File.Exists, _ => true).Path;
        return Find(File.Exists(settings) ? SettingsFile.Read(settings).Paths.GameFolder : null, programFolder);
    }

    /// <summary>The folder itself, or its <c>Wizards and Warriors</c> subfolder, when either holds the game; else null.</summary>
    public static string? GameFolderIn(string? folder) => GameFolders.GameFolderIn(folder, LauncherHost.Probes);
}
