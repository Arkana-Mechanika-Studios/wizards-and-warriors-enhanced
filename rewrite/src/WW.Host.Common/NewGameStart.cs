using System.Security.Cryptography;
using System.Text.Json;

namespace WW.Host.Common;

/// <summary>
/// STAND-IN(-): tests can start from a save: the settings' <c>Paths.NewGameSave</c>, else the project's fixture
/// <c>save100-game00</c> (a level 1 party on level 0, the save the visible walk is built on) found through <c>the project's study files</c> above the game
/// folder or the program, its SHA-256 checked against the manifest. The main menu's New game uses it only where the settings name a save; else it runs party
/// creation and the inn (<see cref="Runner.Screens.NewGame"/>).
/// </summary>
// new: no original counterpart (the original's new game is party creation, pccreate.c, then the inn: NewGame)
internal static class NewGameStart
{
    private const string Fixture = "save100-game00";
    private static readonly IReadOnlyList<string> ManifestPlaces = [Path.Combine("scratch", "fixtures", "manifest.json"), Path.Combine("fixtures", "manifest.json")];

    /// <summary>The starting save's path, or null when none is known.</summary>
    public static string? Find(string named, string gameFolder)
    {
        if (named.Length > 0)
        {
            return File.Exists(named) ? named : null;
        }
        var roots = new[] { Environment.GetEnvironmentVariable("WW_ROOT"), gameFolder, AppContext.BaseDirectory }.Where(r => !string.IsNullOrEmpty(r));
        foreach (var root in roots)
        {
            for (var folder = new DirectoryInfo(Path.GetFullPath(root!)); folder is not null; folder = folder.Parent)
            {
                foreach (var place in ManifestPlaces)
                {
                    if (FromManifest(Path.Combine(folder.FullName, place)) is { } found)
                    {
                        return found;
                    }
                }
            }
        }
        return null;
    }

    // the fixture's file beside the manifest, when the manifest names it and its hash agrees
    private static string? FromManifest(string manifest)
    {
        if (!File.Exists(manifest))
        {
            return null;
        }
        using var document = JsonDocument.Parse(File.ReadAllText(manifest));
        if (!document.RootElement.TryGetProperty(Fixture, out var entry) || entry.GetProperty("file").GetString() is not { } file)
        {
            return null;
        }
        var path = Path.Combine(Path.GetDirectoryName(manifest)!, file);
        if (!File.Exists(path))
        {
            return null;
        }
        var hash = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
        return string.Equals(hash, entry.GetProperty("sha256").GetString(), StringComparison.OrdinalIgnoreCase) ? path : null;
    }
}
