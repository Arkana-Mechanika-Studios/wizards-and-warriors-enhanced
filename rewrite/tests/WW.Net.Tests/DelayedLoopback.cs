using System.Net;
using System.Net.Sockets;

namespace WW.Net.Tests;

// Test-only link between two local sockets. Delay and drop the UDP packets themselves
// so the real transport handles retries, fragmentation and ordering.
internal sealed class DelayedLoopback : IDisposable
{
    private readonly UdpClient _socket = new(new IPEndPoint(IPAddress.Loopback, 0));
    // A later packet with a shorter delay can pass an earlier one. Break ties in arrival order.
    private readonly PriorityQueue<(IPEndPoint To, byte[] Data), (long Due, int Order)> _pending = new();
    private readonly IPEndPoint _host;
    private readonly IPEndPoint _guest;
    private int _order;
    private bool _guestClosed;

    public DelayedLoopback(int hostPort)
    {
        // A retransmission burst can exceed the default 64 KiB between two polls.
        // Leave room for it so the relay controls the packet loss.
        _socket.Client.ReceiveBufferSize = 512 * 1024;
        _host = new IPEndPoint(IPAddress.Loopback, hostPort);
        var local = (IPEndPoint)_socket.Client.LocalEndPoint!;
        Guest = UdpEndpoint.Connect("127.0.0.1", local.Port);
        _guest = new IPEndPoint(IPAddress.Loopback, Guest.Port);
    }

    public UdpEndpoint Guest { get; }
    public int DelayMs { get; set; }
    public int JitterMs { get; set; }
    public int DropEvery { get; set; }
    public bool Blocked { get; set; }
    public int Dropped => ToHost.Dropped + ToGuest.Dropped;
    public int PeakBatchBytes { get; set; }
    public Direction ToHost { get; } = new();
    public Direction ToGuest { get; } = new();

    // Count each direction separately so a busy host cannot mask a clean return path.
    public sealed class Direction
    {
        private int _packets;
        public int Dropped { get; private set; }
        public int ShortestDelay { get; private set; } = int.MaxValue;
        public int LongestDelay { get; private set; }

        // Start a measurement without changing which packet will be lost next.
        public void ResetMeasurements()
        {
            Dropped = 0;
            ShortestDelay = int.MaxValue;
            LongestDelay = 0;
        }

        internal int? NextDelay(DelayedLoopback link)
        {
            _packets++;
            if (link.Blocked || (link.DropEvery > 0 && _packets % link.DropEvery == 0))
            {
                Dropped++;
                return null;
            }
            // Repeat a short pattern to exercise different arrival times without a random seed.
            var delay = link.DelayMs + (_packets % 3) * link.JitterMs / 2;
            ShortestDelay = Math.Min(ShortestDelay, delay);
            LongestDelay = Math.Max(LongestDelay, delay);
            return delay;
        }
    }

    public void Pump()
    {
        var now = Environment.TickCount64;
        var source = new IPEndPoint(IPAddress.Loopback, 0);
        var bytes = 0;
        while (_socket.Available > 0)
        {
            var data = _socket.Receive(ref source);
            if (!source.Equals(_host) && !source.Equals(_guest))
            {
                continue;
            }
            bytes += data.Length;
            var fromHost = source.Equals(_host);
            var direction = fromHost ? ToGuest : ToHost;
            if (direction.NextDelay(this) is { } delay)
            {
                _pending.Enqueue((fromHost ? _guest : _host, data), (now + delay, _order++));
            }
        }
        PeakBatchBytes = Math.Max(PeakBatchBytes, bytes);
        while (_pending.TryPeek(out var packet, out var delivery) && delivery.Due <= now)
        {
            _pending.Dequeue();
            if (!_guestClosed || packet.To.Equals(_host))
            {
                _socket.Send(packet.Data, packet.To);
            }
        }
    }

    // Keep forwarding the disconnect to the host. A late reply to the closed guest
    // port would cause the relay's next receive to fail on Windows.
    public void DisconnectGuest()
    {
        if (!_guestClosed)
        {
            Guest.Dispose();
            _guestClosed = true;
        }
    }

    public void Dispose()
    {
        DisconnectGuest();
        _socket.Dispose();
    }
}
