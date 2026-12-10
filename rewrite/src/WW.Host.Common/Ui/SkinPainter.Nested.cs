using System.Globalization;

namespace WW.Host.Common.Ui;

// A screen's parts painted again inside a rectangle (the town sheet's view, the screen under the book, the world's column under the save screen, a building's
// wipe over the hub), and a screen's back (its backdrop and 3D pictures) that the whole painting and the wipe share.
// new: no original counterpart; the painter's own clipping
internal sealed partial class SkinPainter
{
    // the rectangle of the 640 x 480 screen a nested painting keeps (the town sheet's view: the town's view part), null for the whole screen
    private (int Left, int Top, int Right, int Bottom)? _clip;

    // the town's view part of the screen CreateTownThumb_ reduces into the sheet's view: (100, 0) 440 x 374
    private const int TownViewLeft = 100, TownViewTop = 0, TownViewWidth = 440, TownViewHeight = 374;

    // the part of a picture placed at (x, y) inside the nested painting's rectangle, and where that part goes (the whole picture without one)
    private SkinImage Clipped(SkinImage image, int x, int y, out int left, out int top)
    {
        (left, top) = (x, y);
        if (_clip is not { } c || image.DrawSize is { Width: > 0 })
        {
            return image;
        }
        var (x0, y0) = (Math.Max(x, c.Left), Math.Max(y, c.Top));
        var (x1, y1) = (Math.Min(x + image.Width, c.Right), Math.Min(y + image.Height, c.Bottom));
        if (x1 <= x0 || y1 <= y0)
        {
            return image with { Width = 0 };
        }
        (left, top) = (x0, y0);
        return image with { X = image.X + x0 - x, Y = image.Y + y0 - y, Width = x1 - x0, Height = y1 - y0 };
    }

    // a town building's picture (the inn's, a shop's, a guild's, and its item strip) is drawn with gMyClip set to the town's view, (100, 0) to (540, 374): a
    // picture larger than the view (the original's SHOPINN and SHOPYARD are 460 x 380, a translated one may be larger still) is cut there, never drawn over
    // the right panel or the bottom bar; the screen's other pictures (the panels, the bar) lie outside the view and are not cut
    // orig: InitTInn_, TInnReq_ (pccreate.c), WorkBankReq_ (townhall.c); D6_Bitmap_Draw16_ (menu.c) cuts at gMyClip
    private static bool CutAtView(string screen, Placed placed) =>
        screen is nameof(HostApi.ScreenKind.Building) or nameof(HostApi.ScreenKind.Inn)
        && placed.X >= TownViewLeft && placed.X < TownViewLeft + TownViewWidth && placed.Y >= TownViewTop && placed.Y < TownViewTop + TownViewHeight;

    // the part of a rectangle inside a nested painting's rectangle (the rectangle itself without one)
    private static (int Left, int Top, int Right, int Bottom) Within((int Left, int Top, int Right, int Bottom)? clip, (int Left, int Top, int Right, int Bottom) r) =>
        clip is not { } c ? r : (Math.Max(c.Left, r.Left), Math.Max(c.Top, r.Top), Math.Min(c.Right, r.Right), Math.Min(c.Bottom, r.Bottom));

    private bool Inside(int left, int top, int right, int bottom) =>
        _clip is not { } c || (left >= c.Left && top >= c.Top && right <= c.Right && bottom <= c.Bottom);

    // a screen's back: its backdrop, the set's first picture and the 3D pictures standing on it (a building's DrawBmp16_ of its picture and DrawAnim_); the
    // set's other pictures go over the 3D pictures (a shop's item strip hides the keeper's legs, as the original draws SHOPINV0 after DrawAnim_)
    private void Back(ICanvas canvas, UiPlacement place, Shown shown)
    {
        var skin = Pictures.Skin.Screen(shown.Name);
        (_set, _frame, _world) = (shown.Set, shown.Picture, shown.Name == "World");
        Backdrop(canvas, place, skin.Backdrop, shown.Name);
        Backdrop(canvas, place, Set(skin, shown).Take(1), shown.Name);
        if (!HasView(shown))
        {
            Models(canvas, place, skin, shown.Values);
        }
    }

    // a screen whose picture is a view element (the hub's panorama): its 3D pictures (the guide over the hub, DrawSKAnim_ after TownBuild_) go over the view
    private static bool HasView(Shown shown) => shown.Elements.Any(e => e.Kind == nameof(HostApi.ScreenElementKind.View));

    // the 3D pictures of a screen with a view element, drawn over the view (cut at its last row, 374, by their box), then `over`: the pictures over them
    // (the dialog window pulled up over the view), then the elements
    // orig: DrawSKAnim_ (anim.c)
    // orig: UpdateDialogWindow_ (dialog.c)
    // orig: D3DTimer_CompleteScene_ (d3dtimer.c)
    // the keeper is drawn into the canvas window (100, 0)-(540, 374); the guide's scene (g_CardOrderFlag -1) lays the 2D rectangles before the 3D, but the
    // tall window's area (100, 289) 440 x 191 is an overlay rectangle (Card_OverlayArea_), laid after the 3D (Card_UpdateOverlays_): it hides the keeper
    private void ModelsOverView(ICanvas canvas, UiPlacement place, ScreenSkin skin, Shown shown, Action over)
    {
        Models(canvas, place, skin, shown.Values);
        over();
    }

    private static IReadOnlyList<Placed> Set(ScreenSkin skin, Shown shown) =>
        skin.Sets.TryGetValue(shown.Set.ToString(CultureInfo.InvariantCulture), out var pictured) ? pictured : [];
}
