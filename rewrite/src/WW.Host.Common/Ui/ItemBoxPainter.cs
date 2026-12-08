using WW.Runner.Walk;

namespace WW.Host.Common.Ui;

/// <summary>
/// The item box over the view (a shop's list entry under the pointer): the box's picture, the frame of the icon's well sized to the icon's cells, the
/// shaded well and the icon, the item's name centred over its lines, the restricted line, the lines, and the price after a gap.
/// </summary>
// orig: ShopBoxReq_ (pcinvent.c), ShopBoxText_ (pcinvent.c)
// the places as the original behaves (the item box's spec): the well's frame at +14, the well at +20, the name 18 down, the lines 36 down, 10 a line
internal sealed class ItemBoxPainter(SkinPictures pictures, SkinWriter writer)
{
    // the pack's cell (27 pixels) and the box's insets
    private const int Cell = 27, Frame = 14, Well = 20, NameDown = 18, LinesDown = 36, Step = 10, LinesRight = 36, NameRight = 115, BorderEnd = 223;
    private const int PageLeft = 100, PageTop = 136, TextLeft = 136, TextTop = 168, TextStep = 18, TextWidth = 380;

    /// <summary>Paints the box of the values named <paramref name="key"/> (".box.name", ".box.icon", ".box.restricted", ".box.lines", ".box.price").</summary>
    public void Paint(ICanvas canvas, UiPlacement place, ItemBoxSkin box, PanelValues values, string key)
    {
        var (x0, y0) = (box.X, box.Y);
        if (pictures.Picture(box.Box) is { } back)
        {
            SkinPainter.Draw(canvas, place, back, x0, y0);
        }
        var icon = values.PicturesOf(key + ".icon") is [var first, ..] ? pictures.Picture(box.Icon, first.Number) : null;
        var (w, h) = icon is null ? (1, 1) : (Math.Max(1, icon.Width / Cell), Math.Max(1, icon.Height / Cell));
        Part(canvas, place, box.Left, 0, 6, (Cell * h) + 12, x0 + Frame, y0 + Frame);
        Part(canvas, place, box.Top, 0, (Cell * w) + 13, 6, x0 + Frame, y0 + Frame);
        Part(canvas, place, box.Right, 0, 7, (Cell * h) + 12, x0 + Well + (Cell * w), y0 + Frame);
        Part(canvas, place, box.Bottom, 0, (Cell * w) + 6, 6, x0 + Frame, y0 + Well + (Cell * h));
        Part(canvas, place, box.Bottom, BorderEnd, 7, 6, x0 + Well + (Cell * w), y0 + Well + (Cell * h));
        var (wx, wy) = place.ToCanvas(x0 + Well, y0 + Well);
        canvas.Shade((int)wx, (int)wy, (int)(Cell * w * place.Scale), (int)(Cell * h * place.Scale), Colours.Of(box.Shade));
        if (icon is not null)
        {
            SkinPainter.Draw(canvas, place, icon, x0 + Well + 1, y0 + Well);
        }
        var centre = x0 + NameRight + (((Cell * w) + 21) / 2);
        writer.Text(canvas, place, box.Name with { Align = "Centre", X = 0, Y = 0 }, values.Text(key + ".name"),
            (centre - 150, y0 + NameDown, centre + 150, y0 + NameDown + 14));
        var (x, y) = (x0 + LinesRight + (Cell * w), y0 + LinesDown);
        Line(canvas, place, box.Line with { Colour = box.Restricted }, box.LineShadow, values.Text(key + ".restricted"), x, ref y);
        if (values.Text(key + ".notice") is { Length: > 0 } notice)
        {
            // orig: ItemBoxReq_ (pcinvent.c); a notice is centred under the name, in the lines' font
            var middle = box.Line with { Align = "Centre", X = 0, Y = 0 };
            writer.Text(canvas, place, middle with { Colour = box.LineShadow }, notice, (centre - 149, y + 1, centre + 151, y + 11));
            writer.Text(canvas, place, middle, notice, (centre - 150, y, centre + 150, y + 10));
            y += Step;
        }
        foreach (var line in values.Text(key + ".lines").Split('~', StringSplitOptions.RemoveEmptyEntries))
        {
            Line(canvas, place, box.Line, box.LineShadow, line, x, ref y);
        }
        y += Step;
        Line(canvas, place, box.Price, box.PriceShadow, values.Text(key + ".price"), x, ref y);
        if (values.Text("division.left").Length > 0 && pictures.Picture("division.back") is { } division)
        {
            DrawDivision(canvas, place, division, values, x0, y0, box);
        }
    }

    /// <summary>Paints an item's text page: its picture over the sheet's page, then the lines (blank ones keep their rows).</summary>
    // orig: PCItemBox_ (pcinvent.c), DrawOvlydrop_ (pccreate.c), DisplayStatText_ (pcsttext.c); lines at (136, 168 + 18 n), font 8
    public void PaintPage(ICanvas canvas, UiPlacement place, ItemBoxSkin box, PanelValues values, string key)
    {
        if (pictures.Picture(box.Page) is { } page)
        {
            SkinPainter.Draw(canvas, place, page, PageLeft, PageTop);
        }
        var lines = values.Text(key).Split('\n');
        for (var n = 0; n < lines.Length && box.PageText is { } style; n++)
        {
            if (lines[n].Length > 0)
            {
                var y = TextTop + (TextStep * n);
                writer.Text(canvas, place, style with { Align = "Left", X = 0, Y = 0 }, lines[n], (TextLeft, y, TextLeft + TextWidth, y + 14));
            }
        }
    }

    // orig: DivvyItemReq_ (pcinvent.c); our renderer's own panel, title and two stack counts
    private void DrawDivision(ICanvas canvas, UiPlacement place, SkinImage picture, PanelValues values, int x, int y, ItemBoxSkin box)
    {
        SkinPainter.Draw(canvas, place, picture, x + 6, y + 129);
        void Text(string key, int middle, int down, TextStyle style) =>
            writer.Text(canvas, place, style with { Align = "Centre", X = 0, Y = 0 }, values.Text(key),
                (x + middle - 65, y + down, x + middle + 65, y + down + 14));
        Text("division.title", 77, 133, box.Name);
        Text("division.left", 34, 151, box.Line);
        Text("division.right", 119, 151, box.Line);
    }

    // a part of a border's picture at a place
    private void Part(ICanvas canvas, UiPlacement place, string key, int left, int width, int height, int x, int y)
    {
        if (pictures.Picture(key) is { } image)
        {
            SkinPainter.Draw(canvas, place, image with { X = image.X + left, Width = Math.Min(width, image.Width - left), Height = Math.Min(height, image.Height) }, x, y);
        }
    }

    // a line with its shadow one pixel down and right, then the next line's row
    private void Line(ICanvas canvas, UiPlacement place, TextStyle style, string shadow, string text, int x, ref int y)
    {
        if (text.Length == 0)
        {
            return;
        }
        var left = style with { Align = "Left", X = 0, Y = 0 };
        writer.Text(canvas, place, left with { Colour = shadow }, text, (x + 1, y + 1, x + 200, y + 11));
        writer.Text(canvas, place, left, text, (x, y, x + 200, y + 10));
        y += Step;
    }
}
