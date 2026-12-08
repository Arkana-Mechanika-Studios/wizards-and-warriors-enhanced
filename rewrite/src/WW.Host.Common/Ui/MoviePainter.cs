using WW.Runner.Assets;

namespace WW.Host.Common.Ui;

/// <summary>
/// Draws a movie's picture: black, and the picture as large as fits the window, in its middle, keeping its shape (the display settings' scaling: by a
/// whole number with sharp pixels, or by the largest factor: smoothed, sharp-bilinear, or through FSR 1).
/// </summary>
// orig: Screen_SetForMovie_ (screen.c), BinkVid_Play_ (BinkVid.c); the original switches the screen to 320 x 240 and copies the
// C: movie's picture to its top left, so the movie fills the screen; in a window the picture is scaled as the 640 x 480 interface is
internal static class MoviePainter
{
    /// <summary>
    /// Paints <paramref name="picture"/> over the whole <paramref name="canvas"/>, whose pixels are each <paramref name="pixelsPerCanvas"/> window pixels wide.
    /// </summary>
    public static void Paint(ICanvas canvas, int pixelsPerCanvas, TextureImage picture, UiScaling scaling)
    {
        canvas.Clear((0, 0, 0));
        var scale = scaling == UiScaling.Integer
            ? Math.Max(1, Math.Min(canvas.Width * pixelsPerCanvas / picture.Width, canvas.Height * pixelsPerCanvas / picture.Height)) / (float)pixelsPerCanvas
            : Math.Min(canvas.Width / (float)picture.Width, canvas.Height / (float)picture.Height);
        var (left, top) = ((canvas.Width - (picture.Width * scale)) / 2, (canvas.Height - (picture.Height * scale)) / 2);
        var sampling = UiPlacement.SamplingOf(scaling);
        canvas.Frame(picture, left, top, left + (picture.Width * scale), top + (picture.Height * scale), sampling);
    }
}
