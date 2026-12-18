using WW.HostApi;
using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Net;

/// <summary>What a session's menus need of the program: the player's own files, its rules, its game's making and where its recording goes.</summary>
/// <param name="Files">The game files (the host's: its players' towns are made over them).</param>
/// <param name="Rules">This program's build, rules and rule mods (a host's: the mods its world plays; a player's: the rule mods it has).</param>
/// <param name="Token">This player's token (the same for the program's run: a player coming back after a drop gets its seat).</param>
/// <param name="Roster">The player's roster's file (null: none) for its greeting.</param>
/// <param name="TownFiles">The player's town's files (its shops' stock, the guild's) for its greeting.</param>
/// <param name="Port">The session's UDP port.</param>
// new: no original counterpart
public sealed record SessionSide(WW.Runner.Assets.IGameFiles Files, SessionRules Rules, string Token, Func<byte[]?> Roster, Func<IReadOnlyDictionary<string, byte[]>> TownFiles, int Port = UdpEndpoint.DefaultPort)
{
    /// <summary>
    /// The host's game for the room's options and the adventure the wizard chose (a save to continue; null: a new adventure), and its start (the recording's);
    /// null when the save cannot be loaded (the room says so).
    /// </summary>
    public Func<RoomOptions, HostSave?, (WalkGame Game, SessionStart Start)?>? MakeGame { get; init; }

    /// <summary>
    /// The rules the host's session plays for the adventure chosen (its world's: the save's rules and rule mods, or a new game's as the settings say); null:
    /// <see cref="Rules"/>.
    /// </summary>
    public Func<HostSave?, SessionRules>? HostRules { get; init; }

    /// <summary>The host's saves it may continue, newest first (the wizard's list; none: only a new adventure).</summary>
    public Func<IReadOnlyList<HostSave>> Saves { get; init; } = () => [];

    /// <summary>The local machine's private campaign storage, independent of the roster callbacks.</summary>
    public CampaignStore? Campaigns { get; init; }

    /// <summary>Show a fully constructed campaign without assigning personal writers to it.</summary>
    public Action<WalkGame>? PlayCampaign { get; init; }

    /// <summary>The roster the host sends back (the player's to keep).</summary>
    public Action<byte[]>? RosterReturned { get; init; }

    /// <summary>The town's files the host sends back (the player's to keep).</summary>
    public Action<IReadOnlyDictionary<string, byte[]>>? FilesReturned { get; init; }

    /// <summary>How long the other side may send nothing before it is taken as lost (the host: a player dropped; a player: the host lost).</summary>
    public int TimeOutMs { get; init; } = NetHost.DefaultTimeOutMs;

    /// <summary>The player's settings, whose mouse settings its greeting sends: the host turns its member with them (null: the defaults).</summary>
    public Func<WW.Runner.Menus.GameSettings>? PlayerSettings { get; init; }

    /// <summary>This machine's address on the LAN (the session's name page says it, 6023).</summary>
    public Func<string> LocalAddress { get; init; } = () => "";

    /// <summary>The program's log: a refusal's whole reason (the notice may name fewer rule mods than the host plays, v18h).</summary>
    public Action<string> Log { get; init; } = _ => { };
}

/// <summary>Where a session's menus are.</summary>
// new: no original counterpart (the original's game states of its wizard and room, never reached)
public enum FlowStage
{
    /// <summary>The setup wizard.</summary>
    Wizard,
    /// <summary>A player connecting to the chosen session (6086 Connecting...).</summary>
    Connecting,
    /// <summary>The game room.</summary>
    Room,
    /// <summary>The game started: a player waits for its first frame (5033 ...Waiting... For Controller).</summary>
    Waiting,
    /// <summary>The host plays the session (the program plays <see cref="SessionFlow.Host"/>'s game).</summary>
    Hosting,
    /// <summary>A player plays the session (the program draws <see cref="SessionFlow.Guest"/>'s frames).</summary>
    Playing,
    /// <summary>A guest or host is waiting for the last roster exchange.</summary>
    Leaving,
    /// <summary>The menus were left, or the session ended (<see cref="SessionFlow.Ended"/> says why).</summary>
    Over,
}

/// <summary>
/// A session's menus from MULTI-PLAYER CONNECT on (round R5): the setup wizard (<see cref="SessionWizard"/>), then the host's game room over a listening
/// <see cref="NetHost"/>, or a player's connection (<see cref="NetGuest"/>) and its room; the host's Start makes the game (the adventure the host chose: a new
/// one, or a save) and the program plays it; a player waits for its first frame (5033) and then draws its frames. The program gives each menu turn's pointer
/// and keys and draws <see cref="Frame"/> (our menus' frame) with the room's tooltips (<see cref="Tips"/>); once <see cref="Stage"/> is Hosting or Playing it
/// plays the session itself. A host leaving the room shows 6058.
/// </summary>
// orig: MPC_DoWizard_ and DoGameCreation_NoWOL_ (mpconn.c; not written in the project): the game state the main menu never reached
public sealed partial class SessionFlow : IDisposable
{
    private readonly ISessionNetwork _network;
    private readonly MultiplayerWords _words;
    private readonly SessionSide _side;
    private Task<IReadOnlyList<SessionLine>>? _finding;
    private GameRoom? _room;
    private int _leaveMs;

    /// <summary>A session's menus at the wizard's first page.</summary>
    /// <param name="network">The network.</param>
    /// <param name="words">The texts.</param>
    /// <param name="side">The program's side (files, rules, the game's making).</param>
    /// <param name="read">A file of the player's folder (the wizard's remembered entries), null when absent.</param>
    /// <param name="write">Writes a file of the player's folder.</param>
    public SessionFlow(ISessionNetwork network, MultiplayerWords words, SessionSide side, Func<string, byte[]?> read, Action<string, byte[]> write)
    {
        (_network, _words, _side) = (network, words, side);
        Wizard = new SessionWizard(words, read, write, side.LocalAddress, side.Saves())
        {
            Campaigns = side.Campaigns is null ? null : ListCampaigns,
        };
    }

    /// <summary>Where the menus are.</summary>
    public FlowStage Stage { get; private set; } = FlowStage.Wizard;

    /// <summary>The wizard.</summary>
    public SessionWizard Wizard { get; }

    /// <summary>The game room, once in it.</summary>
    public GameRoom? Room => _room;

    /// <summary>The session's host (this program hosts), null otherwise.</summary>
    public NetHost? Host { get; private set; }

    /// <summary>This program's connection to a host (it joined), null otherwise.</summary>
    public NetGuest? Guest { get; private set; }

    /// <summary>Why the menus ended (the lines shown), null when left by the player or not over.</summary>
    public IReadOnlyList<string>? Ended { get; private set; }

    /// <summary>Opening a local town would rewrite a roster the guest just failed to save.</summary>
    public bool FinalRosterMissing { get; private set; }

    /// <summary>The player's name.</summary>
    public string PlayerName => Wizard.Typed.Player;

    /// <summary>The adventure the host's session plays (the wizard's choice): a save to continue, null for a new adventure (or a player).</summary>
    public HostSave? Adventure { get; private set; }

    /// <summary>The menus' turn: the pointer (640 x 480), its buttons, the keys typed and the time passed (then <see cref="Frame"/> draws it).</summary>
    public void Turn((short X, short Y, PointerButtons Buttons) pointer, int ms, IReadOnlyList<byte> typed)
    {
        switch (Stage)
        {
            case FlowStage.Wizard:
                WizardTurn(pointer, ms, typed);
                break;
            case FlowStage.Connecting:
                ConnectingTurn(ms, typed);
                break;
            case FlowStage.Room:
                RoomTurn(pointer, ms, typed);
                break;
            case FlowStage.Waiting:
                Guest!.Poll();
                Guest.Silent(ms);
                if (!GuestEnded(Guest) && Guest.Latest is not null)
                {
                    Stage = FlowStage.Playing;
                }
                break;
            case FlowStage.Leaving:
                LeaveTurn(ms);
                break;
        }
    }

    /// <summary>Start the roster exchange. Return false when a player needs room for a held item first.</summary>
    public bool Leave()
    {
        if (Stage == FlowStage.Hosting)
        {
            if (!Host!.TryBeginShutdown(out var saved))
            {
                return false;
            }
            if (!saved)
            {
                Ended = [_words["mp.notice.hostSave"]];
            }
            Stage = FlowStage.Leaving;
        }
        else if (Stage == FlowStage.Playing)
        {
            Guest!.RequestLeave();
            Stage = FlowStage.Leaving;
        }
        return true;
    }

    private void LeaveTurn(int ms)
    {
        _leaveMs += ms;
        var expired = _leaveMs >= NetGuest.LeaveTimeoutMs;
        if (Host is { } host)
        {
            FinishHosting(host, expired);
            return;
        }
        var guest = Guest!;
        guest.Poll();
        // If both sides quit together, keep the socket open for the save confirmation.
        if (guest.HostEnding && !guest.Lost && !expired)
        {
            return;
        }
        // A reliable reply and the following disconnect can arrive in the same poll.
        if (guest.InCampaign && (guest.CampaignEnded || guest.Lost || expired))
        {
            Stage = Over([_words["mp.campaign.left"]]);
        }
        else if (guest.FinalRosterReceived)
        {
            Stage = Over([_words["mp.notice.left"]]);
        }
        else if (guest.Kicked is { } kicked)
        {
            Stage = Over(KickedLines(kicked.Reason, kicked.Banned));
        }
        else if (guest.Lost || expired)
        {
            Stage = Over([_words["mp.notice.unconfirmed"]]);
        }
    }

    private void FinishHosting(NetHost host, bool expired)
    {
        host.Poll();
        if (host.ReturnsPending)
        {
            if (!expired)
            {
                return;
            }
            Ended = [.. Ended ?? [], _words["mp.notice.pending"]];
        }
        // The menu collects the host's recording before disposing the connection.
        Stage = FlowStage.Over;
    }

    /// <summary>
    /// A player's turn of play (once <see cref="Stage"/> is Playing): what arrived taken, the time passed counted against the host's silence; false (the
    /// menus over with 6058) once the host is lost: the program takes the player back to its own town.
    /// </summary>
    // orig: HostLost_ (network.c): ReturnToTown_(0x12) on the player's machine
    public bool PlayTurn(int ms)
    {
        if (Stage != FlowStage.Playing || Guest is not { } guest)
        {
            return false;
        }
        guest.Poll();
        guest.Silent(ms);
        return !GuestEnded(guest);
    }

    // Welcome, Start and an immediate departure can arrive in one poll, before the first picture.
    // A connection lost before admission still belongs to the wizard or room.
    private bool GuestEnded(NetGuest guest)
    {
        if (guest.Kicked is { } kicked)
        {
            Stage = Over(KickedLines(kicked.Reason, kicked.Banned));
            return true;
        }
        if ((!guest.Lost && !guest.CampaignEnded) || !guest.Started)
        {
            return false;
        }
        if (guest.InCampaign)
        {
            Stage = Over([_words[guest.StayedAtInn ? "mp.campaign.stayed" : "mp.campaign.left"]]);
            return true;
        }
        FinalRosterMissing = guest.RosterWriteFailed || (guest.HostEnding && !guest.FinalRosterReceived);
        Stage = Over(FinalRosterMissing ? [_words["mp.notice.unconfirmed"]] : _words.Lines(6058));
        return true;
    }

    // the lines a kicked player is shown on its way back to its town (R6): kicked or banned, and the host's reason when it gave one
    private IReadOnlyList<string> KickedLines(string reason, bool banned)
    {
        var lines = new List<string> { _words[banned ? "mp.notice.banned" : "mp.notice.kicked"] };
        if (!string.IsNullOrWhiteSpace(reason))
        {
            lines.Add(_words.Of("mp.notice.reason", reason.Trim()));
        }
        FinalRosterMissing = Guest!.RosterWriteFailed;
        if (FinalRosterMissing)
        {
            lines.Add(_words["mp.notice.unconfirmed"]);
        }
        return lines;
    }

    /// <summary>The tooltips of the screen shown (the game room's, <see cref="GameRoom.Tips"/>; none elsewhere or over a warning), by "Command:argument".</summary>
    public IReadOnlyDictionary<string, string> Tips => Stage == FlowStage.Room && _approval is null && _room is { Notice: null } room ? room.Tips : NoTips;

    private static readonly IReadOnlyDictionary<string, string> NoTips = new Dictionary<string, string>();

    /// <summary>The screen of the menus now as our menus' frame: the wizard's page, a connection's wait, the room, the wait for the first frame; null past them.</summary>
    public ScreenFrame? Frame(MenuFrames frames) => Stage switch
    {
        FlowStage.Wizard => Wizard.Frame(frames),
        FlowStage.Connecting => ConnectingFrame(frames),
        FlowStage.Room when _approval is not null => SessionNotice.Confirm(frames, _approval, _words),
        FlowStage.Room => _room!.Frame(frames),
        FlowStage.Waiting => SessionNotice.Wait(frames, _words.Lines(5033)),
        FlowStage.Leaving => SessionNotice.Wait(frames, [_words[Host is null ? "mp.notice.saving" : "mp.notice.ending"]]),
        _ => null,
    };

    // the wizard: a search asked runs on another thread (half a second) and its sessions are given back; its end hosts, joins or leaves
    private void WizardTurn((short X, short Y, PointerButtons Buttons) pointer, int ms, IReadOnlyList<byte> typed)
    {
        if (_finding is { IsCompleted: true } done)
        {
            _finding = null;
            Wizard.Found(done.IsCompletedSuccessfully ? done.Result : []);
        }
        Wizard.Turn(pointer.X, pointer.Y, pointer.Buttons, ms, typed);
        if (Wizard.Searching is { } address && _finding is null)
        {
            var port = _side.Port;
            _finding = Task.Run(() => _network.Find(address, port));
        }
        if (Wizard.Page != WizardPage.Done)
        {
            return;
        }
        if (Wizard.Choice is not { } choice)
        {
            Stage = FlowStage.Over;
            return;
        }
        if (choice.Campaign is not null || choice.Session?.Campaign is not null)
        {
            CampaignChoice(choice);
            return;
        }
        byte[]? roster;
        try
        {
            roster = _side.Roster();
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            _side.Log($"session: {_words["mp.notice.badRoster"]} ({error.Message})");
            Wizard.Do(MenuCommand.Back, 0);
            Wizard.Warn([_words["mp.notice.badRoster"]]);
            return;
        }
        if (choice.Host)
        {
            HostRoom(choice, roster);
        }
        else
        {
            Join(choice, roster);
        }
    }

    // the host's room on its port; a port in use shows why and the wizard's last page again
    private void HostRoom(WizardChoice choice, byte[]? roster, Func<CampaignRoom>? openCampaign = null)
    {
        NetHost? host = null;
        INetEndpoint? endpoint = null;
        var id = Guid.NewGuid().ToString("N");          // the session's own: listed once however many of the host's addresses answer
        try
        {
            // Opening a campaign can spend a one-use host code. Reserve the port first.
            endpoint = _network.Listen(_side.Port, () =>
                LanDiscovery.Answer(choice.SessionName, _side.Rules.Build, host?.Players(choice.PlayerName) ?? [choice.PlayerName], choice.PlayerName, choice.Password.Length > 0, id, host?.Offer));
            var campaign = openCampaign?.Invoke();
            var rules = HostRulesFor(choice, campaign);
            if (rules is null) return;
            var setup = new RoomSetup(choice.PlayerName, choice.SessionName, choice.Password, RoomPlayer.PortraitOf(roster));
            host = new NetHost(_side.Files, endpoint, rules, setup)
            {
                TimeOutMs = _side.TimeOutMs,
                Words = _words,
            };
            if (campaign is not null) host.OpenCampaign(campaign);
            endpoint = null; // NetHost now owns the listener.
        }
        catch (System.Net.Sockets.SocketException e)
        {
            Wizard.Do(MenuCommand.Back, 0);
            Wizard.Warn([_words.Of("mp.notice.cannotHost", _side.Port.ToString(System.Globalization.CultureInfo.InvariantCulture), e.Message)]);
            return;
        }
        finally
        {
            endpoint?.Dispose();
        }
        (Host, Adventure) = (host, choice.Save);
        OpenRoom(0, host.Room, host.Offer);
        _campaignSession = host.Offer is not null;
        Stage = FlowStage.Room;
    }

    // a player connects to the chosen session with its greeting (its roster and town's files, its rules, the password typed)
    private void Join(WizardChoice choice, byte[]? roster, CampaignLogin? login = null)
    {
        var session = choice.Session!;
        var settings = _side.PlayerSettings?.Invoke();
        var rules = session.Campaign is not null && settings is not null
            ? _side.Rules with { Rules = WalkGame.RulesForNewGames(settings) } : _side.Rules;
        var hello = new Hello(Messages.Protocol, rules, choice.PlayerName, login?.Play ?? _side.Token, roster,
            session.Campaign is { Import: false } ? new Dictionary<string, byte[]>() : _side.TownFiles())
        {
            Password = choice.Password, Mouse = settings?.Mouse, Campaign = session.Campaign,
        };
        _side.Log($"session: joining {session.Name} at {session.Address}:{session.Port} (host {session.Controller})");
        _connectingMs = 0;
        Guest = new NetGuest(_network.Connect(session.Address, session.Port), hello)
        {
            Login = login,
            RosterReturned = session.Campaign is null ? _side.RosterReturned : null,
            FilesReturned = session.Campaign is null ? _side.FilesReturned : null,
            TimeOutMs = _side.TimeOutMs,
            Log = _side.Log,
        };
        _campaignSession = session.Campaign is not null;
        Stage = FlowStage.Connecting;
    }

    // the connection's wait: refused (5046 with its reason) or lost (5046) goes back to the session list; the room once the host sends it
    private void ConnectingTurn(int ms, IReadOnlyList<byte> typed)
    {
        var guest = Guest!;
        guest.Poll();                                       // a connection that never comes is lost by the transport (its own time-out)
        if (GuestEnded(guest))
        {
            return;
        }
        if (guest.Refused is not null || guest.Lost || SignInExpired(guest, ms, typed))
        {
            var lines = guest.Refused is { } why ? Refusal(why.Why, guest.HostRules) : _words.Lines(5046, PlayerName);
            guest.Dispose();
            Guest = null;
            _campaignSession = false;
            Wizard.BackToSessions();
            Wizard.Warn(lines);
            Stage = FlowStage.Wizard;
            return;
        }
        if (guest.Started)
        {
            Stage = FlowStage.Waiting;
        }
        else if (guest.Room is { } room)
        {
            OpenRoom(room.Place, room.Room, Wizard.Choice?.Session?.Campaign);
            Stage = FlowStage.Room;
        }
    }

    // a refusal's notice (RefusalNotice), its whole reason in the log
    private IReadOnlyList<string> Refusal(Refusal why, SessionRules? host)
    {
        var (lines, whole) = RefusalNotice.Of(_words, PlayerName, why, host, Guest!.Rules);
        _side.Log($"session: refused: {whole}");
        return lines;
    }

    // the room: the host's applies its own acts and starts the game; a player's sends its acts and waits for the start; the host gone shows 6058
    private void RoomTurn((short X, short Y, PointerButtons Buttons) pointer, int ms, IReadOnlyList<byte> typed)
    {
        var room = _room!;
        if (Host is { } host)
        {
            host.Poll();
            room.Update(host.Room);
            if (HandleRecovery(host, pointer, ms, typed)) return;
        }
        else if (Guest is { } guest)
        {
            guest.Poll();                                   // the room sends only its changes: a lost host is the transport's to tell
            if (GuestEnded(guest))
            {
                return;
            }
            if (guest.Room is { } now)
            {
                room.Me = now.Place;
                room.Update(now.Room);
            }
            if (guest.Lost && room.Notice is null)
            {
                if (_hostGone)
                {
                    Stage = Over(_words.Lines(6058));
                    return;
                }
                _hostGone = true;
                room.Warn(_words.Lines(6058));          // the host has left the game: read, then the main menu
                return;
            }
            if (guest.Started)
            {
                Stage = FlowStage.Waiting;
                return;
            }
        }
        room.Turn(pointer.X, pointer.Y, pointer.Buttons, typed);
        foreach (var act in room.TakeActs())
        {
            Do(act);
        }
    }

    private bool _hostGone;

    private void Do(RoomAct act)
    {
        if (act.Kind == RoomActKind.Exit)
        {
            Guest?.Act(act);
            Stage = Over(null);
            return;
        }
        if (Guest is { } guest)
        {
            guest.Act(act);
            return;
        }
        var host = Host!;
        if (act.Kind == RoomActKind.Options && host.Offer is { Import: false })
        {
            _room!.Warn([_words["mp.campaign.locked"]]);
            return;
        }
        if (act.Kind != RoomActKind.Start)
        {
            host.Act(act);
            return;
        }
        if (RoomRules.Refuses(host.Room, 0, act) is { } error)
        {
            _room!.Warn(_words.Lines(error));               // a player's Ready box cleared since the click: 6057
            return;
        }
        if (host.Offer is not null)
        {
            StartCampaign(host);
            return;
        }
        if (_side.MakeGame?.Invoke(host.Room.Options, Adventure) is not { } made)
        {
            _room!.Warn([_words["mp.notice.badSave"]]);               // the chosen save cannot be loaded (v18d: no save is no longer a refusal)
            return;
        }
        host.Tape = new SessionTape(made.Start.Bytes(made.Game.Folder));
        host.Start(made.Game);
        Stage = FlowStage.Hosting;
    }

    // the menus over: the network closed (a host's room, a player's connection), with the lines to show (null: none)
    private FlowStage Over(IReadOnlyList<string>? lines)
    {
        Ended = lines;
        Dispose();
        return FlowStage.Over;
    }

    /// <summary>Closes the network (a host's endpoint, a player's connection).</summary>
    public void Dispose()
    {
        Host?.Dispose();
        if (Guest is { Lost: false, Kicked: null, Refused: null } leaving)
        {
            leaving.Leaving();                              // the player's own leaving in its log (v19c); a lost host or a kick wrote its own line
        }
        Guest?.Dispose();
        (Host, Guest) = (null, null);
    }
}
