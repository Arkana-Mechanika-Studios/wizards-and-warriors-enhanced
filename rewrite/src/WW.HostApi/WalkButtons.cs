namespace WW.HostApi;

/// <summary>What a host reports each frame while the party walks, as bits of <see cref="FrameInput.PressedButtons"/>: held keys, as the keys the player has bound leave them.</summary>
// new: replaces the console commands bound to the keys (+forward and the others of body.c), read by the original through DirectInput
[Flags]
public enum WalkButtons : ushort
{
    /// <summary>Nothing held.</summary>
    None = 0,

    /// <summary>Walk forward.</summary>
    Forward = 1 << 0,

    /// <summary>Walk back.</summary>
    Back = 1 << 1,

    /// <summary>Step right.</summary>
    StepRight = 1 << 2,

    /// <summary>Step left.</summary>
    StepLeft = 1 << 3,

    /// <summary>Turn right.</summary>
    TurnRight = 1 << 4,

    /// <summary>Turn left.</summary>
    TurnLeft = 1 << 5,

    /// <summary>Look up.</summary>
    LookUp = 1 << 6,

    /// <summary>Look down.</summary>
    LookDown = 1 << 7,

    /// <summary>Run.</summary>
    Run = 1 << 8,

    /// <summary>Jump.</summary>
    Jump = 1 << 9,

    /// <summary>
    /// The left mouse button went down this frame at the cursor (<see cref="FrameInput.MouseX"/>, <see cref="FrameInput.MouseY"/>, the game's 640 x 480): on an element
    /// of the interface it is that element's command; elsewhere it acts on what is under the cursor (<see cref="FrameInput.PickedObjectId"/>).
    /// </summary>
    Use = 1 << 10,

    /// <summary>
    /// The fight clock's key went down this frame (the original's <c>t</c>, bound to <c>realtime_turnbase</c>): the fight's clock switches between turn-based and
    /// the options' real time.
    /// </summary>
    FightClock = 1 << 11,

    /// <summary>
    /// The pass key went down this frame (the original's space bar, bound to <c>pass</c>): the steered member passes its turn in a turn-based fight.
    /// </summary>
    Pass = 1 << 12,

    /// <summary>The disarming key went down this frame: the steered member tries the trap it inspects (a stand-in for the trap screen).</summary>
    Disarm = 1 << 13,

    /// <summary>The centre-view key went down this frame (the original's keypad 5, bound to <c>centerview</c>): the steered member's view is levelled.</summary>
    CenterView = 1 << 14,

    /// <summary>The host asks the game to end.</summary>
    CloseWindow = 1 << 15,
}
