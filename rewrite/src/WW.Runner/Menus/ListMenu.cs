namespace WW.Runner.Menus;

/// <summary>
/// A menu of entries, one selected: the main menu and the in-game menu. The keys move the selection over the entries that can be chosen and choose it; a
/// click gives an entry's command through the layout. The host acts on the command chosen.
/// </summary>
/// <param name="title">The menu's title.</param>
/// <param name="items">The entries, in order.</param>
/// <param name="backCommand">What the Back key gives (the in-game menu resumes), None for nothing.</param>
// new: our own menus; the original's main menu (PlayDeep6_'s case 0, deep6.c) is not ported
public sealed class ListMenu(string title, IReadOnlyList<MenuItem> items, MenuCommand backCommand = MenuCommand.None)
{
    /// <summary>The menu's title.</summary>
    public string Title { get; } = title;

    /// <summary>The entries.</summary>
    public IReadOnlyList<MenuItem> Items { get; } = items;

    /// <summary>The selected entry: the first that can be chosen at first.</summary>
    public int Selected { get; private set; } = Math.Max(0, items.ToList().FindIndex(i => i.Enabled));

    /// <summary>A line under the entries (what a choice could not do), empty for none.</summary>
    public string Notice { get; set; } = "";

    /// <summary>The main menu: continue (when there is a save), new game (party creation, the inn, the village), load, settings, quit.</summary>
    public static ListMenu Main(bool canContinue, bool canStartNew, bool canLoad) => new("Wizards & Warriors",
    [
        new(MenuCommand.Continue, "Continue", canContinue),
        new(MenuCommand.NewGame, "New game", canStartNew),
        new(MenuCommand.Load, "Load", canLoad),
        new(MenuCommand.Settings, "Settings"),
        new(MenuCommand.Quit, "Quit"),
    ]);

    /// <summary>The in-game menu: resume, save, load, settings, quit to the main menu; Back resumes.</summary>
    public static ListMenu InGame(bool canSave) => new("Game paused",
    [
        new(MenuCommand.Resume, "Resume"),
        new(MenuCommand.Save, "Save", canSave),
        new(MenuCommand.Load, "Load", canSave),
        new(MenuCommand.Settings, "Settings"),
        new(MenuCommand.MainMenu, "Quit to the main menu"),
    ], MenuCommand.Resume);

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
