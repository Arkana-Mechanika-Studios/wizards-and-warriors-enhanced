using WW.Runner.Menus;

namespace WW.Net;

/// <summary>The network a session's menus use: a host's endpoint, a player's connection, the sessions found at an address or on the LAN.</summary>
// new: no original counterpart; DirectPlay's service provider (dpcon.c) as an interface the tests replace (UdpSessionNetwork is the program's)
public interface ISessionNetwork
{
    /// <summary>A host listening on <paramref name="port"/>, answering a LAN's question with <paramref name="lanAnswer"/>'s line.</summary>
    INetEndpoint Listen(int port, Func<byte[]> lanAnswer);

    /// <summary>A player's connection to the host at <paramref name="address"/> and <paramref name="port"/>.</summary>
    INetEndpoint Connect(string address, int port);

    /// <summary>The sessions answering at <paramref name="address"/> (empty: the LAN's broadcast) on <paramref name="port"/>; may take half a second.</summary>
    IReadOnlyList<SessionLine> Find(string address, int port);
}

/// <summary>The program's network: UDP (LiteNetLib) with the LAN's broadcast.</summary>
// new: no original counterpart (D1 of the design note: TCP/IP only, over UDP)
public sealed class UdpSessionNetwork : ISessionNetwork
{
    /// <inheritdoc/>
    public INetEndpoint Listen(int port, Func<byte[]> lanAnswer) => UdpEndpoint.Listen(port, lanAnswer);

    /// <inheritdoc/>
    public INetEndpoint Connect(string address, int port) => UdpEndpoint.Connect(address, port);

    /// <inheritdoc/>
    public IReadOnlyList<SessionLine> Find(string address, int port) =>
        [.. LanDiscovery.Find(port, 500, address).Select(s => new SessionLine(s.Address.Address.ToString(), s.Address.Port, s.Name, s.Players, s.Controller, s.Locked, s.Build) { Campaign = s.Campaign })];
}
