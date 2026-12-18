using WW.HostApi;
using WW.Runner.Menus;

namespace WW.Host.Common;

/// <summary>
/// What the walk's loop (<c>WalkSession</c>) and the menus' host (<c>MenuHost</c>) need of a window: the size and pointer, the keys held and typed, the
/// wheel, and showing a picture. Each host implements it with its own library (SDL: <c>SdlWindow</c>); every "take" returns what happened since the last call.
/// </summary>
// new: no original counterpart; the seam between the host-neutral loops and a host's window
internal interface IHostWindow : IDisposable
{
    /// <summary>The window's size in its own units (the cursor's), which may differ from its pixels on a high-density display.</summary>
    (int Width, int Height) Size { get; }

    /// <summary>The window's size in pixels.</summary>
    (int Width, int Height) Pixels { get; }

    /// <summary>The display's refresh rate in hertz, or 0 when it is not known.</summary>
    float RefreshRate { get; }

    /// <summary>Shows the system's pointer, or hides it when the skin draws the game's.</summary>
    void SystemCursor(bool shown);

    /// <summary>The cursor's pixel in the window (the window's pixels), as of the last <see cref="PollEvents"/>.</summary>
    (int X, int Y) MousePixel { get; }

    /// <summary>Shows the picture after reading the window's events. Returns false when the user closed the window or pressed Escape.</summary>
    bool Present(Framebuffer picture);

    /// <summary>Copies the picture into the window and shows it (the software renderer).</summary>
    void Show(Framebuffer picture);

    /// <summary>Escape ends the window's loop (the scene viewer, the prototype); the walk sets it false and asks for the in-game menu by the key map's menu key.</summary>
    bool EscapeQuits { get; set; }

    /// <summary>Reads the window's waiting events. Returns false when the user closed the window (or pressed Escape, while <see cref="EscapeQuits"/>).</summary>
    bool PollEvents();

    /// <summary>Whether Ctrl-F12 (a problem report) went down since the last call.</summary>
    bool TakeReportAsked();

    /// <summary>Whether Ctrl-F11 (mark a glitch) went down since the last call.</summary>
    bool TakeMarkAsked();

    /// <summary>Whether Ctrl-F10 (the inspect box on or off) went down since the last call.</summary>
    bool TakeInspectAsked();

    /// <summary>Whether the key map's menu key went down since the last call.</summary>
    bool TakeMenuAsked();

    /// <summary>Whether the key map's settings key (Alt-T) went down since the last call; on every screen, and it goes no further.</summary>
    bool TakeSettingsAsked();

    /// <summary>Whether the key map's interface look key (Ctrl-F9) went down since the last call; on every screen, and it goes no further.</summary>
    bool TakeLookAsked();

    /// <summary>The menus' keys that went down since the last call, in order.</summary>
    IReadOnlyList<MenuKey> TakeMenuKeys();

    /// <summary>
    /// The name of the last key that went down since the last call (the host's name), with <c>Ctrl+</c> and <c>Alt+</c> before it while those are held
    /// (<see cref="KeySettings.Chord"/>), or null; a key row of the settings binds it.
    /// </summary>
    string? TakeKeyName();

    /// <summary>The input waiting is dropped (a menu that opens or closes does not pass its keys and clicks on).</summary>
    void ForgetInput();

    /// <summary>The window's size changes (live).</summary>
    void Resize(int width, int height);

    /// <summary>The window covers the display or not (live).</summary>
    void FullScreen(bool on);

    /// <summary>What the mouse buttons did since the last call: a button that went down counts as pressed and held even if it is up again.</summary>
    PointerButtons TakePointer();

    /// <summary>Whether the left button went down since the last call.</summary>
    bool TakeClick();

    /// <summary>The camera key that went down since the last call, or null.</summary>
    CameraMode? TakeCameraKey();

    /// <summary>The mode hot key that went down since the last call, or <see cref="WalkHotKey.None"/>.</summary>
    WalkHotKey TakeHotKey();

    /// <summary>The wheel's turn since the last call, in notches (away from the user positive).</summary>
    float TakeWheel();

    /// <summary>
    /// The wheel's turn since the last call as a 2D screen's buttons: away from the user <see cref="PointerButtons.WheelUp"/>, toward it
    /// <see cref="PointerButtons.WheelDown"/>.
    /// </summary>
    // new: a 2D screen's lists scroll with the wheel (original-register 8.8); the world's camera takes the wheel itself
    PointerButtons TakeWheelButtons()
    {
        var turned = TakeWheel();
        return turned > 0 ? PointerButtons.WheelUp : turned < 0 ? PointerButtons.WheelDown : PointerButtons.None;
    }

    /// <summary>The debug camera's keys held now.</summary>
    CameraKeys HeldCameraKeys();

    /// <summary>Route middle-button drags to the local strategic camera while its world is visible.</summary>
    void EnableOrbit(bool enabled);

    /// <summary>
    /// The keys typed since the last call, as the game's key codes: at most a frame's (<see cref="WW.HostApi.TypedKeys.Most"/>), the rest kept for the next
    /// calls.
    /// </summary>
    string TakeTyped();

    /// <summary>
    /// The text typed since the last call, as the keyboard's layout and the system's input method make it (capitals, accents, any script); empty unless
    /// <see cref="TextInput"/> is on. For the host's own tools (the marker's note); the game's keys are <see cref="TakeTyped"/>.
    /// </summary>
    string TakeText();

    /// <summary>Text input is wanted (a note box of the host's own) or not; the window gives <see cref="TakeText"/> only while it is on.</summary>
    void TextInput(bool on);

    /// <summary>Whether the right button went down since the last call.</summary>
    bool TakeRightClick();

    /// <summary>The walk's command keys that went down since the last call: the disarming key, the fight clock's, the pass key and the centre-view key.</summary>
    WalkButtons TakePressedKeys();

    /// <summary>
    /// The walk's key commands beyond the buttons, by the key map: those pressed since the last call and those held now (the pause, the dialog window, the
    /// y-axis, the view distance); while the free camera flies (<paramref name="cameraFlies"/>) none bound to one of its keys.
    /// </summary>
    WalkCommands TakeCommands(bool cameraFlies);

    /// <summary>The mouse's motion since the last call, in pixels.</summary>
    (short X, short Y) TakeMouseMotion();

    /// <summary>How many nanoseconds ago a key went down since the last call, or null; for the host's key-to-motion measurement.</summary>
    ulong? TakeKeyDownNsAgo();

    /// <summary>The walking keys held now, by the key map.</summary>
    WalkButtons HeldWalkButtons();

    /// <summary>The safe mode's override key is held now, by the key map.</summary>
    bool SafeModeOverrideHeld();

    /// <summary>
    /// The look holds the cursor (<c>gMouseFreeze</c>) or lets it go: while held the system's pointer stays where it was and the motion is read without
    /// bounds, so a long turn never stops at the screen's edge; let go, the pointer is back where the hold took it.
    /// </summary>
    // new: 8.17/G22 ("the view stops turning left and right"), fixed in both modes: a pointer stopped at the desktop's edge gave no sideways motion
    void HoldPointer(bool held);

    /// <summary>Sets the key map of the walk's keys (the settings' keys) from the settings: the window spells the key names its own way.</summary>
    void BindKeys(WW.Runner.Menus.KeySettings keys);
}
