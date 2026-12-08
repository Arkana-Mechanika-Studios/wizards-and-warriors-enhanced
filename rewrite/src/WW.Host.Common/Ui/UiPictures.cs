using WW.Host.Common.Gpu;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Host.Common.Ui;

/// <summary>
/// <c>--ui-pictures DIR</c>: the interface's screens drawn to PNG files for the comparison with the original's captures. Each picture is a fresh game
/// from the save, driven by clicks in the game's 640 x 480 as a player would (a right click on the first portrait opens the sheet, its tabs change the book,
/// the options bar's balls open the save screen and the quit question), the pointer resting where the last click was.
/// </summary>
// new: no original counterpart; a viewing aid
internal static class UiPictures
{
    /// <summary>Draws the pictures with <paramref name="drawing"/>, each from a fresh game of <paramref name="save"/> (the fight's set down beside the spider).</summary>
    public static void Draw(byte[] save, Runner.Assets.IGameFiles files, ISaveFolder? saves, IWalkDrawing drawing, string folder, (int Width, int Height) size)
    {
        WalkGame newGame() => new(LevelLoader.LoadSave(save, files)) { SaveFolder = saves };
        WalkGame beside() => new(LevelLoader.Placed(LevelLoader.LoadSave(save, files), ScreenTour.BesideTheSpider));
        Directory.CreateDirectory(folder);
        if (drawing.Skin is { } skin)
        {
            skin.TooltipDelayMs = 0;                   // a picture is drawn at once: the tooltip of the element under the pointer shows
        }
        WalkGame placedAt(IReadOnlyList<float> place) => new(LevelLoader.Placed(LevelLoader.LoadSave(save, files), place));
        var models = new ScreenModels(files);
        foreach (var stop in ScreenTour.World(newGame).Concat(ScreenTour.Fight(beside)).Concat(ScreenTour.Trap(placedAt)).Concat(ScreenTour.Talk(placedAt)))
        {
            Picture(WithBody(stop, models), drawing, size, Path.Combine(folder, stop.Name + ".png"));
        }
        for (var number = 0; number < 3; number++)
        {
            var town = newGame();
            if (town.VisitTown(number))
            {
                Picture(ScreenTour.Walked($"town{number}", town, 6), drawing, size, Path.Combine(folder, $"town{number}.png"));
            }
        }
    }

    // a walk's stop with its left box's member dressed (as the window's session gives it, WalkSession.WalkModels), drawn when the stop is made
    private static TourStop WithBody(TourStop stop, ScreenModels models)
    {
        if (stop.Game is not WalkGame { AtHome: false } game || models.Walk(game) is not { Count: > 0 } body)
        {
            return stop;
        }
        return stop with { Values = stop.Values with { Models = body }, World = stop.World is { } overlay ? models.WithBody(overlay, game) : null };
    }

    // a stop drawn, the pointer where the tour left it (the picture is the 640 x 480 screen scaled to its size)
    private static void Picture(TourStop stop, IWalkDrawing drawing, (int Width, int Height) size, string path)
    {
        (int X, int Y)? cursor = stop.Pointer is { } at ? (at.X * size.Width / 640, at.Y * size.Height / 480) : null;
        (drawing.Members, drawing.Values, drawing.Scene) = (stop.Members, stop.Values, stop.Scene);
        if (stop.World is { } overlay)
        {
            drawing.World(stop.Scene, overlay, ViewPoint.Of(stop.Scene.Camera), "", cursor);
        }
        else
        {
            drawing.Screen(stop.Frame, cursor);
        }
        var (width, height, rgba) = drawing.Picture;
        File.WriteAllBytes(path, PngWriter.Encode(width, height, rgba));
        Console.WriteLine($"{stop.Frame.Kind} -> {path}");
    }
}
