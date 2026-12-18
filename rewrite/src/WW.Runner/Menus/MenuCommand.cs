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
    /// <summary>Main menu: MULTI-PLAYER CONNECT (5041), the multiplayer's setup wizard.</summary>
    Multiplayer,
    /// <summary>The setup wizard: the next page (the original's next button, <c>wolai/mpmain/nextup.bmp</c>).</summary>
    Next,
    /// <summary>The setup wizard: an entry of a page's list (argument: the entry), or a remembered entry of a page's box.</summary>
    Pick,
    /// <summary>The setup wizard: the chosen session's game info (6112 INFO).</summary>
    Info,
    /// <summary>The game room: the player's Ready box (6049).</summary>
    Ready,
    /// <summary>The game room: a safeguard choice (argument: the safeguard, <c>gSafeMode</c>: 0 Deathmatch to 3 Safe).</summary>
    Safeguard,
    /// <summary>The game room: a start town (argument: the town, 0 to 2).</summary>
    StartTown,
    /// <summary>The game room: the monsters' difficulty one step (argument: 0 down, 1 up).</summary>
    Difficulty,
    /// <summary>The game room: the encounters' frequency one step (argument: 0 down, 1 up).</summary>
    Encounters,
    /// <summary>The game room: the host starts the game (6006 Start Game).</summary>
    StartGame,
    /// <summary>The game room: the player leaves the session (6007 Exit).</summary>
    ExitRoom,
    /// <summary>A notice's button: the warning read.</summary>
    Ok,
    /// <summary>The game room: the chat box's line (a click puts the typing there).</summary>
    ChatLine,
    /// <summary>The game room: a player's portrait (its argument the portrait's number, -1 none); a click does nothing.</summary>
    Player,
    /// <summary>The game room: the host's talks option (argument: 0 Original, 1 Protect the talker; ours, D17).</summary>
    TalkOption,
    /// <summary>The game room: the host's time-phase option (argument: 0 Original, 1 Shared time-phase with the host's pause; ours, D18).</summary>
    TimePhaseOption,
    /// <summary>A session's host's menu: the player list (8512 Current Players; ours, R6).</summary>
    Players,
    /// <summary>A session's player's menu: leave the session (ours, R6, D29).</summary>
    Leave,
    /// <summary>The player list: kick a player (6009 Kick User; argument: its seat); in the question before it, kick it.</summary>
    Kick,
    /// <summary>The question before a kick: kick the player and ban it for the session (6010 Ban User; argument: its seat).</summary>
    Ban,
    /// <summary>Save the shared campaign and return to the main menu only after a successful write.</summary>
    SaveAndQuit,
    /// <summary>A campaign guest asks to leave their character at the inn.</summary>
    StayAtInn,
    /// <summary>Use a saved code to replace a lost campaign identity.</summary>
    LostKey,
    /// <summary>The host approves a verified guest key replacement.</summary>
    ApproveKey,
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
