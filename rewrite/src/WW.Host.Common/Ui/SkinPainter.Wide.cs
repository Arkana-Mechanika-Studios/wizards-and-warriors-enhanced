using WW.Runner.Screens;
using Element = WW.Host.Common.Ui.SkinElement;

namespace WW.Host.Common.Ui;

// The town's hub as wide as the window: the rules lay the hub out on a screen 640 + N columns wide
// (WideTownHub) when the host offers them N (FrameInput.WideColumns, from Room below); the frame says how wide it was laid out (ScreenFrame.WideColumns)
// and the painter places it whole at the interface's scale. The backdrop's right panel moves with the party's column, the bottom bar spans the view.
// new: no original counterpart; the original's screen is 640 x 480
internal sealed partial class SkinPainter
{
    // the bottom bar's picture is cut at its plain middle: the left part, a slice laid again and again across the extra columns, the right part
    private const int BarSliceLeft = 60, BarSliceWidth = 320;

    /// <summary>The town's hub fills the window's width (the display settings' town view, live); off, it stays the original's 4:3.</summary>
    public bool WideTown { get; set; }

    /// <summary>The columns a widening screen may use beyond 640 at the last placement's scale (0 with the town view off, before any painting).</summary>
    public int WideRoom => WideTown && Placement is { } place ? place.Room : 0;

    // a backdrop picture where the original has it (clipped to a nested painting's part); on the wide hub the right panel moved right, the bottom bar (and
    // the dialog window's top pulled up over the view) spanning
    private void Backdrop(ICanvas canvas, UiPlacement place, SkinImage image, int x, int y)
    {
        if (place.Wide == 0)
        {
            Draw(canvas, place, Clipped(image, x, y, out var left, out var top), left, top);
            return;
        }
        if (x >= WideHubPlaces.PanelLeft)
        {
            Draw(canvas, place, image, x + place.Wide, y);
            return;
        }
        if (x != WideHubPlaces.ViewLeft || y < WideHubPlaces.PulledTop || image.Width < BarSliceLeft + BarSliceWidth)
        {
            Draw(canvas, place, image, x, y);
            return;
        }
        var right = BarSliceLeft + BarSliceWidth;
        Draw(canvas, place, image with { Width = BarSliceLeft }, x, y);
        for (var at = 0; at < place.Wide + BarSliceWidth; at += BarSliceWidth)
        {
            var width = Math.Min(BarSliceWidth, place.Wide + BarSliceWidth - at);
            Draw(canvas, place, image with { X = image.X + BarSliceLeft, Width = width }, x + BarSliceLeft + at, y);
        }
        Draw(canvas, place, image with { X = image.X + right, Width = image.Width - right }, x + right + place.Wide, y);
    }

    // how far a 3D picture placed over the original's view (the guide over the hub) moves on the wide hub: with the frame, to the view's middle
    private static int ModelShift(UiPlacement place, int x) => place.Wide > 0 && x >= WideHubPlaces.ViewLeft && x < WideHubPlaces.PanelLeft ? WideHubPlaces.Side(place.Wide) : 0;

    // the wide view's columns on each side of the original's frame (centred in the view), from the view element's width
    private static int ViewSide(Element e) => Math.Max(0, (e.Right - e.Left - TownViewWidth) / 2);

    // the view beside the original's frame: the frame's own blurred, darkened enlargement covering the view (black with the side bands black), a thin edge
    // along the frame's sides; the frame is drawn over its place after it
    // returns the columns the frame is moved right in the view (0 in the original's view: nothing is drawn)
    private int BlurredView(ICanvas canvas, UiPlacement place, SkinImage frame, Element view)
    {
        var side = ViewSide(view);
        if (side == 0)
        {
            return 0;
        }
        var (x0, y0, x1, y1) = place.ToCanvas(view.Left, view.Top, view.Right, view.Bottom);
        var area = ((int)MathF.Floor(x0), (int)MathF.Floor(y0), (int)MathF.Ceiling(x1), (int)MathF.Ceiling(y1));
        canvas.Fill(area.Item1, area.Item2, area.Item3 - 1, area.Item4 - 1, (0, 0, 0));
        if (BlurredBands)
        {
            Cover(canvas, Blurred(frame), area, area, inside: true);
        }
        var (fx0, _, fx1, _) = place.ToCanvas(view.Left + side, view.Top, view.Left + side + TownViewWidth, view.Bottom);
        var (left, right) = ((int)MathF.Floor(fx0), (int)MathF.Ceiling(fx1));
        canvas.Fill(left - EdgeWidth, area.Item2, left - 1, area.Item4 - 1, Edge);
        canvas.Fill(right, area.Item2, right + EdgeWidth - 1, area.Item4 - 1, Edge);
        return side;
    }

    // a wide hub folded back to the original's places (the member sheet's small view of the town shows the original's frame)
    private static Shown Narrowed(Shown shown) => shown.Wide == 0 ? shown : shown with
    {
        Wide = 0,
        Elements = [.. shown.Elements.Select(e => WideHubPlaces.Narrow(e.Left, e.Top, e.Right, e.Bottom, e.Kind, shown.Wide) is var (l, t, r, b)
            ? e with { Left = l, Top = t, Right = r, Bottom = b } : e)],
    };

    // the placement of a screen on the canvas, made again when the canvas, the screen, the scaling or the screen's width changes
    private UiPlacement Place(ICanvas canvas, int pixelsPerCanvas, string screen, ScreenSkin skin, int wide = 0)
    {
        var key = (canvas.Width, canvas.Height, pixelsPerCanvas, screen, Scaling, wide);
        _pixelsPerCanvas = pixelsPerCanvas;
        if (Placement is null || _placedFor != key)
        {
            Placement = new UiPlacement(canvas.Width, canvas.Height, pixelsPerCanvas, Scaling, skin.Regions, wide);
            _placedFor = key;
        }
        return Placement;
    }
}
