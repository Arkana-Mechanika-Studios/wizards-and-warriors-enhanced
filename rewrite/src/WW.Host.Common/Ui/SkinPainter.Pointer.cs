using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Host.Common.Ui;

// new: the skin's painter: the game's pointer
internal sealed partial class SkinPainter
{
    // the game's pointer at the pointer's place, its pointing pixel there, at the interface's scale; the pointer by what a click does (the plain one with
    // the help cursors off), and the held item's icon as the original's item pointer draws it (MakeItemPointer_: the icon centred on the pointer)
    private void Pointer(ICanvas canvas, UiPlacement place, (float X, float Y)? at, string name, PanelValues values)
    {
        if (at is not { } p)
        {
            return;
        }
        if (values.PicturesOf(HeldValue) is [var held, ..] && pictures.Skin.Pointers.TryGetValue(HeldValue, out var heldKey)
            && pictures.Picture(heldKey, held.Number) is { } icon)
        {
            var (ix, iy) = (p.X - (icon.Width * place.Scale / 2), p.Y - (icon.Height * place.Scale / 2));
            canvas.Image(icon.Image, icon.X, icon.Y, icon.Width, icon.Height, ix, iy, ix + (icon.Width * place.Scale), iy + (icon.Height * place.Scale), White, place.Sampling);
            return;
        }
        if (pictures.Pointer(HelpCursors ? name : "") is not { } pointer)
        {
            return;
        }
        var frame = pointer.FrameAt(_clock.ElapsedMilliseconds);
        var (x0, y0) = (p.X - (pointer.HotX * place.Scale), p.Y - (pointer.HotY * place.Scale));
        canvas.Image(pointer.Picture, frame * pointer.FrameWidth, 0, pointer.FrameWidth, pointer.FrameHeight, x0, y0,
            x0 + (pointer.FrameWidth * place.Scale), y0 + (pointer.FrameHeight * place.Scale), White, place.Sampling);
    }
}
