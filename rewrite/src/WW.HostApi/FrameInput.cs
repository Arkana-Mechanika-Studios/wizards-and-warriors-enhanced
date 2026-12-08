namespace WW.HostApi;

/// <summary>
/// Everything a host hands to the game for one frame: plain data, no behaviour, no game types.
/// First sketch of the host interface; fields are added only when a slice needs them.
/// </summary>
// new: replaces the original's direct polling of the keyboard, mouse and clock (CheckW95Msg_ and the Win32 message pump)
public readonly record struct FrameInput(
    uint FrameNumber,
    uint ElapsedMilliseconds,
    ushort PressedButtons,
    short MouseX,
    short MouseY,
    int PickedObjectId)
{
    /// <summary>What the mouse buttons did since the last frame: a 2D screen reads the cursor (<see cref="MouseX"/>, <see cref="MouseY"/>) and these.</summary>
    public PointerButtons Pointer { get; init; }

    /// <summary>
    /// The keys typed since the last frame, in order, as the game's key codes: a character's Latin-1 code, 8 backspace, 13 enter, 27 escape. The
    /// talk and the text requests read them.
    /// </summary>
    public TypedKeys Typed { get; init; }

    /// <summary>
    /// The mouse's motion since the last frame, sideways and up-down, in the platform's counts: the look reads it as the original reads the
    /// platform's (<c>GetMouseDelta_</c>). A host without a mouse leaves it 0.
    /// </summary>
    public short MouseMoveX { get; init; }

    /// <summary>The up-down half of the mouse's motion (<see cref="MouseMoveX"/>): down is positive, as the platform's.</summary>
    public short MouseMoveY { get; init; }

    /// <summary>The mode hot key that went down this frame, if any.</summary>
    public WalkHotKey HotKey { get; init; }

    /// <summary>
    /// The safe mode's override key is held (the original's Ctrl keys, bound to <c>+safemode_override</c>): a click on a member's portrait uses the readied
    /// spell or item on that member, and the safe mode lets a click harm a friend.
    /// </summary>
    public bool SafeModeOverride { get; init; }

    /// <summary>The key commands of this frame beyond the buttons: the pause, the dialog window, the mouse's y-axis and the view distance.</summary>
    public WalkCommands Commands { get; init; }

    /// <summary>
    /// The columns a screen that can widen (the town's hub) may use beyond the 640 x 480 screen's width, at the interface's scale in the host's window
    /// (even); 0: the original's 4:3 screen (a replay, a 4:3 window, the setting off). The cursor's <see cref="MouseX"/> is then on that wider screen.
    /// </summary>
    public short WideColumns { get; init; }

    /// <summary>The view <see cref="PickedObjectId"/> was picked in: the game's own camera, or a tactical view (a registered difference: <see cref="HostApi.PickSource"/>).</summary>
    public PickSource PickSource { get; init; }
}
