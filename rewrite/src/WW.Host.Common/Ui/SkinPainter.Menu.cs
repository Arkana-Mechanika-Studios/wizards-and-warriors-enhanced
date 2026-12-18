using WW.HostApi;
using WW.Runner.Screens;
using WW.Runner.Walk;
using Element = WW.Host.Common.Ui.SkinElement;

namespace WW.Host.Common.Ui;

// Our own menus over a paused screen: the settings and the in-game menu drawn on top of the picture they paused (the walk,
// the town, a building, the front end, a movie), which shows dimmed under them.
// new: no original counterpart
internal sealed partial class SkinPainter
{
    private int _pixelsPerCanvas = 1;                         // the last placement's window pixels per canvas pixel (the over layer is given the canvas alone)

    // the menus' own hover (their tooltips' timing), apart from the picture's under them
    private SkinHover? _menuHover;

    // the tooltip the last menu drawn over a picture showed (for the tests)
    internal (string Text, (int Left, int Top, int Right, int Bottom) Box)? MenuTooltipShown => _menuHover?.TooltipShown;

    /// <summary>
    /// One of our menus (a <see cref="ScreenKind.Menu"/> frame) over what the canvas holds: the picture darkened towards the menus' background, then the menu
    /// placed as any 4:3 screen and its pointer; <paramref name="windowPixel"/> is the pointer in window pixels. The placement is the menu's from then on (a click is
    /// picked on it); the screen under it places itself again when it is drawn.
    /// </summary>
    public void MenuOver(in ScreenFrame frame, ICanvas canvas, (int X, int Y) windowPixel, PanelValues? tips = null)
    {
        var name = nameof(ScreenKind.Menu);
        var skin = pictures.Skin.Screen(name);
        var place = Place(canvas, _pixelsPerCanvas, name, skin);
        canvas.Shade(0, 0, canvas.Width, canvas.Height, Colours.Of(skin.Background));
        var pointer = (windowPixel.X / (float)_pixelsPerCanvas, windowPixel.Y / (float)_pixelsPerCanvas);
        var at = place.ToScreen(pointer.Item1, pointer.Item2);
        var elements = new List<Element>(frame.ElementCount);
        foreach (ref readonly var e in frame.ElementSpan)
        {
            elements.Add(new Element(ScreenCommandNames.Of(frame.Kind, e.Command), e.Argument, e.Kind.ToString(), e.Left, e.Top, e.Right, e.Bottom,
                frame.TextOf(e).ToString(), e.Pressed != 0, false) { Variant = e.Variant });
        }
        Paint(canvas, place, new Shown(name, frame.PictureSet, frame.Picture, elements, [], PanelValues.Empty), at);
        // a session's menu's tooltips (R6, by the menu's own lines: the skin names no menu entry), none on the others
        // its own hover: the picture under the menu, drawn first each frame with the pointer off it, clears the picture's (v19b: no tip ever showed)
        _menuHover ??= new(pictures, _writer);
        _menuHover.Tooltip(canvas, place, name, frame.PictureSet, elements, at, tips ?? PanelValues.Empty, Tooltips && tips is not null, TooltipDelayMs, named: false);
        Pointer(canvas, place, pointer, "Point", PanelValues.Empty);
    }

    // a plain element's box darkened towards its rule's shade (the game room's panels over the multiplayer picture)
    private static void ShadeBox(ICanvas canvas, UiPlacement place, ElementRule rule, Element e, List<string> drawn)
    {
        if (rule.Shade.Length == 0)
        {
            return;
        }
        var (x0, y0, x1, y1) = place.ToCanvas(e.Left, e.Top, e.Right + 1, e.Bottom + 1);
        var (left, top) = ((int)MathF.Round(x0), (int)MathF.Round(y0));
        canvas.Shade(left, top, (int)MathF.Round(x1) - left, (int)MathF.Round(y1) - top, Colours.Of(rule.Shade));
        drawn.Add("shade");
    }
}
