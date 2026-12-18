using System.Net;
using System.Text;
using LiteNetLib;
using WW.Runner.Menus;

namespace WW.Net;

/// <summary>A session as the LAN's list shows it: where it is, its name, its build, its players and its controller (the original's game info, 6101 and 6102).</summary>
/// <param name="Address">The host's address and port.</param>
/// <param name="Name">The session's name ("%s's Game", 6093).</param>
/// <param name="Build">The host's build (the handshake refuses another).</param>
/// <param name="Players">The players in it, the host's first.</param>
/// <param name="Controller">The controller's name (the host's player).</param>
/// <param name="Locked">The session asks for a password.</param>
/// <param name="Id">The hosted session's own id (empty from an older host): one host answers from each of its addresses (IPv4 and IPv6, several networks).</param>
// new: the original's session list (6019 Choose Session to Join) read DirectPlay's enumeration; ours answers a broadcast
public sealed record LanSession(IPEndPoint Address, string Name, string Build, IReadOnlyList<string> Players, string Controller, bool Locked = false, string Id = "")
{
    /// <summary>The shared checkpoint selected by this host, if any.</summary>
    public CampaignOffer? Campaign { get; init; }
}

/// <summary>
/// The LAN's list of hosts: a player's broadcast question on the session's port, each host's answer its session's line. A host answers through its own
/// endpoint (<see cref="UdpEndpoint.Listen"/>).
/// </summary>
// new: replaces DirectPlay's session enumeration on the LAN (dpcon.c's EnumSessions); D1 and D13 of the design note (the LAN list and an address)
public static class LanDiscovery
{
    private static ReadOnlySpan<byte> Question => "WW-Enhanced-LAN?"u8;

    /// <summary>Whether a datagram is the LAN's question.</summary>
    public static bool IsQuestion(ReadOnlySpan<byte> message) => message.SequenceEqual(Question);

    /// <summary>A host's answer: its session's line; <paramref name="id"/> the hosted session's own (one entry in a list however many addresses answer).</summary>
    public static byte[] Answer(string name, string build, IReadOnlyList<string> players, string controller, bool locked = false, string id = "", CampaignOffer? campaign = null) => NetFrame.Written(w =>
    {
        w.Write(name);
        w.Write(build);
        w.Write(players.Count);
        foreach (var player in players)
        {
            w.Write(player);
        }
        w.Write(controller);
        w.Write(locked);
        w.Write(id);
        Messages.WriteOffer(w, campaign);
    });

    /// <summary>
    /// The sessions that answer within <paramref name="waitMs"/> milliseconds a question on <paramref name="port"/>: broadcast on the LAN, or sent to
    /// <paramref name="address"/> (an address or a name) when one is given (the original's TCP/IP page: the host's address, or none for the LAN).
    /// </summary>
    public static IReadOnlyList<LanSession> Find(int port = UdpEndpoint.DefaultPort, int waitMs = 500, string? address = null)
    {
        var found = new List<LanSession>();
        var listener = new EventBasedNetListener();
        var manager = new NetManager(listener) { UnconnectedMessagesEnabled = true, BroadcastReceiveEnabled = true };
        listener.NetworkReceiveUnconnectedEvent += (from, reader, _) =>
        {
            var bytes = reader.GetRemainingBytes();
            reader.Recycle();
            if (ReadAnswer(from, bytes) is { } session)
            {
                Keep(found, session);
            }
        };
        manager.Start();
        try
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                UdpEndpoint.Broadcast(manager, Question.ToArray(), port);
            }
            else if (Resolve(address.Trim(), port) is { } host)
            {
                manager.SendUnconnectedMessage(Question.ToArray(), host);
            }
            var until = Environment.TickCount64 + waitMs;
            while (Environment.TickCount64 < until)
            {
                manager.PollEvents();
                Thread.Sleep(10);
            }
        }
        finally
        {
            manager.Stop();
        }
        return found;
    }

    /// <summary>A host's answer read (<see cref="Answer"/>'s bytes) as the session at <paramref name="from"/>; null when it is not a session's answer.</summary>
    public static LanSession? ReadAnswer(IPEndPoint from, byte[] bytes)
    {
        try
        {
            using var r = new BinaryReader(new MemoryStream(bytes), Encoding.UTF8);
            var (name, build) = (r.ReadString(), r.ReadString());
            var count = r.ReadInt32();
            if (count is < 1 or > 6) return null;
            var players = Enumerable.Range(0, count).Select(_ => r.ReadString()).ToArray();
            var controller = r.ReadString();
            var locked = r.BaseStream.Position < r.BaseStream.Length && r.ReadBoolean();
            var id = r.BaseStream.Position < r.BaseStream.Length ? r.ReadString() : "";
            return new LanSession(from, name, build, players, controller, locked, id) { Campaign = Messages.ReadOffer(r) };
        }
        catch (Exception error) when (error is IOException or InvalidDataException or FormatException)
        {
            return null;            // not a session's answer
        }
    }

    /// <summary>
    /// An answer kept in the list: once per address, and once per session (its <see cref="LanSession.Id"/>): a host answers the broadcast from each of its
    /// addresses (IPv4's and IPv6's, each network's), and the list shows the session once, at its IPv4 address when one answered.
    /// </summary>
    // new: v17b's two-copy check found each session listed twice (the broadcast answered over IPv4 and IPv6)
    public static void Keep(List<LanSession> found, LanSession answer)
    {
        var same = found.FindIndex(s => s.Address.Equals(answer.Address) || (answer.Id.Length > 0 && s.Id == answer.Id));
        if (same < 0)
        {
            found.Add(answer);
        }
        else if (IsIPv4(answer.Address) && !IsIPv4(found[same].Address))
        {
            found[same] = answer;
        }
    }

    private static bool IsIPv4(IPEndPoint address) => address.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork || address.Address.IsIPv4MappedToIPv6;

    // an address or a name to its first address (none when it cannot be resolved)
    private static IPEndPoint? Resolve(string address, int port)
    {
        if (IPAddress.TryParse(address, out var ip))
        {
            return new IPEndPoint(ip, port);
        }
        try
        {
            return Dns.GetHostAddresses(address).FirstOrDefault() is { } first ? new IPEndPoint(first, port) : null;
        }
        catch (System.Net.Sockets.SocketException)
        {
            return null;
        }
    }
}
