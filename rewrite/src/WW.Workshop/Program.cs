using Avalonia;

namespace WW.Workshop;

/// <summary>
/// The W&amp;W Workshop: <c>WizardsAndWarriorsWorkshop [--game &lt;game folder&gt;] [&lt;pack folder&gt;]</c>. Its one editor is the translators' text editor
/// over a language pack; the packs it writes live in the game's <c>packs/languages</c> or anywhere, never in the program.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.Program (the same author's, GPL-3.0; rewrite/PROVENANCE.md)
internal static class Program
{
    [STAThread]
    public static int Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    /// <summary>The application, on this system's window platform.</summary>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure(() => new WorkshopApp()).UsePlatformDetect().LogToTrace();
}
