using WW.Core.Text;

namespace WW.Core.Screens;

/// <summary>The skull's displacement in the expanded shop window or the narrow trap window, and the corresponding first line of history.</summary>
// orig: ShopScrollDialog_ (townsmit.c)
// orig: Shop2ScrollDialog_ (townsmit.c)
// orig: Shop3ScrollDialog_ (townsmit.c)
// orig: ScrollTrapReqDialog_ (d6spoke.c)
public sealed class DialogDrag
{
    private int _startY, _travel;

    /// <summary>The skull is held.</summary>
    public bool Active { get; private set; }

    /// <summary>The skull's distance up its track.</summary>
    public int Pixels { get; private set; }

    /// <summary>The newest line visible, counted back from the end of the ring.</summary>
    public int FirstLine { get; private set; }

    /// <summary>The window's height in lines.</summary>
    public int Rows { get; private set; } = DialogLines.Shown;

    /// <summary>Starts with the released skull at the bottom of the track.</summary>
    // orig: _maxDialogScroll, _gDialogNumLines (dialog.c)
    public void Begin(int mouseY, bool trap)
    {
        _startY = mouseY;
        _travel = trap ? 68 : 125;
        Rows = trap ? 6 : 10;
        Active = true;
    }

    /// <summary>While held, moves up as the mouse moves up. On release, returns to the newest line.</summary>
    // orig: GetMaxDialogScroll_, SetDialogScroll_, SetDialogWindow_ (dialog.c)
    public void Move(ScreenPointer pointer)
    {
        if (!pointer.Held)
        {
            (Active, Pixels, FirstLine, Rows) = (false, 0, 0, DialogLines.Shown);
            return;
        }
        Pixels = int.Clamp(_startY - pointer.Y, 0, _travel);
        FirstLine = Pixels * int.Min(_travel, DialogLines.Lines - Rows) / _travel;
    }
}
