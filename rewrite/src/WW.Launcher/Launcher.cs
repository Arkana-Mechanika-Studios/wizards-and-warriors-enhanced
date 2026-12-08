namespace WW.Launcher;

// new: the launcher's loop, after Darklands Restoration's Launcher.cs (draw, present, wait for input, until Play or Quit)
/// <summary>The launcher in its own look (<see cref="LauncherScreen"/>): draws, shows, and handles input until the player plays or quits. It writes no file.</summary>
public sealed class Launcher : ILauncher
{
    /// <inheritdoc />
    public LauncherResult Run(LauncherContext context, ILauncherSurface surface)
    {
        var model = new LauncherModel(context);
        var screen = new LauncherScreen(model, context, surface);
        Canvas? canvas = null;
        while (true)
        {
            var (width, height) = surface.Size;
            if (canvas is null || canvas.Width != width || canvas.Height != height)
            {
                canvas = new Canvas(width, height);
            }
            screen.Render(canvas);
            surface.Present(canvas.Pixels);
            foreach (var input in surface.Wait())
            {
                if (screen.Handle(input) is { } choice)
                {
                    return new LauncherResult(choice, model.Result());
                }
            }
        }
    }
}
