namespace WW.Runner.Menus;

/// <summary>
/// The launcher's own words (<see cref="MenuTexts"/>' <c>launcher.</c> keys): its title, pages, the Files page's rows and lines, the Mods page's values, its
/// notices and buttons, and where a game folder was found. The launcher (WW.Launcher) draws them by key; the rows of the other pages are
/// <see cref="SettingRows"/>' own, by theirs. Its words live here, beside the table, because the launcher builds on this project.
/// </summary>
// new: not in the original (the launcher is ours, after Darklands Restoration's)
public static class LauncherTexts
{
    /// <summary>The section of a game folder's source ("Found: GOG's registration."): <see cref="MenuTexts.Shown"/> finds its key by its English.</summary>
    public const string SourceSection = "launcher.source.";

    /// <summary>The section of the problems the launcher is shown with (why the game could not start), which it shows by <see cref="MenuTexts.Shown"/>.</summary>
    public const string ProblemSection = "launcher.problem.";

    /// <summary>The section of the notices the launcher is shown with (where the settings are kept), which it shows by <see cref="MenuTexts.Shown"/>.</summary>
    public const string NoticeSection = "launcher.notice.";

    /// <summary>The launcher's words by key, with their English.</summary>
    internal static IEnumerable<(string Key, string English)> Texts() =>
    [
        ("launcher.title", "WIZARDS & WARRIORS"),
        ("launcher.subtitle", "Enhanced – setup   v{0}"),
        ("launcher.page.files", "Files"),
        ("launcher.page.mods", "Mods"),
        ("launcher.heading.advanced", "Advanced"),
        ("launcher.heading.noMods", "No mod is installed (packs/mods beside the program)"),
        ("launcher.row.gameFolder", "Game folder"),
        ("launcher.row.saveFolder", "Saves folder"),
        ("launcher.row.savesKept", "Saves kept"),
        ("launcher.row.settingsFile", "Settings file"),
        ("launcher.value.setBy", "{0}  (set by {1})"),
        ("launcher.value.notSet", "(not set)"),
        ("launcher.value.default", "{0}  (default)"),
        ("launcher.value.savesInGame", "in the game folder"),
        ("launcher.value.savesBeside", "beside the program"),
        ("launcher.value.modOn", "Plays in new games"),
        ("launcher.value.modOnLook", "Applies to every game"),
        ("launcher.value.modOff", "Off"),
        ("launcher.value.modClashing", "Plays in new games: clashes"),
        ("launcher.value.modRefused", "Not usable"),
        ("launcher.value.modMissing", "Chosen, not installed"),
        ("launcher.help.modRefused", "The program does not use this mod: {0}"),
        ("launcher.help.mod", "Whether new games play {0} (packs.mods: \"{1}\"). A saved game keeps its own mods."),
        ("launcher.help.modLook", "Whether every game shows {0}, a saved one too (packs.mods: \"{1}\"). It changes only pictures: no save needs it."),
        ("launcher.refused.noModJson", "{0}: no mod.json, so it is not a mod (see SETTINGS.md, Packs)"),
        ("launcher.refused.noPackJson", "{0}: no pack.json, so it is not a language pack (see LOCALISATION.md)"),
        ("launcher.refused.other", "{0}: not used: {1}"),
        ("launcher.help.modMissing", "The settings choose the mod \"{0}\", which is not installed in packs/mods: new games play without it. A step drops it."),
        ("launcher.hint.saves", "Your saves go here."),
        ("launcher.hint.setBy", "Set by {0}: change it there."),
        ("launcher.hint.gameFolderNotWritable", "Game folder is read-only: saves stay by the program."),
        ("launcher.hint.sharedWithOriginal", "In the original's save folder: both games use it."),
        ("launcher.hint.besideProgram", "Saves go to the saves folder next to this program."),
        ("launcher.hint.noGameFound", "Not found: Browse, type or drop the folder here."),
        ("launcher.hint.noGameInFolder", "No game here (needs deep6.exe and the data files)."),
        ("launcher.hint.exeRefused", "This deep6.exe is not supported (see the note below)."),
        ("launcher.hint.gogFolderGone", "GOG's folder is gone: Browse to where the game is now."),
        ("launcher.hint.found", "Found: {0}."),
        ("launcher.hint.aGameFolder", "A game folder."),
        ("launcher.hint.uses", "Uses {0}."),
        ("launcher.button.browse", "Browse…"),
        ("launcher.button.quit", "Save and quit"),
        ("launcher.button.play", "Play"),
        ("launcher.keys", "Tab: page   Up/Down: row   Left/Right: change   Esc: quit   * after restart"),
        ("launcher.report.lead", "Something broken? "),
        ("launcher.report.link", "make a problem report"),
        ("launcher.reason.welcome", "Welcome. Check the folders, then press Play. Hold Shift at the start, or run with --setup, to come back here."),
        ("launcher.reason.notFound", "Wizards & Warriors was not found. Browse to your Wizards & Warriors folder (the one with deep6.exe)."),
        ("launcher.notice.gogGone", "GOG lists the game at {0}, which is no longer there: Browse to where it is now."),
        ("launcher.notice.chooseGameFirst", "Choose the folder with your copy of Wizards & Warriors first."),
        ("launcher.notice.rowFixed", "{0} is set by {1} on the command line: change it there."),
        ("launcher.notice.modsClash", "These mods cannot be played together: {0}. Untick one of them."),
        ("launcher.notice.gameFolderFixed", "The game folder is set by {0}: change it there."),
        ("launcher.notice.saveFolderFixed", "The saves folder is set by {0}: change it there."),
        ("launcher.notice.savesKeptFixed", "The saves place is set by {0}: change it there."),
        ("launcher.notice.settingsFilePlace", "The settings file's place is set by --settings or WW_SETTINGS, not here."),
        ("launcher.notice.folderFixed", "This folder is set by {0}: change it there."),
        ("launcher.notice.typeFolder", "Type or paste (Ctrl+V) the folder, or drop it on this window."),
        ("launcher.notice.noFolderDialog", "{0} Type or paste the folder, or drop it on this window."),
        ("launcher.notice.savesNotInGame", "Saves are never kept in the game folder: choose another folder."),
        ("launcher.notice.noGameIn", "{0} holds no Wizards & Warriors ({1} and its data files)."),
        ("launcher.notice.appData", "The program's folder cannot be written: settings and saves are in {0}."),
        ("launcher.notice.settingsMoved", "Settings read once from {0}; from now on they are kept beside the program."),
        (ProblemSection + "cannotStart", "The game could not start: {0}"),
        (ProblemSection + "crash", "The game stopped with an error ({0}: {1}). The log is in the logs folder; the link below makes a problem report."),
        (ProblemSection + "hang", "The game got stuck in a turn and was stopped after {0} seconds. The link below makes a problem report with the session's recording. Play starts the program afresh."),
        ("launcher.dialog.gameFolder", "Choose your Wizards & Warriors folder (the one with deep6.exe, or the GOG or Steam install folder)"),
        ("launcher.dialog.saveFolder", "Choose the folder for your saves"),
        (SourceSection + "programFolder", "the program's folder"),
        (SourceSection + "aboveProgram", "the folder above the program"),
        (SourceSection + "insideProgram", "a folder inside the program's folder"),
        (SourceSection + "gogRegistration", "GOG's registration"),
        (SourceSection + "steamLibrary", "Steam's library"),
        (SourceSection + "gogDefault", "GOG's default folder"),
        (SourceSection + "steamDefault", "Steam's default folder"),
        (SourceSection + "usual", "a usual folder"),
        (SourceSection + "heroic", "Heroic's installed games"),
        (SourceSection + "linuxUsual", "a GOG / Heroic / Lutris folder"),
        (SourceSection + "winePrefix", "a Wine prefix ({0})"),
    ];

    /// <summary>A game folder's source in English by its id (<c>launcher.source.ID</c>; with an argument, as <see cref="MenuTexts.Of"/> fills it).</summary>
    public static string Source(string id, params string[] args) => MenuTexts.English.Of(SourceSection + id, args);
}
