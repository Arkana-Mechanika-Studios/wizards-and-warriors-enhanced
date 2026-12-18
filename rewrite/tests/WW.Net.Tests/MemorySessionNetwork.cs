using System.Net;
using System.Net.Sockets;
using WW.Runner.Menus;

namespace WW.Net.Tests;

/// <summary>The in-memory network as the menus use it: one host, its LAN answer read as the sessions found.</summary>
internal sealed class MemorySessionNetwork : ISessionNetwork
{
    private readonly MemoryNetwork _network = new();
    private Func<byte[]>? _answer;

    /// <summary>The players' endpoints, in the order they connected.</summary>
    public List<INetEndpoint> Ends { get; } = [];

    public bool PortBusy { get; set; }

    public INetEndpoint Listen(int port, Func<byte[]> lanAnswer)
    {
        if (PortBusy) throw new SocketException((int)SocketError.AddressAlreadyInUse);
        _answer = lanAnswer;
        return _network.Listen();
    }

    public INetEndpoint Connect(string address, int port)
    {
        var end = _network.Connect();
        Ends.Add(end);
        return end;
    }

    public IReadOnlyList<SessionLine> Find(string address, int port) =>
        _answer is { } answer && LanDiscovery.ReadAnswer(new IPEndPoint(IPAddress.Loopback, port), answer()) is { } s
            ? [new SessionLine("127.0.0.1", port, s.Name, s.Players, s.Controller, s.Locked, s.Build) { Campaign = s.Campaign }]
            : [];
}
