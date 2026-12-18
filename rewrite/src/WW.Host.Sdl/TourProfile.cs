using WW.Host.Sdl.Gpu;
using System.Diagnostics;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Host.Sdl;

/// <summary>
/// <c>--profile-tour N</c>: every screen of the tour (<see cref="ScreenTour"/>) shown in the window for N frames as a player would see it (the GPU renderer, the settings'
/// present mode), its game played on each frame where it has one (<see cref="TourStop.Turn"/>: the values and 3D pictures made again as the window's loops make
/// them), and the frames timed (<see cref="FrameTimes"/>); a line a screen: its first frame, its later frames' median, 95th percentile and longest, what a frame
/// allocates and copies to the GPU, and the textures made after the first frame.
/// </summary>
// new: no original counterpart; the host's own measurement of its screens
internal static class TourProfile
{
    /// <summary>
    /// Plays the asked groups' stops (<see cref="TourPictures.Stops"/>; with <paramref name="only"/> those named only) in a window, <paramref name="framesEach"/> frames each; the
    /// whole run's frames to <paramref name="csv"/>.
    /// </summary>
    public static unsafe void Run(GameSettings settings, MenuLayout layout, string? skinFile, string? worldSave, string[] groups, int framesEach, string? csv, string[] only)
    {
        var display = settings.Display;
        using var window = new SdlWindow($"{ProductVersion.Name}: profile", display.Width, display.Height, forGpu: true, display.Fullscreen);
        using var gpu = GpuDevice.TryCreate(window.Handle, display.Msaa, display.Vsync, out var why) ?? throw new InvalidOperationException("no GPU device: " + why);
        var files = new DirectoryGameFiles(settings.Paths.GameFolder);
        window.SystemCursor(false);
        // the world's stops draw their level: the drawing knows the save's models and buildings (a fresh game of the same save each)
        var level = worldSave is null ? null : new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(worldSave), files));
        using var drawing = new GpuDrawing(gpu, new SceneAssets(files), level?.ModelNames ?? [], level?.BspNames ?? [], display.Width, display.Height, display.Gamma, ownsDevice: false);
        InterfaceSkin.Attach(drawing, files, skinFile, display);
        Console.WriteLine($"profile of the tour: {drawing.Name}; the display refreshes at {window.RefreshRate:F0} Hz; {framesEach} frames a screen");
        var times = new FrameTimes();
        var clock = new FrameClock(FrameClock.RefreshMs(window.RefreshRate, drawing.WaitsForRefresh));
        var lines = new List<string> { FrameTimes.SummaryHeader };
        foreach (var start in TourPictures.Stops(settings, files, layout, worldSave, groups).Where(s => only.Length == 0 || only.Contains(s.Name)))
        {
            var from = times.Frames.Count;
            var stop = start;
            var textures = drawing.Costs.TextureBytes;
            for (var frame = 0; frame < framesEach && window.PollEvents(); frame++)
            {
                times.BeginFrame();
                var ms = clock.Next();
                stop = frame > 0 && stop.Turn is { } turn ? turn(ms) : stop;
                times.Mark(FrameTimes.Phase.Simulate);
                Draw(drawing, stop, window);
                times.Mark(FrameTimes.Phase.Draw);
                var (uploaded, presentMs, gpuMs, textureBytes) = drawing.Costs;
                times.Move(FrameTimes.Phase.Draw, FrameTimes.Phase.Present, presentMs);
                times.Move(FrameTimes.Phase.Draw, FrameTimes.Phase.Gpu, gpuMs);
                times.EndFrame(ms, stop.Name, uploaded, textureBytes - textures);
                textures = textureBytes;
            }
            lines.Add(FrameTimes.Summary(stop.Name, [.. times.Frames.Skip(from)]));
        }
        Console.WriteLine(string.Join(Environment.NewLine, lines));
        Console.WriteLine(times.Report());
        if (csv is not null)
        {
            times.WriteCsv(csv);
        }
    }

    // a stop drawn to the window as the window's loops draw it: a 2D screen with its party, values and scene, or the world with its overlay; the pointer where the
    // stop rests it (the middle of the screen without one)
    private static void Draw(GpuDrawing drawing, TourStop stop, SdlWindow window)
    {
        (drawing.Members, drawing.Values, drawing.Scene) = (stop.Members, stop.Values, stop.Scene);
        var (width, height) = window.Pixels;
        var at = stop.Pointer ?? (320, 240);
        (int X, int Y) cursor = (at.X * width / UiPlacement.ScreenWidth, at.Y * height / UiPlacement.ScreenHeight);
        if (stop.World is { } overlay)
        {
            drawing.World(stop.Scene, overlay, ViewPoint.Of(stop.Scene.Camera), "", cursor);
            return;
        }
        drawing.Screen(stop.Frame, cursor);
    }

}
