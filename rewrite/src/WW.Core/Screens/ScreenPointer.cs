namespace WW.Core.Screens;

/// <summary>What the mouse buttons did in one turn of a screen's loop, as the original's interface reads them once a turn.</summary>
// orig: ProcessMouseIO_ (mouse.c); the four bits it leaves in gProcButtons
[Flags]
public enum ScreenButtons : byte
{
    /// <summary>No button.</summary>
    None = 0,
    /// <summary>The left button went down since the last turn (a click).</summary>
    LeftPressed = 1,
    /// <summary>The right button went down since the last turn.</summary>
    RightPressed = 2,
    /// <summary>The left button is down or went down.</summary>
    LeftHeld = 4,
    /// <summary>The right button is down or went down.</summary>
    RightHeld = 8,
    /// <summary>The wheel turned away from the user (a list scrolls up).</summary>
    // new: the original reads no wheel; ours scrolls the lists longer than their page (original-register 8.8)
    WheelUp = 16,
    /// <summary>The wheel turned toward the user (a list scrolls down).</summary>
    WheelDown = 32,
}

/// <summary>The pointer of one turn of a screen's loop: where the cursor is on the 640 x 480 screen and what the buttons did.</summary>
/// <param name="X">The cursor's column.</param>
/// <param name="Y">The cursor's row.</param>
/// <param name="Buttons">The buttons.</param>
// orig: ProcessMouseIO_ (mouse.c); gMousepos and the buttons it reads at its start
public readonly record struct ScreenPointer(int X, int Y, ScreenButtons Buttons)
{
    /// <summary>The left button went down this turn.</summary>
    public bool Clicked => (Buttons & ScreenButtons.LeftPressed) != 0;

    /// <summary>The left button is held.</summary>
    public bool Held => (Buttons & ScreenButtons.LeftHeld) != 0;

    /// <summary>The right button went down this turn.</summary>
    public bool RightClicked => (Buttons & ScreenButtons.RightPressed) != 0;

    /// <summary>The wheel's step this turn: -1 up (away from the user), 1 down, 0 none.</summary>
    public int Wheel => (Buttons & ScreenButtons.WheelUp) != 0 ? -1 : (Buttons & ScreenButtons.WheelDown) != 0 ? 1 : 0;
}
