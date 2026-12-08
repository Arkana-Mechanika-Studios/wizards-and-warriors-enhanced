namespace WW.Core.Screens;

/// <summary>
/// The hub's places on a screen wider than 640 by <c>extra</c> columns (even): the left panel stays, the view widens by all of them with the original's frame
/// in its middle, the party's column and the right arrow move right by all of them, the bottom bar spans the view (its right end, the skull, moves by all of
/// them, its texts widen by all of them, their left kept). With no extra columns every place is the original's. <see cref="Narrow"/> folds a wide place back.
/// </summary>
// new: no original counterpart; the original's places are ClassicTownHubLayout's
public static class WideTownHub
{
    /// <summary>The view's left column and the right panel's first, the view's last row + 1, and where the bottom bar's right end (the skull's part) starts.</summary>
    public const int ViewLeft = 100, PanelLeft = 540, ViewBottom = 374, BarRightEnd = 500;

    /// <summary>The top row of the dialog window pulled up over the view while its skull is held (the window's top picture's row).</summary>
    // orig: SetDialogWindow_ (dialog.c): gDialogY = gDialogStartY[1] + 374; the top picture MAIN5DT at y 289
    public const int PulledTop = 289;

    private const int ScreenCentre = 320;

    /// <summary>The columns the view gains on each side.</summary>
    public static int Side(int extra) => extra / 2;

    /// <summary>The place of an element of the original's hub on the wider screen.</summary>
    public static ScreenArea Widen(ScreenArea a, ScreenElementKind kind, int extra) =>
        Spans(a, kind) ? a with { Right = a.Right + extra } : Moved(a, Shift(a, extra));

    /// <summary>An element of the original's hub on the wider screen.</summary>
    public static ScreenElement Widen(ScreenElement e, int extra) => extra == 0 ? e : e with { Area = Widen(e.Area, e.Kind, extra) };

    /// <summary>The original's place of an element of the wide hub (the inverse of <see cref="Widen(ScreenArea, ScreenElementKind, int)"/>).</summary>
    public static ScreenArea Narrow(ScreenArea a, ScreenElementKind kind, int extra)
    {
        if (Spans(a with { Right = a.Right - extra }, kind))
        {
            return a with { Right = a.Right - extra };
        }
        // the moved places are told apart on the wide screen as Shift tells them on the original's
        var shift = a.Left >= PanelLeft + extra ? extra
            : a.Left < ViewLeft ? 0
            : a.Top < ViewBottom ? ((a.Left + a.Right) / 2 > ScreenCentre + extra ? extra : 0)
            : a.Left >= BarRightEnd + extra ? extra : 0;
        return Moved(a, -shift);
    }

    // the view and the bottom bar's texts (its lines and the info bar, and the dialog's lines pulled up over the view) widen with the screen
    private static bool Spans(ScreenArea a, ScreenElementKind kind) =>
        kind == ScreenElementKind.View || (kind == ScreenElementKind.Text && a.Top >= PulledTop && a.Left >= ViewLeft && a.Left < BarRightEnd);

    // how far an original place moves: the panel, what in the view lies right of its middle (the right arrow) and the bar's right end (the skull) by all
    private static int Shift(ScreenArea a, int extra) =>
        a.Left >= PanelLeft ? extra
        : a.Left < ViewLeft ? 0
        : a.Top < ViewBottom ? ((a.Left + a.Right) / 2 > ScreenCentre ? extra : 0)
        : a.Left >= BarRightEnd ? extra : 0;

    private static ScreenArea Moved(ScreenArea a, int dx) => dx == 0 ? a : new(a.Left + dx, a.Top, a.Right + dx, a.Bottom);
}

/// <summary>
/// The original's hub layout on a wider screen (<see cref="WideTownHub"/>): the same fields in the same order, so the rules get the same commands; the view
/// reads a point on the original's frame (centred in the wider view) from the original's mask of that frame, and beside it nothing. With no extra columns it
/// is the original's layout, unchanged.
/// </summary>
/// <param name="classic">The original's layout.</param>
/// <param name="tables">The mask values of the buildings and gates.</param>
// new: no original counterpart; the places are ClassicTownHubLayout's (TownBuild_, townhub.c) moved as WideTownHub says
public sealed class WideTownHubLayout(ClassicTownHubLayout classic, TownMapTables tables) : ITownHubLayout
{
    private ScreenLayout _built = ScreenLayout.Empty;

    /// <summary>The columns the screen has beyond 640 (0: the original's screen); even, so the original's frame stays in the view's middle.</summary>
    public int Extra { get; set; }

    /// <inheritdoc/>
    public ScreenLayout Build(TownHub hub)
    {
        var built = classic.Build(hub);
        _built = Extra == 0 ? built : new ScreenLayout([.. built.Elements.Select(e => WideTownHub.Widen(e, Extra))]);
        return _built;
    }

    /// <inheritdoc/>
    public IEnumerable<ScreenElement> Texts(TownHub hub) => classic.Texts(hub).Select(e => WideTownHub.Widen(e, Extra));

    /// <inheritdoc/>
    public TownPick Pick(ScreenPointer pointer)
    {
        if (Extra == 0)
        {
            return classic.Pick(pointer);
        }
        var number = _built.FieldAt(pointer.X, pointer.Y);
        return _built.Field(number) is { } field ? new TownPick((TownCommand)field.Command, field.Argument, number) : new TownPick(TownCommand.None, 0, 0);
    }

    /// <inheritdoc/>
    public bool InView(ScreenPointer pointer) => Extra == 0
        ? classic.InView(pointer)
        : pointer.X >= WideTownHub.ViewLeft && pointer.X < WideTownHub.PanelLeft + Extra && pointer.Y >= 0 && pointer.Y < WideTownHub.ViewBottom;

    /// <inheritdoc/>
    public TownSpot SpotAt(ScreenPointer pointer, int town, int mapFrame)
    {
        if (Extra == 0)
        {
            return classic.SpotAt(pointer, town, mapFrame);
        }
        if (!InView(pointer))
        {
            return tables.Spot(town, 0);
        }
        // the frame is centred in the view: a point on it is the original's point, beside it nothing is picked
        var column = pointer.X - WideTownHub.ViewLeft - WideTownHub.Side(Extra);
        return column is >= 0 and < WideTownHub.PanelLeft - WideTownHub.ViewLeft
            ? classic.SpotAt(pointer with { X = pointer.X - WideTownHub.Side(Extra) }, town, mapFrame)
            : tables.Spot(town, 0);
    }
}
