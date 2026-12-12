using WW.Workshop.Text;

namespace WW.Workshop;

/// <summary>
/// Where the Workshop works: its own folder (its docs and the sample shelf), the game program's folder (the one above it in a release, else its own), the
/// game's program that Play in game starts, and its language packs folder where packs are made and listed; and how the game folder is searched from the
/// program's folder. Given to the window, so a test gives others.
/// </summary>
/// <param name="WorkshopFolder">The Workshop's own folder.</param>
/// <param name="ProgramFolder">The game program's folder.</param>
// new: Darklands Restoration's WorkshopApp.GameProgramFolder and SamplesFolder (settable statics there), as one value
internal sealed record WorkshopPlaces(string WorkshopFolder, string ProgramFolder)
{
    /// <summary>
    /// The places of the running Workshop: the game's program in the folder above it (a release), else the program folder chosen before in
    /// <paramref name="settings"/> when it still holds the program, else its own folder (a developer's build; no program there when unpacked on its own).
    /// </summary>
    public static WorkshopPlaces Here(WorkshopSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var found = GamePlay.ProgramFolder(AppContext.BaseDirectory);
        return new(AppContext.BaseDirectory, !GamePlay.HoldsProgram(found) && GamePlay.HoldsProgram(settings.ProgramFolder) ? settings.ProgramFolder! : found);
    }

    /// <summary>The game folder found from a program folder (the game's own settings, else the launcher's search); a test finds none.</summary>
    public Func<string, string?> FindGame { get; init; } = GamePlay.GameFolder;

    /// <summary>Whether the game's program is in <see cref="ProgramFolder"/>: only then do packs made in <see cref="LanguagesFolder"/> reach the game.</summary>
    public bool HasProgram => GamePlay.HoldsProgram(ProgramFolder);

    /// <summary>The game's program Play in game starts.</summary>
    public string GameProgram => Path.Combine(ProgramFolder, GamePlay.ProgramFile);

    /// <summary>The game's language packs folder (packs/languages beside its program).</summary>
    public string LanguagesFolder => GamePlay.LanguagesFolder(ProgramFolder);

    /// <summary>The sample shelf.</summary>
    public string SamplesFolder => PackList.SamplesFolder(WorkshopFolder);

    /// <summary>The translator's guide beside the Workshop.</summary>
    public string Guide => Path.Combine(WorkshopFolder, "docs", "TRANSLATING.md");

    /// <summary>Whether <paramref name="folder"/> is one of the samples (inside the shelf): it is played or copied, never edited in place.</summary>
    public bool IsSample(string folder) =>
        Path.GetFullPath(folder).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(SamplesFolder)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
