using System.Diagnostics;
using WW.Host.Sdl.Gpu;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Host.Sdl;

/// <summary>
/// <c>--menu-pictures DIR</c>: every screen of the tour (<see cref="ScreenTour"/>) drawn into PNG files of a folder, without a window, and what each element
/// got into <c>elements.tsv</c> (the screens' check).
/// </summary>
// new: no original counterpart; a viewing aid
internal static class TourPictures
{
    // --menu-pictures: every screen of the tour (ScreenTour) drawn by the screens' painter into PNG files (the software canvas: the GPU's canvas draws the
    // same elements), and what each element got into elements.tsv (the screens' check); with --gpu-pictures through our GPU renderer without a window (the
    // town's 3D pictures: the keepers, the members' models). With a game folder: creation; with a roster in the save folder (--saves) the town; with
    // --save FILE the world from that save; --tour GROUP,... only those groups of the tour (menus, creation, town, world); over files, the settings' game folder
    // with the look mods they tick (ModPacks.LookFiles, v14c: the pictures show what the player sees), in the settings' language pack (its letters and
    // pictures) and our words in it (v14e: the sweep of a pack's menus)
    public static void Draw(GameSettings settings, IGameFiles files, MenuLayout layout, string folder, string? skinFile, string? worldSave, string[] groups, bool gpu = false,
        TourWords? words = null)
    {
        var language = words?.Language;
        files = language?.Over(files) ?? files;
        Directory.CreateDirectory(folder);
        var picture = new Framebuffer(settings.Display.Width, settings.Display.Height);
        using var drawing = gpu ? GpuPictures(settings, files, skinFile) : null;
        // our menus' own skin (the classic skin's Menu screen), the game's fonts from the settings' game folder; --skin plain: the plain drawing
        var report = new List<DrawnElement>();
        var skin = skinFile == InterfaceSkin.Plain ? null : new SkinPainter(new SkinPictures(skinFile is null ? Skin.Classic : Skin.Load(skinFile, Skin.Classic),
            new Runner.Assets.InterfaceAssets(files) { AddedGlyphs = language?.Glyphs })) { Language = language, Scaling = InterfaceSkin.ScalingOf(settings.Display.UiScaling), TextMode = InterfaceSkin.TextModeOf(settings.Display.Text), TooltipDelayMs = 0, Report = report,
            WideTown = settings.Display.TownView == "edges", BlurredBands = settings.Display.SideBands == "blurred", AmberStamina = InterfaceSkin.AmberStaminaOf(settings.Display) };
        // the pointer on the 640 x 480 screen at its window pixel (a 2D screen is centred; the world's panels are anchored, its pictures are drawn as the screen)
        var screen = new UiPlacement(picture.Width, picture.Height, 1, InterfaceSkin.ScalingOf(settings.Display.UiScaling), []);
        // the town's hub as wide as the picture with the panels at the edges (the window's room at the interface's scale)
        var wide = settings.Display.TownView == "edges" ? screen.Room : 0;
        (int X, int Y)? Cursor(TourStop stop) => stop.Pointer is { } p ? ((int)screen.ToCanvas(p.X, p.Y).X, (int)screen.ToCanvas(p.X, p.Y).Y) : null;
        void Save(TourStop stop)
        {
            var path = Path.Combine(folder, stop.Name + ".png");
            if (drawing is not null)
            {
                GpuPicture(drawing, stop, path, Cursor(stop));
                return;
            }
            var canvas = new FramebufferCanvas(picture);
            if (skin is null)
            {
                ScreenPainter.Paint(stop.Frame, canvas);
            }
            else if (stop.World is { } overlay)
            {
                skin.World(overlay, canvas, 1, Cursor(stop));
            }
            else
            {
                skin.Screen(stop.Frame, canvas, 1, Cursor(stop), stop.Members, stop.Values);
            }
            File.WriteAllBytes(path, PngWriter.Encode(picture));
            Console.WriteLine($"menu -> {path}");
        }
        var lines = new List<string>();
        void SaveAll(IEnumerable<TourStop> stops)
        {
            foreach (var stop in stops)
            {
                report.Clear();
                Save(stop);
                lines.AddRange(report.Select(e => $"{stop.Name}	{e.Screen}	{e.Command}	{e.Argument}	{e.Kind}	{e.Left},{e.Top},{e.Right},{e.Bottom}	{e.As}	{e.Detail}"));
            }
        }
        // the world's GPU pictures come from --walk --save FILE --ui-pictures DIR (a drawing made for the level); this drawing has no level
        SaveAll(Stops(settings, files, layout, drawing is null ? worldSave : null, groups, wide, words, skin is not null ? skin.BookTextWidth : null));
        File.WriteAllLines(Path.Combine(folder, "elements.tsv"), lines);
        Console.WriteLine($"elements: {lines.Count}, gaps: {lines.Count(l => l.Contains("	Plain	") || l.Contains("	Blank	") || l.Contains("	PictureMissing	"))}");
    }

    // each town's hub at its first frame with the roster's party (the panels at the edges)
    private static IEnumerable<TourStop> Hubs(Func<TownGame> open) => Enumerable.Range(0, 3)
        .Select(town => ScreenTour.TownStop(open, $"town-hub-{town + 1}", t => t.OpenHub(town), null, 1, 1)).OfType<TourStop>();

    /// <summary>
    /// The tour's stops of the asked groups (all when none is asked: menus, front, creation, multiplayer, town, world): with a game folder creation and the front end; with a roster in
    /// the save folder the town (each town's hub first, <paramref name="wide"/> columns wider than 640 with the panels at the edges); with <paramref name="worldSave"/>
    /// the world from that save, its fight and the level-up fixtures beside it (the skill page scrolled too, also alone as the group "scrolled"); over
    /// <paramref name="files"/>, the settings' game folder (with the look mods they tick, for the pictures); our menus and the book's page of ours in
    /// <paramref name="words"/> (null: English), that page laid out by <paramref name="bookWidth"/> with a pack (as ScreenTour.Options says).
    /// </summary>
    public static IEnumerable<TourStop> Stops(GameSettings settings, IGameFiles files, MenuLayout layout, string? worldSave, string[] groups, int wide = 0,
        TourWords? words = null, Func<string, int>? bookWidth = null)
    {
        bool Wanted(string group) => groups.Length == 0 || groups.Contains(group);
        var stops = Wanted("menus") ? ScreenTour.Menus(settings, layout, words) : [];
        if (!Directory.Exists(settings.Paths.GameFolder))
        {
            return stops;
        }
        stops = stops.Concat(Wanted("front") ? ScreenTour.Front(files).Concat(ScreenTour.Options(files, words, bookWidth)) : []);
        stops = stops.Concat(Wanted("creation") ? ScreenTour.Creation(files) : []);
        // the multiplayer's screens (v18a), the game's strings and our words in the pack's
        stops = stops.Concat(Wanted("multiplayer") ? ScreenTour.Multiplayer(files, words, layout) : []);
        var rosterFile = Path.Combine(settings.Paths.SaveFolder, Runner.Flow.ProgramFlow.RosterName);
        if (Wanted("town") && settings.Paths.SaveFolder.Length > 0 && File.Exists(rosterFile))
        {
            TownGame Open()
            {
                var town = TownGame.Open(files, File.ReadAllBytes(rosterFile), _ => { }, 1);
                town.WideColumns = wide;
                return town;
            }
            stops = stops.Concat(Hubs(Open)).Concat(ScreenTour.Town(Open)).Concat(ScreenTour.Brimloch(Open));
        }
        if (Wanted("world") && worldSave is not null)
        {
            stops = stops.Concat(settings.Paths.SaveFolder.Length > 0 ? ScreenTour.Load(files, new DirectorySaveFolder(settings.Paths.SaveFolder)) : []);
            stops = stops.Concat(ScreenTour.World(() => new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(worldSave), files))
            {
                SaveFolder = settings.Paths.SaveFolder.Length > 0 ? new DirectorySaveFolder(settings.Paths.SaveFolder) : null,
            }));
            stops = stops.Concat(ScreenTour.Fight(() => new WalkGame(LevelLoader.Placed(LevelLoader.LoadSave(File.ReadAllBytes(worldSave), files), ScreenTour.BesideTheSpider))));
            stops = stops.Concat(ScreenTour.Trap(place => new WalkGame(LevelLoader.Placed(LevelLoader.LoadSave(File.ReadAllBytes(worldSave), files), place))));
            stops = stops.Concat(ScreenTour.Talk(place => new WalkGame(LevelLoader.Placed(LevelLoader.LoadSave(File.ReadAllBytes(worldSave), files), place))));
            var fixtures = Path.GetDirectoryName(Path.GetFullPath(worldSave))!;
            stops = stops.Concat(Fixture(fixtures, ScreenTour.ReadFixture, files) is { } reading ? ScreenTour.Reading(reading) : []);
            stops = stops.Concat(Fixture(fixtures, ScreenTour.LevelUpFixture, files) is { } rising ? ScreenTour.LevelUp(rising, Fixture(fixtures, ScreenTour.CasterLevelUpFixture, files)) : []);
        }
        // the skill page's lists past their page (with the world, or alone: --tour scrolled), in the save's world and the level-up's fixture beside it
        if ((Wanted("world") || groups.Contains("scrolled")) && worldSave is not null
            && Fixture(Path.GetDirectoryName(Path.GetFullPath(worldSave))!, ScreenTour.LevelUpFixture, files) is { } learned)
        {
            stops = stops.Concat(ScreenTour.Scrolled(() => new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(worldSave), files)), learned));
        }
        return stops;
    }

    // a stop drawn by our GPU renderer into a PNG file, with how long it took
    private static void GpuPicture(GpuDrawing drawing, TourStop stop, string path, (int X, int Y)? cursor)
    {
        (drawing.Members, drawing.Values, drawing.Scene) = (stop.Members, stop.Values, stop.Scene);
        var clock = Stopwatch.StartNew();
        if (stop.World is { } overlay)
        {
            drawing.World(stop.Scene, overlay, ViewPoint.Of(stop.Scene.Camera), "", cursor);
        }
        else
        {
            drawing.Screen(stop.Frame, cursor);
        }
        var ms = clock.Elapsed.TotalMilliseconds;
        var (w, h, rgba) = drawing.Picture;
        File.WriteAllBytes(path, PngWriter.Encode(w, h, rgba));
        Console.WriteLine($"menu -> {path} (GPU: {ms:F1} ms drawn and copied back; {drawing.Counts})");
    }

    // a GPU drawing without a window for --gpu-pictures, with the settings' skin; null (and why on the console) without a GPU device
    private static unsafe GpuDrawing? GpuPictures(GameSettings settings, IGameFiles files, string? skinFile)
    {
        SDL.SDL3.SDL_Init(SDL.SDL_InitFlags.SDL_INIT_VIDEO);
        if (GpuDevice.TryCreate(null, settings.Display.Msaa, true, out var why) is not { } device)
        {
            Console.WriteLine($"no GPU device ({why}): the pictures are drawn in software");
            return null;
        }
        var drawing = new GpuDrawing(device, new SceneAssets(files), [], [], settings.Display.Width, settings.Display.Height, settings.Display.Gamma);
        InterfaceSkin.Attach(drawing, files, skinFile, settings.Display);
        InterfaceSkin.Apply(drawing.Skin as SkinPainter, settings);
        return drawing;
    }

    // a fresh walk of a fixture save beside the world's save, or null where there is none
    private static Func<WalkGame>? Fixture(string folder, string name, IGameFiles files) =>
        File.Exists(Path.Combine(folder, name)) ? () => new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(Path.Combine(folder, name)), files)) : null;
}
