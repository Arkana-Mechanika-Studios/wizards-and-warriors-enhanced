namespace WW.Launcher;

// new: the launcher's screen drawn without a window, for the pictures of its pages (the host's --launcher-pictures and the tests)
/// <summary>The launcher's screen as a picture, after some inputs: the pages drawn to files, the layout checked on pixels.</summary>
public static class LauncherPicture
{
    /// <summary>
    /// Draws the launcher at <paramref name="width"/> x <paramref name="height"/> after <paramref name="inputs"/> (keys, clicks ...) and returns its
    /// 0xFFRRGGBB pixels, row by row. A choice the inputs make (Play, Quit) ends the handling; the picture is still drawn.
    /// </summary>
    public static uint[] Draw(LauncherContext context, int width, int height, params LauncherInput[] inputs)
    {
        var model = new LauncherModel(context);
        var screen = new LauncherScreen(model, context, new DrawingOnly(width, height));
        var canvas = new Canvas(width, height);
        screen.Render(canvas);
        foreach (var input in inputs)
        {
            if (screen.Handle(input) is not null)
            {
                break;
            }
            screen.Render(canvas);
        }
        screen.Render(canvas);
        return canvas.Pixels;
    }

    /// <summary>The names of the launcher's pages, in the order Tab goes through them.</summary>
    public static IReadOnlyList<string> Pages => LauncherModel.Pages;

    // new: a surface for drawing only
    // a surface that shows nothing and has no dialog, clipboard or input
    private sealed class DrawingOnly(int width, int height) : ILauncherSurface
    {
        public (int Width, int Height) Size { get; } = (width, height);

        public void Present(ReadOnlySpan<uint> pixels)
        {
        }

        public IReadOnlyList<LauncherInput> Wait() => [new CloseRequested()];

        public void TextInput(bool on)
        {
        }

        public string? Clipboard() => null;

        public Func<string, string, string?>? PickFolder => null;
    }
}
