using WW.Runner.Menus;

namespace WW.Launcher;

// new: the launcher's contract, after Darklands Restoration's ILauncher.cs (the user's own code, GPL-3): rewrite/PROVENANCE.md
/// <summary>
/// The settings screen shown before the game. A host gives it the settings and a few services and a surface to draw on; it returns what the player
/// chose and the settings to save. It writes no file: the host saves. Any other launcher (another look, another toolkit) fits in by implementing this.
/// </summary>
public interface ILauncher
{
    /// <summary>Shows the screen until the player plays or quits.</summary>
    LauncherResult Run(LauncherContext context, ILauncherSurface surface);
}

// new: after Darklands Restoration's LauncherReason
/// <summary>Why the launcher is shown.</summary>
public enum LauncherReason
{
    /// <summary>No settings file existed before this start.</summary>
    FirstRun,

    /// <summary>The game folder is not set or holds no Wizards &amp; Warriors.</summary>
    GameNotFound,

    /// <summary>The game could not start; <see cref="LauncherContext.Problem"/> says why.</summary>
    StartFailed,

    /// <summary>The player asked for it (--setup, Shift held).</summary>
    Asked,
}

// new: after Darklands Restoration's LauncherContext, cut to what this product sets
/// <summary>What the launcher is given.</summary>
/// <param name="Settings">The settings file's values (the command line's flags are not laid over: <paramref name="FixedKeys"/> says what they fix).</param>
/// <param name="FixedKeys">The setting names the command line or the environment fixes (see <see cref="SettingNames"/>), with what fixes each: shown, not editable.</param>
/// <param name="Version">The program's version.</param>
/// <param name="Reason">Why the launcher is shown.</param>
/// <param name="Problem">A message for the player (why the game could not start), or null.</param>
/// <param name="CheckGameFolder">A folder the player named → the game folder in it (the folder itself or its Wizards and Warriors subfolder), or null.</param>
/// <param name="FoundGameFolders">The game folders found in the usual places, with where each was found.</param>
/// <param name="SettingsFile">Where the settings are kept (shown, and where the host saves).</param>
/// <param name="DefaultSaveFolder">Where the saves go when the settings name no folder (beside the program).</param>
/// <param name="GameSaves">A game folder → the original's saves folder in it when the product may write there, else null (its folder cannot be written).</param>
/// <param name="Notice">A line to show first (where the settings were read from, or why they are not beside the program), or null.</param>
/// <param name="ReportProblem">Makes a problem report from the last run's log and the settings (a zip beside the program), shows its folder, and returns the line to show the player; null: the launcher offers none.</param>
/// <param name="GogListedGone">The folder GOG's registration lists the game at when nothing holds the game there any more, or null (see <see cref="GameFolders.GogListedGone"/>).</param>
/// <param name="ExeRefusal">A game folder → why its deep6.exe is not supported (not the GOG build, nor a copy of it edited only in its text and data), in the given words; or null.</param>
/// <param name="Mods">The mods installed beside the program (packs/mods), which the Mods page offers to tick for new games; null: none.</param>
/// <param name="ModClashes">The ids of mods chosen together → each pair of them that cannot be played together (two fields set to different values), with the
/// sentence that names them; null: none clash.</param>
/// <param name="Languages">The language packs installed beside the program (packs/languages), each its id and name, which the Display page's Language row offers
/// after English (<c>packs.language</c>); null: the row is not shown.</param>
/// <param name="TextsIn">A language pack's id (empty: English) → the launcher's words in it (the pack's <c>ww:</c> texts over the player's
/// <c>translation.json</c>), as the Language row changes; null: English.</param>
public sealed record LauncherContext(
    GameSettings Settings,
    IReadOnlyDictionary<string, string> FixedKeys,
    string Version,
    LauncherReason Reason,
    string? Problem,
    Func<string, string?> CheckGameFolder,
    Func<IReadOnlyList<(string Folder, string Source)>> FoundGameFolders,
    string SettingsFile,
    string DefaultSaveFolder,
    Func<string, string?>? GameSaves = null,
    string? Notice = null,
    Func<string?>? GogListedGone = null,
    Func<string>? ReportProblem = null,
    Func<string, Func<MenuTexts, string>?>? ExeRefusal = null,
    IReadOnlyList<LauncherMod>? Mods = null,
    Func<IReadOnlyList<string>, IReadOnlyList<LauncherModClash>>? ModClashes = null,
    IReadOnlyList<(string Id, string Name)>? Languages = null,
    Func<string, MenuTexts>? TextsIn = null);

/// <summary>A mod installed beside the program, as the Mods page lists it.</summary>
/// <param name="Id">Its id, as <c>packs.mods</c> in the settings names it.</param>
/// <param name="Name">Its name.</param>
/// <param name="Version">Its version.</param>
/// <param name="Refused">Why the program does not use it (its pack is refused), or null: it can be chosen.</param>
// new: not in the original
public sealed record LauncherMod(string Id, string Name, string Version, string? Refused = null)
{
    /// <summary>Whether it is a look mod (pictures only): ticked, it applies to every game, a saved one too, and no save names it.</summary>
    public bool Look { get; init; }

    /// <summary>
    /// Why a folder or zip of the packs folders is not a pack the program uses, as a sentence of the launcher's own words (a folder without a manifest: "portraits:
    /// no mod.json, so it is not a mod ..."); null: <see cref="Refused"/>'s sentence says it.
    /// </summary>
    public Func<MenuTexts, string>? Why { get; init; }
}

/// <summary>Two chosen mods that cannot be played together, and the sentence that says why ("A and B both change items 164 name").</summary>
// new: not in the original
public sealed record LauncherModClash(string First, string Second, string Text);

// new: after Darklands Restoration's LauncherChoice
/// <summary>What the player chose.</summary>
public enum LauncherChoice
{
    /// <summary>Start the game with the settings.</summary>
    Play,

    /// <summary>Leave the program (the host saves the changes first, if any).</summary>
    Quit,
}

// new: after Darklands Restoration's LauncherResult (the host saves the whole settings, so no list of changed keys)
/// <summary>What the player chose and the settings to run with and to save.</summary>
public sealed record LauncherResult(LauncherChoice Choice, GameSettings Settings);

// new: after Darklands Restoration's ILauncherSurface, without the frameless window, the SoundFont file dialog and the tooltip timer
/// <summary>A window the launcher draws on and reads input from.</summary>
public interface ILauncherSurface
{
    /// <summary>The drawing area in pixels.</summary>
    (int Width, int Height) Size { get; }

    /// <summary>Shows a finished frame: <paramref name="pixels"/> holds <see cref="Size"/> ARGB pixels, row by row.</summary>
    void Present(ReadOnlySpan<uint> pixels);

    /// <summary>Waits for input and returns what came (at least one item).</summary>
    IReadOnlyList<LauncherInput> Wait();

    /// <summary>Starts or stops typed-text input (an on-screen keyboard or input method may show).</summary>
    void TextInput(bool on);

    /// <summary>The clipboard's text, or null.</summary>
    string? Clipboard();

    /// <summary>
    /// Asks the system for a folder (its own dialog), given its title and where it opens; null when not available. The function returns null when
    /// the player cancelled and throws <see cref="NotSupportedException"/> (its message says why) when no dialog could be shown.
    /// </summary>
    Func<string, string, string?>? PickFolder { get; }
}

// new: after Darklands Restoration's LauncherInput records
/// <summary>An input event, in surface pixels.</summary>
public abstract record LauncherInput;

// new: after Darklands Restoration's PointerMoved
/// <summary>The pointer moved.</summary>
public sealed record PointerMoved(int X, int Y) : LauncherInput;

// new: after Darklands Restoration's PointerPressed
/// <summary>The button went down.</summary>
public sealed record PointerPressed(int X, int Y) : LauncherInput;

// new: after Darklands Restoration's PointerReleased
/// <summary>The button let go: a plate pressed and let go over itself acts then.</summary>
public sealed record PointerReleased(int X, int Y) : LauncherInput;

// new: v14e, a page's rows scrolled by the wheel
/// <summary>The wheel turned: positive steps away from the player (the rows go up: the page shows earlier rows), negative towards.</summary>
public sealed record WheelTurned(int Steps) : LauncherInput;

// new: after Darklands Restoration's KeyPressed
/// <summary>A key went down.</summary>
public sealed record KeyPressed(LauncherKey Key, bool Shift = false, bool Control = false) : LauncherInput;

// new: after Darklands Restoration's TextTyped
/// <summary>Text was typed (while <see cref="ILauncherSurface.TextInput"/> is on).</summary>
public sealed record TextTyped(string Text) : LauncherInput;

// new: after Darklands Restoration's PathDropped
/// <summary>A file or folder was dropped on the window.</summary>
public sealed record PathDropped(string Path) : LauncherInput;

// new: after Darklands Restoration's SurfaceResized
/// <summary>The surface changed size; draw again at the new <see cref="ILauncherSurface.Size"/>.</summary>
public sealed record SurfaceResized : LauncherInput;

// new: after Darklands Restoration's CloseRequested
/// <summary>The window's close button.</summary>
public sealed record CloseRequested : LauncherInput;

// new: after Darklands Restoration's LauncherKey
/// <summary>The keys the launcher reads.</summary>
public enum LauncherKey
{
    /// <summary>Up arrow.</summary>
    Up,

    /// <summary>Down arrow.</summary>
    Down,

    /// <summary>Left arrow.</summary>
    Left,

    /// <summary>Right arrow.</summary>
    Right,

    /// <summary>Enter.</summary>
    Enter,

    /// <summary>Escape.</summary>
    Escape,

    /// <summary>Tab.</summary>
    Tab,

    /// <summary>Backspace.</summary>
    Backspace,

    /// <summary>Ctrl+V or Shift+Insert.</summary>
    Paste,
}
