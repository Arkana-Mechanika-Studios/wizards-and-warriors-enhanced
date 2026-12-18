using System.Net;
using System.Net.Sockets;
using LiteNetLib;
using LiteNetLib.Utils;

namespace WW.Net;

/// <summary>
/// The session's network over UDP (LiteNetLib, MIT): a host listening on a port (IPv4 and IPv6), or a player connected to a host by its address (an IPv4 or
/// IPv6 address, or a name). The host answers the LAN's broadcast with its session's line (<see cref="LanDiscovery"/>). Its events come from
/// <see cref="Poll"/> on the caller's thread; LiteNetLib's own thread only moves the datagrams.
/// </summary>
// new: no original counterpart; replaces the original's DirectPlay TCP/IP service provider (dpcon.c) (D1 of the design note: UDP, TCP/IP only)
public sealed class UdpEndpoint : INetEndpoint
{
    /// <summary>The port a host listens on unless told otherwise.</summary>
    public const int DefaultPort = 27960;

    // the connection's key: a socket that is not this game's is refused before any message
    private const string Key = "WW-Enhanced-session";

    private readonly EventBasedNetListener _listener = new();
    private readonly NetManager _manager;
    private readonly Dictionary<int, UdpPeer> _peers = [];
    // the connections this side closed, ended once their grace is over (Poll)
    private readonly List<UdpPeer> _closing = [];
    private Func<byte[]>? _lanAnswer;

    private UdpEndpoint(int disconnectMs)
    {
        _manager = new NetManager(_listener) { EnableStatistics = true, DisconnectTimeout = disconnectMs, UnconnectedMessagesEnabled = true, BroadcastReceiveEnabled = true, IPv6Enabled = true };
        _listener.ConnectionRequestEvent += request => request.AcceptIfKey(Key);
        _listener.PeerConnectedEvent += peer => Connected?.Invoke(PeerOf(peer));
        _listener.NetworkReceiveEvent += (peer, reader, _, _) =>
        {
            var message = reader.GetRemainingBytes();
            reader.Recycle();
            if (PeerOf(peer) is { Closing: false } from)
            {
                Received?.Invoke(from, message);                    // a connection this side closed says nothing more
            }
        };
        _listener.PeerDisconnectedEvent += (peer, info) =>
        {
            var gone = PeerOf(peer);
            gone.Left = info.Reason == DisconnectReason.RemoteConnectionClose;     // the other side closed it (a player left), not a time-out
            _peers.Remove(peer.Id);
            _closing.Remove(gone);
            Disconnected?.Invoke(gone);
        };
        _listener.NetworkReceiveUnconnectedEvent += (from, reader, type) =>
        {
            var message = reader.GetRemainingBytes();
            reader.Recycle();
            if (_lanAnswer is { } answer && LanDiscovery.IsQuestion(message))
            {
                _manager.SendUnconnectedMessage(answer(), from);
            }
        };
    }

    /// <summary>A host listening on <paramref name="port"/>; <paramref name="lanAnswer"/> makes its line for a LAN's question (null: it does not answer).</summary>
    /// <param name="port">The UDP port (0: any free one, read back from <see cref="Port"/>).</param>
    /// <param name="lanAnswer">The session's line, made when asked.</param>
    /// <param name="disconnectMs">How long a silent connection lasts before it is lost.</param>
    public static UdpEndpoint Listen(int port, Func<byte[]>? lanAnswer = null, int disconnectMs = 10000)
    {
        var endpoint = new UdpEndpoint(disconnectMs) { _lanAnswer = lanAnswer };
        if (!endpoint._manager.Start(port))
        {
            throw new SocketException((int)SocketError.AddressAlreadyInUse);
        }
        return endpoint;
    }

    /// <summary>A player's connection to the host at <paramref name="address"/> (an address or a name) and <paramref name="port"/>.</summary>
    public static UdpEndpoint Connect(string address, int port, int disconnectMs = 10000)
    {
        var endpoint = new UdpEndpoint(disconnectMs);
        endpoint._manager.Start();
        endpoint._manager.Connect(address, port, Key);
        return endpoint;
    }

    /// <summary>The bytes this endpoint's socket sent, with LiteNetLib's headers, acknowledgements and resends.</summary>
    public long BytesSent => _manager.Statistics.BytesSent;

    /// <summary>The port this endpoint's socket is bound to.</summary>
    public int Port => _manager.LocalPort;

    /// <inheritdoc/>
    public event Action<INetPeer>? Connected;

    /// <inheritdoc/>
    public event Action<INetPeer, byte[]>? Received;

    /// <inheritdoc/>
    public event Action<INetPeer>? Disconnected;

    /// <inheritdoc/>
    /// <remarks>LiteNetLib discards queued messages on disconnect, so allow time for delivery first.</remarks>
    public void Poll()
    {
        _manager.PollEvents();
        var now = Environment.TickCount64;
        foreach (var peer in _closing.Where(p => now >= p.CloseAt).ToArray())
        {
            _closing.Remove(peer);
            peer.End();
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _manager.Stop();

    private UdpPeer PeerOf(NetPeer peer)
    {
        if (!_peers.TryGetValue(peer.Id, out var known))
        {
            _peers[peer.Id] = known = new UdpPeer(peer, _closing.Add);
        }
        return known;
    }

    // new: no original counterpart; a LiteNetLib peer as the session's; its close waits its grace (the endpoint's Poll ends it), so that what was sent
    // before it still goes
    private sealed class UdpPeer(NetPeer peer, Action<UdpPeer> closed) : INetPeer
    {
        // When to disconnect (Environment.TickCount64), null while open.
        public long? CloseAt { get; private set; }

        public bool Closing => CloseAt is not null;

        public int Id => peer.Id;

        public long BytesSent { get; private set; }

        public void Send(ReadOnlySpan<byte> message, Delivery delivery)
        {
            BytesSent += message.Length;
            peer.Send(message, delivery == Delivery.Frame ? DeliveryMethod.ReliableUnordered : DeliveryMethod.ReliableOrdered);
        }

        public void Close(int graceMs)
        {
            if (!Closing)
            {
                CloseAt = Environment.TickCount64 + graceMs;
                closed(this);
            }
        }

        // the grace is over: the connection ends (the other side sees it closed)
        public void End() => peer.Disconnect();

        public bool Left { get; set; }

        public int PingMs => peer.RoundTripTime;
    }

    /// <summary>A datagram's sending for the LAN's question (the discovery's own socket).</summary>
    internal static void Broadcast(NetManager manager, byte[] question, int port)
    {
        var writer = new NetDataWriter();
        writer.Put(question);
        manager.SendBroadcast(writer, port);
    }
}
