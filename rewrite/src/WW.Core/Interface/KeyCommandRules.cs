namespace WW.Core.Interface;

/// <summary>
/// The rules of the key commands the walk's keys give beyond walking: the view distance's keys held (the keypad's + and -), the mouse's up-down axis switched
/// (Tab) and the dialog window opened or closed (w). Each is a pure step of the original's globals; the walk keeps the values.
/// </summary>
// orig: Process_RepeatingKeys_ (mouse.c), Cmd_ToggleY_, Cmd_WizardEyeToggle_ (cmd.c)
public static class KeyCommandRules
{
    /// <summary>The view distance's limits in tiles: the keys stop at them.</summary>
    public const int NearestView = 8, FarthestView = 16;

    /// <summary>The ready mode in which the dialog window's key does nothing: the trap's inspection (<c>gPCReadyMode</c> 0x24).</summary>
    public const int InspectMode = 0x24;

    /// <summary>The dialog window's sizes (<c>gDialogYSizeIndex</c>): the four lines, the ten lines pulled up over the view, the trap screen's.</summary>
    public const int SmallWindow = 0, TallWindow = 1, TrapWindow = 2;

    /// <summary>
    /// One turn of the held view distance keys: the nearer key takes a tile off above 8, then the farther key adds one below 16 (both held, both apply);
    /// <c>ResetSky</c> is whether either did (the sky is set up afresh: <c>gResetSkyFlag</c> 1, <c>gSkyType</c> -1).
    /// </summary>
    /// <param name="distance">The view distance in tiles (<c>gViewDist</c>).</param>
    /// <param name="nearer">The nearer view's key is held (<c>g_vd_in</c>).</param>
    /// <param name="farther">The farther view's key is held (<c>g_vd_out</c>).</param>
    // orig: Process_RepeatingKeys_ (mouse.c); as the original behaves, its first two tests (the third-person camera's zoom after them is bound to no key)
    // orig: Cmd_ViewDistIn_, Cmd_ViewDistOut_ (cmd.c) and their releases set the flags
    public static (int Distance, bool ResetSky) ViewDistance(int distance, bool nearer, bool farther)
    {
        var reset = false;
        if (nearer && distance > NearestView)
        {
            distance--;
            reset = true;
        }
        if (farther && distance < FarthestView)
        {
            distance++;
            reset = true;
        }
        return (distance, reset);
    }

    /// <summary>The mouse's up-down axis after the y-axis key's press or release: 1 (it walks) from anything but 1, else 0 (it tilts).</summary>
    /// <param name="axis">The axis now (<c>g_mouse_Y_axis</c>).</param>
    // orig: Cmd_ToggleY_ (cmd.c); cmp 1, setne; then a jump to ClearMouseFilter_ (the caller empties the look's history)
    public static int UpDownAxis(int axis) => axis != 1 ? 1 : 0;

    /// <summary>
    /// The dialog window's size the window's key asks for: the ten lines from the four (or from any size not above 0), the four from the ten; null when the key does
    /// nothing (the trap screen's window, or the steered member inspecting a trap).
    /// </summary>
    /// <param name="size">The window's size now (<c>gDialogYSizeIndex</c>).</param>
    /// <param name="readyMode">The steered member's ready mode (<c>gPCReadyMode[gPCaop]</c>).</param>
    // orig: Cmd_WizardEyeToggle_ (cmd.c); its tests of the world screen (gGamePLoc 1), gCMDOpsDisable and the key mode are the walk's (the
    // command runs in the world loop's key commands); then SetDialogWindow_(0) when the size is above 0, else SetDialogWindow_(1)
    public static int? DialogWindow(int size, int readyMode) => readyMode == InspectMode || size == TrapWindow ? null : size > 0 ? SmallWindow : TallWindow;
}
