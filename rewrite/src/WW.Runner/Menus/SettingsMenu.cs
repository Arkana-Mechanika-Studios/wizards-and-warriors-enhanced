using WW.Core.RuleSets;

namespace WW.Runner.Menus;

/// <summary>
/// The settings menu: pages of rows (<see cref="SettingRows"/>) over a draft of the settings. Steps change the draft; Apply hands it to the host (which saves
/// it to the settings file and applies it, live or at the next start); Back drops it. A key row waits for the next key pressed and binds it.
/// </summary>
/// <param name="current">The settings in use.</param>
/// <param name="game">The game being played, whose rules the Gameplay page's "Rules for this game" switches; null: no game (the row is not shown).</param>
/// <param name="texts">The words its rows, buttons and lines are drawn in (<see cref="MenuTexts"/>).</param>
// new: our own settings menu; replaces the original's options book (ConFig_Display_, InitConFigBook_, config.c), which is not ported
public sealed class SettingsMenu(GameSettings current, IGameRules? game, MenuTexts texts)
{
    /// <summary>The menu without a game being played (no row of the game's rules).</summary>
    /// <param name="current">The settings in use.</param>
    public SettingsMenu(GameSettings current)
        : this(current, null, MenuTexts.English)
    {
    }

    /// <summary>The menu in English.</summary>
    /// <param name="current">The settings in use.</param>
    /// <param name="game">The game being played, or null.</param>
    public SettingsMenu(GameSettings current, IGameRules? game)
        : this(current, game, MenuTexts.English)
    {
    }

    // the row of the game's rules: not a setting of the file, an action on the game being played (asked once, then done)
    private readonly SettingRow? _gameRow = game is null ? null : new SettingRow("Gameplay", SettingRows.RulesForThisGame, (_, t) => RulesName(game!, t), (s, _) => s)
    {
        Id = "rulesForThisGame",
        Help = MenuTexts.EnglishTable["settings.row.rulesForThisGame.help"],
    };

    /// <summary>The words the menu is drawn in.</summary>
    public MenuTexts Texts { get; } = texts;

    /// <summary>The preset the player asked to switch the game to, waiting for the answer (Enter, or a click on the row again), or null.</summary>
    public RulePreset? Asked { get; private set; }

    /// <summary>Called with the preset's name in the file ("fixed", "classic") after the game's rules were switched (the host notes it in its recording).</summary>
    public Action<string>? RulesSwitched { get; set; }

    /// <summary>The bottom buttons, after the rows in the selection's order.</summary>
    public static IReadOnlyList<MenuCommand> Buttons { get; } = [MenuCommand.Apply, MenuCommand.Defaults, MenuCommand.Back];

    /// <summary>The settings in use (the last applied).</summary>
    public GameSettings Current { get; private set; } = current;

    /// <summary>The settings as edited.</summary>
    public GameSettings Draft { get; private set; } = current;

    /// <summary>The page shown.</summary>
    public int Page { get; private set; }

    /// <summary>The selected row of the page, or past the rows a bottom button (<see cref="Buttons"/>).</summary>
    public int Selected { get; private set; }

    /// <summary>The key action waiting for its next key, or null.</summary>
    public string? Binding { get; private set; }

    /// <summary>The menu was left (Back): the draft is dropped.</summary>
    public bool Closed { get; private set; }

    /// <summary>A line under the rows (what Apply did), empty for none.</summary>
    public string Notice { get; private set; } = "";

    /// <summary>The row the pointer is over (its explanation is shown), or null.</summary>
    public int? Hovered { get; private set; }

    /// <summary>The line under the rows: the notice, else the hovered row's explanation, else the selected row's, else what the * means.</summary>
    public string Line => Notice.Length > 0 ? Notice
        : (Hovered ?? Selected) is var at && at >= 0 && at < Rows.Count && Rows[at].Help.Length > 0 ? Rows[at].HelpIn(Texts)
        : Texts["settings.notice.restartMark"];

    /// <summary>The pointer is over a row (null: over none); a key pressed after it gives the line back to the selected row.</summary>
    public void Hover(int? row) => Hovered = row is { } r && r >= 0 && r < Rows.Count ? r : null;

    /// <summary>
    /// The row of the language (<see cref="SettingRows.LanguageRow"/>, over the language packs the host found), or null: the host gives no list and the row is
    /// not shown.
    /// </summary>
    public SettingRow? LanguageRow { get; init; }

    /// <summary>
    /// The page's rows (the Display page with the language after the interface text where the host gives it; the Gameplay page with the game's rules after
    /// the rules of new games, while a game is played).
    /// </summary>
    public IReadOnlyList<SettingRow> Rows => _gameRow is { } row && SettingRows.Pages[Page] == row.Page
        ? [.. SettingRows.Of(Page).SelectMany(r => r.Label == SettingRows.RulesForNewGames ? new[] { r, row } : [r])]
        : SettingRows.WithLanguage(SettingRows.Of(Page), LanguageRow);

    /// <summary>The draft differs from the settings in use.</summary>
    public bool Changed => Serialized(Draft) != Serialized(Current);

    /// <summary>Called with the settings applied (to save and apply them) and the rows whose change shows only after a restart.</summary>
    public Action<GameSettings, IReadOnlyList<string>>? Applied { get; set; }

    /// <summary>A key: Up and Down move over the rows and buttons, Left and Right step the selected row (or change the page on a button), Enter does the selected
    /// row's or button's command, Back leaves.</summary>
    public void Press(MenuKey key)
    {
        if (Binding is not null)
        {
            // waiting for a key to bind: Back gives up
            Binding = key == MenuKey.Back ? null : Binding;
            return;
        }
        if (Asked is not null && key != MenuKey.Enter)
        {
            // the rules' question: any other key keeps the game's rules
            (Asked, Notice) = (null, Texts["settings.notice.rulesKept"]);
            return;
        }
        var count = Rows.Count + Buttons.Count;
        Hovered = null;
        switch (key)
        {
            case MenuKey.Up:
                Selected = (Selected + count - 1) % count;
                break;
            case MenuKey.Down:
                Selected = (Selected + 1) % count;
                break;
            case MenuKey.Left or MenuKey.Right when Selected < Rows.Count:
                Do(key == MenuKey.Left ? MenuCommand.Decrease : MenuCommand.Increase, Selected);
                break;
            case MenuKey.Left or MenuKey.Right:
                Do(MenuCommand.Tab, (Page + (key == MenuKey.Left ? SettingRows.Pages.Count - 1 : 1)) % SettingRows.Pages.Count);
                break;
            case MenuKey.Enter when Selected < Rows.Count:
                Do(MenuCommand.Increase, Selected);
                break;
            case MenuKey.Enter:
                Do(Buttons[Selected - Rows.Count], 0);
                break;
            case MenuKey.Back:
                Do(MenuCommand.Back, 0);
                break;
        }
    }

    /// <summary>A command with its argument (a click through the layout, or a key).</summary>
    public void Do(MenuCommand command, int argument)
    {
        Notice = "";
        if (Asked is { } asked && TheGameRow(command, argument) is not null)
        {
            Answered(asked);
            return;
        }
        Asked = null;
        if (TheGameRow(command, argument) is not null)
        {
            Ask();
            return;
        }
        switch (command)
        {
            case MenuCommand.Tab when argument >= 0 && argument < SettingRows.Pages.Count:
                // a bottom button stays selected (the keys page through on it); else the first row
                var button = Selected - Rows.Count;
                (Page, Binding, Hovered) = (argument, null, null);
                Selected = button >= 0 ? Rows.Count + button : 0;
                break;
            case MenuCommand.Row when argument >= 0 && argument < Rows.Count:
                Selected = argument;
                break;
            case MenuCommand.Increase or MenuCommand.Decrease when argument >= 0 && argument < Rows.Count:
                Selected = argument;
                var row = Rows[argument];
                if (row.KeyAction is { } action && command == MenuCommand.Increase)
                {
                    Binding = action;
                    Notice = Texts.Of("settings.notice.pressKey", row.NameIn(Texts));
                }
                else
                {
                    Draft = row.Step(Draft, command == MenuCommand.Increase ? 1 : -1);
                }
                break;
            case MenuCommand.Defaults:
                Draft = SettingRows.Defaults(Draft, Page);
                break;
            case MenuCommand.Apply:
                Apply();
                break;
            case MenuCommand.Back:
                Closed = true;
                break;
        }
    }

    /// <summary>A key went down while a key row waits: it is bound to that action alone (taken from any other action that had it).</summary>
    /// <param name="keyName">The key's name in the host's key names.</param>
    /// <returns>Whether the key was taken.</returns>
    public bool KeyPressed(string keyName)
    {
        if (Binding is not { } action || string.IsNullOrWhiteSpace(keyName))
        {
            return false;
        }
        // a chord (Alt+T) for the program's own keys; every other action takes the key without its modifiers
        var key = KeySettings.ChordActions.Contains(action) ? keyName : KeySettings.Bare(keyName);
        Draft = Draft with { Keys = Draft.Keys.Bound(action, key) };
        Binding = null;
        return true;
    }

    /// <summary>
    /// The interface look was switched while the menu is open (its key): the settings in use are <paramref name="applied"/>, and the draft takes its look (the
    /// look and every part it sets) and keeps its other edits.
    /// </summary>
    public void LookChanged(GameSettings applied)
    {
        Current = applied;
        var parts = InterfaceLooks.Parts.Aggregate(Draft, (d, p) => p.Set(d, p.Get(applied)));
        Draft = parts with { Display = parts.Display with { InterfaceLook = applied.Display.InterfaceLook, EnhancedLook = applied.Display.EnhancedLook } };
        Notice = Texts.Of("settings.notice.look", applied.LookName(Texts));
    }

    // the game's rules row's step or value (null for any other command or row)
    private SettingRow? TheGameRow(MenuCommand command, int argument) =>
        command is MenuCommand.Increase or MenuCommand.Decrease && argument >= 0 && argument < Rows.Count && ReferenceEquals(Rows[argument], _gameRow) ? _gameRow : null;

    // a step of the game's rules row: the question, or why the rules cannot be switched now
    private void Ask()
    {
        Selected = Rows.ToList().IndexOf(_gameRow!);
        var to = game!.Rules.Preset == RulePreset.Fixed ? RulePreset.Classic : RulePreset.Fixed;
        if (game.RulesRefusal(Texts) is { } refusal)
        {
            Notice = refusal;
            return;
        }
        Asked = to;
        Notice = Texts.Of("settings.notice.askRules", Texts[$"settings.value.rules.{RulePresets.Name(to)}"]);
    }

    // the answer: the game switched (or why not)
    private void Answered(RulePreset to)
    {
        Asked = null;
        var result = game!.SwitchRules(to, Texts);
        Notice = result;
        if (game.Rules.Preset == to)
        {
            RulesSwitched?.Invoke(RulePresets.Name(to));
        }
    }

    // the draft becomes the settings in use; the host saves and applies it
    private void Apply()
    {
        var restart = SettingRows.All.Append(LanguageRow).OfType<SettingRow>().Where(r => r.Restart && r.Value(Draft) != r.Value(Current)).ToList();
        Current = Draft;
        Notice = restart.Count == 0 ? Texts["settings.notice.applied"]
            : Texts.Of("settings.notice.appliedRestart", string.Join(", ", restart.Select(r => r.NameIn(Texts))));
        Applied?.Invoke(Current, [.. restart.Select(r => r.Label)]);
    }

    // the game's rules in the menu's words: the preset's name, and the switches set otherwise by their ids (GameRules.ToString's form)
    private static string RulesName(IGameRules game, MenuTexts texts)
    {
        var preset = texts[$"settings.value.rules.{RulePresets.Name(game.Rules.Preset)}"];
        var line = game.Rules.ToString();
        return line.StartsWith(game.Rules.Preset.ToString(), StringComparison.Ordinal) ? preset + line[game.Rules.Preset.ToString().Length..] : line;
    }

    // the settings as text, to compare two of them by value (records holding lists compare by reference)
    private static string Serialized(GameSettings s) => string.Join("|", SettingRows.All.Select(r => r.Value(s)));
}
