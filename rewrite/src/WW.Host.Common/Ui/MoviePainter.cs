using WW.Runner.Assets;

namespace WW.Host.Common.Ui;

/// <summary>
/// Draws a movie's picture: black, and the picture as large as fits the window, in its middle, keeping its shape (the display settings' scaling: by a
/// whole number with sharp pixels, or by the largest factor: smoothed, sharp-bilinear, or through FSR 1); then the subtitle of the moment, if any, over
/// the picture's foot (<see cref="SubtitleLayout"/>).
/// </summary>
// orig: Screen_SetForMovie_ (screen.c), BinkVid_Play_ (BinkVid.c); the original switches the screen to 320 x 240 and copies the
// C: movie's picture to its top left, so the movie fills the screen; in a window the picture is scaled as the 640 x 480 interface is
internal static class MoviePainter
{
    /// <summary>
    /// Paints <paramref name="picture"/> over the whole <paramref name="canvas"/>, whose pixels are each <paramref name="pixelsPerCanvas"/> window pixels wide,
    /// and <paramref name="caption"/> (null: none) over it.
    /// </summary>
    public static void Paint(ICanvas canvas, int pixelsPerCanvas, TextureImage picture, UiScaling scaling, MovieCaption? caption = null)
    {
        canvas.Clear((0, 0, 0));
        var scale = scaling == UiScaling.Integer
            ? Math.Max(1, Math.Min(canvas.Width * pixelsPerCanvas / picture.Width, canvas.Height * pixelsPerCanvas / picture.Height)) / (float)pixelsPerCanvas
            : Math.Min(canvas.Width / (float)picture.Width, canvas.Height / (float)picture.Height);
        var (width, height) = (picture.Width * scale, picture.Height * scale);
        var (left, top) = ((canvas.Width - width) / 2, (canvas.Height - height) / 2);
        var sampling = UiPlacement.SamplingOf(scaling);
        canvas.Frame(picture, left, top, left + width, top + height, sampling);
        // new: the language pack's subtitle: a band of half black, the lines in HD text over it
        if (caption is not null && SubtitleLayout.Lay(caption, left, top, width, height, canvas.Density) is { } laid)
        {
            canvas.Dim(laid.Band.X0, laid.Band.Y0, laid.Band.X1, laid.Band.Y1, laid.BandKeep);
            foreach (var run in laid.Runs)
            {
                canvas.Text(run);
            }
        }
    }
}
