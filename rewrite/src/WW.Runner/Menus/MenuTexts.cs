using System.Globalization;

namespace WW.Runner.Menus;

/// <summary>
/// This program's own words (the settings menu, the main and in-game menus, the page of ours in the original's options book, the launcher, every key's
/// name, the notices of a game loaded) by key, with a translation laid over the English: a language pack's (its <c>ww:</c> keys, <see cref="PackKey"/>) over
/// a player's <c>translation.json</c>. A key neither gives keeps its English. The words are only drawn: the rows, the settings file, saves and replays keep
/// reading the English names and the file's values.
/// </summary>
/// <remarks>
/// The keys are dotted ids that do not change with the English (<c>settings.row.windowSize.name</c>, <c>settings.value.townView.edges</c>,
/// <c>keys.Forward.name</c>, <c>keys.key.Left Shift</c>, <c>menus.main.continue</c>, <c>book.row.windowSize</c>, <c>launcher.button.play</c>,
/// <c>notice.modVersion</c>). In a translation file the first part is the section (<c>"settings": { "row.windowSize.name": ... }</c>); in a language pack
/// each is <c>ww:</c> and the key (a key name's by its id: <c>ww:keys.key.left-shift</c>), its Fluent id <c>ww-settings-row-windowsize-name</c>; the English
/// of every one is <c>rewrite/src/WW.Host.Common/Languages/ww.ftl</c>. A text is drawn exactly as written: with the game's own letters each character is the
/// game font's glyph of that code, so a translation with its own modded game fonts can use their encoding.
/// </remarks>
// new: a translation of our own texts
public sealed class MenuTexts
{
    private readonly IReadOnlyDictionary<string, string> _translated;

    private MenuTexts(IReadOnlyDictionary<string, string> translated) => _translated = translated;

    /// <summary>The prefix of our texts' keys in a language pack (<c>ww:settings.row.windowSize.name</c>).</summary>
    public const string PackPrefix = "ww:";

    /// <summary>The English: no translation.</summary>
    public static MenuTexts English { get; } = new(new Dictionary<string, string>());

    /// <summary>Every key with its English text.</summary>
    public static IReadOnlyDictionary<string, string> EnglishTable => LazyTable.Value;

    private static readonly Lazy<IReadOnlyDictionary<string, string>> LazyTable = new(Table);

    /// <summary>
    /// The translator's notes of the keys that have one, by key: where the text shows and what each argument is (the template's comment says them after the
    /// box, rewrite/packaging/the project's design notes). Every text of ours added since 1.2.0 has one (a test keeps it so).
    /// </summary>
    public static IReadOnlyDictionary<string, string> NoteTable => LazyNotes.Value;

    // the notes of the texts of ours that are not the multiplayer's (MultiplayerWords.Notes has those)
    // new: v18a (every text new in 1.2.0 says where it shows)
    private static readonly IReadOnlyDictionary<string, string> PlaceNotes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["menus.notice.followCamera"] = "short warning at the top of the third-person view, F7 returns to first person",
        ["menus.notice.strategicCamera"] = "short warning at the top of the strategic view, F7 returns to first person",
        ["settings.row.subtitles.name"] = "the settings' Display page (the game's settings menu and the launcher), a row's name under the Language row",
        ["settings.row.subtitles.help"] = "the settings' Display page, the help line under the rows while the Movie subtitles row is chosen (one line)",
    };

    private static readonly Lazy<IReadOnlyDictionary<string, string>> LazyNotes = new(() =>
        new Dictionary<string, string>(MultiplayerWords.Notes().Concat(PlaceNotes), StringComparer.Ordinal));

    /// <summary>The keys the translation gives (none: English).</summary>
    public IReadOnlyCollection<string> Given => [.. _translated.Keys];

    /// <summary>
    /// Called with each text the translation gives (not the English) as it is asked for: the host marks it as a translated text, so its log of the texts
    /// no key reached leaves it out. Null: nobody asks.
    /// </summary>
    public Action<string>? Said { get; init; }

    /// <summary>
    /// Called with each English text of ours it gives where the translation has none (filled where <see cref="Of"/> fills it): the host draws it as it is,
    /// never as the original behaves against the game's texts (v18a: a piece of an untranslated line of ours read as a game's pattern). Null: nobody asks.
    /// </summary>
    public Action<string>? Kept { get; init; }

    /// <summary>A key's text: the translation's, else the English; a key of neither is shown as itself (a test keeps every key used in the table).</summary>
    public string this[string key]
    {
        get
        {
            if (_translated.TryGetValue(key, out var text))
            {
                Said?.Invoke(text);
                return text;
            }
            if (EnglishTable.TryGetValue(key, out var english))
            {
                Kept?.Invoke(english);
                return english;
            }
            return key;
        }
    }

    /// <summary>Whether the table has the key (a text of ours, in English at least).</summary>
    public bool Has(string key) => EnglishTable.ContainsKey(key);

    /// <summary>A key's text with <c>{0}</c>, <c>{1}</c> ... replaced by the arguments (a translation may move them; a missing one is left as written).</summary>
    public string Of(string key, params string[] args)
    {
        var text = this[key];
        for (var i = 0; i < args.Length; i++)
        {
            text = text.Replace("{" + i.ToString(CultureInfo.InvariantCulture) + "}", args[i], StringComparison.Ordinal);
        }
        if (_translated.ContainsKey(key))
        {
            Said?.Invoke(text);
        }
        else if (EnglishTable.ContainsKey(key))
        {
            Kept?.Invoke(text);
        }
        return text;
    }

    /// <summary>
    /// A reason the content layer names (<see cref="WW.Content.TextReason"/>: a key and its arguments) in these words: each argument that is a reason of its own
    /// in words too, each other as written.
    /// </summary>
    public string Say(WW.Content.TextReason reason) =>
        Of(reason.Key, [.. reason.Args.Select(a => a is WW.Content.TextReason part ? Say(part) : Convert.ToString(a, CultureInfo.InvariantCulture) ?? "")]);

    /// <summary>Why <paramref name="e"/> stopped something, for the player: a game file's reason in these words (<see cref="WW.Content.ContentFormatException.Reason"/>), else its message.</summary>
    public string Why(Exception e) => e is WW.Content.ContentFormatException { Reason: { } reason } ? Say(reason) : e.Message;

    /// <summary>
    /// The words of a text written in English from the table's <paramref name="section"/> (a game folder's source, "GOG's registration", "a Wine prefix
    /// (/home/me/.wine)", a problem the launcher shows): the translation of the key whose English it is, the arguments of a text with <c>{0}</c> ... kept as
    /// written; a text of no key there is shown as it is.
    /// </summary>
    public string Shown(string english, string section)
    {
        foreach (var (key, text) in EnglishTable.Where(p => p.Key.StartsWith(section, StringComparison.Ordinal)))
        {
            if (text == english)
            {
                return this[key];
            }
            if (ArgumentsIn(text, english) is { } arguments)
            {
                return Of(key, arguments);
            }
        }
        return english;
    }

    // the arguments of english written from text (its {0}, {1} ... in order), each the shortest that fits; null when english is not text's
    private static string[]? ArgumentsIn(string text, string english)
    {
        var parts = new List<string>();
        var rest = text;
        for (var i = 0; rest.IndexOf($"{{{i}}}", StringComparison.Ordinal) is var at && at >= 0; i++)
        {
            parts.Add(rest[..at]);
            rest = rest[(at + 3)..];
        }
        parts.Add(rest);
        if (parts.Count == 1 || english.Length < parts[0].Length + parts[^1].Length
            || !english.StartsWith(parts[0], StringComparison.Ordinal) || !english.EndsWith(parts[^1], StringComparison.Ordinal))
        {
            return null;
        }
        var (from, end) = (parts[0].Length, english.Length - parts[^1].Length);
        var arguments = new List<string>();
        foreach (var between in parts.Skip(1).SkipLast(1))
        {
            var at = english.IndexOf(between, from, end - from, StringComparison.Ordinal);
            if (at < 0)
            {
                return null;
            }
            arguments.Add(english[from..at]);
            from = at + between.Length;
        }
        arguments.Add(english[from..end]);
        return [.. arguments];
    }

    /// <summary>
    /// These texts with <paramref name="over"/> laid over them (a language pack's words by our keys, <see cref="PackKey"/>): a key both give shows
    /// <paramref name="over"/>'s; a key neither gives keeps its English.
    /// </summary>
    public MenuTexts Over(IReadOnlyDictionary<string, string> over, Action<string>? said = null, Action<string>? kept = null)
    {
        var merged = new Dictionary<string, string>(_translated, StringComparer.Ordinal);
        foreach (var (key, text) in over.Where(p => EnglishTable.ContainsKey(p.Key)))
        {
            merged[key] = text;
        }
        return new MenuTexts(merged) { Said = said ?? Said, Kept = kept ?? Kept };
    }

    /// <summary>
    /// A text's key in a language pack: <see cref="PackPrefix"/> and the key (<c>ww:menus.main.continue</c>), a key name's by its id
    /// (<c>keys.key.Left Shift</c>: <c>ww:keys.key.left-shift</c>; the options book's <c>book.key.Keypad 8</c>: <c>ww:book.key.keypad-8</c>;
    /// <see cref="KeyNames.Id"/>).
    /// </summary>
    public static string PackKey(string key) =>
        PackPrefix + (KeyNamePrefixes.FirstOrDefault(p => key.StartsWith(p, StringComparison.Ordinal)) is { } prefix ? prefix + KeyNames.Id(key[prefix.Length..]) : key);

    /// <summary>The prefixes of the key names' keys: the Keys page's (<c>keys.key.</c>) and the options book's key boxes' (<c>book.key.</c>).</summary>
    public static IReadOnlyList<string> KeyNamePrefixes { get; } = ["keys.key.", OptionsScreen.KeyNamePrefix];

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

    // the table: the settings' rows, keys and values (SettingRows), the options book's page of ours and its key names (OptionsScreen), the key names
    // (KeyNames), the launcher's words (LauncherTexts), the notices of a game loaded (ModsAtLoad), the pouch's lines (PouchLines), the texts the Fixed
    // rules put in place of the game's (CreationHelp), the item box's note of ours (ItemBoxLines), and the words that live nowhere else
    private static IReadOnlyDictionary<string, string> Table()
    {
        var table = new Dictionary<string, string>(Words, StringComparer.Ordinal);
        foreach (var (key, english) in SettingRows.Texts().Concat(OptionsScreen.Texts()).Concat(KeyNames.Texts()).Concat(LauncherTexts.Texts()).Concat(Mods.ModsAtLoad.Texts())
            .Concat(Core.Items.PouchLines.Texts()).Concat(Screens.CreationHelp.Texts()).Concat(Screens.ItemBoxLines.Texts()).Concat(MultiplayerWords.Texts()))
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
        ["menus.notice.followCamera"] = "Third person | Experimental - expect bugs | F7 back",
        ["menus.notice.strategicCamera"] = "Strategic | Experimental - expect bugs | F7 back",
        ["menus.notice.cannotStart"] = "Cannot start: {0}",
        ["menus.notice.noGameFolder"] = "No game folder: give one with --game DIR or in the settings file (paths.gameFolder)",
        ["menus.notice.optionsBookOpen"] = "The options book is open: its exit ball closes it first",
        ["menus.notice.lookSwitched"] = "Interface look: {0} (Ctrl-F9 switches it)",
        // the help line of a member's second bar (the host's skin): the stamina now and at most, or the readied spell's school's name and its mana
        ["panel.bar.stamina"] = "Stamina {0}/{1}",
        ["panel.bar.mana"] = "Mana ({0}) {1}/{2}",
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
