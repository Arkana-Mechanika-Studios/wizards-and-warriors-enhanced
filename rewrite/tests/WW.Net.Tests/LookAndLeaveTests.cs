using WW.HostApi;
using WW.Runner.Menus;
using WW.Runner.Screens;

namespace WW.Net.Tests;

/// <summary>
/// v17c's wire changes: the room carries each player's portrait; a frame carries a town's 3D pictures
/// (the left box's member) whole; a connection the other side closed reads as left on purpose, a cut one as lost.
/// </summary>
// new: no original counterpart; tests of Messages.Room, ModelCodec and INetPeer.Left
public sealed class LookAndLeaveTests
{
    [Fact]
    public void TheRoomCarriesEachPlayersPortrait()
    {
        var room = new RoomState("Alda's Game", [new RoomPlayer("Alda", false, 7), new RoomPlayer("Bren", true, -1)], new RoomOptions(), [], "Classic", []);
        var (kind, reader) = Messages.Open(Messages.Room(room, 1));
        Assert.Equal(MessageKind.Room, kind);
        var (back, place) = Messages.ReadRoom(reader);
        Assert.Equal(1, place);
        Assert.Equal(room.Players, back.Players);
    }

    [Fact]
    public void AScreensModelsCrossTheWireWhole()
    {
        var turn = new SceneMatrix(1, 2, 3, 4, 5, 6, 7, 8, 9);
        var models = new Dictionary<string, ScreenModel>
        {
            ["member"] = new ScreenModel("PCMALE.MDL", 12, new SceneVec3(1, 2, 3), turn, new SceneVec3(-4, 5, -6), turn, 0.75f, 0.5f)
            {
                HiddenGroups = 0x15,
                ClipBottom = 0.8f,
                Hung = [new HungItem("SWORD.MDL", 3, new SceneFit(new SceneVec3(0.1f, 0.2f, 0.3f), turn))],
            },
            ["keeper"] = new ScreenModel("KEEPER.MDL", 0, default, turn, default, turn, 1, 1),
        };
        var written = Bytes(models);
        using var reader = new BinaryReader(new MemoryStream(written));
        var back = ModelCodec.Read(reader);
        Assert.Equal(written, Bytes(back));
        Assert.Equal(models.Keys, back.Keys);
        Assert.Equal(models["member"].Hung, back["member"].Hung);
        Assert.Equal(models["member"] with { Hung = [] }, back["member"] with { Hung = [] });
    }

    [Fact]
    public void AClosedConnectionReadsAsLeftACutOneAsLost()
    {
        var (host, left) = Pair(out var player);
        player.Dispose();                                            // the player's program closes its connection
        host.Poll();
        Assert.True(left());

        var (host2, left2) = Pair(out var player2);
        MemoryNetwork.Cut(player2);                                  // the connection lost
        host2.Poll();
        Assert.False(left2());
    }

    // a host and a player on the memory network, connected; whether the host's view of the player reads as left once it is gone
    private static (INetEndpoint Host, Func<bool> Left) Pair(out INetEndpoint player)
    {
        var network = new MemoryNetwork();
        var host = network.Listen();
        INetPeer? seen = null;
        bool? leftWhenGone = null;
        host.Connected += p => seen = p;
        host.Disconnected += p => leftWhenGone = p.Left;
        player = network.Connect();
        host.Poll();
        player.Poll();
        Assert.NotNull(seen);
        return (host, () => leftWhenGone ?? throw new InvalidOperationException("not gone"));
    }

    private static byte[] Bytes(IReadOnlyDictionary<string, ScreenModel> models)
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream))
        {
            ModelCodec.Write(w, models);
        }
        return stream.ToArray();
    }
}
