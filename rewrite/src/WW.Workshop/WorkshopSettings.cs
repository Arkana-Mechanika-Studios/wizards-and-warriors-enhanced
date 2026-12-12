using System.Text.Json;

namespace WW.Workshop;

/// <summary>
/// What the Workshop remembers between runs (<c>settings.json</c> beside the Workshop, as the game keeps its own; in the user's application data,
/// <c>WizardsAndWarriorsWorkshop/settings.json</c>, only when the Workshop's folder cannot be written): the game folder, the packs opened lately, the last
/// author given, and the game's program folder when the Workshop is not inside it. Never the game's files or a pack's texts.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.WorkshopSettings (the same author's, GPL-3.0; rewrite/PROVENANCE.md)
internal sealed class WorkshopSettings
{
    private static readonly JsonSerializerOptions Written = new() { WriteIndented = true };

    /// <summary>The settings file's name.</summary>
    public const string FileName = "settings.json";

    /// <summary>The folder name under the user's application data folder that keeps the settings when the Workshop's own folder cannot be written.</summary>
    public const string AppDataName = "WizardsAndWarriorsWorkshop";

    /// <summary>Where the running Workshop keeps its settings (<see cref="PlaceOf"/> on the real file system), with the notice for the player or null.</summary>
    public static (string File, string? Notice) Here() => PlaceOf(AppContext.BaseDirectory,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppDataName), FolderWritable);

    /// <summary>
    /// The settings file's place, the game's rule: <c>settings.json</c> in the Workshop's own folder (so a copied folder carries them), and only when that
    /// folder cannot be written (Program Files) in <paramref name="appDataFolder"/>, with a notice. Nothing is read from the application data folder while
    /// the Workshop's own folder works: a copy never inherits another copy's packs.
    /// </summary>
    // new: the game's SettingsFile.PlaceOf (rewrite/src/WW.Host.Common), without its older-file migration: the Workshop is new in 1.1
    public static (string File, string? Notice) PlaceOf(string workshopFolder, string appDataFolder, Func<string, bool> writable) =>
        writable(workshopFolder)
            ? (Path.Combine(workshopFolder, FileName), null)
            : (Path.Combine(appDataFolder, FileName), $"The Workshop's folder cannot be written: its settings are kept in {appDataFolder}.");

    /// <summary>A folder where a file can be made (probed with a temporary file that is removed at once), as the game checks its own.</summary>
    // new: the game's SettingsFile.FolderWritable (internal to its host library, mirrored here)
    public static bool FolderWritable(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            using var probe = new FileStream(Path.Combine(folder, $".write-test-{Environment.ProcessId}"), FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    /// <summary>The game folder chosen in the Workshop (null: the game's own, or the launcher's search).</summary>
    public string? GameFolder { get; set; }

    /// <summary>The game's program folder chosen in the Workshop (null: the folder above the Workshop's, where a release puts it).</summary>
    public string? ProgramFolder { get; set; }

    /// <summary>The packs opened lately, the newest first.</summary>
    public List<string> RecentPacks { get; set; } = [];

    /// <summary>The author a new pack takes (the last one given).</summary>
    public string? Author { get; set; }

    /// <summary>Where these settings are kept (not saved in them).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string File { get; private set; } = FileName;

    /// <summary>A line for the player about where the settings are kept (null: beside the Workshop, nothing to say).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? Notice { get; private set; }

    /// <summary>The settings in <paramref name="file"/> (none there, or unreadable: the defaults), with the <paramref name="notice"/> about where they are.</summary>
    public static WorkshopSettings Load(string file, string? notice = null)
    {
        WorkshopSettings settings;
        try
        {
            settings = System.IO.File.Exists(file) ? JsonSerializer.Deserialize<WorkshopSettings>(System.IO.File.ReadAllText(file)) ?? new() : new();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            settings = new();
        }
        settings.File = file;
        settings.Notice = notice;
        return settings;
    }

    /// <summary>Writes the settings (a failure is let pass: remembering is a comfort, the Workshop works without it).</summary>
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File)!);
            System.IO.File.WriteAllText(File, JsonSerializer.Serialize(this, Written));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // not remembered this time
        }
    }

    /// <summary>Puts <paramref name="pack"/> first in the recent packs (ten kept).</summary>
    public void Opened(string pack)
    {
        RecentPacks.RemoveAll(p => string.Equals(p, pack, StringComparison.OrdinalIgnoreCase));
        RecentPacks.Insert(0, pack);
        if (RecentPacks.Count > 10)
        {
            RecentPacks.RemoveRange(10, RecentPacks.Count - 10);
        }
    }

    /// <summary>Drops <paramref name="pack"/> from the recent packs (nothing on disk is touched); whether it was listed.</summary>
    public bool Forget(string pack) => RecentPacks.RemoveAll(p => string.Equals(p, pack, StringComparison.OrdinalIgnoreCase)) > 0;
}
