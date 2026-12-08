using WW.Fonts;
using WW.HostApi;

namespace WW.Host.Common;

/// <summary>
/// Draws a 2D screen from its layout: each element as a plain rectangle with its text, in this host's own way. The
/// screen's places are the game's 640 x 480; the canvas may be any size. Our own drawing: nothing here imitates the original's pictures, and the town's view is
/// a plain field with its frame number, not the panorama.
/// </summary>
// new: the host's own drawing of a screen's layout; replaces the original's drawing of its buttons, portraits and text (TownBuild_, DrawTheTown_ and their callees)
internal static class ScreenPainter
{
    private const int ScreenWidth = 640, ScreenHeight = 480, CharW = PixelFont.Advance, CharH = 9;
    private static readonly (byte R, byte G, byte B) Back = (24, 22, 30), View = (70, 110, 150), Button = (90, 80, 60), Pressed = (190, 160, 70), Portrait = (60, 70, 60),
        Edge = (200, 190, 150), Ink = (240, 232, 200), Dim = (150, 150, 150);

    /// <summary>Draws the screen over the whole canvas.</summary>
    public static void Paint(in ScreenFrame screen, ICanvas picture)
    {
        picture.Clear(Back);
        // the large elements first (the view, the portraits), so that the buttons and name bars the layout lays over them show
        Pass(screen, picture, large: true);
        Pass(screen, picture, large: false);
    }

    private static void Pass(in ScreenFrame screen, ICanvas picture, bool large)
    {
        foreach (ref readonly var e in screen.ElementSpan)
        {
            if (large != e.Kind is ScreenElementKind.View or ScreenElementKind.Portrait)
            {
                continue;
            }
            var (x0, y0) = (e.Left * picture.Width / ScreenWidth, e.Top * picture.Height / ScreenHeight);
            var (x1, y1) = (e.Right * picture.Width / ScreenWidth, e.Bottom * picture.Height / ScreenHeight);
            var text = screen.TextOf(e).ToString();
            switch (e.Kind)
            {
                case ScreenElementKind.Text:
                    // a line of text, centred in its place
                    picture.Write(text, (x0 + x1 - text.Length * CharW) / 2, (y0 + y1 - CharH) / 2, Ink);
                    continue;
                case ScreenElementKind.View:
                    picture.Fill(x0, y0, x1, y1, View);
                    picture.Write($"town {screen.PictureSet + 1}: view {screen.Picture} of 0-63 (our own drawing)", x0 + 4, y0 + 4, Dim);
                    // a mark that moves with the view's frame, so that turning shows
                    var mark = x0 + (x1 - x0 - 8) * screen.Picture / 63;
                    picture.Fill(mark, y1 - 6, mark + 8, y1, Edge);
                    break;
                case ScreenElementKind.NameBar when screen.Kind == ScreenKind.Menu:
                    // a settings row's label, plain text; the selected row's marked by a bar at its left
                    picture.Write(Fit(text, (x1 - x0 - 12) / CharW), x0 + 10, (y0 + y1 - CharH) / 2, e.Pressed != 0 ? Ink : Dim);
                    if (e.Pressed != 0)
                    {
                        picture.Fill(x0, y0 + 2, x0 + 4, y1 - 2, Pressed);
                    }
                    continue;
                default:
                    picture.Fill(x0, y0, x1, y1, e.Pressed != 0 ? Pressed : e.Kind == ScreenElementKind.Portrait ? Portrait : Button);
                    var fitted = Fit(text, (x1 - x0 - 4) / CharW);
                    // a menu's buttons have their text centred
                    var left = screen.Kind == ScreenKind.Menu ? (x0 + x1 - (fitted.Length * CharW)) / 2 : x0 + 3;
                    picture.Write(fitted, left, (y0 + y1 - CharH) / 2, Ink);
                    break;
            }
            Outline(picture, x0, y0, x1, y1, Edge);
        }
    }

    private static string Fit(string text, int characters) => characters <= 0 ? "" : text.Length <= characters ? text : text[..characters];

    private static void Outline(ICanvas p, int x0, int y0, int x1, int y1, (byte R, byte G, byte B) c)
    {
        p.Fill(x0, y0, x1, y0, c);
        p.Fill(x0, y1, x1, y1, c);
        p.Fill(x0, y0, x0, y1, c);
        p.Fill(x1, y0, x1, y1, c);
    }
}
