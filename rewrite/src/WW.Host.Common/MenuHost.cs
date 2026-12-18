using WW.Launcher;
using System.Diagnostics;
using WW.Host.Common.Gpu;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Flow;
using WW.Runner.Menus;
using WW.Runner.Mods;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Host.Common;

/// <summary>
/// The SDL host's program around the walk: the original's front end at start (the logo, the intro once,
/// the main menu, the credits), the village's hub on START THE GAME, the hub's load screen, the walk, in the order of the program flow
/// (<see cref="ProgramFlow"/>, which owns the stages, the roster, the shops' files and the saves). One window and one GPU device serve them all; each game has
/// its own drawing. With <c>--plain-menus</c> (a debug flag the scripted tests use) our own plain menus replace the front end: a list main menu, the in-game
/// menu on the menu key (Escape) and the settings; while one is open no frame is played (<see cref="WalkSession"/>), so the game's clock, its random sequence
/// and the frames' hashes are those of a run without the menu.
/// </summary>
// orig: PlayDeep6_ (deep6.c); its game states 0 (the main menu), 2 (the town), 9 (the hub's load), 16 (the credits), 17 (the intro), 99 (the end)
internal sealed partial class MenuHost : IDisposable
{
    private const uint LongestTurnMs = 100;
    private const uint ScriptedSeed = 1;                // a scripted run's clock: the seed of its new games and loads

    // a scripted run's turn clock: every reading a design frame (RedrawPace.RedrawMs) after the last, whatever the wall's time
    // new: the host's; the original's screens take the wall's time (GetFrameRate_ms_), which a script cannot repeat
    private static FrameClock ScriptedClock()
    {
        double wall = 0;
        return new FrameClock(longest: LongestTurnMs, wallMs: () => wall += Core.Screens.RedrawPace.RedrawMs);
    }

    // a scripted run's clock for the skin's screen changes (the main menu's fade, a building's wipe, the hub's fade in): a design frame a turn of the loop,
    // so that they end on the same turn on every run (the host waits for the fade before the new game)
    private double ScriptedEffectsMs() => _turns * Core.Screens.RedrawPace.RedrawMs;

    // new: where the program is: a menu, the walk, the main menu's load
    private enum Mode
    {
        Logo,
        Movie,
        Front,
        Options,
        MainMenu,
        Playing,
        GameMenu,
        Marking,
        Settings,
        Loading,
        NewGame,
        Multiplayer,
        Players,
        Done,
    }

    // the program's order (the main menu, a new game, the load, the walk) and its files in the save folder; the new game's 3D pictures while one runs
    private readonly ProgramFlow _flow;
    private ScreenModels? _newGameModels;          // the new game's town screens' 3D pictures
    private readonly string _settingsPath;
    private readonly IHostWindow _window;
    private readonly IHostBackend _backend;       // the host's libraries: the GPU device, the sound device, the launcher's window (disposed with this)
    private readonly IWalkDrawing _menuDrawing;
    private readonly MenuFrames _frames;
    private readonly (int Width, int Height) _picture;
    private readonly bool _endWithWalk;
    private readonly Queue<MenuKey> _scriptedKeys = new();
    private readonly Dictionary<uint, string[]> _scriptedMenus;
    private readonly FrameClock _turnClock;
    private readonly string? _skinFile;                      // --skin (null: the classic skin; "plain": none)
    private readonly Ui.Translation _translation;             // the player's translation of our own words (none in a scripted run)
    private readonly Languages.LanguageOverlay? _language;     // the language pack the texts are drawn in (none in a scripted run: the English)
    private readonly MenuTexts _texts;                          // our own words: the language pack's over the player's translation (the pack wins), else English
    private GameSettings _settings;
    private WalkSession? _session;
    private Mode _mode = Mode.MainMenu;
    private Mode _settingsFrom;
    private ListMenu _list;
    private SettingsMenu? _settingsMenu;

    /// <summary>
    /// Opens the window (the settings' size, full screen and renderer) and the GPU device, at the main menu. <paramref name="picture"/> is the software renderer's
    /// picture size; <paramref name="endWithWalk"/>: the program ends when its first walk ends (a command line's <c>--walk</c>), else it goes back to the main menu.
    /// </summary>
    public MenuHost(IHostBackend backend, GameSettings settings, string settingsPath, (int Width, int Height) picture, bool endWithWalk, MenuLayout layout, string? menuScript,
        string? skinFile = null, bool plainMenus = false, string? clickScript = null, int playthrough = 0, string? languagePack = null, string? packsFolder = null,
        bool multiplayerMenu = false)
    {
        _settings = settings;
        _skinFile = skinFile;
        _settingsPath = settingsPath;
        _picture = picture;
        _endWithWalk = endWithWalk;
        _frames = new MenuFrames(new MenuScreens(layout));
        _scriptedMenus = ParseMenuScript(menuScript);
        _scripted = menuScript is not null || clickScript is not null || playthrough > 0;
        // MULTI-PLAYER CONNECT on the main menus; a scripted run's menus stay as before (their pictures' hashes) unless it asks for it (--mp-menu)
        _multiplayerMenu = !_scripted || multiplayerMenu;
        // the player's translation of our own words, beside the settings; never in a scripted run (recordings and tours stay the same on every machine)
        _translation = _scripted ? Ui.Translation.None
            : Ui.Translation.Read(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_settingsPath)) ?? "", Ui.Translation.FileName), Console.WriteLine);
        (_language, _mods, _languages, _catalog) = PacksOf(settings, settingsPath, languagePack, packsFolder);
        _texts = _language is { } language ? _translation.Texts.Over(language.OwnWords, language.Said, language.Ours) : _translation.Texts;
        var display = settings.Display;
        var gpuAsked = display.Renderer != "cpu";
        _backend = backend;
        _window = backend.OpenWindow(ProductVersion.Name, display, forGpu: gpuAsked);
        _window.EscapeQuits = false;
        _window.BindKeys(settings.Keys);
        if (gpuAsked && backend.StartGpu(_window, display) is { } why)
        {
            Console.WriteLine($"no GPU renderer: {why}; the software renderer draws");
        }
        _menuDrawing = Drawing(LookFiles, [], [], clock: null);       // the look mods the settings tick, from the main menu on (v14c)
        // a scripted run is the same on every run: each turn of the screens is one design frame and the clock's seed is fixed (the walk's scripts give
        // their frames fixed times too), so a script's turns fall on the same screens whatever the machine's speed
        _turnClock = _scripted ? ScriptedClock() : new FrameClock(FrameClock.RefreshMs(_window.RefreshRate, _menuDrawing.WaitsForRefresh), longest: LongestTurnMs);
        _sound = backend.OpenSound(GameFiles, settings.Sound, Environment.GetCommandLineArgs().Contains("--no-sound"));
        _music = MusicSession.Of(GameFiles);
        _introOff = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_settingsPath)) ?? ".", IntroOffName);
        _front = plainMenus || !Directory.Exists(settings.Paths.GameFolder) ? null : FrontScreen.Open(GameFiles, multiplayer: _multiplayerMenu);
        _mode = _front is null ? Mode.MainMenu : Mode.Logo;
        _flow = new ProgramFlow(ModdedGameFiles.Over(GameFiles, _mods), _recorder.Folder(new DirectorySaveFolder(SaveFolder, WorkFolder)),
            _recorder.Clock(_scripted ? () => ScriptedSeed : () => (uint)Environment.TickCount), _front)
        {
            Settings = Played(settings), StartNote = _recorder, JournalWords = PackJournal(),
        };
        _playView = new Runner.Playthrough.PlaythroughView(_flow);
        _list = MainList();
        if (_front is null)
        {
            _music.Start();     // the plain menus have no logo and no intro; the front end starts the music where the original's intro ends
        }
        _playthrough = playthrough > 0 ? new Runner.Playthrough.PlaythroughScript(_playView, playthrough) { Noted = Console.WriteLine } : null;
        _logoMs = _scripted ? 0 : LogoMs;
        _scriptedClicks = ParseClicks(clickScript);
    }

    // the game's sounds: the walk's frames play their requests; between them (a menu) the device is kept fed
    private readonly IGameSound _sound;
    // the music: one state for the menus and every walk, as the original's front end, town and world share theirs
    private readonly MusicSession _music;
    private readonly FrameClock _musicClock = new(shortest: 0, longest: LongestTurnMs);

    // the mods installed beside the program (packs/mods), which the games may play
    private readonly ModShelf _mods;

    /// <summary>The game's files of the settings (a folder that may not exist: the menus then offer no game).</summary>
    private DirectoryGameFiles GameFiles => new(_settings.Paths.GameFolder);

    /// <summary>The save folder of the settings: theirs, or <c>saves</c> beside the settings file.</summary>
    private string SaveFolder => _settings.Paths.SaveFolder.Length > 0 ? _settings.Paths.SaveFolder : SettingsFile.DefaultSaveFolder(_settingsPath);

    /// <summary>
    /// Where the roster and the shops' files go: the saves folder, but beside the program when that is inside the game folder (the original's own saves
    /// folder: the product writes only the slots there, as the original's <c>save\gameNN.sav</c>).
    /// </summary>
    private string WorkFolder => GameFolders.GameFolderIn(_settings.Paths.GameFolder, LauncherHost.Probes) is { } game && GameFolders.IsInside(SaveFolder, game)
        ? SettingsFile.DefaultSaveFolder(_settingsPath) : SaveFolder;

    /// <summary>Open a local walk or host a multiplayer session. Command-line overrides apply to the first level.</summary>
    public WalkSession Play(WalkGame game, WalkWindowOptions options, GameMain? main = null, IGameFiles? initialFiles = null, int? clock = null)
    {
        // Use the same session mode on the first map and after every change of level or mods.
        IWalkDrawing Level(IReadOnlyList<string> models, IReadOnlyList<string> bsps, IGameFiles? files = null, int? time = null) =>
            Drawing(files ?? game.Files ?? LookFiles, models, bsps, time, main);

        var drawing = Level(game.ModelNames, game.BspNames, initialFiles, clock);
        if (!ReferenceEquals(_flow.Walk, game))
        {
            _recorder.FromElsewhere("a walk made by the command line");
        }
        _flow.Play(game);
        game.Music = _music;
        WalkBegan(game);
        _session = new WalkSession(_window, drawing, game, options, _sound, main)
        {
            Recorder = _recorder,
            TacticalPick = _settings.Camera.TacticalPick, DebugViews = _settings.Camera.DebugViews, Files = game.Files ?? LookFiles,
            Redraw = (models, bsps) => Level(models, bsps),
        };
        _mode = Mode.Playing;
        return _session;
    }

    // one frame of the walk; the menu key opens the in-game menu over the world (in a 2D screen of the game or in the talk that reads it, it is theirs: a typed
    // escape; in the town's other screens it opens the settings), with our plain menus and with the original's front end alike (new: the original binds nothing
    // to Escape in the world, the hub, the inn or the buildings; its way out, the options bar's quit, stays as well)
    private void PlayTurn()
    {
        var session = _session!;
        if (session.Game.TakeRulesNotice(_texts) is { } notice)
        {
            Say(notice);                                        // a save's record that could not be read, its mods missing: in the player's words
        }
        if (MenuAsked() && !session.TakesEscape)
        {
            if (HostsASession)
            {
                OpenSessionMenu(session);                       // a session's: the world runs on (R6, D29)
                return;
            }
            if (session.InScreen)
            {
                OpenSettings();                                 // the town: no save or load there, and its own red cross quits
                return;
            }
            _list = ListMenu.InGame(canSave: session.Game.CanSave, _texts);
            _pausedUnder = session;
            Console.WriteLine($"menu: the in-game menu opens before frame {session.Played} (the walk paused)");
            Enter(Mode.GameMenu);
            return;
        }
        session.FollowTheLevel();
        if (session.Step())
        {
            if (MarkAt is { Turns: false } scripted && scripted.Frame == session.Played)
            {
                ScriptedMark(session);
            }
            if (ReportAt is { Turns: false } report && report.At == session.Played)
            {
                MakeReport();
            }
            OpenOptionsIfAsked();
            PlayEndingIfAsked();
        }
        else
        {
            EndWalk();
            if (_endWithWalk)
            {
                Enter(Mode.Done);
                return;
            }
            BackToMenu();
        }
    }

    // one turn of a list menu or the settings: the keys, a click, then the picture
    private void MenuTurn()
    {
        if (!WorldBehindTheMenus())
        {
            return;
        }
        var keys = _window.TakeMenuKeys().Concat(_scriptedKeys.Count > 0 ? [_scriptedKeys.Dequeue()] : []).ToList();
        var pointer = Pointer(MenuDrawing);
        (MenuCommand Command, int Argument)? click = _window.TakeClick() ? _frames.Pick(pointer.X, pointer.Y) : null;
        if (_mode == Mode.Players)
        {
            PlayersTurn(keys, click);
            return;
        }
        if (_mode == Mode.Settings)
        {
            HoverSettings(pointer);
            SettingsTurn(keys, click);
        }
        else
        {
            var command = click is { } c ? _list.Click(c.Command) : MenuCommand.None;
            foreach (var key in keys)
            {
                command = command != MenuCommand.None ? command : _list.Press(key);
            }
            Act(command);
        }
        if (_mode is Mode.MainMenu or Mode.GameMenu or Mode.Settings)
        {
            ShowMenu(_mode == Mode.Settings ? _frames.Frame(_settingsMenu!) : _frames.Frame(_list), _mode switch { Mode.Settings => "settings", Mode.GameMenu => "in-game menu", _ => "plain main menu" },
                HostsASession && _mode == Mode.GameMenu ? ListMenu.SessionTips(_texts) : null);
            Rest();
        }
    }

    // the settings: a key row takes the next key's name; else the keys and a click are the menu's
    private void SettingsTurn(List<MenuKey> keys, (MenuCommand Command, int Argument)? click)
    {
        var menu = _settingsMenu!;
        var named = _window.TakeKeyName();
        if (menu.Binding is not null)
        {
            if (keys.Contains(MenuKey.Back))
            {
                menu.Press(MenuKey.Back);
            }
            else if (named is not null)
            {
                menu.KeyPressed(named);
            }
            return;
        }
        if (click is { } c)
        {
            menu.Do(c.Command, c.Argument);
        }
        foreach (var key in keys)
        {
            menu.Press(key);
        }
        if (menu.Closed)
        {
            CloseSettings();
        }
    }

    // a list menu's command
    private void Act(MenuCommand command)
    {
        switch (command)
        {
            case MenuCommand.Continue when _flow.Folder.Newest() is not null:
                Follow(() => _flow.Continue(), makesWalk: true);
                break;
            // STAND-IN(-): tests can start from a configured save. Otherwise the game starts with party creation, the inn and the town.
            case MenuCommand.NewGame when _settings.Paths.NewGameSave.Length > 0 && NewGameStart.Find(_settings.Paths.NewGameSave, _settings.Paths.GameFolder) is { } start:
                Follow(() => _flow.StartFromSave(File.ReadAllBytes(start)), makesWalk: true);
                break;
            case MenuCommand.NewGame:
                BeginNewGame(atHub: false);
                break;
            case MenuCommand.Load when _session is { } session:
                _recorder.Note("load-screen");
                session.Game.OpenSaveLoadScreen(restore: true);
                Resume();
                break;
            case MenuCommand.Load:
                Follow(() => _flow.OpenLoad());
                break;
            case MenuCommand.Save or MenuCommand.SaveAndQuit when HostsASession && _net!.InCampaign:
                var save = _net.SaveCampaign();
                _list.Notice = save.Notice;
                if (save.Saved && command == MenuCommand.SaveAndQuit) LeaveHostedSession(savedCampaign: true);
                break;
            case MenuCommand.Save when _session is { } session:
                _recorder.Note("save-screen");
                session.Game.OpenSaveLoadScreen(restore: false);
                Resume();
                break;
            case MenuCommand.Settings:
                OpenSettings();
                break;
            case MenuCommand.Resume:
                Resume();
                break;
            case MenuCommand.MainMenu when HostsASession:
                LeaveHostedSession();
                break;
            case MenuCommand.MainMenu:
                EndWalk();
                BackToMenu();
                break;
            case MenuCommand.Multiplayer:
                OpenMultiplayer();
                break;
            case MenuCommand.Players when HostsASession:
                OpenPlayers();
                break;
            case MenuCommand.Quit:
                Enter(Mode.Done);
                break;
        }
    }

    // one turn of the load screen; once it closes the flow goes on: a slot resumed starts the walk from it, exit goes back to the hub or the main menu. Escape
    // opens the settings (the screen drops its keys), unless a request over it reads it
    private void LoadTurn()
    {
        var load = _flow.Load!;
        if (MenuAsked() && !load.TakesEscape)
        {
            OpenSettings();
            return;
        }
        var ms = _turnClock.Next();
        var pointer = PointerTurn(_menuDrawing);
        var frame = load.Turn(pointer.X, pointer.Y, pointer.Buttons, ms, TypedTurn());
        _lastScreen = frame;
        _menuDrawing.Values = load.Values;
        Show(_menuDrawing, frame, "load screen", CursorOf(_menuDrawing));
        if (!load.Closed)
        {
            Rest();
            return;
        }
        Follow(_flow.LoadTurned, makesWalk: load.Chosen is not null);
    }

    // a new game's screens (the hub, or party creation at once) as the flow begins them
    private void BeginNewGame(bool atHub) => Follow(() => _flow.BeginNewGame(atHub));

    // one turn of the new game's screens; the flow goes on after it: a gate starts the walk, the load ball the load screen, the hub's quit (or, with our plain
    // menus, the menu key) the main menu. With the original's front end the menu key opens the settings before the turn where the town's screen reads no Escape
    // (the hub, the inn, a building, creation's pictures; not a name typed or the guide's scene)
    private void NewGameTurn()
    {
        var game = _flow.NewGame!;
        var menuKey = MenuAsked();
        if (menuKey && _front is not null && !game.Town.TakesEscape)
        {
            OpenSettings();
            return;
        }
        var ms = _turnClock.Next();
        var pointer = PointerTurn(_menuDrawing);
        var frame = game.Turn(pointer.X, pointer.Y, pointer.Buttons, ms, TypedTurn().ToArray());
        _lastScreen = frame;
        if (OpenOptionsIfAsked())
        {
            return;
        }
        // the town's party, its values and 3D pictures with the new game's screens
        _newGameModels ??= new ScreenModels(game.Town.Files);
        _menuDrawing.Members = TownPanels.Of(game.Town.PartyFrame());
        _menuDrawing.Values = ScreenValues.Town(game.Town) with { Models = _newGameModels.Of(game.Town, ms) };
        Show(_menuDrawing, frame, "new game", CursorOf(_menuDrawing));
        // the menu key quits a new game's screens with our plain menus; with the original's front end the town's own exit ball does, and a key the town's
        // screen read is dropped here so that it does not open the walk's menu later
        var quitAsked = !game.Entered && !game.LoadAsked && !game.Quit && _front is null && menuKey;
        Follow(() => _flow.NewGameTurned(quitAsked), makesWalk: game.Entered);
        if (_flow.Stage == ProgramStage.NewGame)
        {
            Rest();
        }
    }

    // the flow moved (or tried to): the host's mode follows its stage: the walk played in the window, the new game's screens, the load screen, the main menu.
    // A walk that cannot be made (an indoor level, a damaged file: the readers' format errors, which this host does not name) is said on the main menu
    private void Follow(Action move, bool makesWalk = false)
    {
        var from = _flow.Stage;
        if (makesWalk)
        {
            _list.Notice = _texts["menus.notice.loading"];
            Show(_menuDrawing, _frames.Frame(_list), "loading");
        }
        try
        {
            move();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _list.Notice = _texts.Of("menus.notice.cannotStart", _texts.Why(e));
            Console.WriteLine("cannot start: " + MenuTexts.English.Why(e));
            if (_front is not null)
            {
                BackToMenu();
            }
        }
        if (_flow.Stage == from)
        {
            return;
        }
        if (_flow.NewGame is null)
        {
            // no new game's screens (left, or never there): the menus' drawing shows no party, values or 3D pictures
            (_menuDrawing.Members, _menuDrawing.Values, _newGameModels) = ([], PanelValues.Empty, null);
        }
        if (from == ProgramStage.Front)
        {
            _turnClock.Restart();
        }
        switch (_flow.Stage)
        {
            case ProgramStage.Walk:
                BackToMenu();
                PlayFlowWalk();
                break;
            case ProgramStage.NewGame:
                Enter(Mode.NewGame);
                break;
            case ProgramStage.Load:
                Enter(Mode.Loading);
                break;
            default:
                BackToMenu();
                break;
        }
    }

    // the flow's walk in the window: the game's own drawing, its loading screens shown
    private void PlayFlowWalk()
    {
        var game = _flow.Walk!;
        game.ShowsLoading = true;
        var options = new WalkWindowOptions(uint.MaxValue, _playthrough is not null, _ => NextPlaythroughInput(), 1, null, 0, CameraOf(_settings.Camera.StartView));
        Play(game, options);
        _window.ForgetInput();
    }

    // the settings applied: saved to the file; what is live is changed now (the window, the keys, the gamma, the camera, the rule inputs of the game played)
    private void Apply(GameSettings settings, IReadOnlyList<string> atRestart)
    {
        var before = _settings;
        _settings = settings;
        _flow.Settings = Played(settings);
        SettingsFile.Write(_settingsPath, settings);
        if ((settings.Display.Width, settings.Display.Height) != (before.Display.Width, before.Display.Height))
        {
            _window.Resize(settings.Display.Width, settings.Display.Height);
        }
        if (settings.Display.Fullscreen != before.Display.Fullscreen)
        {
            _window.FullScreen(settings.Display.Fullscreen);
        }
        _window.BindKeys(settings.Keys);
        foreach (var drawing in new[] { _menuDrawing, _session?.Drawing })
        {
            drawing?.SetGamma(settings.Display.Gamma);
        }
        foreach (var drawing in new[] { _menuDrawing, _session?.Drawing })
        {
            InterfaceSkin.Apply(drawing?.Skin, settings);           // the scaling, the tooltips and the help cursors, live
        }
        _sound.Use(settings.Sound);
        if (_session is { } session)
        {
            session.TacticalPick = settings.Camera.TacticalPick;
            session.DebugViews = settings.Camera.DebugViews;
            _recorder.SettingsChanged(RecordedSettings());
            if (_net?.CampaignOptions is { } room) settings.ApplyTo(session.Game, room);
            else _flow.Settings.ApplyTo(session.Game);
        }
        Console.WriteLine($"settings: written to {_settingsPath}" + (atRestart.Count > 0 ? $"; at the next start: {string.Join(", ", atRestart)}" : ""));
        _list = _session is null ? MainList() : _list;
    }

    private void Resume()
    {
        _pausedUnder = null;
        _session?.Resumed();
        Console.WriteLine($"menu: the walk resumes at frame {_session?.Played}");
        Enter(Mode.Playing);
    }

    // a new mode: the input of the old one is not passed on
    private void Enter(Mode mode)
    {
        _mode = mode;
        _window.ForgetInput();
        _scriptEscape = false;
    }

    // the walk ends: its report, its drawing and game thread released
    private void EndWalk()
    {
        if (_session is null)
        {
            return;
        }
        _recorder.Note("walk-ended");
        _worldBehind = false;
        _pausedUnder = null;
        EndSession();
        _flow.WalkEnded();
        SayNetwork();
        _session.Report();
        _session.Dispose();
        _session = null;
        _sound.Silence();
    }

    /// <summary>The debug camera's view of a settings name.</summary>
    public static CameraMode CameraOf(string? name) => name switch
    {
        "overhead" => CameraMode.Overhead,
        "behind" => CameraMode.Behind,
        "follow" => CameraMode.Follow,
        "strategic" => CameraMode.Strategic,
        _ => CameraMode.Party,
    };

    /// <inheritdoc />
    // orig: DoneStuff_ (deep6.c); the host's own shutdown saves guild state and releases display, sound and session resources
    public void Dispose()
    {
        WriteUntranslated();
        EndWalk();
        EndSession();
        _flow.End();
        _menuDrawing.Dispose();
        _backend.Dispose();
        _music.Stop();
        _sound.Play(default, _music.Take());
        _sound.Dispose();
        _window.Dispose();
    }
}
