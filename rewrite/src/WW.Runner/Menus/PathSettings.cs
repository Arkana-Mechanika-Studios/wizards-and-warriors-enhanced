namespace WW.Runner.Menus;

/// <summary>Where the game's files are, where the saves go, and the save a new game starts from.</summary>
// new: no original counterpart (the original runs in its own folder)
public sealed record PathSettings
{
    /// <summary>A copy of the game's folder (empty: none; a command line's <c>--game</c> gives it).</summary>
    public string GameFolder { get; init; } = "";

    /// <summary>The folder of the saves' slots, <c>gameNN.sav</c> (empty: <c>saves</c> beside the settings file).</summary>
    public string SaveFolder { get; init; } = "";

    /// <summary>
    /// The saves go to the original's own saves folder (<c>save</c> in the game folder, shared with the original game) instead of beside the program; used when
    /// <see cref="SaveFolder"/> names none. The host falls back to beside the program where the game folder cannot be written.
    /// </summary>
    public bool SavesInGameFolder { get; init; }

    /// <summary>The save a new game starts from, a test seam (empty: none).</summary>
    public string NewGameSave { get; init; } = "";
}
