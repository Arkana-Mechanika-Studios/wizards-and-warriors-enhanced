using System.Globalization;

namespace WW.Runner.Menus;

/// <summary>
/// This program's own words in the game's window (the settings menu, the main and in-game menus, the page of ours in the original's options book, their
/// notices) by key, with a player's translation laid over the English. A key the translation leaves out keeps its English. The words are only drawn: the
/// rows, the settings file, saves and replays keep reading the English names and the file's values.
/// </summary>
/// <remarks>
/// The keys are dotted ids that do not change with the English (<c>settings.row.windowSize.name</c>, <c>settings.value.townView.edges</c>,
/// <c>keys.Forward.name</c>, <c>keys.key.Left Shift</c>, <c>menus.main.continue</c>, <c>book.row.windowSize</c>), so a language pack can take them as they
/// are. In a translation file the first part is the section (<c>"settings": { "row.windowSize.name": ... }</c>). A text is drawn exactly as written:
/// with the game's own letters each character is the game font's glyph of that code, so a translation with its own modded game fonts can use their encoding.
/// </remarks>
// new: a translation of our own texts
public sealed class MenuTexts
{
    private readonly IReadOnlyDictionary<string, string> _translated;

    private MenuTexts(IReadOnlyDictionary<string, string> translated) => _translated = translated;

    /// <summary>The English: no translation.</summary>
    public static MenuTexts English { get; } = new(new Dictionary<string, string>());

    /// <summary>Every key with its English text.</summary>
    public static IReadOnlyDictionary<string, string> EnglishTable => LazyTable.Value;

    private static readonly Lazy<IReadOnlyDictionary<string, string>> LazyTable = new(Table);

    /// <summary>The keys the translation gives (none: English).</summary>
    public IReadOnlyCollection<string> Given => [.. _translated.Keys];

    /// <summary>A key's text: the translation's, else the English; a key of neither is shown as itself (a test keeps every key used in the table).</summary>
    public string this[string key] => _translated.TryGetValue(key, out var text) ? text : EnglishTable.TryGetValue(key, out var english) ? english : key;

    /// <summary>A key's text with <c>{0}</c>, <c>{1}</c> ... replaced by the arguments (a translation may move them; a missing one is left as written).</summary>
    public string Of(string key, params string[] args)
    {
        var text = this[key];
        for (var i = 0; i < args.Length; i++)
        {
            text = text.Replace("{" + i.ToString(CultureInfo.InvariantCulture) + "}", args[i], StringComparison.Ordinal);
        }
        return text;
    }

    /// <summary>
    /// A translation of the keys in <paramref name="texts"/> (full keys, <c>settings.row.windowSize.name</c>); a key the table does not have is named in
    /// <paramref name="report"/> and left out.
    /// </summary>
    public static MenuTexts Translated(IEnumerable<KeyValuePair<string, string>> texts, string source, Action<string> report)
    {
        var translated = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, text) in texts)
        {
            if (EnglishTable.ContainsKey(key))
            {
                translated[key] = text;
            }
            else
            {
                report($"texts: {source}: no text has the key \"{key}\"; it is ignored");
            }
        }
        return new MenuTexts(translated);
    }

    // the table: the settings' rows, keys and values (SettingRows), the options book's page of ours (OptionsScreen), and the words that live nowhere else
    private static IReadOnlyDictionary<string, string> Table()
    {
        var table = new Dictionary<string, string>(Words, StringComparer.Ordinal);
        foreach (var (key, english) in SettingRows.Texts().Concat(OptionsScreen.Texts()))
        {
            table.Add(key, english);
        }
        return table;
    }

    // the menus', the settings' and the rules' words that are not a row's
    private static readonly IReadOnlyDictionary<string, string> Words = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // the main menu and the in-game menu (ListMenu)
        ["menus.main.title"] = "Wizards & Warriors",
        ["menus.main.continue"] = "Continue",
        ["menus.main.newGame"] = "New game",
        ["menus.main.load"] = "Load",
        ["menus.main.settings"] = "Settings",
        ["menus.main.quit"] = "Quit",
        ["menus.paused.title"] = "Game paused",
        ["menus.paused.resume"] = "Resume",
        ["menus.paused.save"] = "Save",
        ["menus.paused.load"] = "Load",
        ["menus.paused.settings"] = "Settings",
        ["menus.paused.mainMenu"] = "Quit to the main menu",
        // the menus' notices (the host's)
        ["menus.notice.loading"] = "Loading...",
        ["menus.notice.cannotStart"] = "Cannot start: {0}",
        ["menus.notice.noGameFolder"] = "No game folder: give one with --game DIR or in the settings file (paths.gameFolder)",
        ["menus.notice.optionsBookOpen"] = "The options book is open: its exit ball closes it first",
        ["menus.notice.lookSwitched"] = "Interface look: {0} (Ctrl-F9 switches it)",
        // the settings menu's buttons and lines (SettingsMenu, MenuScreens)
        ["settings.button.apply"] = "Apply",
        ["settings.button.defaults"] = "Defaults",
        ["settings.button.back"] = "Back",
        ["settings.button.decrease"] = "<",
        ["settings.button.increase"] = ">",
        ["settings.button.keyDefault"] = "def",
        ["settings.button.keySet"] = "set",
        ["settings.value.pressAKey"] = "press a key...",
        ["settings.value.size"] = "{0} x {1}",
        ["settings.value.times"] = "{0}x",
        ["settings.notice.restartMark"] = "* shows after a restart",
        ["settings.notice.pressKey"] = "Press a key for {0} (Escape gives up)",
        ["settings.notice.applied"] = "Applied",
        ["settings.notice.appliedRestart"] = "Applied; at the next start: {0}",
        ["settings.notice.look"] = "Interface look: {0}",
        ["settings.notice.rulesKept"] = "The game keeps its rules.",
        ["settings.notice.askRules"] = "Switch this game to {0}? A copy is kept, then it is saved as a new file. Enter or click again: switch; any other key: keep.",
        ["settings.row.rulesForThisGame.name"] = SettingRows.RulesForThisGame,
        ["settings.row.rulesForThisGame.help"] = "Switches the game being played; a copy is kept first.",
        // the game's rules switched from the settings (WalkGame.SwitchRules): why not, or what was done
        ["settings.rules.noFolder"] = "This game has no save folder: its rules cannot be switched.",
        ["settings.rules.inWorldOnly"] = "The rules can be switched in the world only, with no screen open.",
        ["settings.rules.noReload"] = "This game cannot be loaded again: its rules cannot be switched.",
        ["settings.rules.inFight"] = "Not in a fight: switch the rules when no creature is after the party.",
        ["settings.rules.noFreeSlot"] = "Every save slot is in use: free one to switch the rules (the game is saved as a new file).",
        ["settings.rules.already"] = "This game already plays {0}.",
        ["settings.rules.switched"] = "The game plays {0} now, saved in slot {1}; the game as it was is kept in {2}.",
    };
}
