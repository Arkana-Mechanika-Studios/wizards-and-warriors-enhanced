namespace WW.Runner.Prototype;

/// <summary>
/// PROTOTYPE. What the bits of <see cref="WW.HostApi.FrameInput.PressedButtons"/> mean to the prototype screens. Real input mapping is not
/// in scope; these only let a script walk through the screens.
/// </summary>
// new: no original counterpart; stands in for the mouse fields and keys the original's screens read (ProcessMouseIO_, ProcessKeyboardIO_)
[Flags]
public enum PrototypeButtons : ushort
{
    /// <summary>Nothing pressed.</summary>
    None = 0,

    /// <summary>Play: open the status screen.</summary>
    Status = 1 << 0,

    /// <summary>Status screen: close it.</summary>
    Close = 1 << 1,

    /// <summary>Status screen: open the system requester.</summary>
    Menu = 1 << 2,

    /// <summary>Requester: save the world to the slot and close.</summary>
    Save = 1 << 3,

    /// <summary>Requester: load the slot (unwinds to the top loop).</summary>
    Load = 1 << 4,

    /// <summary>Requester: quit the game (unwinds to the top loop, which ends).</summary>
    Quit = 1 << 5,

    /// <summary>Requester: close without doing anything.</summary>
    Cancel = 1 << 6,

    /// <summary>The host's window was closed (the WM_QUIT of the original): seen by the pump, anywhere.</summary>
    CloseWindow = 1 << 7,
}
