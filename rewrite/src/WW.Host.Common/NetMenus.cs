using System.Diagnostics;
using WW.HostApi;
using WW.Net;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Flow;
using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Host.Common;

// new: Both the game and an offline pair of windows use the same profile, display and sound bindings.
internal sealed record SessionSetup(IHostBackend Backend, IHostWindow Window, ProgramFlow Flow, IGameFiles Files,
    GameSettings Settings, MultiplayerWords Words, IGameSound Sound, (int Width, int Height) Picture, string? Skin, string Folder);

/// <summary>
/// What the program's menus see of a session (round R5): its menus' turns, the host's game once started, a player's turns of play. It names no type of the
/// network, so that single play never loads it (<see cref="NetMenus"/> does, made only from MULTI-PLAYER CONNECT).
/// </summary>
// new: no original counterpart
internal interface ISessionMenus : IDisposable
{
    /// <summary>One turn of the menus (the wizard, the room, a wait); the layout to draw, null once the menus are over or play.</summary>
    ScreenFrame? Turn((short X, short Y, PointerButtons Buttons) pointer, int ms, IReadOnlyList<byte> typed, MenuFrames frames);

    /// <summary>The host's session started: the main that plays its frames (the flow's walk is the session's world); null otherwise.</summary>
    GameMain? HostMain { get; }

    /// <summary>A player plays the session (its turns are <see cref="PlayTurn"/>).</summary>
    bool Playing { get; }

    /// <summary>A campaign never returns to a personal town on disconnect.</summary>
    bool InCampaign { get; }

    /// <summary>The last confirmed generation, including after a reconnect.</summary>
    int Generation { get; }

    /// <summary>Ask to leave the character at the inn and wait for confirmation.</summary>
    void RequestInn();

    /// <summary>Keep reading the host's frames until the request is resolved.</summary>
    bool InnPending { get; }

    /// <summary>Save the shared world while the simulation waits between frames.</summary>
    (bool Saved, string Notice) SaveCampaign();

    /// <summary>The host's most recent automatic save message, until the next manual save.</summary>
    string? AutomaticSaveNotice { get; }

    /// <summary>The campaign's fixed room choices, independent of display settings.</summary>
    RoomOptions? CampaignOptions { get; }

    /// <summary>The menus or the session ended.</summary>
    bool Over { get; }

    /// <summary>Keep the last checkpoint untouched when the guest could not save the final roster.</summary>
    bool FinalRosterMissing { get; }

    /// <summary>The lines to show at the end (the host gone, 6058), null when the player left.</summary>
    IReadOnlyList<string>? Ended { get; }

    /// <summary>
    /// One turn of a player's play: its input sent, the newest frame drawn, its sounds played; false once the host is lost (or kicked it). With
    /// <paramref name="over"/> (the player's session menu, R6) the frame is drawn under it and the input sent holds no key of the window's.
    /// </summary>
    bool PlayTurn(Action<ICanvas>? over);

    /// <summary>Start the roster exchange, or keep playing if an item would be lost.</summary>
    bool Leave();

    /// <summary>The drawing a player's frames are drawn with (its skin draws a menu over them), null before the first.</summary>
    IWalkDrawing? Drawing { get; }

    /// <summary>The host's players after its last frame (the host's player list, R6); empty for a player.</summary>
    IReadOnlyList<SessionPlayer> Players { get; }

    /// <summary>The host kicks the player of a seat with a reason, and bans it for the session with <paramref name="ban"/> (R6).</summary>
    void Kick(int seat, string reason, bool ban);

    /// <summary>The frame drawn reads the menu key as a typed Escape (the player's talk, a screen that reads it): the menu key then leaves nothing.</summary>
    bool TakesEscape { get; }

    /// <summary>The host's world's frames in the session's log (the host's) to keep beside its saves; null when none.</summary>
    byte[]? Tape { get; }

    /// <summary>The tooltips of the screen shown (the game room's), by "Command:argument"; none elsewhere.</summary>
    IReadOnlyDictionary<string, string> Tips { get; }
}

/// <summary>
/// The program's side of a session's menus: the flow (<see cref="SessionFlow"/>) over UDP with the player's own files (its roster, its town's; a host's saves
/// and the settings of its new games), its window's drawing of a player's frames (<see cref="NetPlay.Screen"/>), and the host's session's main.
/// </summary>
// new: no original counterpart (the original's MPC_DoWizard_ and DoGameCreation_NoWOL_, mpconn.c, were never reached)
internal sealed class NetMenus : ISessionMenus
{
    private readonly SessionFlow _flow;
    private readonly IGameSound _sound;
    private readonly NetPlay.Screen _screen;
    private readonly Stopwatch _clock = new();
    private uint _frame;
    private long _last;

    private NetMenus(SessionFlow flow, IGameSound sound, NetPlay.Screen screen) => (_flow, _sound, _screen) = (flow, sound, screen);

    /// <summary>
    /// The menus at the wizard's first page: the player's files and program flow (its saves, its roster), its settings and words, its window's drawing.
    /// </summary>
    public static ISessionMenus Open(SessionSetup setup, ISessionNetwork? network = null, Func<string>? address = null)
    {
        var (backend, window, flow, files, settings, words, sound, picture, skin, folder) = setup;
        var shelf = files.Shelf;
        string Rules(byte[]? save) => save is null ? WalkGame.RulesForNewGames(settings) : WalkGame.RulesAloneOfSave(save);
        byte[]? SaveOf(HostSave? save) => save is null ? null : flow.Folder.Read(save.Slot);
        // a host's rules: the adventure's (the world it plays): a save's rules and the rule mods it plays, or a new game's as the settings say (v18d)
        SessionRules HostRules(HostSave? chosen)
        {
            var save = SaveOf(chosen);
            var played = save is null ? Runner.Screens.NewGame.ModsOf(files, settings.Packs.Mods)
                : WalkGame.ModIdsOfSave(save).Select(shelf.Find).OfType<WW.Runner.Mods.InstalledMod>().ToList();
            return new SessionRules(SessionRules.ThisBuild, Rules(save), SessionRules.RuleModLines(played));
        }
        // a player's: its newest save's rules (else its new games'), the rule mods it has installed
        var playerRules = new SessionRules(SessionRules.ThisBuild, Rules(flow.Folder.Newest() is { } newest ? flow.Folder.Read(newest) : null),
            SessionRules.RuleModLines(shelf.Mods));
        var roster = SessionRoster.For(flow.Folder);
        var side = new SessionSide(files, playerRules, Token(folder), roster.Read,
            () => roster.Files(files, flow.Folder.ReadFile(Runner.Screens.TownFiles.GuildFile)))
        {
            HostRules = HostRules,
            Saves = () => HostSave.Of(flow.Folder),
            Campaigns = new CampaignStore(System.IO.Path.Combine(folder, "campaigns")),
            PlayCampaign = flow.PlayCampaign,
            MakeGame = (options, save) => MakeGame(flow, options, save, SaveOf(save)),
            RosterReturned = roster.Write,
            FilesReturned = roster.ReceiveFiles,
            LocalAddress = address ?? LocalAddress,
            PlayerSettings = () => flow.Settings,
            Log = Console.WriteLine,
        };
        string Path(string name) => System.IO.Path.Combine(folder, name);
        var sessions = new SessionFlow(network ?? new UdpSessionNetwork(), words, side, name => File.Exists(Path(name)) ? File.ReadAllBytes(Path(name)) : null,
            (name, bytes) =>
            {
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path(name), bytes);
            });
        return new NetMenus(sessions, sound, new NetPlay.Screen(backend, window, files, settings, picture, skin));
    }

    // the player's token, kept in its folder: a player back after a drop, a crash or a new start of the program finds its seat again
    private static string Token(string folder)
    {
        var path = System.IO.Path.Combine(folder, TokenFile);
        try
        {
            if (File.Exists(path) && File.ReadAllText(path).Trim() is { Length: 32 } kept)
            {
                return kept;
            }
            var token = Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(folder);
            File.WriteAllText(path, token);
            return token;
        }
        catch (IOException)
        {
            return Guid.NewGuid().ToString("N");
        }
    }

    private const string TokenFile = "session-token.txt";

    // the host's game with the room's monsters and encounters, its own town at the seed: the chosen save (its bytes), or a new adventure (no save chosen) with
    // the settings of new games; null when the save is gone or cannot be loaded
    private static (Runner.Walk.WalkGame Game, SessionStart Start)? MakeGame(ProgramFlow flow, RoomOptions options, HostSave? chosen, byte[]? save)
    {
        if (chosen is not null && save is null)
        {
            Console.WriteLine($"session: the save of slot {chosen.Slot} is gone");
            return null;
        }
        try
        {
            var played = flow.Settings;
            var roster = SessionRoster.For(flow.Folder);
            var start = new SessionStart(save, roster.Read(), (uint)Environment.TickCount | 1,
                played.Gameplay with { Difficulty = options.Difficulty, Encounters = options.Encounters }, played.Mouse)
            {
                New = new NewGames(played.Rules, played.Packs.Mods),
                HostPouches = save is null ? roster.Pouches ?? [] : null,
            };
            flow.PlaySession(start.Make, roster.OpenTown);
            Console.WriteLine(start.IsNewAdventure ? "session: a new adventure" : $"session: the save of slot {chosen!.Slot}");
            return (flow.Walk!, start);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Console.WriteLine($"session: the adventure cannot be played ({e.Message})");
            return null;
        }
    }

    // this machine's first IPv4 address on a network (the wizard's session page says it), else none
    private static string LocalAddress()
    {
        try
        {
            return System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName())
                .FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(a))?.ToString() ?? "";
        }
        catch (System.Net.Sockets.SocketException)
        {
            return "";
        }
    }

    /// <inheritdoc/>
    public ScreenFrame? Turn((short X, short Y, PointerButtons Buttons) pointer, int ms, IReadOnlyList<byte> typed, MenuFrames frames)
    {
        // The menu clock caps long frames. A network timeout needs the actual elapsed time.
        _flow.Turn(pointer, _flow.Stage == FlowStage.Leaving ? ElapsedMs() : ms, typed);
        return _flow.Frame(frames);
    }

    /// <inheritdoc/>
    public GameMain? HostMain => _flow.Stage == FlowStage.Hosting && _flow.Host is { } host ? host.Main : null;

    /// <inheritdoc/>
    public bool Playing => _flow.Stage == FlowStage.Playing;

    /// <inheritdoc/>
    public bool InCampaign => _flow.InCampaign;

    /// <inheritdoc/>
    public int Generation => _flow.CampaignGeneration;

    /// <inheritdoc/>
    public void RequestInn() => _flow.Guest!.RequestInn();

    /// <inheritdoc/>
    public bool InnPending => _flow.Guest?.InnPending == true;

    /// <inheritdoc/>
    public (bool Saved, string Notice) SaveCampaign() => _flow.Host!.SaveCampaign();

    /// <inheritdoc/>
    public string? AutomaticSaveNotice => _flow.Host?.AutomaticSaveNotice;

    /// <inheritdoc/>
    public RoomOptions? CampaignOptions => InCampaign ? _flow.Host?.Room.Options : null;

    /// <inheritdoc/>
    public bool Over => _flow.Stage == FlowStage.Over;

    /// <inheritdoc/>
    public bool FinalRosterMissing => _flow.FinalRosterMissing;

    /// <inheritdoc/>
    public IReadOnlyList<string>? Ended => _flow.Ended;

    /// <inheritdoc/>
    public byte[]? Tape => _flow.Host?.Tape?.Bytes();

    /// <inheritdoc/>
    public bool TakesEscape => _screen.TakesEscape;

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> Tips => _flow.Tips;

    /// <inheritdoc/>
    public IWalkDrawing? Drawing => _screen.Drawn;

    /// <inheritdoc/>
    public IReadOnlyList<SessionPlayer> Players => _flow.Host?.Listed ?? [];

    /// <inheritdoc/>
    public void Kick(int seat, string reason, bool ban) => _flow.Host?.Kick(seat, reason, ban);

    /// <inheritdoc/>
    public bool Leave()
    {
        _clock.Start();
        _last = _clock.ElapsedMilliseconds;
        return _flow.Leave();
    }

    private int ElapsedMs()
    {
        _clock.Start();
        var now = _clock.ElapsedMilliseconds;
        var elapsed = (int)(now - _last);
        _last = now;
        return elapsed;
    }

    /// <inheritdoc/>
    public bool PlayTurn(Action<ICanvas>? over)
    {
        if (_flow.Guest is not { } guest)
        {
            return false;
        }
        if (!_flow.PlayTurn(ElapsedMs()))
        {
            return false;
        }
        guest.Send(over is null ? _screen.Input(_frame++) : _screen.Quiet(_frame++), _screen.DrawnFrame);
        guest.PlayArrived(_sound.Play);
        if (guest.Latest is { } latest)
        {
            _screen.Draw(latest, over);
        }
        // a frame of the host's length (the drawing's own wait for the display paces it further)
        var due = (long)(_frame * Runner.Walk.WalkScript.FrameMs) - _clock.ElapsedMilliseconds;
        if (due > 0)
        {
            Thread.Sleep((int)due);
        }
        return true;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _screen.Dispose();
        _flow.Dispose();
    }
}
