namespace WW.Net;

/// <summary>How a message travels.</summary>
// new: no original counterpart (DirectPlay's guaranteed and unguaranteed sends, network.c, as two kinds)
public enum Delivery
{
    /// <summary>Reliable and in order: the handshake, the inputs, the rosters, the session's events.</summary>
    Ordered,
    /// <summary>Reliable, in any order: the frames (a newer one may pass an older; each names the frame it changes, which the player keeps).</summary>
    Frame,
}

/// <summary>The other end of a connection.</summary>
// new: no original counterpart
public interface INetPeer
{
    /// <summary>The connection's number on this side.</summary>
    int Id { get; }

    /// <summary>Sends a message.</summary>
    void Send(ReadOnlySpan<byte> message, Delivery delivery);

    /// <summary>Stop receiving now. Give queued messages up to the requested time to reach the other side.</summary>
    void Close(int graceMs = 1000);

    /// <summary>Once its connection is gone: the other side closed it itself (a player left on purpose), not lost to a time-out or a cut.</summary>
    bool Left { get; }

    /// <summary>The bytes sent to this peer so far, as the transport counts them (with its own headers where it has any).</summary>
    long BytesSent { get; }

    /// <summary>The connection's round trip in milliseconds, as the transport last measured it (0 where it measures none).</summary>
    int PingMs { get; }
}

/// <summary>
/// One side of the session's network: a host listening for players, or a player's connection to its host. Its events come only from <see cref="Poll"/>, on
/// the caller's thread (the game is not thread-safe).
/// </summary>
// new: no original counterpart (DirectPlay's session, dpcon.c and network.c, as an interface the tests replace)
public interface INetEndpoint : IDisposable
{
    /// <summary>A connection opened (the host: a player came; a player: the host answered).</summary>
    event Action<INetPeer>? Connected;

    /// <summary>A message arrived.</summary>
    event Action<INetPeer, byte[]>? Received;

    /// <summary>A connection closed or was lost.</summary>
    event Action<INetPeer>? Disconnected;

    /// <summary>Delivers what arrived since the last call to the events.</summary>
    void Poll();
}

/// <summary>
/// An in-memory network for tests: a host's endpoint and players' endpoints in one process, each message delivered whole at the receiver's next
/// <see cref="INetEndpoint.Poll"/>. A player's endpoint can be cut (<see cref="Cut"/>) as a lost connection; the host's closed loses every player's.
/// </summary>
// new: no original counterpart; the design note's section 8 (a host and clients over an in-memory transport)
public sealed class MemoryNetwork
{
    private MemoryEnd? _host;

    /// <summary>The host's endpoint.</summary>
    public INetEndpoint Listen() => _host = new MemoryEnd();

    /// <summary>A player's endpoint, connected to the host (its Connected event at both ends' next poll).</summary>
    public INetEndpoint Connect()
    {
        var host = _host ?? throw new InvalidOperationException("no host listens");
        var player = new MemoryEnd();
        var toHost = new MemoryPeer(host.NextId(), host);        // the host's view of the player, held by the host
        var toPlayer = new MemoryPeer(1, player);                // the player's view of the host, held by the player
        (toHost.Other, toPlayer.Other) = (toPlayer, toHost);
        host.Held.Add(toHost);
        host.Queue(() => host.RaiseConnected(toHost));
        player.Queue(() => player.RaiseConnected(toPlayer));
        player.HostPeer = toPlayer;
        return player;
    }

    /// <summary>Cuts a player's connection: both sides see it lost.</summary>
    public static void Cut(INetEndpoint player)
    {
        if (player is MemoryEnd { HostPeer: { } peer })
        {
            peer.Close(lost: true);
        }
    }

    // new: no original counterpart; one side of the in-memory network
    private sealed class MemoryEnd : INetEndpoint
    {
        private readonly Queue<Action> _arrived = new();
        private int _ids;

        public MemoryPeer? HostPeer { get; set; }

        // a host's connections to its players (closed with it)
        public List<MemoryPeer> Held { get; } = [];

        public event Action<INetPeer>? Connected;

        public event Action<INetPeer, byte[]>? Received;

        public event Action<INetPeer>? Disconnected;

        public int NextId() => ++_ids;

        public void Queue(Action act) => _arrived.Enqueue(act);

        public void RaiseConnected(INetPeer peer) => Connected?.Invoke(peer);

        public void RaiseReceived(INetPeer peer, byte[] message) => Received?.Invoke(peer, message);

        public void RaiseDisconnected(INetPeer peer) => Disconnected?.Invoke(peer);

        public void Poll()
        {
            for (var n = _arrived.Count; n > 0; n--)
            {
                _arrived.Dequeue()();
            }
        }

        public void Dispose()
        {
            HostPeer?.Close(lost: false);
            Held.ForEach(p => p.Close(lost: false));
        }
    }

    // one side's view of a connection, held by that side's end: a send queues the message at the other side's end
    // new: no original counterpart
    private sealed class MemoryPeer(int id, MemoryEnd holder) : INetPeer
    {
        private bool _closed;

        public int Id { get; } = id;

        public MemoryPeer? Other { get; set; }

        // the end that holds this peer
        public MemoryEnd Holder { get; } = holder;

        public long BytesSent { get; private set; }

        public void Send(ReadOnlySpan<byte> message, Delivery delivery)
        {
            if (_closed || Other is not { } other)
            {
                return;
            }
            BytesSent += message.Length;
            var copy = message.ToArray();
            other.Holder.Queue(() => other.Holder.RaiseReceived(other, copy));
        }

        public bool Left { get; private set; }

        public int PingMs => 0;

        // Queued messages are already at the other end in memory.
        public void Close(int graceMs) => Close(lost: false);

        // closed by this side (the other side's view then left on purpose), or lost (a cut: neither left)
        public void Close(bool lost)
        {
            if (_closed || Other is not { } other)
            {
                return;
            }
            (_closed, other._closed, other.Left) = (true, true, !lost);
            Holder.Queue(() => Holder.RaiseDisconnected(this));
            other.Holder.Queue(() => other.Holder.RaiseDisconnected(other));
        }
    }
}
