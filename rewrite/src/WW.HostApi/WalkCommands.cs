namespace WW.HostApi;

/// <summary>
/// Commands beyond the walking buttons, including whether movement expires after the current tick.
/// </summary>
// new: replaces the console commands the original binds to p, w, Tab and the keypad's + and - (KeyboardOptions_SetDefaults_, config.c); its r (viewres)
// has no flag: the product's renderer has no half-size view; the attack key is ours
[Flags]
public enum WalkCommands : byte
{
    /// <summary>No command.</summary>
    None = 0,

    /// <summary>The pause key went down this frame (the original's p, <c>pause</c>): the warning card "paused" stands until it is closed.</summary>
    Pause = 1 << 0,

    /// <summary>The dialog window's key went down this frame (the original's w, <c>wizardeye</c>): the dialog window opens to ten lines, or closes to four.</summary>
    DialogWindow = 1 << 1,

    /// <summary>The y-axis key is held (the original's Tab, <c>+Y_axis_toggle</c>): its press and its release each switch what the mouse's up-down motion does.</summary>
    YAxisHeld = 1 << 2,

    /// <summary>The nearer view's key is held (the original's keypad -, <c>+viewdistin</c>): the view distance shrinks by a tile a frame, to 8.</summary>
    ViewDistanceIn = 1 << 3,

    /// <summary>The farther view's key is held (the original's keypad +, <c>+viewdistout</c>): the view distance grows by a tile a frame, to 16.</summary>
    ViewDistanceOut = 1 << 4,

    /// <summary>
    /// The attack key went down this frame (ours; the original has none): the steered member acts as a left click in the view would, on the creature under the
    /// pointer, else on the nearest hostile creature in reach in front of it.
    /// </summary>
    Attack = 1 << 5,

    /// <summary>Movement towards a local destination, valid for one simulation tick only.</summary>
    StrategicStep = 1 << 6,

    /// <summary>One strategic interaction with a specific object or peaceful NPC. Never repeat or choose a replacement.</summary>
    Interact = 1 << 7,

    /// <summary>One checked blow at the selected enemy. Never fall back to the nearest creature.</summary>
    Strike = Interact | Attack,

    /// <summary>Use an idle door or lift control once, subject to a fresh host check.</summary>
    StartPassage = Interact | StrategicStep,
}
