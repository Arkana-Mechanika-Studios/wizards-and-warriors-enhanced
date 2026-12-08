using WW.Runner.Walk;
using Element = WW.Host.Common.Ui.SkinElement;

namespace WW.Host.Common.Ui;

// The screens' value pictures in their rows (an item's icon over its shade), and an element's picture ghosted.
// new: no original counterpart; the painter's pictures of values
internal sealed partial class SkinPainter
{
    // a value's pictures in their rows; the count drawn
    private int Icons(ICanvas canvas, UiPlacement place, IconPart icon, PanelValues values, int x, int y)
    {
        var list = values.PicturesOf(icon.Value);
        var drawn = 0;
        for (var n = 0; n < list.Count && (icon.Most == 0 || n < icon.Most); n++)
        {
            var (column, row) = icon.PerRow > 0 ? (n % icon.PerRow, n / icon.PerRow) : (n, 0);
            if (!icon.Sets.TryGetValue(list[n].Set, out var key) || Pictures.Picture(key, list[n].Number) is not { } image)
            {
                continue;
            }
            var (left, top) = (x + icon.X + (icon.StepX * column) - (icon.Centre ? image.Width / 2 : 0), y + icon.Y + (icon.StepY * row));
            if (icon.Shade)
            {
                // orig: DrawShadedItemIcon_ (d6spoke.c); the shade a pixel up and left of the icon and the icon over it
                Draw(canvas, place, Pictures.Shade(image), left - 1, top - 1);
            }
            if (place.Wide > 0 && left == WW.Runner.Screens.WideHubPlaces.ViewLeft && top >= WW.Runner.Screens.WideHubPlaces.PulledTop)
            {
                Backdrop(canvas, place, image, left, top);          // the wide hub's pulled-up dialog window: its top spans the view as the bar does
            }
            else
            {
                Draw(canvas, place, image, left, top);
            }
            drawn++;
        }
        return drawn;
    }

    // an element's picture ghosted (refused), the rule's pixels in from its sides
    // orig: D6_GhostArea_ (menu.c); ConFig_Draw_Game_ ghosts the reset button 2 pixels in from its sides
    private void Ghost(ICanvas canvas, UiPlacement place, ElementRule rule, SkinImage image, Element e)
    {
        if (rule.Ghost >= 0)
        {
            var ghost = (image.Width - (2 * rule.Ghost), image.Height - (2 * rule.Ghost));
            Draw(canvas, place, Pictures.Ghost(ghost.Item1, ghost.Item2), e.Left + rule.X + rule.Ghost, e.Top + rule.Y + rule.Ghost);
        }
    }

    // images of the values (no game file: a save slot's picture), each scaled into its box; {argument} in a name is the element's argument; the count drawn
    private static int Images(ICanvas canvas, UiPlacement place, IReadOnlyList<ImagePart> parts, PanelValues values, int x, int y, string argument)
    {
        var count = 0;
        foreach (var part in parts)
        {
            if (values.Images.TryGetValue(part.Value.Replace("{argument}", argument, StringComparison.Ordinal), out var image))
            {
                var (x0, y0, x1, y1) = place.ToCanvas(x + part.X, y + part.Y, x + part.X + part.Width, y + part.Y + part.Height);
                canvas.Image(image, 0, 0, image.Width, image.Height, x0, y0, x1, y1, White, Sampling.Smooth);
                count++;
            }
        }
        return count;
    }
}
