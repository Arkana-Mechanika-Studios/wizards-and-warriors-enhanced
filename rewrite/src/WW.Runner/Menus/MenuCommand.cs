namespace WW.Runner.Menus;

/// <summary>
/// The menus' named commands: what a click on an element or a key gives. A layout puts them on the screen; the models never see a place.
/// </summary>
// new: our own menus' commands; the original's main menu and options book are its own screens (deep6.c's case 0, config.c), not ported
public enum MenuCommand
{
    /// <summary>Nothing (text).</summary>
    None = 0,
    /// <summary>Main menu: go on from the last save.</summary>
    Continue,
    /// <summary>Main menu: a new game (party creation, then the inn).</summary>
    NewGame,
    /// <summary>Main and in-game menu: the load screen (the save/load screen).</summary>
    Load,
    /// <summary>Main and in-game menu: the settings.</summary>
    Settings,
    /// <summary>Main menu: end the program.</summary>
    Quit,
    /// <summary>In-game menu: back to the game.</summary>
    Resume,
    /// <summary>In-game menu: the save screen (the save/load screen).</summary>
    Save,
    /// <summary>In-game menu: leave the game for the main menu.</summary>
    MainMenu,
    /// <summary>Settings: back to the menu that opened them, unapplied changes dropped.</summary>
    Back,
    /// <summary>Settings: show a page (argument: the page).</summary>
    Tab,
    /// <summary>Settings: select a row (argument: the row).</summary>
    Row,
    /// <summary>Settings: the row's value one step down (argument: the row).</summary>
    Decrease,
    /// <summary>Settings: the row's value one step up, or a key row's next key pressed binds it (argument: the row).</summary>
    Increase,
    /// <summary>Settings: keep the changes (saved to the settings file and applied).</summary>
    Apply,
    /// <summary>Settings: this page's values back to their defaults (not yet applied).</summary>
    Defaults,
}

/// <summary>The keys a menu reads, whatever the host's keys are.</summary>
// new: the menus' own keys
public enum MenuKey
{
    /// <summary>No key.</summary>
    None = 0,
    /// <summary>The selection one up.</summary>
    Up,
    /// <summary>The selection one down.</summary>
    Down,
    /// <summary>A value one step down; the page before.</summary>
    Left,
    /// <summary>A value one step up; the page after.</summary>
    Right,
    /// <summary>The selected element's command.</summary>
    Enter,
    /// <summary>Back (the in-game menu resumes, the settings go back).</summary>
    Back,
}

/// <summary>One entry of a list menu: its command, label and whether it can be chosen now.</summary>
/// <param name="Command">What choosing it gives.</param>
/// <param name="Label">What it says.</param>
/// <param name="Enabled">It can be chosen (a continue without a save cannot).</param>
// new: an entry of our own menus
public sealed record MenuItem(MenuCommand Command, string Label, bool Enabled = true);
