using System.Diagnostics;
using WW.HostApi;
using WW.Net;
using WW.Runner.Assets;
using WW.Runner.Flow;
using WW.Runner.Screens;

namespace WW.Host.Common;

/// <summary>
/// A player's window in a session (round R4; the menu's entry and the wizard are R5): <c>--mp-join ADDRESS</c> connects to
/// a session's host, greets it with the player's roster and town's files, and then each frame sends the window's input and draws the newest frame the host
/// sent for the player's seat: the world with its overlay, or a 2D screen with its party and values, and plays each frame's sounds. The level's models and
/// buildings are read from the player's own game folder (the handshake asks the same build and rule mods). Options: <c>--game DIR</c> (else the settings'),
/// <c>--port P</c>, <c>--name NAME</c>, <c>--roster FILE</c> (the player's roster: read at the greeting, written when the host sends it back), <c>--rules
/// LINE</c> (the rules the player plays: "Fixed" unless told), <c>--settings FILE</c>, the display flags, <c>--no-sound</c>. Only this option loads the network.
/// </summary>
// new: no original counterpart; the player's machine of the original ran its own game from DirectPlay's messages, ours draws the host's frames (model C)
public static class NetPlay
{
    /// <summary>Both command-line guests save characters only when the player supplies a roster path.</summary>
    internal static SessionRoster? OpenRoster(string? path) => string.IsNullOrWhiteSpace(path) ? null :
        new SessionRoster(path, ReadFile, (name, bytes) => SafeFile.Write(name, bytes));

    private static byte[]? ReadFile(string name)
    {
        try
        {
            return File.ReadAllBytes(name);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Prepare a command-line guest before opening the window or connecting to the host.</summary>
    public static (Hello Hello, SessionRoster? Roster)? Greeting(Func<string, string?> option, IGameFiles files)
    {
        var roster = OpenRoster(option("--roster"));
        byte[]? members;
        try
        {
            members = roster?.Read();
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"session: --roster {option("--roster")} ({error.Message})");
            return null;
        }
        var rules = new SessionRules(SessionRules.ThisBuild, option("--rules") ?? "Fixed", []);
        var hello = new Hello(Messages.Protocol, rules, option("--name") ?? "Player", Guid.NewGuid().ToString("N"),
            members, roster?.Files(files) ?? TownGame.StartingPlayerFiles(files));
        return (hello, roster);
    }

    /// <summary>Plays a session in a window until the window closes or the connection ends; the exit code: 0 played, 2 refused or lost.</summary>
    internal static int Join(IHostBackend backend, Func<string, string?> option, string[] arguments)
    {
        var address = option("--mp-join") ?? throw new ArgumentException("--mp-join ADDRESS is required");
        var settings = SettingsFile.WithFlags(option("--settings") is { } file ? SettingsFile.Read(file) : SettingsFile.Read(SettingsFile.PathOf(option)), option, arguments);
        var files = new DirectoryGameFiles(option("--game") ?? settings.Paths.GameFolder);
        if (Greeting(option, files) is not (var hello, var roster))
        {
            return 2;
        }
        var display = settings.Display;
        var gpu = display.Renderer != "cpu";
        using var window = backend.OpenWindow($"{ProductVersion.Name}: {address}", display, forGpu: gpu);
        window.EscapeQuits = true;
        window.BindKeys(settings.Keys);
        if (gpu && backend.StartGpu(window, display) is { } why)
        {
            Console.WriteLine($"no GPU renderer: {why}; the software renderer draws");
        }
        using var sound = backend.OpenSound(files, settings.Sound, arguments.Contains("--no-sound"));
        using var guest = new NetGuest(UdpEndpoint.Connect(address, int.TryParse(option("--port"), out var port) ? port : UdpEndpoint.DefaultPort), hello.WithMouseOf(settings))
        {
            Log = Console.WriteLine,
            RosterReturned = roster is null ? null : roster.Write,
            FilesReturned = roster is null ? null : roster.ReceiveFiles,
        };
        var screen = new Screen(backend, window, files, settings, gpu ? (display.Width, display.Height) : (640, 480), option("--skin"));
        var clock = Stopwatch.StartNew();
        uint frame = 0;
        while (window.PollEvents() && !guest.Lost && guest.Refused is null)
        {
            guest.Poll();
            guest.Send(screen.Input(frame++), screen.DrawnFrame);
            guest.PlayArrived(sound.Play);
            if (guest.Latest is { } latest)
            {
                screen.Draw(latest);
            }
            // a frame of the host's length (the drawing's own wait for the display paces it further)
            var due = (long)(frame * Runner.Walk.WalkScript.FrameMs) - clock.ElapsedMilliseconds;
            if (due > 0)
            {
                Thread.Sleep((int)due);
            }
        }
        screen.Dispose();
        if (guest.Refused is { } refused)
        {
            backend.ShowMessage(window, ProductVersion.Name, $"5046 Network Error: {refused.Line}");
            Console.WriteLine($"refused ({refused.Why}): {refused.Line}");
            return 2;
        }
        Console.WriteLine($"session player: {guest.Counts.Received} frames received" + (guest.Lost ? ", the connection lost" : ""));
        return guest.Lost ? 2 : 0;
    }

    // the window's input and drawing of the received frames: a drawing made for the level's names, made again when they change
    // new: no original counterpart (WalkSession's input and drawing, over received frames)
    internal sealed class Screen(IHostBackend backend, IHostWindow window, IGameFiles files, Runner.Menus.GameSettings settings, (int Width, int Height) picture,
        string? skin) : IDisposable
    {
        private IWalkDrawing? _drawing;
        private List<string> _models = [];
        private IReadOnlyList<string> _bsps = [];
        private readonly GuestView _view = new(MenuHost.CameraOf(settings.Camera.StartView));
        private uint _elapsed;
        public NetFrame? DrawnFrame => _view.Frame;
        private readonly FrameClock _clock = new();

        /// <summary>The frame drawn reads the menu key as a typed Escape (<see cref="NetFrame.TakesEscape"/>).</summary>
        public bool TakesEscape => DrawnFrame?.TakesEscape ?? false;

        // the window's input of a frame, as the walk's window makes it (WalkSession.Step)
        public FrameInput Input(uint frame)
        {
            var held = window.HeldWalkButtons() | window.TakePressedKeys();
            if (window.TakeClick())
            {
                held |= WalkButtons.Use;
            }
            var (moveX, moveY) = window.TakeMouseMotion();
            _elapsed = _clock.Next();
            var input = new FrameInput(frame, _elapsed, (ushort)held, 0, 0, ScenePick.None)
            {
                Pointer = window.TakePointer() | (_view.InScreen ? window.TakeWheelButtons() : PointerButtons.None),
                Typed = TypedKeys.Of(window.TakeTyped()),
                MouseMoveX = moveX,
                MouseMoveY = moveY,
                HotKey = window.TakeHotKey(),
                SafeModeOverride = window.SafeModeOverrideHeld(),
                Commands = window.TakeCommands(false),
                WideColumns = (short)(_drawing?.Skin?.WideRoom ?? 0),
            };
            return _view.Input(input, window.MousePixel, window.Pixels, window.TakeCameraKey());
        }

        // a frame's input that holds nothing of the window's (the player's session menu over its frames, R6): its member stands, its pointer off the screen
        public FrameInput Quiet(uint frame)
        {
            window.TakeCameraKey();
            _view.CancelWalk();
            return new FrameInput(frame, _clock.Next(), 0, -1000, -1000, ScenePick.None);
        }

        // the drawing of the frames, null before the first
        public IWalkDrawing? Drawn => _drawing;

        public void Draw(NetFrame latest, Action<ICanvas>? over = null)
        {
            var drawing = latest == DrawnFrame ? _drawing! : Drawing(latest);
            var controls = over is null && !_view.InScreen;
            _view.Draw(drawing, latest, window.MousePixel, window.Pixels, over,
                controls ? window.HeldCameraKeys() : default, controls ? window.TakeWheel() : 0, _elapsed / 1000f);
            window.EnableOrbit(over is null && _view.CanOrbit);
        }

        // the drawing of a frame: the one made for its level's names, kept while they are the same or only grew (a model named while the world runs, v19c: the
        // drawing reads the names it was made with, so the new ones are added to them in place), made again for another level's
        private IWalkDrawing Drawing(NetFrame frame)
        {
            var names = frame.ModelNames;
            if (_drawing is { } kept && (names.Count == 0 || (names.Count >= _models.Count && names.Take(_models.Count).SequenceEqual(_models) && frame.BspNames.SequenceEqual(_bsps))))
            {
                _models.AddRange(names.Skip(_models.Count));
                return kept;
            }
            _drawing?.Dispose();
            (_models, _bsps) = ([.. names], frame.BspNames);
            var drawing = backend.WindowDrawing(window, SceneAssets.ForMultiplayer(files), _models, _bsps, picture, settings.Display.Gamma, null);
            Ui.InterfaceSkin.Attach(drawing, files, skin, settings.Display);
            Ui.InterfaceSkin.Apply(drawing.Skin, settings);
            window.SystemCursor(drawing.Skin is not { DrawsPointer: true });
            return _drawing = drawing;
        }

        public void Dispose()
        {
            window.EnableOrbit(false);
            _drawing?.Dispose();
        }
    }

    // new: both windowed guests send input for the picture the player saw, even when polling has already received a newer one.
    internal sealed class GuestView
    {
        private readonly FollowCamera _follow;
        private readonly StrategicWalk _walk = new();
        private PickSource _source;
        private CameraMode? _nextMode;
        private IWalkDrawing? _drawing;
        private (int X, int Y) _cursor;
        private (int Width, int Height) _pixels;
        private int _pick = ScenePick.None;
        public NetFrame? Frame { get; private set; }
        public bool InScreen { get; private set; } = true;
        public bool CanOrbit { get; private set; }

        public GuestView(CameraMode start = CameraMode.Party) => _follow = new FollowCamera(start);

        public void CancelWalk() => _walk.Reset();

        public FrameInput Input(uint frame, uint elapsed, WalkButtons held, (int X, int Y) cursor, (int Width, int Height) pixels) =>
            Input(new FrameInput(frame, elapsed, (ushort)held, 0, 0, ScenePick.None), cursor, pixels);

        public FrameInput Input(FrameInput input, (int X, int Y) cursor, (int Width, int Height) pixels, CameraMode? mode = null)
        {
            // Stop the old route before sending this turn. A simultaneous manual
            // click still belongs to the last picture until the new view is drawn.
            if (!InScreen && mode is { } selected && FollowCamera.IsPlayMode(selected))
            {
                _walk.Reset();
                _nextMode = selected;
            }
            var (x, y) = _drawing?.ToScreen(cursor.X, cursor.Y, pixels) ?? (0, 0);
            // A moved click belongs to the scene still visible. Pick it without presenting an extra frame.
            var pick = !InScreen && _drawing is { } drawing && !Unchanged(cursor, pixels) ? drawing.PickAt(cursor) : _pick;
            input = input with { MouseX = (short)x, MouseY = (short)y, PickedObjectId = pick, PickSource = _source };
            if (_drawing is null || _pixels != pixels || InScreen)
            {
                _walk.Reset();
                return input;
            }
            return _walk.Input(input, _drawing, cursor, pixels);
        }

        private bool Unchanged((int X, int Y) cursor, (int Width, int Height) pixels) =>
            _cursor == cursor && _pixels == pixels && _drawing?.Over is null;

        public void Draw(IWalkDrawing drawing, NetFrame latest, (int X, int Y) cursor, (int Width, int Height) pixels, Action<ICanvas>? over = null,
            CameraKeys keys = default, float wheel = 0, float seconds = 0)
        {
            var mode = _nextMode;
            _nextMode = null;
            if (mode.HasValue) _follow.Select(mode.Value);
            if (_drawing != drawing)
            {
                _follow.Reset();
            }
            if (!_follow.Enabled && mode is null && latest == Frame && over is null && Unchanged(cursor, pixels))
            {
                return;
            }
            var repeated = latest == Frame;
            if (_drawing != drawing || over is not null) _walk.Reset();
            Frame = latest;
            _drawing = drawing;
            (_cursor, _pixels) = (cursor, pixels);
            drawing.Over = over;
            var pointer = over is null ? cursor : WalkSession.OffPicture;
            var output = latest.Output();
            drawing.Scene = output.Scene;
            InScreen = output.Screen.Kind != ScreenKind.None;
            CanOrbit = false;
            if (InScreen)
            {
                drawing.Members = output.Party.Given ? TownPanels.Of(output.Party) : latest.Overlay.Members;
                drawing.Values = latest.Values;
                drawing.Screen(output.Screen, pointer);
                _pick = ScenePick.None;
                _source = PickSource.Classic;
                _walk.Reset();
                _follow.Reset();
            }
            else
            {
                var overlay = latest.Overlay;
                var view = _follow.Enabled
                    ? _follow.View(output.Scene, overlay, drawing.CameraSpace, keys, seconds, wheel)
                    : Gpu.ViewPoint.Of(output.Scene.Camera);
                _source = view.Subject.HasValue ? PickSource.Tactical : PickSource.Classic;
                CanOrbit = view.Subject?.Strategy is not null;
                if ((latest.TakesEscape && !overlay.CanResumeFight) || over is not null) _walk.Reset();
                else view = _walk.Show(output.Scene, view, overlay, repeated);
                _pick = drawing.World(output.Scene, overlay, view, "", pointer, pickInView: view.Subject.HasValue);
            }
        }
    }
}
