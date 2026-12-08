using WW.HostApi;

namespace WW.Runner.Replay;

/// <summary>
/// Turns the recorded input commands into the walk's per-frame input: the keys held as the original's default bindings leave them, the left button's press,
/// the cursor. What the walk has no counterpart for (keys bound to other commands, the right button, the cursor's steering of the view) is counted, by kind,
/// so the replay's summary can say what input it dropped.
/// </summary>
// new: the replay's input; the bindings are KeyboardOptions_SetDefaults_'s (below), the timing is the project's study files's
public sealed class SessionInput(IReadOnlyList<RecordedCommand> commands)
{
    // orig: KeyboardOptions_SetDefaults_ (config.c)
    // the default bindings of the movement commands, by Windows virtual-key code;
    // +moveleft and +moveright are the walk's StepLeft and StepRight, +lookleft and +lookright its TurnLeft and TurnRight (MovementKeys' names in brackets)
    private static readonly IReadOnlyDictionary<int, WalkButtons> Bindings = new Dictionary<int, WalkButtons>
    {
        [0x26] = WalkButtons.Forward, [0x68] = WalkButtons.Forward,          // K_UP, K_NUMPAD8: +forward
        [0x28] = WalkButtons.Back, [0x62] = WalkButtons.Back,                // K_DOWN, K_NUMPAD2: +back
        [0x25] = WalkButtons.StepLeft, [0x67] = WalkButtons.StepLeft,        // K_LEFT, K_NUMPAD7: +moveleft (MoveLeft)
        [0x27] = WalkButtons.StepRight, [0x61] = WalkButtons.StepRight,      // K_RIGHT, K_NUMPAD1: +moveright (MoveRight)
        [0x64] = WalkButtons.TurnLeft,                                       // K_NUMPAD4: +lookleft (LookLeft)
        [0x66] = WalkButtons.TurnRight,                                      // K_NUMPAD6: +lookright (LookRight)
        [0x21] = WalkButtons.LookUp, [0x69] = WalkButtons.LookUp,            // K_PGUP, K_NUMPAD9: +lookup
        [0x22] = WalkButtons.LookDown, [0x63] = WalkButtons.LookDown,        // K_PGDN, K_NUMPAD3: +lookdown
        [0x10] = WalkButtons.Run, [0xA0] = WalkButtons.Run, [0xA1] = WalkButtons.Run,    // K_LSHIFT, K_RSHIFT: +run
        [0x60] = WalkButtons.Jump,                                           // K_NUMPAD0: +jump
    };

    // the default bindings of the commands a key's press gives once (not while it is held): the fight clock, the pass, the centre view
    // orig: KeyboardOptions_SetDefaults_ (config.c); t: realtime_turnbase, space: pass, keypad 5: centerview
    private static readonly IReadOnlyDictionary<int, WalkButtons> Commands = new Dictionary<int, WalkButtons>
    {
        [0x54] = WalkButtons.FightClock,                                     // K_T
        [0x20] = WalkButtons.Pass,                                           // K_SPACE
        [0x65] = WalkButtons.CenterView,                                     // K_NUMPAD5
    };

    // the key commands beyond the buttons: p (pause) and w (wizardeye, the dialog window) once a press; Tab (+Y_axis_toggle) and the keypad's + and -
    // (+viewdistout, +viewdistin) while held. r (viewres) stays dropped: the product's renderer has no half-size view
    // orig: KeyboardOptions_SetDefaults_ (config.c)
    private static readonly IReadOnlyDictionary<int, WalkCommands> PressedCommands = new Dictionary<int, WalkCommands>
    {
        [0x50] = WalkCommands.Pause, [0x57] = WalkCommands.DialogWindow,                       // K_P, K_W
    };

    private static readonly IReadOnlyDictionary<int, WalkCommands> HeldCommands = new Dictionary<int, WalkCommands>
    {
        [0x09] = WalkCommands.YAxisHeld, [0x6B] = WalkCommands.ViewDistanceOut, [0x6D] = WalkCommands.ViewDistanceIn,    // K_TAB, K_ADD, K_SUBTRACT
    };

    // the safe mode's override, held: both Ctrl keys (and the generic code a recording may hold)
    // orig: KeyboardOptions_SetDefaults_ (config.c); bind K_LCONTROL and K_RCONTROL "+safemode_override"
    private static readonly IReadOnlySet<int> OverrideKeys = new HashSet<int> { 0x11, 0xA2, 0xA3 };

    // the mode hot keys: F1 hotkey_fight, F2 hotkey_spell, F3 hotkey_thief, F4 hotkey_use, F5 hotkey_drag, F6 hotkey_orders
    // orig: KeyboardOptions_SetDefaults_ (config.c)
    // Return (hotkey_talk) is dropped, as before the hot keys: in the requests tour the original's talk opens eight frames after the key, not explained yet
    private static readonly IReadOnlyDictionary<int, WalkHotKey> HotKeys = new Dictionary<int, WalkHotKey>
    {
        [0x70] = WalkHotKey.Fight, [0x71] = WalkHotKey.Spell, [0x72] = WalkHotKey.Thief, [0x73] = WalkHotKey.Use, [0x74] = WalkHotKey.Carry, [0x75] = WalkHotKey.Map,
    };

    private readonly HashSet<int> _held = [];
    private int _next;
    private short _x, _y;

    // a command logged up to this long after a frame's line came in that frame's pump
    private const long SameFrameMs = 1;

    /// <summary>Input the walk has no counterpart for, by kind ("key 0x54", "right button", "cursor moves"), with the frame it first came in.</summary>
    public SortedDictionary<string, (int Count, int FirstFrame)> Dropped { get; } = [];

    /// <summary>
    /// The input of one frame: every command due by <paramref name="dueMs"/> (game time since the first traced frame) is applied first.
    /// </summary>
    /// <param name="frame">The frame's number (the trace's).</param>
    /// <param name="elapsedMs">The frame's milliseconds.</param>
    /// <param name="dueMs">The game time up to which commands have come in.</param>
    public FrameInput For(int frame, uint elapsedMs, long dueMs)
    {
        var typed = "";
        var pressed = WalkButtons.None;
        var pointer = PointerButtons.None;
        var hotKey = WalkHotKey.None;
        var keyCommands = WalkCommands.None;
        // RECORDED SEAM "input timing": the script runs its commands in the game's pump, and a command logged 1 ms after a frame's line is that frame's
        // (session 30: its keys come 1 ms after the lines, and the original's frame of that line takes them)
        for (; _next < commands.Count && commands[_next].AtMs <= dueMs + SameFrameMs; _next++)
        {
            var c = commands[_next];
            switch (c.Kind)
            {
                case RecordedCommandKind.Move:
                    (_x, _y) = ((short)c.A, (short)c.B);
                    Drop("cursor moves (the view's mouse steering, ProcessMouseIO_)", frame);
                    break;
                case RecordedCommandKind.Down:
                    _held.Add(c.A);
                    typed += TypedOf(c.A);
                    if (c.A == RecordedSession.LeftButton)
                    {
                        pressed |= WalkButtons.Use;
                        pointer |= PointerButtons.LeftPressed | PointerButtons.LeftHeld;
                    }
                    else if (c.A == RecordedSession.RightButton)
                    {
                        pointer |= PointerButtons.RightPressed | PointerButtons.RightHeld;
                    }
                    else if (Commands.TryGetValue(c.A, out var command))
                    {
                        pressed |= command;
                    }
                    else if (HotKeys.TryGetValue(c.A, out var hot))
                    {
                        hotKey = hot;
                    }
                    else if (PressedCommands.TryGetValue(c.A, out var once))
                    {
                        keyCommands |= once;
                    }
                    else if (!Bindings.ContainsKey(c.A) && !OverrideKeys.Contains(c.A) && !HeldCommands.ContainsKey(c.A))
                    {
                        Drop(c.A == RecordedSession.RightButton ? "right button" : c.A == RecordedSession.MiddleButton ? "middle button" : $"key 0x{c.A:X2}", frame);
                    }
                    break;
                case RecordedCommandKind.Up:
                    _held.Remove(c.A);
                    break;
            }
        }
        foreach (var key in _held)
        {
            pressed |= Bindings.GetValueOrDefault(key);
            keyCommands |= HeldCommands.GetValueOrDefault(key);
        }
        // the mouse buttons as a 2D screen reads them (a button that went down and up within the frame still counts as pressed and held)
        pointer |= (_held.Contains(RecordedSession.LeftButton) ? PointerButtons.LeftHeld : 0) | (_held.Contains(RecordedSession.RightButton) ? PointerButtons.RightHeld : 0);
        Typed = TypedKeys.Of(typed);
        return new FrameInput((uint)frame, elapsedMs, (ushort)pressed, _x, _y, -1) { Pointer = pointer, HotKey = hotKey, SafeModeOverride = _held.Overlaps(OverrideKeys),
            Commands = keyCommands };
    }

    /// <summary>
    /// The keys the last frame's commands typed, as the game's key codes (a letter's small one, a digit, 13 Enter, 8 backspace, 27 Escape, 32 the space): the
    /// map book's note reads them (its MyKBGet_ has no line in the screen trace; the requests' keys come from the trace's key lines instead).
    /// </summary>
    public TypedKeys Typed { get; private set; }

    // a key's code as the game's keyboard buffer gives it (Windows' character of the key without Shift), or nothing for a key that types none
    private static string TypedOf(int key) => key switch
    {
        >= 'A' and <= 'Z' => ((char)(key + ('a' - 'A'))).ToString(),
        >= '0' and <= '9' or 0x0D or 0x08 or 0x1B or 0x20 => ((char)key).ToString(),
        _ => "",
    };

    private void Drop(string kind, int frame) => Dropped[kind] = Dropped.TryGetValue(kind, out var d) ? (d.Count + 1, d.FirstFrame) : (1, frame);
}
