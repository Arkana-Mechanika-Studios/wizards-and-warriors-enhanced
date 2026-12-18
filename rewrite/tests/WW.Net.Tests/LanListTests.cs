using System.Net;

namespace WW.Net.Tests;

/// <summary>
/// The LAN's list keeps each session once: a host answers the broadcast from each of its addresses (IPv4 and IPv6 on one machine, or several networks), and
/// the list shows it at its IPv4 address; two hosts stay two, and an older host's answer (no id) is kept once per address as before.
/// </summary>
// new: no original counterpart; v17b's two-copy check found each session listed twice (LanDiscovery.Keep)
public sealed class LanListTests
{
    private static LanSession Answer(string address, string id, string name = "Alda's Game") =>
        LanDiscovery.ReadAnswer(new IPEndPoint(IPAddress.Parse(address), 27960), LanDiscovery.Answer(name, "1", ["Alda"], "Alda", locked: true, id))!;

    [Fact]
    public void EachSessionIsListedOnceAtItsIPv4Address()
    {
        var found = new List<LanSession>();
        LanDiscovery.Keep(found, Answer("fe80::1", "a"));
        LanDiscovery.Keep(found, Answer("192.168.1.10", "a"));
        LanDiscovery.Keep(found, Answer("10.0.0.5", "a"));
        LanDiscovery.Keep(found, Answer("192.168.1.11", "b", "Bren's Game"));
        LanDiscovery.Keep(found, Answer("192.168.1.11", "b", "Bren's Game"));
        Assert.Equal(["192.168.1.10", "192.168.1.11"], found.Select(s => s.Address.Address.ToString()));
        Assert.Equal(["a", "b"], found.Select(s => s.Id));
        Assert.True(found[0].Locked);

        // an answer without an id (an older host): once per address
        var old = new List<LanSession>();
        LanDiscovery.Keep(old, Answer("192.168.1.10", ""));
        LanDiscovery.Keep(old, Answer("192.168.1.10", ""));
        LanDiscovery.Keep(old, Answer("192.168.1.12", ""));
        Assert.Equal(2, old.Count);
    }
}
