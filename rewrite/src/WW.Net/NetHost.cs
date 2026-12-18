using WW.HostApi;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Net;

/// <summary>What the host knows of one player and what it sent it.</summary>
/// <param name="Name">The player's name.</param>
/// <param name="Seat">Its seat's number (-1 while it waits in the game room).</param>
/// <param name="Connected">Its connection is open.</param>
/// <param name="Frames">The frames sent to it.</param>
/// <param name="FrameBytes">Their bytes (the messages', before the transport's own headers).</param>
/// <param name="KeyFrames">How many of them were key frames (no frame of the player's to change).</param>
/// <param name="OtherBytes">The bytes of the other messages sent to it (welcome, room, roster, town files).</param>
// new: no original counterpart; what a session's host shows and a test measures
public sealed record GuestLine(string Name, int Seat, bool Connected, int Frames, long FrameBytes, int KeyFrames, long OtherBytes)
{
    /// <summary>Pictures still held for delta encoding and target validation on this connection.</summary>
    public int RetainedFrames { get; init; }
}

/// <summary>The game room a host opens: its player's name, the session's name, its password (empty: none), its member's portrait (-1: none).</summary>
// new: the wizard's choices on the host's side (the original's gSessionName and the player's name, mpconn.c)
public sealed record RoomSetup(string HostName, string Session, string Password, int HostPortrait = -1);

/// <summary>
/// The session's host (model C of the design note): it runs the one world (<see cref="WalkGame"/>), takes players over its network endpoint, plays each
/// frame's inputs of every seat (<see cref="WalkGame.Frames"/>) and sends each player its seat's frame. A player is taken after the handshake (the same build,
/// rules and rule mods, D14; the password when the session has one), seated in its own town over its own roster and town's files (D3), and sent back its
/// roster and files as the host's town for it writes them. A session opened with a game room (round R5) holds its players there (Ready, chat, the host's
/// options) until the host starts it: then every player, the host's too, starts in its own town. A player whose connection is lost, or who sends nothing for
/// a minute, leaves the world as its quit does (D15) and finds its seat again by its token. With a <see cref="Tape"/> every seat's inputs are recorded.
/// </summary>
// new: the original's controller (the host's machine of DirectPlay's session: network.c's Network_Receive_ and the ProcMsg*_ handlers) as one object
public sealed partial class NetHost : IDisposable
{
    /// <summary>The most players of a session, the host's own with them (6054 Max Players: 6).</summary>
    public const int MostPlayers = 6;

    /// <summary>How long a player in the session may send nothing before the host drops it (the design note's section 2: the original's sixty seconds).</summary>
    // orig: CheckForTimeouts_ (network.c; its body not written in the project): the controller drops a player gone silent
    public const int DefaultTimeOutMs = 60000;

    // Keep the last acknowledged frame and a bounded number of changes waiting for a reply.
    private const int KeptFrames = 64;

    // Keep moving through short gaps, then release held controls while the player is still connected.
    private const int HoldInputMs = 250;

    private readonly IGameFiles _files;
    private readonly INetEndpoint _endpoint;
    private readonly SessionRules _rules;
    private readonly RoomSetup _setup;
    private readonly List<Guest> _guests = [];
    private readonly List<string> _chat = [];
    private WalkGame? _game;
    private RoomOptions _options = new();
    private bool _inTowns;
    private uint _ms;                               // the frame's time (the town's 3D pictures' animations)
    private uint _sequence;
    private (WalkScene Scene, int Named, byte[] Bytes)? _level;

    /// <summary>A session over <paramref name="game"/> (its host's player the first seat) started at once, taking players at <paramref name="endpoint"/> (R4).</summary>
    /// <param name="game">The host's game: the world every player plays in.</param>
    /// <param name="files">The host's game files (the players' towns are made over them; a rule mod's files are the same on every side).</param>
    /// <param name="endpoint">The network.</param>
    /// <param name="rules">The session's build, rules and rule mods.</param>
    public NetHost(WalkGame game, IGameFiles files, INetEndpoint endpoint, SessionRules rules)
        : this(files, endpoint, rules, new RoomSetup("Host", "", ""))
    {
        Begin(game, inTowns: false);
    }

    /// <summary>A session's game room (R5): players greet and wait in it until <see cref="Start"/>.</summary>
    /// <param name="files">The host's game files.</param>
    /// <param name="endpoint">The network.</param>
    /// <param name="rules">The session's build, rules and rule mods.</param>
    /// <param name="setup">The host's player, the session's name and password.</param>
    public NetHost(IGameFiles files, INetEndpoint endpoint, SessionRules rules, RoomSetup setup)
    {
        (_files, _endpoint, _rules, _setup) = (files, endpoint, rules, setup);
        endpoint.Connected += Challenge;
        endpoint.Received += Received;
        endpoint.Disconnected += Lost;
    }

    /// <summary>The game (the world every player plays in); null while the game room waits.</summary>
    public WalkGame? Game => _game;

    /// <summary>The game started (the room is over).</summary>
    public bool Started => _game is not null;

    /// <summary>The session asks for a password.</summary>
    public bool Locked => _setup.Password.Length > 0;

    /// <summary>The session's name.</summary>
    public string Session => _setup.Session;

    /// <summary>How long a player may send nothing before it is dropped, in the host's frame time.</summary>
    public int TimeOutMs { get; init; } = DefaultTimeOutMs;

    /// <summary>The multi-seat recording the session writes (every seat's inputs, its players' arrivals and drops), null: none.</summary>
    public SessionTape? Tape { get; set; }

    /// <summary>The game room as every player sees it: the host's player first, then the players in the order they came.</summary>
    public RoomState Room => new(_setup.Session, [new RoomPlayer(_setup.HostName, false, _setup.HostPortrait), .. _guests.Where(g => g.Peer is not null || g.Seat is not null)
        .Select(g => new RoomPlayer(g.Name, g.Ready, g.Portrait))], _options, [.. _chat], _rules.Rules, [.. _rules.RuleMods.Select(Mark)]);

    /// <summary>The words of the lines the players in the world are told (a player left, came back, joined): the host's language.</summary>
    public MultiplayerWords Words { get; init; } = MultiplayerWords.English;

    // a rule mod's line shown in the room: its mark without its hash
    private static string Mark(string line) => line.LastIndexOf(' ') is var at and > 0 ? line[..at] : line;

    /// <summary>The players, in the order they came.</summary>
    public IReadOnlyList<GuestLine> Guests => [.. _guests.Select(g => new GuestLine(g.Name, g.Seat?.Number ?? -1, g.Peer is not null,
        g.Frames, g.FrameBytes, g.KeyFrames, g.OtherBytes) { RetainedFrames = g.Sent.Count })];

    /// <summary>The seat of a player by its name, or null.</summary>
    public WalkSeat? SeatOf(string name) => _guests.FirstOrDefault(g => g.Name == name)?.Seat;

    /// <summary>The frame sent last to a seat's player (what its host draws once it arrives), or null.</summary>
    public NetFrame? SentTo(WalkSeat seat) => _guests.FirstOrDefault(g => g.Seat == seat) is { } guest && guest.Sent.TryGetValue(guest.LastSent, out var sent) ? sent.Frame : null;

    /// <summary>The names of the players connected, the host's first, for the LAN's answer.</summary>
    public IReadOnlyList<string> Players(string hostName) => [hostName, .. _guests.Where(g => g.Peer is not null).Select(g => g.Name)];

    /// <summary>The host's simulation tick. A guest's transport sequence counts only frames sent to that guest.</summary>
    public uint Sequence => _sequence;

    /// <summary>Takes what arrived (players, inputs, room acts, losses) without playing a frame.</summary>
    public void Poll() => _endpoint.Poll();

    /// <summary>Whether an input of <paramref name="seat"/>'s player waits for the next frame.</summary>
    public bool InputWaits(WalkSeat seat) => _guests.FirstOrDefault(g => g.Seat == seat) is { Waiting: true };

    /// <summary>The host's own act in the game room (its options, its chat line), applied as the rules allow and sent to every player.</summary>
    public void Act(RoomAct act)
    {
        if (Started || (_campaign?.Saved is not null && act.Kind == RoomActKind.Options) || RoomRules.Refuses(Room, 0, act) is not null)
        {
            return;
        }
        if (act.Kind == RoomActKind.Options && act.Options is { } options)
        {
            _options = options.Within();
        }
        else if (act.Kind == RoomActKind.Chat)
        {
            Chat(0, act.Text);
        }
        SendRoom();
    }

    /// <summary>
    /// The host starts the game from its room (every player ready): <paramref name="game"/> is the world (the host's adventure); every player, the host's too,
    /// starts in its own town of the room's choice with the room's safeguard; each player is seated and told.
    /// </summary>
    /// <exception cref="InvalidOperationException">The session started already, or a player is not ready (6057).</exception>
    // orig: DoGameCreation_NoWOL_ (mpconn.c; not written in the project): Start once every client is ready
    public void Start(WalkGame game)
    {
        if (Started || _campaign is not null || RoomRules.Refuses(Room, 0, new RoomAct(RoomActKind.Start)) is not null)
        {
            throw new InvalidOperationException("the session started already, or a player is not ready");
        }
        Begin(game, inTowns: true);
    }

    // the world takes the session: the safeguard set, the host in its town (a room's start), each player waiting seated in its own town
    private void Begin(WalkGame game, bool inTowns)
    {
        (_game, _inTowns) = (game, inTowns);
        // the room's host options of ours (D17, D18; the original's way unless the host chose otherwise) and the words of the session's lines
        (game.ProtectsTalkers, game.SharedTimePhase, game.Words, game.Seats[0].PlayerName) = (_options.ProtectsTalkers, _options.SharesTimePhase, Words, _setup.HostName);
        if (inTowns)
        {
            game.StartSessionInTown(_options.Safeguard, RoomOptions.StartTown);
        }
        else
        {
            game.StartSession();
        }
        game.ShowsLoading = true;                       // every player sees the loading message at a level change (5031)
        Tape?.Begin(_options, inTowns, _setup.HostName);
        foreach (var guest in _guests.Where(g => g.Peer is not null).ToArray())
        {
            Seat(guest);
        }
        ListThePlayers();
    }

    /// <summary>
    /// One frame of the session: what arrived is taken (new players, inputs, losses), a player silent too long is dropped, every seat's frame is played (the
    /// host's own input first), and each connected player is sent its frame; the host's own frame is returned.
    /// </summary>
    public FrameOutput Tick(FrameInput host)
    {
        var game = _game ?? throw new InvalidOperationException("the game room waits: Start first");
        _endpoint.Poll();
        KicksAsked();
        FinishLeaves();
        TimeOuts(host.ElapsedMilliseconds);
        _ms = host.ElapsedMilliseconds;
        var outputs = PlayFrame(game, host);
        if (_campaign is not null) CheckAutomaticSave(game);
        _sequence++;
        foreach (var guest in _guests.Where(g => g.Peer is not null && g.Seat is not null))
        {
            SendFrame(guest, outputs[guest.Seat!.Number]);
            if (guest.PendingRoster is { } roster)
            {
                SendRoster(guest, roster);
            }
        }
        ListThePlayers();
        return outputs[0];
    }

    /// <summary>The game's main on the runner's game thread (<see cref="GameRunner"/>): each input a frame of the session, until the window closes.</summary>
    public void Main(FrameInput first, IFrameExchange exchange)
    {
        var input = first;
        while (!((WalkButtons)input.PressedButtons).HasFlag(WalkButtons.CloseWindow))
        {
            input = exchange.Exchange(Tick(input));
        }
    }

    // a player that sent nothing for the time-out is dropped as a lost connection is (its connection closed)
    // orig: CheckForTimeouts_ (network.c; not written in the project)
    private void TimeOuts(uint ms)
    {
        foreach (var guest in _guests.Where(g => g.Peer is not null && g.Seat is not null).ToArray())
        {
            guest.SilentMs += (int)ms;
            if (guest.SilentMs >= TimeOutMs)
            {
                var peer = guest.Peer!;
                Drop(guest);
                peer.Close();
            }
        }
    }

    private void Received(INetPeer peer, byte[] message)
    {
        var (kind, r) = Messages.Open(message);
        using (r)
        {
            if (_ending)
            {
                ClosingMessage(peer, kind);
                return;
            }
            var guest = _guests.FirstOrDefault(g => g.Peer == peer);
            if (guest is not null)
            {
                guest.SilentMs = 0;
            }
            if (kind == MessageKind.Hello && guest is null && !_closing.Contains(peer))
            {
                Hello hello;
                try { hello = Messages.ReadHello(r, signed: _campaign is not null); }
                catch (Exception error) when (error is InvalidDataException or IOException or FormatException or System.Text.Json.JsonException)
                {
                    peer.Close();
                    return;
                }
                Authenticate(peer, hello, r, message);
            }
            else if (kind == MessageKind.Input && guest is { Leaving: false })
            {
                var has = r.ReadUInt32();
                guest.Arrived(has, InputCodec.Read(r));
            }
            else if (guest is { Seat: not null, Leaving: false } &&
                (kind == MessageKind.Leave || (kind == MessageKind.StayAtInn && _campaign is not null)))
            {
                guest.Leaving = true;
                guest.WantsInn = kind == MessageKind.StayAtInn;
            }
            else if (kind == MessageKind.RoomAct && guest is not null && !Started)
            {
                RoomActOf(guest, Messages.ReadAct(r));
            }
        }
    }

    // a player's act in the room: its Ready box, its chat line, its leaving (Exit: its connection closed)
    private void RoomActOf(Guest guest, RoomAct act)
    {
        var place = _guests.IndexOf(guest) + 1;
        if (act.Kind == RoomActKind.Exit)
        {
            _guests.Remove(guest);
            guest.Peer?.Close();
            SendRoom();
            return;
        }
        if (RoomRules.Refuses(Room, place, act) is not null)
        {
            return;
        }
        if (act.Kind == RoomActKind.Ready)
        {
            guest.Ready = act.Ready;
        }
        else if (act.Kind == RoomActKind.Chat)
        {
            Chat(place, act.Text);
        }
        SendRoom();
    }

    // a chat line in every player's box: "name> words"
    // orig: DoGameCreation_NoWOL_ (mpconn.c; not written in the project): its format "%s> %s"
    private void Chat(int place, string text)
    {
        var chat = RoomRules.Apply(Room, place, new RoomAct(RoomActKind.Chat, Text: text)).Chat;
        _chat.Clear();
        _chat.AddRange(chat);
    }

    // the room to every player in it, each with its place
    private void SendRoom()
    {
        var room = Room;
        for (var i = 0; i < _guests.Count; i++)
        {
            if (_guests[i].Peer is not null)
            {
                Send(_guests[i], Messages.Room(room, i + 1));
            }
        }
    }

    // the handshake: a player refused (another build, rules, rule mods; the password; the session full) is told why and its connection closed; a player
    // coming back (its token) gets its seat again; a new one waits in the room, or is seated in its own town once the game runs (a late join)
    private void Welcome(INetPeer peer, Hello hello)
    {
        var why = CheckGreeting(hello);
        var back = _guests.FirstOrDefault(g => g.Token == hello.Token && g.Peer is null && g.Seat is not null);
        if (why == Refusal.None && _guests.FirstOrDefault(g => g.Token == hello.Token && g.Peer is { } before && before != peer) is { } stale)
        {
            // the same player again before its old connection was found lost (a restart within the transport's time-out): the old one ends here
            var old = stale.Peer!;
            if (stale.Seat is null)
            {
                _guests.Remove(stale);
            }
            else
            {
                Drop(stale);
            }
            old.Close();
        }
        back ??= _guests.FirstOrDefault(g => g.Token == hello.Token && g.Peer is null && g.Seat is not null);
        if (why == Refusal.None && back is null && 1 + _guests.Count(g => g.Peer is not null || g.Seat is not null) >= MostPlayers)
        {
            why = Refusal.Full;
        }
        if (why != Refusal.None)
        {
            peer.Send(Messages.Refused(why, RefusalLine(why, hello.Rules), _rules), Delivery.Ordered);
            peer.Close();
            return;
        }
        if (back is not null)
        {
            back.Peer = peer;
            if (_campaign is not null) back.Hello = hello;
            Reconnect(back);
            return;
        }
        var guest = new Guest(hello, peer);
        _guests.Add(guest);
        if (Started && _campaign is not null)
        {
            ReturnFromInn(guest);
        }
        else if (Started)
        {
            Seat(guest);
            Announce(Words.Of("mp.world.joined", guest.Name));
        }
        else
        {
            SendRoom();
        }
    }

    // a player seated in its own town over its roster and files (the room's start town), welcomed and told the game runs
    private void Seat(Guest guest)
    {
        var hello = guest.Hello;
        var seed = (uint)(_guests.IndexOf(guest) + 2);
        var game = _game!;
        var town = TownGame.OfPlayer(game.Files ?? _files, hello.Roster, hello.TownFiles,
            _campaign is null ? bytes => guest.PendingRoster = bytes : _ => { }, seed);
        foreach (var (name, bytes) in hello.TownFiles)
        {
            guest.FilesSent[name] = bytes;
        }
        guest.Seat = game.AddSeat(town);
        var mouse = hello.Mouse ?? new WW.Runner.Menus.MouseSettings();
        if (_inTowns)
        {
            town.AllToInn(RoomOptions.StartTown);       // the start town, its hub a network game's (the seat made it one), every member at its inn (D4)
        }
        Tape?.Seat(guest.Seat.Number, hello.Name, hello.Roster, hello.TownFiles, seed, _inTowns, mouse);
        WelcomeSeat(guest);
    }

    private string RefusalLine(Refusal why, SessionRules player) => why switch
    {
        Refusal.Protocol => "another version of the session's messages",
        Refusal.Build => $"the host plays build {_rules.Build}, the player {player.Build}",
        Refusal.Rules => $"the host plays {_rules.Rules}, the player {player.Rules}",
        Refusal.RuleMods => $"the host plays the rule mods [{string.Join(", ", _rules.RuleMods)}], the player has [{string.Join(", ", player.RuleMods)}]",
        Refusal.Full => $"the session has its {MostPlayers} players",
        Refusal.Password => "the password is not the session's",
        Refusal.Banned => "the host banned the player from the session",
        Refusal.Campaign => Words["mp.campaign.refused"],
        Refusal.Roster => Words["mp.notice.badRoster"],
        _ => "",
    };

    private void SendFrame(Guest guest, in FrameOutput output)
    {
        // The channel is reliable. Wait for the first frame or a newer acknowledgement instead
        // of queuing more full copies. Roster and session messages still travel independently.
        // Once held controls expire, avoid filling the reliable channel with stale
        // views. Keep one change in flight so the guest can always acknowledge it.
        if (guest.Sent.Count >= (guest.Has == uint.MaxValue ? 1 : KeptFrames) ||
            (guest.SilentMs >= HoldInputMs && guest.Sent.Count > 1))
        {
            guest.Loops.Missed(output, guest.LastSent + 1);
            return;
        }
        var seat = guest.Seat!;
        var values = _game!.ValuesOf(seat);
        if (seat.InTown && seat.Town is { } town)
        {
            // the town's 3D pictures (the left box's member, a keeper) made here, as the host's own window makes its own (v17b: a player's box was empty)
            values = values with { Models = (guest.Models ??= new ScreenModels(town.Files)).Of(town, _ms) };
        }
        var overlay = seat.InTown ? WalkOverlay.Empty : seat.LastOverlay;
        // the world's left box: the member's snapshot dressed (PCBox_'s picture), in the world and under its screens, as the host's own window draws its own
        // (v18j: a player's box drew its member's live body, framed to its hung weapons, an off hand's blade out of the arch)
        var models = guest.Models ??= new ScreenModels(seat.Town?.Files ?? _files);
        if (!seat.InTown && _game.AtSeat<IReadOnlyDictionary<string, ScreenModel>?>(seat, () => models.Walk(_game), null) is { Count: > 0 } body)
        {
            values = values with { Models = body };
            overlay = overlay with { Values = overlay.Values with { Models = body } };
        }
        var sequence = ++guest.LastSent;
        var heard = output with { Music = guest.Loops.TakeMusic(output.Music) };
        var frame = NetFrame.Of(heard, overlay, values, Level(_game.Scene), seat.TakesEscape, guest.Loops.TakeStops());
        guest.Loops.Played(heard, sequence);
        var baseline = guest.Sent.TryGetValue(guest.Has, out var has) ? has.Frame : null;
        var change = FrameCodec.Encode(frame, baseline);
        // A slow guest may skip ticks. Only a gap in pictures actually sent means audio might still be on its way.
        var message = Messages.Frame(sequence, baseline is null ? uint.MaxValue : guest.Has, change);
        guest.Peer!.Send(message, Delivery.Frame);
        guest.Sent[sequence] = (frame, seat.TargetRevision, seat.Steered);
        (guest.Frames, guest.FrameBytes, guest.KeyFrames) = (guest.Frames + 1, guest.FrameBytes + message.Length, guest.KeyFrames + (baseline is null ? 1 : 0));
    }

    // Each seat has its own water buffer, and town frames have none. Use the world's scene for every seat.
    // An encounter can append model names without changing the level.
    private byte[] Level(WalkScene scene)
    {
        var models = scene.ModelNames;
        if (_level is not { } level || !ReferenceEquals(level.Scene, scene) || level.Named != models.Count)
        {
            _level = level = (scene, models.Count, NetFrame.Level(models, scene.BspNames, scene.LevelWater));
        }
        return level.Bytes;
    }

    private static void Send(Guest guest, byte[] message)
    {
        guest.Peer?.Send(message, Delivery.Ordered);
        guest.OtherBytes += message.Length;
    }

    /// <inheritdoc/>
    public void Dispose() => _endpoint.Dispose();

    // one player: its greeting, its connection, its seat, its Ready box, its inputs waiting, the frames it was sent
    // new: the controller's player table (PlayerIndex_ and its rows, network.c) with what the network adds
    private sealed class Guest(Hello hello, INetPeer peer)
    {
        private PlayerInputs _inputs = new();
        private FrameInput _last = new(0, 0, 0, 0, 0, -1);

        public Hello Hello { get; set; } = hello;

        public bool Waiting => _inputs.Waiting;

        public bool Leaving { get; set; }
        public bool WantsInn { get; set; }

        public string Name => Hello.Name;

        public string Token => Hello.Token;

        public INetPeer? Peer { get; set; } = peer;

        public WalkSeat? Seat { get; set; }

        public bool Ready { get; set; }

        // its roster's first member's portrait (the room's face)
        public int Portrait { get; } = RoomPlayer.PortraitOf(hello.Roster);

        // the 3D pictures of its town's screens (their animations), made when its town is first sent
        public ScreenModels? Models { get; set; }

        // the host's frame time since the player's last message
        public int SilentMs { get; set; }

        // the last frame the player has (uint.MaxValue: none yet), the frames sent and kept to change against, the last sent
        public uint Has { get; private set; } = uint.MaxValue;

        public Dictionary<uint, (NetFrame Frame, uint Revision, int Steered)> Sent { get; } = [];

        public uint LastSent { get; set; }
        public LoopStops Loops { get; private set; } = new();

        // the roster to send back (null: none waiting), and the town's files as the player has them
        public byte[]? PendingRoster { get; set; }

        public Dictionary<string, byte[]> FilesSent { get; } = new(StringComparer.OrdinalIgnoreCase);

        public int Frames { get; set; }

        public long FrameBytes { get; set; }

        public int KeyFrames { get; set; }

        public long OtherBytes { get; set; }

        // Keep the displayed frame's target revision even after a later acknowledgement retires its picture.
        public void Arrived(uint has, FrameInput input)
        {
            if (Sent.TryGetValue(has, out var sent) && has != Has)
            {
                Has = has;
                foreach (var old in Sent.Keys.Where(n => n < has).ToArray())
                {
                    Sent.Remove(old);
                }
            }
            // The input queue checks the age and the member again when playing the action.
            if ((input.Commands & (WalkCommands.StrategicStep | WalkCommands.Interact)) != 0 && sent.Frame is null)
            {
                return;
            }
            _inputs.Add(input, sent.Revision, sent.Steered, has);
        }

        // this frame's input of the player: the one waiting, else its last held; the host's frame time and number (the world's clock is the host's); none
        // while it is away
        public FrameInput Take(in FrameInput host, WalkGame game)
        {
            var idle = Peer is null || (!Waiting && SilentMs >= HoldInputMs);
            _last = idle ? new FrameInput(0, 0, 0, _last.MouseX, _last.MouseY, -1) { WideColumns = _last.WideColumns }
                : _inputs.Take(_last, Seat?.Steered ?? -1, LastSent);
            var input = _last with { FrameNumber = host.FrameNumber, ElapsedMilliseconds = host.ElapsedMilliseconds };
            return game.CheckTarget(input, _inputs.Revision);
        }

        // A returning player keeps their seat and character. Pictures and pending input belong to one connection.
        public void ClearHistory()
        {
            Leaving = WantsInn = false;
            Has = uint.MaxValue;
            Sent.Clear();
            Loops = new LoopStops();
            Models = null;
            FilesSent.Clear();
            PendingRoster = null;
            _inputs = new PlayerInputs();
            _last = new FrameInput(0, 0, 0, 0, 0, -1);
            SilentMs = 0;
        }
    }
}
