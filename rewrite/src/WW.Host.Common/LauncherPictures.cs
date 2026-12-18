using WW.Launcher;
using WW.Runner.Menus;

namespace WW.Host.Common;

// new: the launcher's pages drawn to PNG files without a window (--launcher-pictures DIR), like the menus' --menu-pictures
/// <summary>
/// Draws each page of the launcher to a PNG file of a folder, from the settings, the game folders found and the packs beside the program and the settings
/// (no window, no input).
/// </summary>
internal static class LauncherPictures
{
    /// <summary>The default picture size: the launcher's window.</summary>
    public const int Width = 1280, Height = 720;

    /// <summary>Writes <c>launcher-&lt;page&gt;.png</c> for every page of the launcher into <paramref name="folder"/>; returns the files.</summary>
    public static IReadOnlyList<string> Draw(string folder, GameSettings settings, string settingsPath, GameFolderProbes probes, int width = Width, int height = Height)
    {
        // with no game to be found the pictures show what a player without one sees, the reason line included
        var reason = GameFolders.GameFolderIn(settings.Paths.GameFolder, probes) is null && GameFolders.Found(AppContext.BaseDirectory, probes).Count == 0
            ? LauncherReason.GameNotFound : LauncherReason.Asked;
        // the packs beside the program and the settings, as the launcher itself finds them: the Mods page lists the mods, and the settings' language pack
        // draws the pages in its words (v14e: the pictures of a pack's launcher)
        var catalog = Packs.PackCatalog.Find(Packs.PackCatalog.Roots(AppContext.BaseDirectory, settingsPath), ProductVersion.Text);
        var mods = LauncherHost.ModsFor(Packs.ModPacks.Shelf(catalog), catalog);
        var context = new LauncherContext(
            settings,
            new Dictionary<string, string>(),
            ProductVersion.Text,
            reason,
            null,
            named => GameFolders.GameFolderIn(named, probes),
            () => GameFolders.Found(AppContext.BaseDirectory, probes),
            settingsPath,
            SettingsFile.DefaultSaveFolder(settingsPath),
            game => LauncherHost.WritableOriginalSaves(game),
            GogListedGone: () => GameFolders.GogListedGone(probes),
            ReportProblem: () => "",                    // the problem report's link as the player's launcher shows it (a picture never follows it)
            Mods: mods.Mods,
            ModClashes: mods.Clashes,
            Languages: Languages.LanguageChoice.Installed(catalog),
            TextsIn: LauncherHost.TextsIn(catalog, settingsPath));
        return Draw(folder, context, width, height);
    }

    /// <summary>Writes <c>launcher-&lt;page&gt;.png</c> for every page of the launcher, as it shows for <paramref name="context"/>, into <paramref name="folder"/>; returns the files.</summary>
    public static IReadOnlyList<string> Draw(string folder, LauncherContext context, int width = Width, int height = Height)
    {
        Directory.CreateDirectory(folder);
        var files = new List<string>();
        for (var page = 0; page < LauncherPicture.Pages.Count; page++)
        {
            var tabs = Enumerable.Repeat<LauncherInput>(new KeyPressed(LauncherKey.Tab), page).ToArray();
            var pixels = LauncherPicture.Draw(context, width, height, tabs);
            var rgba = new byte[width * height * 4];
            for (var i = 0; i < pixels.Length; i++)
            {
                (rgba[i * 4], rgba[(i * 4) + 1], rgba[(i * 4) + 2], rgba[(i * 4) + 3]) = ((byte)(pixels[i] >> 16), (byte)(pixels[i] >> 8), (byte)pixels[i], (byte)255);
            }
            var file = Path.Combine(folder, $"launcher-{LauncherPicture.Pages[page].ToLowerInvariant()}.png");
            File.WriteAllBytes(file, PngWriter.Encode(width, height, rgba));
            files.Add(file);
        }
        return files;
    }
}
