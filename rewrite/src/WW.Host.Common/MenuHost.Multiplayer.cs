using System.Runtime.CompilerServices;
using WW.Runner;
using WW.Runner.Menus;

namespace WW.Host.Common;

// The program's multiplayer: MULTI-PLAYER CONNECT opens the session's menus (the wizard, the game room) drawn
// as our menus' frames; the host's Start plays the session's world in the walk's window (every seat's frames each frame), a player's draws the frames the host
// sends. The network is loaded only here: the menus are made by NetMenus behind ISessionMenus, so single play never loads it.
// orig: MPC_DoWizard_ and DoGameCreation_NoWOL_ (mpconn.c; never reached by the shipped main menu)
internal sealed partial class MenuHost
{
    private ISessionMenus? _net;            // the session's menus and play, while open
    private readonly bool _multiplayerMenu;  // the main menus offer MULTI-PLAYER CONNECT

    private string? _networkSaid;           // the network line last printed

    // whether the network's assembly is loaded (single play never loads it), printed when it changed: before a walk's report (whose last line is the
    // hash the tests read) and at the run's end
    private void SayNetwork()
    {
        var now = AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "WW.Net") ? "network: loaded" : "network: not loaded";
        if (now != _networkSaid)
        {
            Console.WriteLine(now);
            _networkSaid = now;
        }
    }

    // MULTI-PLAYER CONNECT: the wizard's first page
    private void OpenMultiplayer()
    {
        EndSession();
        _notice = null; // Clear the last session's departure notice before choosing another one.
        _net = SessionMenus();
        Console.WriteLine("multiplayer: the wizard");
        Enter(Mode.Multiplayer);
    }

    internal Func<SessionSetup, ISessionMenus>? SessionFactory { get; init; }

    internal MenuFrames Frames => _frames;

    internal IWalkDrawing CurrentDrawing => _net?.Drawing ?? MenuDrawing;

    // the session's menus over the network (loaded here, never in single play: this method is compiled at its first call only)
    [MethodImpl(MethodImplOptions.NoInlining)]
    private ISessionMenus SessionMenus()
    {
        var setup = new SessionSetup(_backend, _window, _flow, LookFiles, _settings, MultiplayerWords(), _sound, _picture, _skinFile, WorkFolder);
        return SessionFactory?.Invoke(setup) ?? NetMenus.Open(setup);
    }

    // the multiplayer screens' words: the game's table (the language pack's over it) and our own
    private MultiplayerWords MultiplayerWords()
    {
        // the game's lines in the pack's words before the screens cut them into their own lines (v18a: else a pack's strings never showed here)
        return Runner.Menus.MultiplayerWords.OfFiles(_language?.Over(GameFiles) ?? (Runner.Assets.IGameFiles)GameFiles, _texts, _language is { } language ? language.GameWords : null);
    }

    // a turn of the session: a player's play, or the menus' turn (the wizard, the room, a wait); the host's Start plays the world; the end: the main menu,
    // or (the host lost while playing) the player's own town with its members, as the original's player went back to its town (HostLost_: ReturnToTown_(0x12))
    // orig: HostLost_ (network.c)
    private void MultiplayerTurn()
    {
        var net = _net!;
        if (net.Playing)
        {
            // the menu key opens the player's session menu (R6: Resume, Leave the session; the game runs on under it), unless the frame reads it as a typed
            // Escape (the talk ends, a screen closes), as WalkSession.TakesEscape keeps it in single play (v17b: a player's Escape in its talk left the session)
            if (_guestMenu is null && MenuAsked() && !net.TakesEscape)
            {
                _guestMenu = ListMenu.InSession(_texts, null, net.InCampaign);
                _innChoice = InnChoice.None;
                Console.WriteLine("menu: the session menu opens (the game runs on)");
                _window.ForgetInput();
            }
            if (!(_guestMenu is { } menu ? GuestMenuTurn(net, menu) : net.PlayTurn(null)))
            {
                _guestMenu = null;
                var lines = net.Ended ?? MultiplayerWords().Lines(6058);
                var returnToTown = !net.InCampaign && !net.FinalRosterMissing;
                EndSession();
                Say(string.Join(" ", lines), SessionEndMs);
                if (returnToTown)
                {
                    Follow(() => _flow.BeginNewGame(atHub: true, returnToTown: RoomOptions.StartTown));
                }
                else
                {
                    BackToMenu();
                }
            }
            return;
        }
        var typed = TypedTurn().ToArray().ToList();
        if (MenuAsked() && !typed.Contains(27))
        {
            typed.Add(27);                                  // the menu key is the page's Escape (Back, or the room's Exit)
        }
        var ms = _turnClock.Next();
        var pointer = PointerTurn(_menuDrawing);
        var shown = net.Turn(pointer, (int)ms, typed, _frames);
        if (net.HostMain is { } main)
        {
            PlayHostSession(main);
            return;
        }
        if (net.Over)
        {
            var ended = net.Ended;
            if (_session is not null)
            {
                var home = _session.Game.Home;
                var saved = home?.CheckpointError is null;
                EndWalk();
                // Closing the walk writes the guild file after the guest confirmations.
                if (saved && home?.CheckpointError is not null)
                {
                    ended = [.. ended ?? [], MultiplayerWords()["mp.notice.hostSave"]];
                }
            }
            else
            {
                EndSession();
            }
            if (ended is not null)
            {
                Say(string.Join(" ", ended));
            }
            BackToMenu();
            return;
        }
        if (shown is { } frame)
        {
            _menuDrawing.Values = TipValues(net.Tips);          // the game room's tooltips (v18d), none on the other pages
            ShowMenu(frame, "multiplayer");
        }
        Rest();
    }

    // a menu's tooltips as the values a skin reads them by ("Command:argument.tag": SkinHover's tag of an element)
    private static Runner.Walk.PanelValues TipValues(IReadOnlyDictionary<string, string> tips) =>
        tips.Count == 0 ? Runner.Walk.PanelValues.Empty : new() { Texts = tips.ToDictionary(t => t.Key + Ui.SkinHover.TagSuffix, t => t.Value) };

    // the host's session: the flow's walk (the adventure the host chose, every player in its own town) played in the window, each frame the session's
    private void PlayHostSession(GameMain main)
    {
        var game = _flow.Walk!;
        game.ShowsLoading = true;
        Console.WriteLine("multiplayer: the session starts");
        var options = new WalkWindowOptions(uint.MaxValue, false, _ => default, 1, null, 0, CameraOf(_settings.Camera.StartView));
        Play(game, options, main);
        _window.ForgetInput();
    }

    // the session ends (the host's walk ended, the player left or lost the host, the program ends): the network closed, the host's recording kept beside the
    // saves (sessions/), so that it can be played again (--mp-replay)
    private void EndSession()
    {
        if (_net is not { } net)
        {
            return;
        }
        _net = null;
        _menuDrawing.Values = Runner.Walk.PanelValues.Empty;
        if (net.Tape is { } tape)
        {
            try
            {
                var folder = Path.Combine(WorkFolder, "sessions");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, $"session-{DateTime.Now:yyyyMMdd-HHmmss}.wwmp");
                File.WriteAllBytes(path, tape);
                Console.WriteLine($"multiplayer: the session's recording written to {path}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Console.WriteLine($"multiplayer: the session's recording not written ({e.Message})");
            }
        }
        net.Dispose();
    }
}
