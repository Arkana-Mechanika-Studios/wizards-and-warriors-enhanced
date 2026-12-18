namespace WW.Runner.Menus;

/// <summary>
/// A menu of entries, one selected: the main menu and the in-game menu. The keys move the selection over the entries that can be chosen and choose it; a
/// click gives an entry's command through the layout. The host acts on the command chosen.
/// </summary>
/// <param name="title">The menu's title.</param>
/// <param name="items">The entries, in order.</param>
/// <param name="backCommand">What the Back key gives (the in-game menu resumes), None for nothing.</param>
// new: our own menus; the original's main menu (PlayDeep6_'s case 0, deep6.c) is not ported
public sealed class ListMenu(string title, IReadOnlyList<MenuItem> items, MenuCommand backCommand)
{
    /// <summary>The menu's title.</summary>
    public string Title { get; } = title;

    /// <summary>The entries.</summary>
    public IReadOnlyList<MenuItem> Items { get; } = items;

    /// <summary>The selected entry: the first that can be chosen at first.</summary>
    public int Selected { get; private set; } = Math.Max(0, items.ToList().FindIndex(i => i.Enabled));

    /// <summary>A line under the entries (what a choice could not do), empty for none.</summary>
    public string Notice { get; set; } = "";

    private bool _warnedAboutGifts;
    private bool _discardChanges;

    /// <summary>A campaign quits without writing personal files or automatically replacing the shared save.</summary>
    public bool ConfirmCampaignEnd(MenuTexts texts)
    {
        if (_discardChanges && Notice == texts["mp.campaign.quit"]) return true;
        Notice = texts["mp.campaign.quit"];
        _discardChanges = true;
        return false;
    }

    /// <summary>Allow a second Quit in this menu to end a session with an unfinished hand-in.</summary>
    public bool ConfirmSessionEnd(bool unfinishedGift, MenuTexts texts)
    {
        if (!unfinishedGift || _warnedAboutGifts)
        {
            return true;
        }
        Notice = texts["mp.notice.giftPending"];
        _warnedAboutGifts = true;
        return false;
    }

    /// <summary>The main menu: continue (when there is a save), new game (party creation, the inn, the village), load, settings, quit; in a translation's words (null: English).</summary>
    /// <remarks>With <paramref name="multiplayer"/> (the string table's 5041, MULTI-PLAYER CONNECT) an entry for the multiplayer's wizard after the load.</remarks>
    public static ListMenu Main(bool canContinue, bool canStartNew, bool canLoad, MenuTexts? texts = null, string? multiplayer = null)
    {
        var t = texts ?? MenuTexts.English;
        return new(t["menus.main.title"],
        [
            new(MenuCommand.Continue, t["menus.main.continue"], canContinue),
            new(MenuCommand.NewGame, t["menus.main.newGame"], canStartNew),
            new(MenuCommand.Load, t["menus.main.load"], canLoad),
            .. multiplayer is null ? Array.Empty<MenuItem>() : [new MenuItem(MenuCommand.Multiplayer, multiplayer, canStartNew)],
            new(MenuCommand.Settings, t["menus.main.settings"]),
            new(MenuCommand.Quit, t["menus.main.quit"]),
        ], MenuCommand.None);
    }

    /// <summary>The in-game menu: resume, save, load, settings, quit to the main menu; Back resumes; in a translation's words (null: English).</summary>
    public static ListMenu InGame(bool canSave, MenuTexts? texts = null)
    {
        var t = texts ?? MenuTexts.English;
        return new(t["menus.paused.title"],
        [
            new(MenuCommand.Resume, t["menus.paused.resume"]),
            new(MenuCommand.Save, t["menus.paused.save"], canSave),
            new(MenuCommand.Load, t["menus.paused.load"], canSave),
            new(MenuCommand.Settings, t["menus.paused.settings"]),
            new(MenuCommand.MainMenu, t["menus.paused.mainMenu"]),
        ], MenuCommand.Resume);
    }

    /// <summary>
    /// A session's in-game menu, which does not pause the game (R6, D29): the host's has Resume, the player list (<paramref name="players"/>: 8512 Current
    /// Players), the settings and the quit to the main menu (the session ends for everyone, as before); a player's (<paramref name="players"/> null) Resume
    /// and Leave the session. Back resumes.
    /// </summary>
    // new: R6 (the original's network game had no menu over its world)
    public static ListMenu InSession(MenuTexts texts, string? players, bool campaign = false)
    {
        ArgumentNullException.ThrowIfNull(texts);
        IReadOnlyList<MenuItem> items = players is null
            ?
            [
                new(MenuCommand.Resume, texts["menus.paused.resume"]),
                .. campaign ? new[] { new MenuItem(MenuCommand.StayAtInn, texts["mp.campaign.inn"]) } : Array.Empty<MenuItem>(),
                new(MenuCommand.Leave, texts["mp.menu.leave"]),
            ]
            :
            [
                new(MenuCommand.Resume, texts["menus.paused.resume"]),
                new(MenuCommand.Players, players),
                .. campaign ? new[] { new MenuItem(MenuCommand.Save, texts["mp.campaign.save"]) } : Array.Empty<MenuItem>(),
                new(MenuCommand.Settings, texts["menus.paused.settings"]),
                .. campaign ? new[] { new MenuItem(MenuCommand.SaveAndQuit, texts["mp.campaign.saveQuit"]) } : Array.Empty<MenuItem>(),
                new(MenuCommand.MainMenu, texts[campaign ? "mp.campaign.discard" : "menus.paused.mainMenu"]),
            ];
        return new(texts["mp.menu.title"], items, MenuCommand.Resume);
    }

    /// <summary>The tooltips of a session's menu's entries of ours, by "Command:argument" (none for the others).</summary>
    // new: R6 (tooltips where buttons are new)
    public static IReadOnlyDictionary<string, string> SessionTips(MenuTexts texts, bool campaign = false) => new Dictionary<string, string>
    {
        [$"{MenuCommand.Resume}:0"] = texts["mp.tip.menuResume"],
        [$"{MenuCommand.Players}:0"] = texts["mp.tip.players"],
        [$"{MenuCommand.Leave}:0"] = texts[campaign ? "mp.tip.campaignLeave" : "mp.tip.leave"],
        [$"{MenuCommand.StayAtInn}:0"] = texts["mp.tip.inn"],
        [$"{MenuCommand.SaveAndQuit}:0"] = texts["mp.tip.saveQuit"],
    };

    /// <summary>A key: Up and Down move over the entries that can be chosen, Enter gives the selected one's command, Back the menu's back command.</summary>
    public MenuCommand Press(MenuKey key)
    {
        switch (key)
        {
            case MenuKey.Up:
                Move(-1);
                return MenuCommand.None;
            case MenuKey.Down:
                Move(1);
                return MenuCommand.None;
            case MenuKey.Enter:
                return Items[Selected].Enabled ? Items[Selected].Command : MenuCommand.None;
            case MenuKey.Back:
                return backCommand;
            default:
                return MenuCommand.None;
        }
    }

    /// <summary>A click on an element: the entry with that command is selected and its command given, unless it cannot be chosen.</summary>
    public MenuCommand Click(MenuCommand command)
    {
        var at = Items.ToList().FindIndex(i => i.Command == command);
        if (at < 0 || !Items[at].Enabled)
        {
            return MenuCommand.None;
        }
        Selected = at;
        return command;
    }

    // the next entry that can be chosen in a direction, wrapping round; none moves when none can be chosen
    private void Move(int step)
    {
        for (var tried = 1; tried <= Items.Count; tried++)
        {
            var at = ((Selected + (step * tried)) % Items.Count + Items.Count) % Items.Count;
            if (Items[at].Enabled)
            {
                Selected = at;
                return;
            }
        }
    }
}
