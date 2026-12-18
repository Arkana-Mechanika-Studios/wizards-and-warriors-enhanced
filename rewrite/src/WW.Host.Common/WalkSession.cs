using System.Diagnostics;
using WW.Host.Common.Gpu;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Walk;

namespace WW.Host.Common;

/// <summary>How a walk in the window is played: by the keys, or by a script; how often drawn; what is measured; the camera.</summary>
/// <param name="MaxFrames">The frames played at most.</param>
/// <param name="Scripted">The frames' input is the script's, not the keys'.</param>
/// <param name="Script">The scripted input by frame.</param>
/// <param name="DrawEvery">Draw every N-th frame (0 never).</param>
/// <param name="Times">The frame times measured (<c>--profile</c>), or null.</param>
/// <param name="PressEvery">The stand-in player of <c>--press-every N</c>, 0 none.</param>
/// <param name="StartView">The initial view. Only the debug views require the GPU.</param>
/// <param name="DebugViews">The debug camera's keys work.</param>
/// <param name="TacticalPick">A click in a tactical view picks in that view.</param>
/// <param name="ProfileCsv">The file the profile writes every frame to (<c>--profile-csv</c>), or null.</param>
/// <param name="LiveClock">A scripted frame is given the measured time, not the script's (<c>--live-clock</c>: the script played as a player would, for the profile).</param>
// new: the options of the window's walk (taken out of WalkLoop.PlayInWindow, unchanged)
internal sealed record WalkWindowOptions(uint MaxFrames, bool Scripted, Func<uint, FrameInput> Script, uint DrawEvery, FrameTimes? Times, uint PressEvery,
    CameraMode StartView, bool DebugViews = true, bool TacticalPick = true, bool LiveClock = false, string? ProfileCsv = null);

/// <summary>
/// One walk played in the window, a frame a <see cref="Step"/> (the visible walk's loop): keyboard input to <see cref="FrameInput"/>,
/// the runner's game thread, the drawing. The host's menus pause it between steps: no frame is played while a menu is open, so the game's clock, its random
/// sequence and its frames' hashes do not see the menu; the frame time after a pause is the next frame's own.
/// </summary>
// new: no original counterpart; the SDL host's driver of WalkGame, in the shape of PrototypeLoop (WalkLoop.PlayInWindow's loop body, its state kept between steps)
internal sealed partial class WalkSession : IDisposable
{
    private const byte Escape = 27;
    private const WalkButtons CameraKeys = WalkButtons.Forward | WalkButtons.Back | WalkButtons.StepLeft | WalkButtons.StepRight | WalkButtons.TurnLeft
        | WalkButtons.TurnRight | WalkButtons.LookUp | WalkButtons.LookDown | WalkButtons.Run;

    private readonly IHostWindow _window;
    private readonly WalkGame _game;
    private readonly WalkWindowOptions _options;
    private readonly DebugCamera _camera = new();
    private readonly GameRunner _runner;
    private readonly FrameClock _clock;
    private ulong _combined = FrameHasher.CombinedStart;
    private uint _played;
    private SceneVec3? _lastEye;
    private int _pick = ScenePick.None;                // what the last picture had under the cursor: the original's gTargetId is one frame old too
    private PickSource _pickSource = PickSource.Classic; // and the view it was picked in (the tactical views pick through themselves: a registered difference)
    private ViewPoint? _party;
    private CameraMode _startMode;
    private Runner.Screens.ScreenModels? _models;      // the screens' 3D pictures, made with the first that shows one

    /// <summary>The game folder the screens' 3D pictures are read from (the walk's left box); without it the walk's box shows none.</summary>
    public Runner.Assets.IGameFiles? Files { get; init; }

    private readonly IGameSound? _sound;

    /// <summary>The input recording of the session (a problem report packs it): each frame's input and the hash of its output are noted; null: none.</summary>
    public WW.Recording.SessionRecorder? Recorder { get; init; }

    /// <summary>
    /// A walk of <paramref name="game"/> in <paramref name="window"/>, drawn by <paramref name="drawing"/> (which the session disposes), its sound requests played by
    /// <paramref name="sound"/> (the host's; none: silent); <paramref name="main"/> plays its frames on the game thread (none: the game's own; a session's host:
    /// each frame the session's, every seat's).
    /// </summary>
    public WalkSession(IHostWindow window, IWalkDrawing drawing, WalkGame game, WalkWindowOptions options, IGameSound? sound = null, GameMain? main = null)
    {
        _window = window;
        _sound = sound;
        Drawing = drawing;
        _game = game;
        (_drawnModels, _drawnBsps, _drawnFiles) = (game.ModelNames, game.BspNames, game.Files);
        _options = options;
        _runner = new GameRunner(main ?? game.Main);
        _clock = new FrameClock(FrameClock.RefreshMs(window.RefreshRate, drawing.WaitsForRefresh));
        InScreen = game.Town is not null;
        _follow = new FollowCamera(options.StartView);
        _startMode = drawing.DrawsDebugViews && !_follow.Enabled ? options.StartView : CameraMode.Party;
        Console.WriteLine($"drawing with the {drawing.Name}" + (options.Times is null ? "" : $"; the display refreshes at {window.RefreshRate:F0} Hz"));
    }

    /// <summary>The game played.</summary>
    public WalkGame Game => _game;

    /// <summary>The drawing (the in-game menu draws through it too).</summary>
    public IWalkDrawing Drawing { get; private set; }

    /// <summary>
    /// Makes a drawing for a level's model and building names: a segment change or a load gives the walk a new scene whose names are its own level's, and a
    /// drawing holds the names it was made for. Null: the drawing is kept (a host whose walk never changes level).
    /// </summary>
    public Func<IReadOnlyList<string>, IReadOnlyList<string>, IWalkDrawing>? Redraw { get; init; }

    private IReadOnlyList<string> _drawnModels, _drawnBsps;
    private Runner.Assets.IGameFiles? _drawnFiles;

    /// <summary>
    /// The walk's scene changed level since the drawing was made (in the last frame): a drawing for the new level's names, before the next frame (the frame of
    /// a segment change or a load is the old scene's; the frames after it are the new one's). The host calls it before each <see cref="Step"/>.
    /// </summary>
    public void FollowTheLevel()
    {
        // a load that plays other mods changes the game's files (their pictures and models) as well
        if (Redraw is not { } make
            || (ReferenceEquals(_game.ModelNames, _drawnModels) && ReferenceEquals(_game.BspNames, _drawnBsps) && ReferenceEquals(_game.Files, _drawnFiles)))
        {
            return;
        }
        (_drawnModels, _drawnBsps, _drawnFiles) = (_game.ModelNames, _game.BspNames, _game.Files);
        Drawing.Dispose();
        Drawing = make(_drawnModels, _drawnBsps);
        _walk.Reset();
        _follow.Reset();
        _pick = ScenePick.None;
    }

    /// <summary>The frames played.</summary>
    public uint Played => _played;

    /// <summary>The last frame showed a 2D screen of the game (the cursor is sent in the game's 640 x 480 always); the menu key then goes to the screen.</summary>
    public bool InScreen { get; private set; }

    /// <summary>
    /// The last frame left the talk under way (<see cref="WalkGame.Talking"/>): Escape is typed into it, as the original's talk loop reads it (its way out,
    /// <c>InputKeyStr_</c>), and does not open the in-game menu (user play-test 7, mark 4).
    /// </summary>
    public bool Talking { get; private set; }

    /// <summary>
    /// The menu key goes to the game as a typed Escape: the talk, or a 2D screen of the game that reads it (<see cref="WalkGame.ScreenTakesEscape"/>: its requests,
    /// the sheet, the save screen; in the town only its text requests and the guide's scene). Elsewhere in the town the host opens its settings with it.
    /// </summary>
    public bool TakesEscape => InScreen ? _screenTakesEscape : Talking;

    private bool _screenTakesEscape;

    /// <summary>The 2D screen of the last frame (kind None in the world); valid until the next step.</summary>
    public ScreenFrame LastScreen { get; private set; }

    /// <summary>The tactical pick is used in a tactical view (a setting, live).</summary>
    public bool TacticalPick { get; set; } = true;

    /// <summary>The debug camera's keys work (a setting, live).</summary>
    public bool DebugViews { get; set; } = true;

    /// <summary>Plays one frame and draws it; false when the walk ended (the frame limit, or the game's end).</summary>
    public bool Step() => _played < _options.MaxFrames && PlayedAndDrawn();

    /// <summary>
    /// Plays one frame with no input of the window's (no key, no click, the pointer off the picture) and keeps it to be drawn under a layer of the host's
    /// (<see cref="DrawUnder"/>): a session's world behind the host's menus, which do not pause it (D29); false when the walk ended.
    /// </summary>
    // new: R6 of the design note (a session's menus do not pause everyone)
    public bool StepQuiet() => _played < _options.MaxFrames && QuietStep();

    // a frame played and drawn, with the window's input
    private bool PlayedAndDrawn()
    {
        var times = _options.Times;
        var window = _window;
        // the keys are read right before the frame that uses them: a key pressed during the last frame moves this one
        times?.BeginFrame();
        if (window.TakeCameraKey() is { } mode && !InScreen)
        {
            SelectCamera(mode);
        }
        var scripted = _options.Scripted;
        var held = scripted ? WalkButtons.None : window.HeldWalkButtons() | Pressed(_options.PressEvery, _played);
        if (_camera.TakesWalkKeys)
        {
            held &= ~CameraKeys;                   // the free camera flies on the walking keys: the party gets none of them
        }
        if (window.TakeClick() && !scripted)
        {
            held |= WalkButtons.Use;
        }
        var pressed = window.TakePressedKeys();
        if (!scripted)
        {
            held |= pressed;
            RefreshWorldPick();
        }
        if (window.TakeKeyDownNsAgo() is { } ago)
        {
            times?.KeyDown((long)(ago * (double)Stopwatch.Frequency / 1e9));
        }
        else if (_options.PressEvery > 0 && _played % _options.PressEvery == _options.PressEvery / 2)
        {
            times?.KeyDown();
        }
        times?.Mark(FrameTimes.Phase.Input);
        var elapsed = _clock.Next();
        var typed = Typed(window, scripted);
        // the pointer goes to the game in its 640 x 480 through the interface's placement (anchored panels, a scaled screen), as the rules' input always was
        var (screenX, screenY) = Drawing.ToScreen(window.MousePixel.X, window.MousePixel.Y, window.Pixels);
        // the mouse's relative motion of the frame goes to the look
        var (moveX, moveY) = window.TakeMouseMotion();
        var input = scripted ? Scripted(elapsed) : new FrameInput(_played, elapsed, (ushort)held, (short)screenX, (short)screenY, _pick) { Pointer = window.TakePointer() | (InScreen ? window.TakeWheelButtons() : PointerButtons.None),
            PickSource = _pickSource, Typed = TypedKeys.Of(typed), MouseMoveX = moveX, MouseMoveY = moveY, HotKey = window.TakeHotKey(), SafeModeOverride = window.SafeModeOverrideHeld(), Commands = window.TakeCommands(_camera.TakesWalkKeys),
            WideColumns = (short)(Drawing.Skin?.WideRoom ?? 0) };                 // the columns the town's hub may widen by in this window
        input = WalkInput(input);
        var output = Advance(input);
        KeepFrame(output, scripted);
        _sound?.Play(output.Sounds, output.Music);
        _played++;
        times?.Mark(FrameTimes.Phase.Simulate);
        if (output.Ended)
        {
            return false;
        }
        Drawing.Over = InspectLayer();                                     // the inspect box over the picture (its facts are read when it is drawn)
        if (InScreen)
        {
            // a 2D screen, drawn from its layout in this host's own way
            // a town screen's party comes with its frame; the world's screens show the world's last panels
            Drawing.Members = output.Party.Given ? Runner.Screens.TownPanels.Of(output.Party) : Runner.Screens.ScreenValues.Panels(_game);
            Drawing.Values = ScreenValues(elapsed);
            SavePicture(output);
            Drawing.Scene = output.Scene;                                    // the sheet's view of the world and the left box's body
            Drawing.Screen(output.Screen, window.MousePixel);
            _pick = ScenePick.None;
            _pickSource = PickSource.Classic;
            _walk.Reset();
            _follow.Reset();
        }
        else if (_options.DrawEvery > 0 && _played % _options.DrawEvery == 0)
        {
            PrepareWorld(output.Scene, elapsed, quiet: false);
            (_drawnCursor, _drawnPixels) = (window.MousePixel, window.Pixels);
            _pick = Drawing.World(output.Scene, _lastWorld.Overlay, _lastWorld.View, _lastWorld.Label, window.MousePixel, pickInView: _pickSource == PickSource.Tactical);
        }
        Measured(input.ElapsedMilliseconds, output);
        CollectAfterLoad(output.Scene.Spoke);
        return true;
    }

    // the keys typed this frame: Escape is the menu's key in the world; a 2D screen of the game gets it as a typed key (its requests' cancel), and so does
    // the talk (its way out); a language pack's keyword is typed in its words, the game given the keyword's English (never in a scripted run: no pack there)
    private string Typed(IHostWindow window, bool scripted)
    {
        var typed = window.TakeTyped();
        typed = TakesEscape ? typed : typed.Replace(((char)Escape).ToString(), "", StringComparison.Ordinal);
        return Drawing.Skin?.Language is { } language && !scripted ? language.Talk.Keys(window, typed, Talking && !InScreen) : typed;
    }

    // what the host keeps of the frame's output; the look's hold of the cursor: the system's pointer is held with it, so its motion has no edge
    // (8.17, fixed in both modes)
    private void KeepFrame(FrameOutput output, bool scripted)
    {
        (InScreen, LastScreen, Talking, _screenTakesEscape) = (output.Screen.Kind != ScreenKind.None, output.Screen, _game.Talking, _game.HostScreenTakesEscape);
        _window.HoldPointer(!scripted && !output.Ended && !InScreen && _game.LookHoldsCursor);
        if (InScreen || output.Ended) _window.EnableOrbit(false);
    }

    // the game's frame for an input: the input is noted for the recording before the game is given it (a frame that fails is in the tape), the output's hash after
    private FrameOutput Advance(in FrameInput input)
    {
        Recorder?.Input(input);
        var output = _runner.Advance(input);
        var hash = FrameHasher.Hash(output);
        _combined = FrameHasher.Combine(_combined, hash);
        Recorder?.Output(hash);
        return output;
    }

    // the screen's values the layout does not carry, with its 3D pictures: the town's (the keeper, the member's snapshot, their animations moved on by the
    // frame's time) or the walk's left box's member, dressed
    private Runner.Walk.PanelValues ScreenValues(uint elapsed)
    {
        if (OwnTown() is { } home)
        {
            _models ??= new Runner.Screens.ScreenModels(home.Files);
            return Runner.Screens.ScreenValues.Town(home) with { Models = _models.Of(home, elapsed) };
        }
        var values = Runner.Screens.ScreenValues.Of(_game);
        return WalkModels() is { } models ? values with { Models = models } : values;
    }

    // the town this window's player is in: single play's home town, or a session host's own town (its seat's: the session's start from the game room puts
    // it there, D4); null in the world
    // new: v17b found the session host's inn drawn without its members (the world's values were drawn over the town's screen)
    private Runner.Screens.TownGame? OwnTown() =>
        _game.AtHome ? _game.Home : _game.HostTown;

    // the walk's left box's 3D picture (the member dressed), when the game folder is known
    private IReadOnlyDictionary<string, Runner.Screens.ScreenModel>? WalkModels()
    {
        if (Files is null)
        {
            return null;
        }
        _models ??= new Runner.Screens.ScreenModels(Files);
        return _models.Walk(_game);
    }

    // a scripted frame's input: the script's, with the measured time instead of the script's under --live-clock
    private FrameInput Scripted(uint elapsed) => _options.LiveClock ? _options.Script(_played) with { ElapsedMilliseconds = elapsed } : _options.Script(_played);

    // the frame's end for the profile (--profile): the drawing's waits moved out of its time, whether the view moved, what the frame was given and showed
    private void Measured(uint gameMs, in FrameOutput output)
    {
        var eye = output.Scene.Camera.Position;
        var moved = _lastEye is { } before ? MathF.Sqrt(((eye.X - before.X) * (eye.X - before.X)) + ((eye.Y - before.Y) * (eye.Y - before.Y)) + ((eye.Z - before.Z) * (eye.Z - before.Z))) : 0f;
        _lastEye = eye;
        if (_options.Times is not { } times)
        {
            return;
        }
        times.Mark(FrameTimes.Phase.Draw);
        var (uploaded, presentMs, gpuMs, textureBytes) = Drawing.Costs;
        times.Move(FrameTimes.Phase.Draw, FrameTimes.Phase.Present, presentMs);
        times.Move(FrameTimes.Phase.Draw, FrameTimes.Phase.Gpu, gpuMs);
        times.Presented(moved > 0);
        times.EndFrame(gameMs, InScreen ? output.Screen.Kind.ToString() : "World", uploaded, textureBytes - _textureBytes, moved);
        _textureBytes = textureBytes;
    }

    // when the save screen opens in the world, the view as the party sees it is drawn once for the save's picture (the original's save screen shows the
    // live world view in the box it copies into the save: ShowWorldView_, then SegWrite_WriteWorldViewPicture_ at the save); a town's save keeps the game's own
    private void SavePicture(in FrameOutput output)
    {
        if (output.Screen.Kind is not (ScreenKind.SaveLoad or ScreenKind.Request))
        {
            _savePictured = false;
            return;
        }
        if (_savePictured || output.Screen.Kind != ScreenKind.SaveLoad || WW.Recording.RecordingPlayerFolder.Real(_game.SaveFolder) is not DirectorySaveFolder folder)
        {
            return;
        }
        _savePictured = true;
        folder.ViewPicture = output.Scene.ObjectCount > 0 ? Drawing.ViewPicture(output.Scene, Runner.Walk.SavePicture.Width, Runner.Walk.SavePicture.Height) : null;
    }

    private bool _savePictured;
    private int? _spoke;                              // the level of the last frame drawn (CollectAfterLoad)

    // a frame that loaded a level (the walk's first, or a new spoke) is long anyway: the garbage collector runs then, at full, so that what the load made is
    // settled in the old generation; otherwise the first collection of the walk pays for it a few seconds later (8 to 20 ms, a frame shown twice:
    // the project's design notes, frame pacing)
    private void CollectAfterLoad(int spoke)
    {
        if (_spoke != spoke)
        {
            _spoke = spoke;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        }
    }
    private long _textureBytes;                       // the drawing's texture bytes after the last frame (the profile's new textures a frame)

    // the camera the walk was started with, chosen once at the first picture of the world
    private void StartCamera()
    {
        if (_startMode != CameraMode.Party)
        {
            _camera.Select(_startMode, _party!.Value);
            _startMode = CameraMode.Party;
        }
    }

    /// <summary>The last picture of the world as a PNG for a problem report (the world's view without the interface; null where the drawing cannot make one).</summary>
    public byte[]? ScreenshotPng() => Screenshot() is { } picture ? PngWriter.Encode(picture.Width, picture.Height, picture.Rgba) : null;

    /// <summary>
    /// The last picture as RGBA rows: what the window showed (the world with its interface, or the 2D screen over the walk: the save screen, the sheet), else the
    /// GPU's world view without the interface (640 x 480), else the software picture; null where there is none.
    /// </summary>
    public (int Width, int Height, byte[] Rgba)? Screenshot()
    {
        if (Drawing.Presented() is { } shown)
        {
            return shown;
        }
        var scene = Drawing.Scene;
        if (scene.ObjectCount > 0 && Drawing.ViewPicture(scene, 640, 480) is { } rgba)
        {
            return (640, 480, rgba);
        }
        var (width, height, last) = Drawing.Picture;
        return width > 0 && last.Length >= width * height * 4 ? (width, height, last) : null;
    }

    /// <summary>The walk goes on after a menu: the first frame's time is a normal frame's, not the pause's.</summary>
    public void Resumed() => _clock.Restart();

    /// <summary>The walk's report on the console: the frames played and their combined hash (the same number the headless host prints for the same input), the profile.</summary>
    public void Report()
    {
        Console.WriteLine($"sdl host: {_played} frames, combined hash {_combined:X16}");
        if (_options.Times is { } times)
        {
            Console.WriteLine(times.Report());
            if (_options.ProfileCsv is { } csv)
            {
                times.WriteCsv(csv);
            }
            Console.WriteLine(Drawing.Counts);
            Console.WriteLine($"memory: working set {Environment.WorkingSet / 1048576.0:F0} MB, managed heap {GC.GetTotalMemory(false) / 1048576.0:F0} MB");
        }
    }

    // A stand-in player for --press-every N: Forward is held in the second half of every period of N frames, so the view stops and starts again.
    private static WalkButtons Pressed(uint period, uint frame) => period > 0 && frame % period >= period / 2 ? WalkButtons.Forward : WalkButtons.None;

    /// <inheritdoc />
    public void Dispose()
    {
        _window.EnableOrbit(false);
        _window.HoldPointer(false);                 // the menus get a free pointer back
        _runner.Dispose();
        Drawing.Dispose();
    }
}
