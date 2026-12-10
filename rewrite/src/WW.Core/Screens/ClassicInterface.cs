namespace WW.Core.Screens;

/// <summary>
/// The original's places of the interface every screen shares: the party panel (a name bar and a portrait per member on the right), the options bar (three
/// balls at the bottom left), the step buttons, and the dialog window's buttons (its scroll buttons, its skull, its answer lines). The world's main screen,
/// the town's hub and the member's sheet all register these at the same places; each screen's classic layout takes them from here.
/// </summary>
// orig: PCUpdateCheck_, LPCStatusUpdate_, OptionMenu_ (d6pc.c); SetPCNEXTField_, SetSCROLLField_,
// orig: SetREPEATField_, SetMODEOPField_, SetModeButtons_, SetDialogSkull_ (d6spoke.c)
// orig: SetReplyButts_ (npc.c)
// C: the sizes of the pictures (the balls, the step and scroll buttons, the skull) are taken from the recorded mouse fields, where the session replay compares them
// tests: SessionReplayTests (the world's 5,596 recorded turns), WorldInterfaceTests
public static class ClassicInterface
{
    /// <summary>The 3D view's place on the main screen: a click outside it is not a click into the world.</summary>
    public const int ViewLeft = 100, ViewRight = 540, ViewBottom = 374;

    private const int ScreenBottom = 479;

    private const int NameLeft = 543, NameWidth = 94, NameTop = 2, NameBottom = 16, PanelStep = 80;
    private const int PortraitLeft = 540, PortraitWidth = 100;
    private const int OptionLeft = 3, OptionStep = 32, OptionTop = 443, OptionBottom = 472;
    private const int StepY = 176, PreviousX = 12, NextX = 64;
    private const int ScrollX = 4, ScrollUpY = 320, ScrollDownY = 424;
    private const int SkullX = 515, TrapSkullX = 295;
    private const int AnswerLeft = 11, AnswerTop = 348, AnswerStep = 9, AnswerHeight = 8, AnswerWidest = 76;

    /// <summary>A step button's size (gPCNextButt).</summary>
    public static ScreenSize StepSize => new(23, 25);

    /// <summary>A mode ball's size (gBallIcon[3 * mode]): the fight's and the spell's balls are the large ones.</summary>
    public static ScreenSize ModeBallSize(int mode) => mode is 0 or 1 ? new(41, 40) : new(29, 29);

    /// <summary>The skull's size (gLexiSkull).</summary>
    public static ScreenSize SkullSize => new(12, 17);

    /// <summary>The dialog window's two scroll buttons' sizes (gScrollButt): the upper and the lower picture differ by a row.</summary>
    public static ScreenSize ScrollSize(int button) => button == 0 ? new(92, 17) : new(92, 16);

    /// <summary>The eight mode balls: their places and the value (the mode) each gives, in the order the original registers them.</summary>
    // orig: SetModeButtons_ (d6spoke.c); its eight calls of SetMODEOPField_
    public static IReadOnlyList<(int X, int Y, int Mode)> ModeBalls { get; } = [(7, 208, 0), (52, 208, 1), (3, 252, 2), (35, 252, 4), (67, 252, 3), (3, 286, 5), (35, 286, 6), (67, 286, 7)];

    /// <summary>The two repeat buttons of the use and shop modes (x, y, width, height), value 0 and 1.</summary>
    // orig: SetRepeatButtons_ (d6spoke.c); its two calls of SetREPEATField_
    public static IReadOnlyList<(int X, int Y, int Width, int Height)> RepeatButtons { get; } = [(16, 409, 24, 10), (48, 409, 35, 10)];

    /// <summary>The skull's row by the dialog window's size (gDialogSkullY), less the member's dialog scroll.</summary>
    // orig: _gDialogSkullX, _gDialogSkullY (dialog.c); the two wide windows and the trap panel
    private static ReadOnlySpan<int> SkullY => [424, 424, 452];

    /// <summary>A member's name bar at its place in the party: dragged, it moves the member.</summary>
    public static ScreenArea NameBar(int place) => new(NameLeft, NameTop + PanelStep * place, NameLeft + NameWidth, NameBottom + PanelStep * place);

    /// <summary>A member's portrait at its place in the party.</summary>
    public static ScreenArea Portrait(int place) => new(PortraitLeft, PanelStep * place, PortraitLeft + PortraitWidth, PanelStep * (place + 1));

    /// <summary>The options bar's ball at a slot (0 to 2).</summary>
    // orig: OptionMenu_ (d6pc.c); SetMField_(32 * slot + 3, 443, 32 * slot + 32, 472): the right edge is the next ball's start less 3
    public static ScreenArea Option(int slot) => new(OptionLeft + OptionStep * slot, OptionTop, OptionStep * (slot + 1), OptionBottom);

    /// <summary>The previous (0) or next (1) member's step button.</summary>
    public static ScreenArea Step(int button) => ScreenArea.OfPicture(button == 0 ? PreviousX : NextX, StepY, StepSize);

    /// <summary>The dialog window's scroll button: 0 up, 1 down.</summary>
    public static ScreenArea Scroll(int button) => ScreenArea.OfPicture(ScrollX, button == 0 ? ScrollUpY : ScrollDownY, ScrollSize(button));

    /// <summary>A mode ball by its place in <see cref="ModeBalls"/>.</summary>
    public static ScreenArea ModeBall(int index) => ScreenArea.OfPicture(ModeBalls[index].X, ModeBalls[index].Y, ModeBallSize(ModeBalls[index].Mode));

    /// <summary>A repeat button.</summary>
    public static ScreenArea Repeat(int button) => new(RepeatButtons[button].X, RepeatButtons[button].Y, RepeatButtons[button].X + RepeatButtons[button].Width,
        RepeatButtons[button].Y + RepeatButtons[button].Height);

    /// <summary>The dialog window's skull for a window size (0 to 2) and the member's dialog scroll.</summary>
    // orig: SetDialogSkull_ (d6spoke.c); y = gDialogSkullY[size] - the member's scroll (_PCLexicon's middle dword)
    public static ScreenArea Skull(int size, int scroll) => ScreenArea.OfPicture(size == 2 ? TrapSkullX : SkullX, SkullY[size] - scroll, SkullSize);

    /// <summary>An answer line of the dialog window, as wide as its text in pixels (the original adds 2), cut where the text does not fit 76 pixels.</summary>
    // orig: SetReplyButts_ (npc.c); SetMField_(11, 348 + 9 * line, 11 + width + 2, 348 + 9 * line + 8); the text is cut by Font_StrMax_(font 8, 76)
    public static ScreenArea Answer(int line, int textWidth) => new(AnswerLeft, AnswerTop + AnswerStep * line, AnswerLeft + textWidth + 2, AnswerTop + AnswerStep * line + AnswerHeight);

    /// <summary>The dialog window at its small size: below the view, between the left column and the party panel, to the screen's foot.</summary>
    // orig: SetDialogWindow_ (dialog.c); gDialogY = gDialogStartY[0] + 374, the window as wide as the view
    public static ScreenArea DialogWindow => new(ViewLeft, ViewBottom, ViewRight - 1, ScreenBottom);

    /// <summary>The widest an answer's text is shown, in pixels.</summary>
    public static int AnswerWidth => AnswerWidest;

    /// <summary>A button of the trap screen (0 disarm, 1 bash, 2 stop): its 34 x 34 picture on the panel's row.</summary>
    // orig: DisarmTrapReq_ (d6spoke.c); SetTRAPField_ at (100 + 0xE1 + 39 * button, 374 + 0x42); SetMField_(x, y, x + 34, y + 34)
    public static ScreenArea TrapButton(int button) => ScreenArea.OfPicture(TrapButtonLeft + TrapButtonStep * button, TrapButtonTop, TrapButtonSize);

    private const int TrapButtonLeft = 325, TrapButtonStep = 39, TrapButtonTop = 440;
    private static readonly ScreenSize TrapButtonSize = new(34, 34);
}
