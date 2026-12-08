namespace WW.Core.Screens;

/// <summary>
/// The move arrows beside the view and the view's tilt slider, shown when the options say so (<c>gMoveArrowFlag</c>): six arrow fields (look left, forward,
/// look right, step left, back, step right), whose walking the mouse's look holds (<see cref="PartyMovement.MouseLook"/>), and the slider, whose thumb
/// stands at the steered member's pitch and, dragged, sets it.
/// </summary>
// orig: MoveArrows_, ScrollCamUD_ (d6spoke.c); as the original behaves
// tests: MoveArrowPanelTests
public sealed class MoveArrowPanel
{
    /// <summary>The arrows' fields, their values 0 to 5.</summary>
    public const int Arrows = 6;

    /// <summary>The slider's field value (buttVal 7) and the panel's and the thumb's picture numbers (<c>gMoveArrow[6]</c>, <c>[7]</c>).</summary>
    public const int Slider = 7, PanelPicture = 6, ThumbPicture = 7;

    // the arrows: three columns 19 apart from 466, two rows from 328, each field 17 wide and high past its corner; the panel at (528, 328); the slider's
    // field 14 past its corner at 524 and 321 plus the thumb's place; the pressed arrow's picture one pixel down and right
    private const int ArrowLeft = 0x1D2, ArrowTop = 0x148, ArrowStep = 0x13, ArrowSize = 0x11, Columns = 3, PanelX = 0x210, PanelY = 0x148;
    private const int SliderX = 0x20C, SliderTop = 0x141, SliderSize = 0xE, PressedShift = 1;
    // the thumb's places 0 to 36 (18 level); its pitch 16 a place, held to 290 either way; the grab's row is counted from 328
    private const int ThumbMost = 0x24, ThumbLevel = 0x12, PitchStep = 16, MostPitch = 0x122, GrabRow = 0x148;
    // orig: MoveArrows_ (d6spoke.c); the floats (0.0625) and (18.0)
    private const float ThumbScale = 0.0625f, ThumbOffset = 18f;
    // the middle dialog window covers the panel: gDialogYSizeIndex 1
    private const int CoveringDialog = 1;

    /// <summary>Shown (<c>gMoveArrowFlag</c>).</summary>
    public bool Shown { get; set; }

    /// <summary>The thumb's place, 0 (up) to 36 (<c>gMoveArrowY</c>).</summary>
    public int Thumb { get; private set; }

    /// <summary>The first arrow's field index, 0 the first field (<c>gMoveArrowButtI</c>); with <see cref="FieldCount"/> 0 there are none.</summary>
    public int FirstField { get; private set; }

    /// <summary>How many fields the arrows and the slider registered: 7, or 0 when not shown (<c>gMoveArrowButtN</c>).</summary>
    public int FieldCount { get; private set; }

    /// <summary>The member whose view the slider tilts while it is held (<c>ScrollCamUD_</c>'s loop), or null.</summary>
    public int? Tilting { get; private set; }

    // the rows between the pointer and the thumb when the slider was taken
    private int _grab;

    /// <summary>
    /// The registration in the world loop's turn: when shown and not covered, the six arrows (each drawn one pixel down and right while pressed), the panel and
    /// the slider at the thumb's place, which the pitch sets; else none.
    /// </summary>
    /// <param name="e">The layout's elements so far; the fields are added in the original's order.</param>
    /// <param name="trapScreen">The trap screen's loop is on (<c>DisarmTrapLoop_</c> registers no arrows).</param>
    /// <param name="dialogSize">The dialog window's size (<c>gDialogYSizeIndex</c>).</param>
    /// <param name="pitch">The steered member's view pitch (<c>PCCamRotation[3m]</c>).</param>
    /// <param name="pressed">Whether an arrow's press time runs (<c>gMoveArrowStatus</c>).</param>
    // orig: MoveArrows_ (d6spoke.c); MovementLoop_ (shown only with gMoveArrowFlag, else ButtI and ButtN 0)
    public void Register(List<ScreenElement> e, bool trapScreen, int dialogSize, float pitch, Func<int, bool> pressed)
    {
        FirstField = 0;
        FieldCount = 0;
        if (!Shown || trapScreen)
        {
            return;
        }
        FirstField = e.Count(x => x.Command != 0);
        if (dialogSize == CoveringDialog)
        {
            return;
        }
        Thumb = Held(X87.Chop((double)pitch * ThumbScale + ThumbOffset));
        for (var arrow = 0; arrow < Arrows; arrow++)
        {
            int x = arrow % Columns * ArrowStep + ArrowLeft, y = arrow / Columns * ArrowStep + ArrowTop;
            var shift = pressed(arrow) ? PressedShift : 0;
            e.Add(new((int)WorldCommand.MoveArrow, arrow, new ScreenArea(x, y, x + ArrowSize, y + ArrowSize), ScreenElementKind.Button, "", pressed(arrow)));
            e.Add(Picture(arrow, x + shift, y + shift));
        }
        e.Add(Picture(PanelPicture, PanelX, PanelY));
        var top = SliderTop + Thumb;
        e.Add(new((int)WorldCommand.MoveArrow, Slider, new ScreenArea(SliderX, top, SliderX + SliderSize, top + SliderSize), ScreenElementKind.Button));
        FieldCount = Slider;
    }

    // a picture the original draws without a field (an element without a command)
    private static ScreenElement Picture(int number, int x, int y) => new(0, number, new ScreenArea(x, y, x, y), ScreenElementKind.Button, "movearrow");

    /// <summary>The slider is taken at the pointer's row: its loop runs from the next turn while the button is held.</summary>
    /// <param name="member">The member whose view it tilts (<c>gPCaop</c>).</param>
    /// <param name="pointerY">The pointer's row (<c>gMousepos.y</c>).</param>
    // orig: ScrollCamUD_ (d6spoke.c); its entry: a member 0 to 5, the grab's offset
    public void Take(int member, int pointerY)
    {
        if (member is < 0 or >= Arrows)
        {
            return;
        }
        _grab = pointerY - GrabRow - Thumb;
        Tilting = member;
    }

    /// <summary>
    /// One pass of the slider's loop after the world's frame: with the button held the thumb follows the pointer; the thumb is held to its range and gives the
    /// pitch. A pass with the button up is the last.
    /// </summary>
    /// <param name="pointerY">The pointer's row.</param>
    /// <param name="held">The left button is held.</param>
    /// <returns>The pitch for the tilted member's view.</returns>
    // orig: ScrollCamUD_ (d6spoke.c)
    public float Drag(int pointerY, bool held)
    {
        if (held)
        {
            Thumb = pointerY - GrabRow - _grab;
        }
        Thumb = Held(Thumb);
        var pitch = PitchStep * (Thumb - ThumbLevel);
        pitch = pitch > MostPitch ? MostPitch : pitch < -MostPitch ? -MostPitch : pitch;
        if (!held)
        {
            Tilting = null;
        }
        return pitch;
    }

    /// <summary>The loop ends at once (a wiped party, another segment: <c>CheckTerminateGameLoop_</c>).</summary>
    public void Stop() => Tilting = null;

    private static int Held(int place) => place < 0 ? 0 : place > ThumbMost ? ThumbMost : place;
}
