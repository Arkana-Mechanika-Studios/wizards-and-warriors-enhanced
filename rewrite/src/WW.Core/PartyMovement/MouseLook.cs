using WW.Core.Screens;

namespace WW.Core.PartyMovement;

/// <summary>The mouse's options (the options screen's; the image's values where the options file is absent, as in the oracle's runs).</summary>
/// <param name="TurnsWithX">0: the cursor's sideways motion turns the view; else it steps sideways (<c>g_mouse_X_axis</c>).</param>
/// <param name="TurnsWithY">0: the cursor's up-down motion tilts the view; else it steps forward and back (<c>g_mouse_Y_axis</c>).</param>
/// <param name="ButtonUse">How the buttons look and walk (<c>gMouseConfigType</c>): 0 the left looks and the right looks and walks, 1 and 2 the right looks.</param>
/// <param name="LeftOnLook">What the left button does while looking with the right (<c>gMouseLeftOnLook</c>): 2 walk.</param>
/// <param name="Steady">The other mouse mode (<c>g_ncMouseFlag</c>): the sideways motion only turns a counter, the view stays.</param>
/// <param name="Smoothing">How many of the last motions the turn is averaged with (<c>mfilter_value</c>).</param>
/// <param name="DeadZone">The up-down motion's step towards 0 before it tilts: 4 in the original code; the GOG edition's patch removes it (0).</param>
/// <param name="Sensitivity">Ours (the host's settings): a factor on the motion where the original scales it (the turn's 0.8, the step's 8.0, the
/// steady mode's 0.7); 1 is the original's.</param>
/// <param name="InvertUpDown">Ours: the up-down motion's sign turned before the dead zone; false is the original's.</param>
/// <param name="Direct">Ours: the motion turns (or steps) at once and in proportion, every pixel alike: no rounding, no averaging with the last motions, no
/// small turn dropped, so a hand's motion turns the view as far at any frame rate and stops when the hand stops. False is the original's filter, which a
/// replay of the original's input and a scripted run keep.</param>
// DIVERGENCE(option): DeadZone: the GOG edition patches the two steps of ProcessMouseIO_ (+0x1E1, +0x1F1) to lea eax,[edx]
// orig: _g_mouse_X_axis, _g_mouse_Y_axis (config.c), _gMouseConfigType, _gMouseLeftOnLook
// orig: _g_ncMouseFlag, _mfilter_value (mouse.c)
public sealed record MouseOptions(int TurnsWithX = 0, int TurnsWithY = 0, int ButtonUse = 0, int LeftOnLook = 2, int Steady = 0, float Smoothing = 2f, int DeadZone = 4,
    float Sensitivity = 1f, bool InvertUpDown = false, bool Direct = false)
{
    /// <summary>The options of the GOG edition, the user's game: the original's values with the up-down dead zone removed.</summary>
    public static MouseOptions Gog { get; } = new(DeadZone: 0);
}

/// <summary>Where the world is shown on the screen: the cursor looks only there (unless the look already holds it).</summary>
/// <param name="X">The first column (<c>gWorldView_x</c>).</param>
/// <param name="Y">The first row (<c>gWorldView_y</c>).</param>
/// <param name="Width">The width (<c>gWorldView_w</c>), doubled when <paramref name="Half"/>.</param>
/// <param name="Height">The height (<c>gWorldView_h</c>), doubled when <paramref name="Half"/>.</param>
/// <param name="Half">The view is drawn at half size and doubled (<c>gWorldViewSize</c>).</param>
/// <param name="ShortDialog">The dialog window's larger size (<c>gDialogYSizeIndex</c> 1): the view ends at row 289.</param>
// the view's first place is InitStuff_'s: 100, 0, 440, 374, full size
// orig: InitStuff_ (deep6.c), _gWorldView_x, _gWorldView_y, _gWorldView_w, _gWorldView_h
// orig: _gWorldViewSize, _gDialogYSizeIndex
public readonly record struct WorldViewArea(int X, int Y, int Width, int Height, bool Half, bool ShortDialog)
{
    /// <summary>The place InitStuff_ gives the view: from column 100, row 0, 440 by 374, full size, the dialog window small.</summary>
    public static WorldViewArea Initial { get; } = new(100, 0, 440, 374, false, false);
}

/// <summary>The walking flags the mouse holds down for the steered member (it writes the bound keys' own flags in the original).</summary>
/// <param name="Forward">Walking forward (<c>player_forward</c>), by the look's button or a move arrow.</param>
/// <param name="Back">A move arrow (<c>player_back</c>).</param>
/// <param name="StepLeft">A move arrow (<c>player_moveleft</c>).</param>
/// <param name="StepRight">A move arrow (<c>player_moveright</c>).</param>
/// <param name="LookLeft">A move arrow (<c>player_lookleft</c>).</param>
/// <param name="LookRight">A move arrow (<c>player_lookright</c>).</param>
// the flags ProcessMouseIO_ writes, of the twelve bytes from _player_forward
// orig: _player_forward (body.c), ProcessMouseIO_ (mouse.c)
public readonly record struct MouseKeys(bool Forward, bool Back, bool StepLeft, bool StepRight, bool LookLeft, bool LookRight);

/// <summary>
/// The world half of the mouse: while the look's button is held in the view (or the look holds the cursor), the cursor's motion turns the view (tilting with
/// the up-down motion, turning with the sideways one; each step rounded away from zero, averaged with the last motions, small turns dropped) and the right
/// button walks; the move arrows hold a walking flag for a tenth of a second; the cursor on an element of the interface stops the frame's turn.
/// </summary>
// orig: ProcessMouseIO_ (mouse.c), DrawTargetName_ (d6spoke.c); the first's world half (the field loop is ScreenLayout's) and the
// second's freeze, as the original behaves; checked by the session replay against the original's move vectors
public sealed class MouseLook(MouseOptions options, WorldViewArea view)
{
    /// <summary>The mode of the screen's loop that is no world (<c>ProcessMouseIO_</c>'s argument): no look, no arrows.</summary>
    public const int ScreenMode = 2;

    private const int History = 8;                       // pmouse: eight entries of three floats
    private const double TurnScale = 0.8, StepScale = 8.0, SteadyScale = 0.7, Least = 0.7;

    // new: the direct look's share over the original's scales: the original's filter, at its 30 frames a second, rounds each frame's turn up and runs on
    // for a few frames after the hand stops, turning a half-second motion about 15% further than its scale says
    private const double DirectGain = 1.15;
    private const float Half = 0.5f;
    private const int ShortDialogBottom = 0x121;
    private const int Arrows = 6, ArrowHold = 100;       // the move arrows: look left, forward, look right, step left, back, step right

    private readonly (float X, float Y)[] _history = new (float, float)[History];
    private readonly int[] _arrows = new int[Arrows];
    private int _oldest;
    private bool _walks;
    private MouseKeys _keys;
    private MovementKeys _held;

    /// <summary>The options it looks with.</summary>
    public MouseOptions Options => options;

    /// <summary>The look holds the cursor (<c>gMouseFreeze</c>).</summary>
    public bool Frozen { get; private set; }

    /// <summary>What the cursor's up-down motion does (<c>g_mouse_Y_axis</c>): 0 it tilts the view, else it steps; the options' value until the y-axis key switches it.</summary>
    // orig: _g_mouse_Y_axis (config.c)
    public int UpDownAxis { get; private set; } = options.TurnsWithY;

    /// <summary>The dialog window stands at its ten lines (<c>gDialogYSizeIndex</c> 1): the view ends at row 289 for the look.</summary>
    public bool TallDialog { get; set; } = view.ShortDialog;

    /// <summary>The y-axis key went down or up: the up-down motion's use switches and the motion's history is emptied.</summary>
    // orig: Cmd_ToggleY_ (cmd.c); C# (KeyCommandRules.UpDownAxis), then ClearMouseFilter_
    public void SwitchUpDownAxis()
    {
        UpDownAxis = Interface.KeyCommandRules.UpDownAxis(UpDownAxis);
        ClearFilter();
    }

    /// <summary>The look asks to hold the cursor: 1 by the left button, 2 by the right (<c>gMouseSetFreeze</c>), 0 not.</summary>
    public int HoldAsked { get; private set; }

    /// <summary>How the cursor is held (<c>gMouseFreezeMode</c>).</summary>
    public int HoldMode { get; private set; }

    /// <summary>The steady mode's turn counter (<c>g_ncMouseRot</c>).</summary>
    public float SteadyTurn { get; private set; }

    /// <summary>The walking flags the mouse holds.</summary>
    public MouseKeys Keys => _keys;

    /// <summary>Whether an arrow's press time runs (<c>gMoveArrowStatus[arrow]</c> not 0): it is drawn pressed.</summary>
    public bool ArrowPressed(int arrow) => _arrows[arrow] != 0;

    /// <summary>The tilt slider is taken: the look lets go of the cursor (the hold asked for stays).</summary>
    // orig: ScrollCamUD_ (d6spoke.c); gMouseFreeze and gMouseFreezeMode 0 when the cursor was held
    public void LetGoForSlider()
    {
        Frozen = false;
        HoldMode = 0;
    }

    /// <summary>
    /// One read of the mouse in a screen's loop of <paramref name="mode"/> (0 the world): the vectors cleared and the look's turn put in; the walking flags and
    /// the move arrows' timers; the cursor on a field (by <paramref name="fieldAt"/>, 1 the first, 0 none) stops the turn; the arrows are the fields from
    /// <paramref name="firstArrow"/> on when <paramref name="arrowsShown"/>.
    /// </summary>
    /// <param name="mode">The loop's mode.</param>
    /// <param name="pointer">Where the cursor is and what the buttons did this turn.</param>
    /// <param name="motion">The platform's mouse motion since the last call (<c>GetMouseDelta_</c>): the seam the host answers.</param>
    /// <param name="frameMs">The frame's milliseconds (<c>g_frameMS</c>): the arrows' timers.</param>
    /// <param name="v">The steering vectors, written.</param>
    /// <param name="fieldAt">The field number under a place, 1 the first, 0 none.</param>
    /// <param name="held">The bound keys held this frame: the original's walking flags are one byte each for the keys and the mouse.</param>
    /// <param name="arrowsShown">The move arrows are shown (<c>gMoveArrowFlag</c> and <c>gMoveArrowButtN</c>).</param>
    /// <param name="firstArrow">The first arrow's field index, 0 the first field (<c>gMoveArrowButtI</c>).</param>
    // orig: ProcessMouseIO_ (mouse.c); as the original behaves
    public void Read(int mode, ScreenPointer pointer, Func<(int X, int Y)> motion, int frameMs, SteeringVectors v, Func<int, int, int> fieldAt, MovementKeys held,
        bool arrowsShown = false, int firstArrow = 0)
    {
        _held = held;
        v.Turn = default;
        v.Step = default;
        v.MouseAdjust = default;
        HoldAsked = 0;
        bool leftClick = (pointer.Buttons & ScreenButtons.LeftPressed) != 0, leftHeld = (pointer.Buttons & ScreenButtons.LeftHeld) != 0;
        bool rightClick = (pointer.Buttons & ScreenButtons.RightPressed) != 0, rightHeld = (pointer.Buttons & ScreenButtons.RightHeld) != 0;
        if (leftClick || rightClick)
        {
            motion();
        }
        if (mode == ScreenMode)
        {
            StopWalking();
            Release();
        }
        else if (!Frozen && !InView(pointer.X, pointer.Y))
        {
            StopWalking();
        }
        else if (rightHeld || (leftHeld && options.ButtonUse == 0) || options.Steady != 0)
        {
            Look(rightHeld, motion(), v);
            Walk(leftHeld, leftClick, rightHeld);
        }
        else
        {
            StopWalking();
            Release();
        }
        v.MouseAdjust = v.Turn;
        CountDownArrows(frameMs);
        if (!leftHeld || mode == ScreenMode)
        {
            LetGoOfArrows();
        }
        Fields(mode, pointer, leftClick, v, fieldAt, arrowsShown, firstArrow);
    }

    // the cursor in the world's view: from its corner, the width and height doubled for the half-size view, the bottom at 289 with the larger dialog window
    // orig: ProcessMouseIO_ (mouse.c)
    private bool InView(int x, int y)
    {
        int w = view.Half ? view.Width * 2 : view.Width, h = view.Half ? view.Height * 2 : view.Height;
        var bottom = TallDialog ? ShortDialogBottom : h + view.Y;
        return x >= view.X && x < view.X + w && y >= view.Y && y < bottom;
    }

    // the look: the hold asked for (2 by the right button, 1 else); the motion read; in the steady mode the sideways motion turns the counter only; the up-down
    // motion loses 4 towards 0 when it tilts; each axis's turn (or step) rounded away from 0, averaged, dropped below 0.7, and kept in the history
    // orig: ProcessMouseIO_ (mouse.c)
    private void Look(bool rightHeld, (int X, int Y) moved, SteeringVectors v)
    {
        HoldAsked = rightHeld ? 2 : 1;
        var (mx, my) = moved;
        // ours: the settings' inversion; at the original's values (1, false) every step below is the original's
        if (options.InvertUpDown)
        {
            my = -my;
        }
        double turnScale = TurnScale * options.Sensitivity, stepScale = StepScale * options.Sensitivity;
        if (options.Steady != 0)
        {
            SteadyTurn = (float)(mx * SteadyScale * options.Sensitivity + SteadyTurn);
            mx = my = 0;
        }
        if (options.Direct)
        {
            Direct(mx, UpDownAxis == 0 ? WithoutDeadZone(my) : my, turnScale * DirectGain, stepScale * DirectGain, v);
            return;
        }
        if (UpDownAxis == 0)
        {
            my = WithoutDeadZone(my);
            v.Turn = v.Turn with { X = AwayFromZero((float)(my * turnScale)) };
        }
        else
        {
            v.Step = v.Step with { Z = AwayFromZero(Forward || _keys.Back || _held.Back ? v.Step.Z : (float)(-my * stepScale)) };
        }
        if (options.TurnsWithX == 0)
        {
            v.Turn = v.Turn with { Y = AwayFromZero((float)(mx * turnScale)) };
        }
        else
        {
            v.Step = v.Step with { X = AwayFromZero(_keys.StepRight || _keys.StepLeft || _held.MoveRight || _held.MoveLeft ? v.Step.X : (float)(mx * stepScale)) };
        }
        var smoothing = X87.Chop(options.Smoothing);
        var tilt = Smooth(UpDownAxis == 0 ? v.Turn.X : v.Step.Z, smoothing, e => e.X);
        var turn = Smooth(options.TurnsWithX == 0 ? v.Turn.Y : v.Step.X, smoothing, e => e.Y);
        tilt = X87.Abs(tilt) >= Least ? tilt : 0f;
        turn = X87.Abs(turn) >= Least ? turn : 0f;
        if (UpDownAxis == 0)
        {
            v.Turn = v.Turn with { X = tilt };
        }
        else
        {
            v.Step = v.Step with { Z = tilt };
        }
        if (options.TurnsWithX == 0)
        {
            v.Turn = v.Turn with { Y = turn };
        }
        else
        {
            v.Step = v.Step with { X = turn };
        }
        // C: the value's bits are compared with 1.0's as integers
        if (!X87.BitsBelow(options.Smoothing, 1f))
        {
            _history[_oldest] = (tilt, turn);
            _oldest = (_oldest + 1) % smoothing;
        }
    }

    // the up-down motion less the dead zone, towards 0
    // orig: ProcessMouseIO_ (mouse.c); its two steps of 4 (the GOG edition's 0)
    private int WithoutDeadZone(int my) =>
        my > 0 ? (my - options.DeadZone < 0 ? 0 : my - options.DeadZone) : my < 0 ? (my + options.DeadZone > 0 ? 0 : my + options.DeadZone) : 0;

    // the direct look (MouseOptions.Direct): each axis's turn or step the motion times its scale, as it is; the history is not kept (nothing runs on)
    // new: ours, in place of the original's rounding, averaging and drop
    private void Direct(int mx, int my, double turnScale, double stepScale, SteeringVectors v)
    {
        if (UpDownAxis == 0)
        {
            v.Turn = v.Turn with { X = (float)(my * turnScale) };
        }
        else
        {
            v.Step = v.Step with { Z = Forward || _keys.Back || _held.Back ? v.Step.Z : (float)(-my * stepScale) };
        }
        if (options.TurnsWithX == 0)
        {
            v.Turn = v.Turn with { Y = (float)(mx * turnScale) };
        }
        else
        {
            v.Step = v.Step with { X = _keys.StepRight || _keys.StepLeft || _held.MoveRight || _held.MoveLeft ? v.Step.X : (float)(mx * stepScale) };
        }
    }

    // a motion rounded away from zero: up for a positive one, down for zero and below
    // orig: ProcessMouseIO_ (mouse.c); the ceil_ and floor_ calls after each scaling (the compare with 0 decides)
    private static float AwayFromZero(float value) => (float)(0f < value ? -X87.Floor(-(double)value) : X87.Floor(value));

    // averaged: a zero motion with all the history (the sum over it divided by its count plus one), else with the entry before the oldest, halved
    // orig: ProcessMouseIO_ (mouse.c); the same code for each axis
    // C: a zero is tested by its bits less the sign (either zero); the sum is kept as a float after each addition
    private float Smooth(float value, int smoothing, Func<(float X, float Y), float> axis)
    {
        if (value == 0f)
        {
            for (var i = 0; i < smoothing; i++)
            {
                value = (float)((double)axis(_history[i]) + value);
            }
            return (float)(value / ((double)options.Smoothing + 1.0));
        }
        var before = _oldest - 1;
        if (before < 0)
        {
            before += smoothing;
        }
        return (float)(((double)value + axis(_history[before % smoothing])) * Half);
    }

    // the look's walking: by type 0 the right button walks while held; by type 2 a left click while looking turns the walk on and off (when the left button is to
    // walk); by type 1 the left button walks while held (when it is to walk); a walk the mouse started stops when its button lets go
    // orig: ProcessMouseIO_ (mouse.c)
    private void Walk(bool leftHeld, bool leftClick, bool rightHeld)
    {
        if (options.ButtonUse == 0)
        {
            if (rightHeld)
            {
                SetWalk(true);
            }
            else
            {
                StopWalking();
            }
        }
        else if (options.ButtonUse == 2)
        {
            if (leftClick && options.LeftOnLook == options.ButtonUse)
            {
                SetWalk(!Forward);
            }
        }
        else if (leftHeld && options.LeftOnLook == 2)
        {
            SetWalk(true);
        }
        else
        {
            StopWalking();
        }
    }

    // player_forward as the original reads it: the key's or the mouse's
    // C: the original's byte is written by both; here the mouse's flag and the key's held state are or-ed (a key held keeps it on where the original's mouse
    // would clear it until the key repeats)
    private bool Forward => _keys.Forward || _held.Forward;

    private void SetWalk(bool on)
    {
        _walks = on;
        _keys = _keys with { Forward = on };
    }

    // a walk the mouse started stops (gMouseForward)
    // orig: ProcessMouseIO_ (mouse.c)
    private void StopWalking()
    {
        if (_walks)
        {
            SetWalk(false);
        }
    }

    // the cursor is let go: no hold, the history cleared
    // orig: ProcessMouseIO_ (mouse.c)
    private void Release()
    {
        if (!Frozen)
        {
            return;
        }
        Frozen = false;
        HoldAsked = 0;
        HoldMode = 0;
        ClearFilter();
    }

    /// <summary>The motion's history is emptied: the next look's turn starts from no motion (the steering passing to another member does it too).</summary>
    // orig: ClearMouseFilter_ (mouse.c); as the original behaves: pmouse's eight entries zeroed and mfilter_oldest 0
    public void ClearFilter()
    {
        Array.Clear(_history);
        _oldest = 0;
    }

    // each pressed arrow's time runs down to 1
    // orig: ProcessMouseIO_ (mouse.c)
    private void CountDownArrows(int frameMs)
    {
        for (var i = 0; i < Arrows; i++)
        {
            if (_arrows[i] > 1)
            {
                _arrows[i] -= frameMs;
                if (_arrows[i] < 1)
                {
                    _arrows[i] = 1;
                }
            }
        }
    }

    // with the left button up (or no world), an arrow whose time ran out lets go of its walking flag
    // orig: ProcessMouseIO_ (mouse.c)
    private void LetGoOfArrows()
    {
        for (var i = 0; i < Arrows; i++)
        {
            if (_arrows[i] == 1)
            {
                _arrows[i] = 0;
                _keys = Arrow(i, false);
            }
        }
    }

    // the walking flag of an arrow: look left, forward, look right, step left, back, step right
    private MouseKeys Arrow(int arrow, bool on) => arrow switch
    {
        0 => _keys with { LookLeft = on },
        1 => _keys with { Forward = on },
        2 => _keys with { LookRight = on },
        3 => _keys with { StepLeft = on },
        4 => _keys with { Back = on },
        _ => _keys with { StepRight = on },
    };

    // the cursor on a field: on an arrow (shown, in the world) the hold is let go and a click holds the arrow's flag for 100 ms (the look arrows clear the turn, the
    // others the step, in the world only); on any other field the frame's turn and step are cleared
    // orig: ProcessMouseIO_ (mouse.c); ClearTarget_ is the caller's
    private void Fields(int mode, ScreenPointer pointer, bool leftClick, SteeringVectors v, Func<int, int, int> fieldAt, bool arrowsShown, int firstArrow)
    {
        var field = fieldAt(pointer.X, pointer.Y) - 1;
        if (field < 0)
        {
            return;
        }
        if (arrowsShown && mode != ScreenMode && field >= firstArrow && field < firstArrow + Arrows)
        {
            Frozen = false;
            HoldAsked = 0;
            HoldMode = 0;
            if (!leftClick)
            {
                return;
            }
            var arrow = field - firstArrow;
            var looks = arrow is 0 or 2;
            if (!looks && mode != 0)
            {
                return;
            }
            _arrows[arrow] = ArrowHold;
            _keys = Arrow(arrow, true);
            if (looks)
            {
                v.Turn = default;
            }
            else
            {
                v.Step = default;
            }
            return;
        }
        v.Turn = default;
        v.Step = default;
    }

    /// <summary>
    /// After the frame is drawn: a hold the look asks for takes the cursor where it is (not while the cursor is on a target and the cursor is free), once per
    /// way of holding.
    /// </summary>
    /// <param name="target">The target under the cursor (<c>gTargetId</c>), 0 none.</param>
    // orig: DrawTargetName_ (d6spoke.c); its input half (the pointer's picture is the host's)
    public void AfterDraw(uint target)
    {
        if (target != 0 && !Frozen)
        {
            return;
        }
        if (HoldAsked != 0 && HoldAsked != HoldMode)
        {
            Frozen = true;
            HoldMode = HoldAsked;
        }
    }
}
