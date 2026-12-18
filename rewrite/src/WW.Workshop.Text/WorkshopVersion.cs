using System.Reflection;
using WW.Host.Common;

namespace WW.Workshop.Text;

/// <summary>
/// The Workshop's own version, apart from the game's: one source, the build's <c>WorkshopVersion</c> (WW.Workshop.Text.csproj), put into this assembly.
/// Every pack the Workshop saves records it in its <c>pack.json</c> (<see cref="ManifestField"/>, Darklands Restoration's field, which the program accepts
/// and names in its check), and so does every export.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.Text.WorkshopVersion (the same author's, GPL-3.0; rewrite/PROVENANCE.md)
public static class WorkshopVersion
{
    /// <summary>The field of <c>pack.json</c> that names the Workshop that last wrote the pack.</summary>
    public const string ManifestField = "workshop";

    /// <summary>The version, as <c>1.1.0-beta.1</c> ("unknown" when the build did not say it).</summary>
    public static string Current { get; } = Metadata("WorkshopVersion") ?? "unknown";

    /// <summary>A beta: the Workshop shows its Beta badge.</summary>
    public static bool IsBeta => Current.Contains("-beta", StringComparison.Ordinal);

    /// <summary>The editor's name in the window and in exported files.</summary>
    public static string Name => ProductVersion.Name + " Workshop";

    /// <summary>The name and version recorded by the editor.</summary>
    public static string Label => Name + " " + Current;

    /// <summary>
    /// The oldest game program the Workshop plays with (the build's <c>WorkshopNeedsGame</c>, 1.1.0): Play in game passes <c>--language-pack</c> and
    /// <c>--saves</c>, which came with 1.1.0; an older game does not know the first and quits.
    /// </summary>
    public static string NeedsGame { get; } = Metadata("WorkshopNeedsGame") ?? "1.1.0";

    /// <summary>
    /// The game's version as its program says it ("1.0.2", "1.1.0-rc1"): older than <see cref="NeedsGame"/>? Only the numbers count; a version that cannot
    /// be read is not called older (the game is tried as it is).
    /// </summary>
    public static bool IsOlderGame(string? game) =>
        Numbers(game) is { } have && Numbers(NeedsGame) is { } need && have < need;

    /// <summary>The status line when a play is not started for an older game (<paramref name="game"/>).</summary>
    public static string OlderGameLine(string game) =>
        $"This Workshop needs {ProductVersion.Name} or Wizards & Warriors Enhanced {NeedsGame} or later. "
        + $"The installed version is {Clean(game)}. Install the matching game and Workshop downloads in a new folder.";

    /// <summary>"1.0.0" from "1.0.0-rc6+abc1234".</summary>
    public static string Clean(string? version) => (version ?? "").Split('+')[0].Trim();

    private static Version? Numbers(string? version) =>
        Version.TryParse(Clean(version).Split('-')[0], out var v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : null;

    private static string? Metadata(string key) =>
        typeof(WorkshopVersion).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value is { Length: > 0 } v ? v : null;
}
