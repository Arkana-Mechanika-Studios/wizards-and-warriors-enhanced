using WW.HostApi;
using WW.Runner.Menus;
using WW.Runner.Screens;

namespace WW.Net;

/// <summary>
/// A player's side of a session: it greets the host (<see cref="Hello"/>), sends each frame's input with the last frame it has, and keeps the frames the host
/// sends (each a change from one it has). Its host draws <see cref="Latest"/>. The roster and the town's files the host sends back are handed to
/// <see cref="RosterReturned"/> and <see cref="FilesReturned"/> (the player's own, D3). Before the game starts the player waits in the host's game room
/// (<see cref="Room"/>, <see cref="Act"/>); a host gone silent for a minute is lost as a closed connection is (<see cref="Silent"/>).
/// </summary>
// new: no original counterpart; the original's player machine ran its own town and its world from DirectPlay's messages (network.c), ours draws the host's frames
public sealed class NetGuest : IDisposable
{
    // the frames kept to decode the host's changes against: the host changes against the last frame this side said it has
    private const int KeptFrames = 128;

    // Both sides allow the same time for a large roster to arrive over a slow connection.
    internal const int LeaveTimeoutMs = 5000;

    private readonly INetEndpoint _endpoint;
    private readonly Hello _hello;

    internal CampaignLogin? Login { get; init; }
    private bool _answered;
    private readonly SortedDictionary<uint, NetFrame> _frames = [];
    private INetPeer? _host;
    private bool _leaveRequested;
    private uint _latest = uint.MaxValue;

    /// <summary>A player connecting through <paramref name="endpoint"/>, greeting the host with <paramref name="hello"/> once connected.</summary>
    public NetGuest(INetEndpoint endpoint, Hello hello)
    {
        (_endpoint, _hello) = (endpoint, hello);
        endpoint.Connected += peer =>
        {
            _host = peer;
            if (!InCampaign) peer.Send(Messages.Of(hello), Delivery.Ordered);
        };
        endpoint.Received += Received;
        endpoint.Disconnected += _ =>
        {
            if (!Lost && Refused is null && !FinalRosterReceived)
            {
                Log($"session: the connection to the host closed (frame {Number()})");
            }
            (Lost, _host) = (true, null);
        };
        _frameLog = new GuestLog(line => Log(line));
    }

    /// <summary>The player's log (v19c: its joining, its world, the creatures it is sent, its member's death, its leaving); none by default.</summary>
    public Action<string> Log { get; init; } = _ => { };

    private readonly GuestLog _frameLog;

    // the newest frame's number for a line, "none" before the first
    private string Number() => _latest == uint.MaxValue ? "none" : _latest.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The player leaves the session (its menu's Leave, the program closed): a line in its log; the connection closes with <see cref="Dispose"/>.</summary>
    public void Leaving() => Log($"session: leaving the session (frame {Number()})");

    /// <summary>Ask the host to return the character to town. Keep polling until the final roster arrives or the wait expires.</summary>
    public void RequestLeave()
    {
        if (!Closing && !InnPending && _host is { } host && Seat is not null)
        {
            _leaveRequested = true;
            host.Send(Messages.Leave(), Delivery.Ordered);
        }
    }

    /// <summary>The final roster reached the player's roster handler.</summary>
    public bool FinalRosterReceived { get; private set; }

    /// <summary>A kick or disconnect must not open a local town over a failed checkpoint.</summary>
    internal bool RosterWriteFailed { get; private set; }

    /// <summary>The host chose to end the session and is waiting for final roster writes.</summary>
    public bool HostEnding { get; private set; }

    /// <summary>Campaign guests never use their personal save writers, even on a failed join.</summary>
    public bool InCampaign => _hello.Campaign is not null;

    /// <summary>The confirmed checkpoint number. Zero means the host has not saved yet.</summary>
    public int CampaignGeneration { get; private set; }

    internal bool CampaignEnded { get; private set; }

    /// <summary>Wait for the host to finish earlier inputs before leaving the campaign.</summary>
    public bool InnPending { get; private set; }

    internal bool StayedAtInn { get; private set; }

    /// <summary>Ask to leave this seat at an inn. Only the host can confirm it is safe.</summary>
    public void RequestInn()
    {
        if (!InCampaign || Closing || InnPending || _host is not { } host || Seat is null) return;
        InnPending = true;
        host.Send(Messages.StayAtInn(), Delivery.Ordered);
    }

    internal SessionRules Rules => _hello.Rules;

    private bool Closing => _leaveRequested || HostEnding;

    /// <summary>The seat the host gave this player, null until welcomed.</summary>
    public int? Seat { get; private set; }

    /// <summary>The player's number in the session (the host's is 1).</summary>
    public int Player { get; private set; }

    /// <summary>Why the host refused this player, and its line; null while not refused.</summary>
    public (Refusal Why, string Line)? Refused { get; private set; }

    /// <summary>The host kicked this player (R6): its reason (empty: none given) and whether it is banned; null while not kicked.</summary>
    public (string Reason, bool Banned)? Kicked { get; private set; }

    /// <summary>The host's build, rules and rule mods, sent with a refusal; null otherwise.</summary>
    public SessionRules? HostRules { get; private set; }

    /// <summary>The connection was lost (or refused, or the host went silent: <see cref="Silent"/>).</summary>
    public bool Lost { get; private set; }

    /// <summary>The game room as the host last sent it, and this player's place in it; null before the first.</summary>
    public (RoomState Room, int Place)? Room { get; private set; }

    /// <summary>The host started the game: this player's frames come.</summary>
    public bool Started { get; private set; }

    /// <summary>How long the host may send nothing before it is taken as lost (its frames come every frame once the game runs).</summary>
    public int TimeOutMs { get; init; } = NetHost.DefaultTimeOutMs;

    // the time since the host's last message
    private int _silentMs;

    /// <summary>
    /// The player's time passed with nothing from the host: once it reaches <see cref="TimeOutMs"/> the host is lost (the connection closed), as the original's
    /// player took a controller gone silent.
    /// </summary>
    // orig: CheckForTimeouts_ (network.c; not written in the project), HostLost_: ReturnToTown_(0x12) on the player's machine
    public void Silent(int ms)
    {
        if (Lost || (_silentMs += ms) < TimeOutMs)
        {
            return;
        }
        Lost = true;
        Log($"session: the host sent nothing for {TimeOutMs / 1000} s: lost (frame {Number()})");
        _endpoint.Dispose();
    }

    /// <summary>An act of this player in the game room (Ready, a chat line, Exit), sent to the host.</summary>
    public void Act(RoomAct act) => _host?.Send(Messages.Act(act), Delivery.Ordered);

    /// <summary>The newest frame received, null before the first.</summary>
    public NetFrame? Latest => _latest == uint.MaxValue ? null : _frames[_latest];

    /// <summary>The frames received, and the frames that could not be read (a change against a frame not kept).</summary>
    public (int Received, int Unreadable) Counts { get; private set; }

    /// <summary>Drain pending frames in host order. Windowed guests use <see cref="PlayArrived"/>.</summary>
    public IReadOnlyList<NetFrame> TakeArrived()
    {
        if (_arrived.Count == 0)
        {
            return [];
        }
        SortArrivals();
        var arrived = _arrived.ToArray();
        _arrived.Clear();
        return arrived;
    }

    private readonly List<NetFrame> _arrived = [];
    private uint? _lastPlayed;
    private int _waitingTurns;
    private readonly LoopStops _loops = new();

    private void SortArrivals() => _arrived.Sort((a, b) => a.Sequence.CompareTo(b.Sequence));

    // new: Windowed guests play audio in host order while drawing the newest picture immediately.
    /// <summary>Play one frame of sound effects and music.</summary>
    public delegate void PlayAudio(in SoundFrame sounds, in MusicRequest music);

    /// <summary>Play each frame's audio once. Allow a short wait for a missing frame without delaying input or drawing.</summary>
    public void PlayArrived(PlayAudio play)
    {
        // Reliable frames can pass one another. Bound the wait if a frame was unreadable or the host skipped a number.
        const int MaxWaitTurns = 6;
        SortArrivals();
        var consumed = 0;
        foreach (var frame in _arrived)
        {
            if (frame.Sequence <= _lastPlayed)
            {
                _loops.Missed(frame.Output(), frame.Sequence);
                _loops.PlayLate(play);
                consumed++;
                continue;
            }
            if (frame.Sequence > _lastPlayed + 1 && _waitingTurns < MaxWaitTurns && _arrived.Count - consumed < MaxWaitTurns)
            {
                _waitingTurns++;
                play(default, default);
                break;
            }
            var output = frame.Output();
            _loops.Played(output, frame.Sequence);
            play(output.Sounds, output.Music);
            _lastPlayed = frame.Sequence;
            _waitingTurns = 0;
            consumed++;
        }
        _arrived.RemoveRange(0, consumed);
    }

    /// <summary>The roster the host sent back (the player's to keep).</summary>
    public Action<byte[]>? RosterReturned { get; set; }

    /// <summary>The town's files the host sent back, by name.</summary>
    public Action<IReadOnlyDictionary<string, byte[]>>? FilesReturned { get; set; }

    /// <summary>Takes what arrived.</summary>
    public void Poll() => _endpoint.Poll();

    /// <summary>Send input based on the newest frame received, for a client without a separate drawing step.</summary>
    public void Send(in FrameInput input) => Send(input, Latest);

    /// <summary>Acknowledge the frame actually drawn when reading this input, even if a newer one arrived during polling.</summary>
    public void Send(in FrameInput input, NetFrame? drawn)
    {
        if (!Closing && !InnPending && _host is { } host && Seat is not null)
        {
            host.Send(Messages.Input(drawn?.Sequence ?? uint.MaxValue, input), Delivery.Ordered);
        }
    }

    private void Received(INetPeer peer, byte[] message)
    {
        var (kind, r) = Messages.Open(message);
        _silentMs = 0;
        using (r)
        {
            switch (kind)
            {
                case MessageKind.CampaignChallenge when InCampaign && !_answered && Login is not null:
                    _answered = true;
                    try { peer.Send(Login.Answer(_hello, message), Delivery.Ordered); }
                    catch (Exception error) when (CampaignStore.IsFileError(error) || error is ArgumentException)
                    {
                        Refused = (Refusal.Campaign, "");
                        peer.Close();
                    }
                    finally { Login.Dispose(); }
                    break;
                case MessageKind.Room:
                    var (room, place) = Messages.ReadRoom(r);
                    Room = (room, place);
                    break;
                case MessageKind.Started:
                    Started = true;
                    break;
                case MessageKind.Welcome:
                    (Seat, Player) = (r.ReadInt32(), r.ReadInt32());
                    Log($"session: joined as {_hello.Name}: seat {Seat}, player {Player}");
                    break;
                case MessageKind.Refused:
                    Refused = ((Refusal)r.ReadByte(), r.ReadString());
                    HostRules = Messages.ReadHostRules(r);
                    break;
                case MessageKind.Frame when !Closing:
                    Frame(r.ReadUInt32(), r.ReadUInt32(), message.AsSpan(1 + 8));
                    break;
                case MessageKind.CampaignSaved when InCampaign && Seat is not null:
                    CampaignGeneration = r.ReadInt32();
                    break;
                case MessageKind.InnReply when InnPending:
                    InnPending = false;
                    StayedAtInn = r.ReadBoolean();
                    if (StayedAtInn) CampaignEnded = true;
                    break;
                case MessageKind.CampaignEnded when InCampaign:
                    CampaignEnded = true;
                    break;
                case MessageKind.HostEnding when !InCampaign && Seat is not null:
                    HostEnding = true;
                    break;
                case MessageKind.Roster when !InCampaign && !FinalRosterReceived:
                case MessageKind.FinalRoster when !InCampaign && _leaveRequested && !FinalRosterReceived:
                    ReceiveRoster(r, HostEnding || kind == MessageKind.FinalRoster);
                    if (HostEnding && FinalRosterReceived)
                    {
                        peer.Send(Messages.RosterSaved(), Delivery.Ordered);
                    }
                    break;
                case MessageKind.TownFiles when !InCampaign:
                    FilesReturned?.Invoke(Messages.ReadFiles(r));
                    break;
                case MessageKind.Kicked:
                    Kicked = (r.ReadString(), r.ReadBoolean());
                    Log($"session: {(Kicked.Value.Banned ? "banned" : "kicked")} by the host (frame {Number()})");
                    break;
            }
        }
    }

    // Never replace a checkpoint with part of a roster, or confirm it before the handler finishes.
    private void ReceiveRoster(BinaryReader reader, bool final)
    {
        RosterWriteFailed = RosterReturned is not null;
        var stream = reader.BaseStream;
        if (stream.Length - stream.Position < sizeof(int))
        {
            return;
        }
        var length = reader.ReadInt32();
        if (length <= 0 || length != stream.Length - stream.Position)
        {
            return;
        }
        var roster = reader.ReadBytes(length);
        if (!TownGame.IsCompleteRoster(roster))
        {
            Log("session: incomplete roster ignored");
            return;
        }
        if (RosterReturned is not { } write)
        {
            return;
        }
        try
        {
            write(roster);
            RosterWriteFailed = false;
            FinalRosterReceived = final;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Log($"session: roster write failed ({error.Message})");
        }
    }

    // a frame: decoded against the frame it changes (kept), kept itself; the newest is the one drawn
    private void Frame(uint number, uint baseline, ReadOnlySpan<byte> change)
    {
        NetFrame? before = null;
        if (baseline != uint.MaxValue && !_frames.TryGetValue(baseline, out before))
        {
            Counts = (Counts.Received + 1, Counts.Unreadable + 1);
            return;
        }
        Counts = (Counts.Received + 1, Counts.Unreadable);
        if (_frames.ContainsKey(number))
        {
            return;
        }
        var frame = FrameCodec.Decode(change, before);
        frame.Sequence = number;
        _frames.Add(number, frame);
        _arrived.Add(frame);
        if (_latest == uint.MaxValue || number > _latest)
        {
            if (_latest == uint.MaxValue)
            {
                Log($"session: first frame {number}");
            }
            _latest = number;
            _frameLog.Frame(frame, number);
        }
        while (_frames.Count > KeptFrames)
        {
            _frames.Remove(_frames.Keys.First());
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Login?.Dispose();
        _endpoint.Dispose();
    }
}
