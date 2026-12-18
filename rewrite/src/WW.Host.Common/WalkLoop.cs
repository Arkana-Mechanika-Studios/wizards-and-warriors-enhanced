using System.Diagnostics;
using WW.Host.Common.Gpu;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Host.Common;

/// <summary>
/// The SDL3 host's loop of the visible walk: keyboard input to <see cref="FrameInput"/>, the runner's game thread, the drawing
/// (our GPU renderer, or the software renderer: <see cref="IWalkDrawing"/>). With <c>--png</c> no window is opened: the scripted walk is
/// played and the asked frames are drawn to files.
/// Keys: W S or the up and down arrows walk, A D step, the left and right arrows turn, Page Up and Page Down look, Shift runs, Space jumps (the settings' key map), Escape opens the in-game menu; the left
/// mouse button acts on what is under the cursor (a lever, a gate's switch). The debug camera (GPU only): F8 free, Shift+F9 overhead, F10 behind and above, F7 or the
/// mode's own key back to the party's view (<see cref="DebugCamera"/>).
/// Drawing: <c>--renderer cpu</c> the software renderer (default gpu, with the software renderer when no GPU device can be made); <c>--msaa N</c> samples a pixel
/// (default 4); <c>--vsync off</c>; <c>--fullscreen</c>; <c>--size WxH</c> (default 1280x720 on the GPU, 640x480 in software); <c>--gamma G</c> (default 1).
/// Pictures: <c>--png FRAME FILE</c> (repeatable) draws frames of the scripted walk, or with <c>--idle</c> of a party standing still; <c>--camera follow</c> uses third person. <c>--camera overhead|behind</c> draws
/// them from the debug camera (in the window: starts in it). <c>--bench</c> with <c>--frames N</c>: draws N frames of the scripted walk without a window and prints the drawing's times.
/// Checks: <c>--tactical-pick overhead|behind</c> (the tactical pick on the nearest creature, item and door, and what their clicks do), <c>--pick-compare N</c>.
/// Settings: <c>--settings FILE</c> reads a settings file (the flags win over it); <c>--menu-layout FILE</c> a menu layout; <c>--menu-keys FRAME:KEY,...;...</c>
/// opens the in-game menu at that frame and presses the keys in it (up, down, left, right, enter, back), for a scripted check that a menu changes no frame.
/// Measuring: <c>--profile</c> prints where the frame time goes and the delay from a key going down to the view moving (<c>--profile-csv FILE</c> every frame);
/// <c>--press-every N</c> plays Forward in the second half of every N frames; <c>--live-clock</c> gives a <c>--script</c>'s frames the measured time (the script played as a player would).
/// </summary>
// new: no original counterpart; the SDL host's driver of WalkGame, in the shape of PrototypeLoop
internal static class WalkLoop
{

    /// <summary>Runs the walk until the window closes, the frame limit, or for its pictures.</summary>
    public static void Run(IHostBackend backend, Func<string, string?> option, string[] arguments, int width, int height)
    {
        var savePath = option("--save") ?? throw new ArgumentException("--save FILE is required");
        var gamePath = option("--game") ?? throw new ArgumentException("--game DIR is required");
        var files = new DirectoryGameFiles(gamePath);
        var start = LevelLoader.LoadSave(File.ReadAllBytes(savePath), files);
        // --steer M steers member M, leading its row (STAND-IN(-): a click on its portrait)
        start = int.TryParse(option("--steer"), out var steer) ? LevelLoader.Steered(start, steer) : start;
        // --effect KIND@FRAME[:SPELL],... starts effects at the nearest creature (STAND-IN(-): a creature's cast); --place X,Y,Z,HEADING sets the party down
        var game = new WalkGame(option("--place") is { } place ? LevelLoader.Placed(start, Spot(place), files, walls => SayWalls(Spot(place), walls)) : start)
        {
            EffectsAt = WalkScript.ParseEffects(option("--effect")),
            // --saves DIR, the folder of the save screen's slots (gameNN.sav); without it the slots are empty and a save fails
            SaveFolder = option("--saves") is { } saves ? new DirectorySaveFolder(saves) : null,
        };
        // --spell ROW readies that row of the spell table for the steered member (STAND-IN(-): the spell book); a click on a creature casts it
        if (int.TryParse(option("--spell"), out var spell))
        {
            game.ReadySpell(spell);
        }
        // --town N starts in the hub of town N (0 to 2), as if the party had come through its gate (a viewing aid)
        if (int.TryParse(option("--town"), out var town) && !game.VisitTown(town))
        {
            Console.WriteLine("--town: the game folder has no town files; the walk starts in the world");
        }
        // --arm-bow N gives the steered member a bow and N arrows (STAND-IN(-): the inventory screen)
        if (int.TryParse(option("--arm-bow"), out var arrows))
        {
            game.ArmWithBow(arrows);
        }
        // --list-buildings: each building of the level and where it stands (to set the party down by one with --place)
        if (arguments.Contains("--list-buildings"))
        {
            foreach (var p in game.Scene.Placements)
            {
                Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{p.BspId,3} {game.BspNames[p.BspId],-12} origin {p.Origin.X},{p.Origin.Y},{p.Origin.Z} box x {p.MinX}..{p.MaxX} z {p.MinZ}..{p.MaxZ}"));
            }
            return;
        }
        // the display's values are the settings' with the flags laid over; a settings file is read only with --settings, so that a scripted run draws the
        // same on every machine (the size without --size or a file: 1280 x 720 on the GPU, the program's 640 x 480 in software, as before)
        var settings = SettingsFile.WithFlags(option("--settings") is { } file ? SettingsFile.Read(file) : new GameSettings(), option, arguments);
        var gpuAsked = settings.Display.Renderer != "cpu";
        if (option("--size") is not null || option("--settings") is not null)
        {
            (width, height) = (settings.Display.Width, settings.Display.Height);
        }
        else if (gpuAsked)
        {
            (width, height) = (1280, 720);
        }
        settings = WithGameplay(game, option, arguments, settings with { Display = settings.Display with { Width = width, Height = height } });
        var script = new Script(option, arguments);
        var assets = new SceneAssets(files);
        var pngs = arguments.Select((a, i) => (a, i)).Where(t => t.a == "--png").Select(t => (Frame: uint.Parse(arguments[t.i + 1]), Path: arguments[t.i + 2])).ToArray();
        if (uint.TryParse(option("--pick-compare"), out var compareFrames))
        {
            backend.ComparePicks(game, assets, script.For, compareFrames);
            return;
        }
        if (option("--tactical-pick") is { } tactical)
        {
            backend.CheckTacticalPicks(game, assets, MenuHost.CameraOf(tactical));
            return;
        }
        var bench = arguments.Contains("--bench");
        // --ui-pictures DIR draws the interface's screens, each from a fresh game of the save
        if (option("--ui-pictures") is { } uiFolder)
        {
            using var drawing = InterfaceSkin.Attach(backend.PictureDrawing(settings.Display, option, game, assets, width, height), files, option("--skin"), settings.Display);
            // with --saves DIR the save screen's slots show that folder's saves (their texts, pictures and parties)
            var saveFolder = option("--saves") is { } savesDir ? new DirectorySaveFolder(savesDir) : null;
            UiPictures.Draw(File.ReadAllBytes(savePath), files, saveFolder, drawing, uiFolder, (width, height));
            return;
        }
        if (pngs.Length > 0 || bench)
        {
            using var drawing = InterfaceSkin.Attach(backend.PictureDrawing(settings.Display, option, game, assets, width, height), files, option("--skin"), settings.Display);
            Console.WriteLine($"drawing with the {drawing.Name}");
            if (bench)
            {
                Bench(game, drawing, script, uint.Parse(option("--frames") ?? "300"));
                return;
            }
            Pictures(game, drawing, pngs, script, MenuHost.CameraOf(option("--camera")), new ScreenModels(files));
            return;
        }
        PlayInWindow(backend, option, arguments, game, files, settings, (width, height), script);
    }

    // --place's X,Y,Z,HEADING
    private static float[] Spot(string place) => [.. place.Split(',').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture))];

    // a spot on a tile's flagged half is inside a forest's or a castle's walls, where no party can walk: the walls and the canopy are drawn from outside only,
    // so such a view shows thin dark slivers in the air (the canopies about the eye's height) and no ground: it is said
    private static void SayWalls(float[] at, int walls)
    {
        if ((walls & 0x0F) != 0)
        {
            Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"--place: {at[0]},{at[2]} is inside walls (tile flags 0x{walls:X2}): the view from there sees through the walls and the canopy; choose an open spot"));
        }
    }

    // with --settings FILE the walk plays with that file's gameplay options too (the view distance, as the player's game does; the README's
    // pictures); without it the save's own, as before. Only for pictures (--png): a scripted walk in the window keeps
    // its replay's options, as the headless host does (MenusHostTests.TheInGameMenuChangesNoFrameOfTheWalk)
    private static GameSettings WithGameplay(WalkGame game, Func<string, string?> option, string[] arguments, GameSettings settings)
    {
        if (option("--settings") is not null && arguments.Contains("--png"))
        {
            settings.ForScriptedRun().ApplyTo(game);     // the script's mouse motion as it was made
        }
        return settings;
    }

    // the window's walk (a command line's, for checks): the menus' host plays it with our plain menus (the in-game menu on Escape; the walk's loop is
    // WalkSession's), and ends the program when it ends
    private static void PlayInWindow(IHostBackend backend, Func<string, string?> option, string[] arguments, WalkGame game, DirectoryGameFiles files, GameSettings settings, (int Width, int Height) size,
        Script script)
    {
        var options = new WalkWindowOptions(
            MaxFrames: uint.Parse(option("--frames") ?? uint.MaxValue.ToString()),
            Scripted: arguments.Contains("--script"),
            Script: script.For,
            DrawEvery: uint.TryParse(option("--draw-every"), out var every) ? every : 1,
            Times: arguments.Contains("--profile") ? new FrameTimes() : null,
            PressEvery: uint.TryParse(option("--press-every"), out var period) ? period : 0,
            StartView: MenuHost.CameraOf(settings.Camera.StartView),
            LiveClock: arguments.Contains("--live-clock"),
            ProfileCsv: option("--profile-csv"));
        using var host = new MenuHost(backend, settings, SettingsFile.PathOf(option), size, endWithWalk: true, SettingsFile.ReadLayout(option("--menu-layout")), option("--menu-keys"),
            option("--skin"), plainMenus: true);
        // --clock HHMM: the air drawn at that time of day (a look only: the game's clock is the game's)
        host.Play(game, options, initialFiles: files, clock: int.TryParse(option("--clock"), out var clock) ? clock : null);
        host.Run();
    }

    // the scripted walk's frames, or with --idle frames of the same length with no key held (the party stands where --place put it)
    private static void Pictures(WalkGame game, IWalkDrawing drawing, (uint Frame, string Path)[] pngs, Script script, CameraMode mode, ScreenModels models)
    {
        var last = pngs.Max(p => p.Frame);
        (short X, short Y)? pointer = Environment.GetCommandLineArgs().SkipWhile(a => a != "--pointer").Skip(1).FirstOrDefault()?.Split(',') is { Length: 2 } at
            ? (short.Parse(at[0], System.Globalization.CultureInfo.InvariantCulture), short.Parse(at[1], System.Globalization.CultureInfo.InvariantCulture)) : null;
        var camera = new DebugCamera();
        var follow = new FollowCamera(mode);
        var combined = FrameHasher.CombinedStart;
        for (uint frame = 0; frame <= last; frame++)
        {
            var input = script.For(frame);
            // in a 2D screen the cursor rests where --pointer X,Y puts it (the screen's own 640 x 480)
            var output = game.Frame(game.Town is null || pointer is null ? input : input with { MouseX = pointer.Value.X, MouseY = pointer.Value.Y });
            combined = FrameHasher.Combine(combined, FrameHasher.Hash(output));
            foreach (var png in pngs.Where(p => p.Frame == frame))
            {
                if (output.Screen.Kind != ScreenKind.None)
                {
                    drawing.Screen(output.Screen);
                    Save(drawing, png.Path);
                    Console.WriteLine($"frame {frame} (a 2D screen) -> {png.Path}");
                    continue;
                }
                var party = ViewPoint.Of(output.Scene.Camera);
                if (!follow.Enabled && camera.Mode != mode)
                {
                    camera.Select(mode, party);
                }
                var overlay = models.WithBody(game.LastOverlay, game);
                var view = follow.Enabled
                    ? follow.View(output.Scene, overlay, drawing.CameraSpace, default, WalkScript.FrameMs / 1000f, 0, game.SoloPoseFrame)
                    : camera.View(party, default, 0f, 0f);
                // --sweep FROM,COUNT,STEP: the frame drawn COUNT times, the view turned by FROM, FROM + STEP, ... 1,024ths of a turn (NAME-nn.png), to see
                // what moves, steps or pops while the view turns
                foreach (var (turn, path) in Sweep(png.Path, "--sweep", unswept: true))
                {
                    drawing.World(output.Scene, overlay, view.Turned(turn), camera.Label, cursor: null);   // the box's member dressed
                    Save(drawing, path);
                }
                // --tilt FROM,COUNT,STEP[,TURN]: the same with the view tipped up by those 1,024ths, first turned by TURN (NAME-tilt-nn.png)
                var tiltTurn = float.TryParse(Environment.GetCommandLineArgs().SkipWhile(a => a != "--tilt").Skip(1).FirstOrDefault()?.Split(',').ElementAtOrDefault(3),
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t) ? t : 0f;
                foreach (var (tilt, path) in Sweep(png.Path, "--tilt", unswept: false))
                {
                    drawing.World(output.Scene, overlay, view.Turned(tiltTurn).Tilted(tilt), camera.Label, cursor: null);
                    Save(drawing, path);
                }
                var eye = output.Scene.Camera.Position;
                var party0 = output.Scene.ObjectSpan.Length > 0 ? output.Scene.ObjectSpan[0] : default;
                Console.WriteLine(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                    $"frame {frame} -> {png.Path} (eye {eye.X:F0},{eye.Y:F0},{eye.Z:F0}; forward {party.Forward.X:F3},{party.Forward.Y:F3},{party.Forward.Z:F3}; first object visible {party0.Visible}; {output.Scene.ObjectCount} objects, {output.Scene.FarObjectCount} far)"));
            }
        }
        Console.WriteLine($"sdl host: {last + 1} frames, combined hash {combined:X16}");
    }

    // the turns (1,024ths) and files of a picture: itself unturned (when unswept), or with --sweep FROM,COUNT,STEP COUNT pictures NAME-nn.png (as many digits as
    // COUNT needs) turned by FROM + n x STEP; with --tilt the same, NAME-tilt-nn.png
    private static IEnumerable<(float Turn, string Path)> Sweep(string path, string option, bool unswept)
    {
        if (Environment.GetCommandLineArgs().SkipWhile(a => a != option).Skip(1).FirstOrDefault()?.Split(',') is not [var from, var count, var step, ..])
        {
            return unswept ? [(0f, path)] : [];
        }
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        var stem = Path.Combine(Path.GetDirectoryName(path) ?? "", Path.GetFileNameWithoutExtension(path) + (option == "--sweep" ? "" : "-tilt"));
        var pictures = int.Parse(count, invariant);
        var digits = new string('0', Math.Max(2, (pictures - 1).ToString(invariant).Length));   // as many digits as the last number: the files sort in turn order
        return Enumerable.Range(0, pictures)
            .Select(n => (float.Parse(from, invariant) + (n * float.Parse(step, invariant)), $"{stem}-{n.ToString(digits, invariant)}.png"));
    }

    private static void Save(IWalkDrawing drawing, string path)
    {
        var (width, height, rgba) = drawing.Picture;
        File.WriteAllBytes(path, PngWriter.Encode(width, height, rgba));
    }

    // --bench: the scripted walk drawn frame by frame without a window; the drawing's wall time a frame (the CPU's work and the wait for the GPU's)
    private static void Bench(WalkGame game, IWalkDrawing drawing, Script script, uint frames)
    {
        drawing.DiscardPictures();
        var times = new List<double>();
        var clock = new Stopwatch();
        for (uint frame = 0; frame < frames; frame++)
        {
            var output = game.Frame(script.For(frame));
            if (output.Screen.Kind != ScreenKind.None)
            {
                continue;
            }
            clock.Restart();
            drawing.World(output.Scene, game.LastOverlay, ViewPoint.Of(output.Scene.Camera), "", cursor: null);
            times.Add(clock.Elapsed.TotalMilliseconds);
        }
        var steady = times.Skip(Math.Min(30, times.Count / 4)).OrderBy(t => t).ToArray();   // the first frames make the level's meshes and the poses
        Console.WriteLine($"bench: {times.Count} frames drawn; the first {times[0]:F1} ms; then mean {steady.Average():F2} ms, median {steady[steady.Length / 2]:F2} ms, p95 {steady[(int)(steady.Length * 0.95)]:F2} ms");
        Console.WriteLine(drawing.Counts);
        Console.WriteLine($"memory: working set {Environment.WorkingSet / 1048576.0:F0} MB, managed heap {GC.GetTotalMemory(false) / 1048576.0:F0} MB");
    }

    // The scripted input of the command line (--script, --png, --bench): the same for every frame number.
    // new: no original counterpart
    private sealed class Script(Func<string, string?> option, string[] arguments)
    {
        private readonly IReadOnlyList<ScriptedClick> _clicks = ScriptedClick.ParseAll(option("--use"));
        // --answer FRAME:N,... presses the answer key N at FRAME (N 1 the first answer)
        private readonly IReadOnlyList<ScriptedClick> _answers = ScriptedClick.ParseAll(option("--answer"));
        private readonly uint? _fightAt = uint.TryParse(option("--fight"), out var f) ? f : null;
        private readonly IReadOnlyList<uint> _itemAt = WalkScript.ParseFrames(option("--item"));
        private readonly (uint From, uint To)? _forward = WalkScript.ParseHold(option("--hold"));
        private readonly IReadOnlyList<uint> _disarmAt = WalkScript.ParseFrames(option("--disarm"));
        private readonly (uint From, uint To)? _lookDown = WalkScript.ParseHold(option("--look-down"));
        private readonly bool _idle = arguments.Contains("--idle");
        // --turn FROM-TO holds the right turn over those frames (a turning sweep: the view's stability while it turns)
        private readonly (uint From, uint To)? _turn = WalkScript.ParseHold(option("--turn"));
        // --inputs FILE.wwrec plays the frames' inputs of a recording's first walk (a report's), from this save: a player's moves seen again where the
        // recording itself cannot be replayed (a party made on the creation screens); past its end the party stands still
        private readonly FrameInput[] _recorded = option("--inputs") is { } tape
            ? [.. WW.Recording.TapeReader.Read(WW.Recording.TapeWriter.Unpack(WW.Recording.SessionRecording.Read(File.ReadAllBytes(tape)).Tape))
                .SkipWhile(e => e is not WW.Recording.WalkStartEntry).Skip(1).TakeWhile(e => e is not WW.Recording.WalkStartEntry)
                .OfType<WW.Recording.FrameEntry>().Select(e => e.Input)]
            : [];

        public FrameInput For(uint frame)
        {
            if (_recorded.Length > 0)
            {
                return frame < _recorded.Length ? _recorded[frame] with { FrameNumber = frame } : new FrameInput(frame, WalkScript.FrameMs, 0, 0, 0, -1);
            }
            var input = WalkScript.For(frame, _clicks, _fightAt, _idle, _itemAt, _forward, _disarmAt, _lookDown, _answers);
            return _turn is { } turn && frame >= turn.From && frame < turn.To
                ? input with { PressedButtons = (ushort)(input.PressedButtons | (ushort)WalkButtons.TurnRight) }
                : input;
        }
    }
}
