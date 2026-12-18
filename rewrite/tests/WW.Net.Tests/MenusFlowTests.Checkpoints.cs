using WW.Runner.Menus;
using WW.Runner.Screens;

namespace WW.Net.Tests;

public sealed partial class MenusFlowTests
{
    [Fact]
    public void TheWizardRejectsAnUnreadableRosterBeforeOpeningAPort()
    {
        var network = new MemorySessionNetwork();
        if (Side.Make(network, "Gwen") is not { } host)
        {
            return;
        }
        using var gwen = host.Flow(() => throw new InvalidDataException());
        gwen.HostGame("Gwen", "");
        Assert.Equal(FlowStage.Wizard, gwen.Stage);
        Assert.NotEqual(WizardPage.Done, gwen.Wizard.Page);
        Assert.Equal([MultiplayerWords.English["mp.notice.badRoster"]], gwen.Wizard.Notice);
        Assert.Empty(network.Find("127.0.0.1", host.Port));
    }

    [Fact]
    public void AFailedShopCheckpointWarnsTheHostAndLetsTheGuestSave()
    {
        if (Side.Make(new MemorySessionNetwork(), "Gwen") is not { } host)
        {
            return;
        }
        using var gwen = host.Flow();
        using var bo = new Side(host.Files, host.Network, host.Save, "Bo").Flow();
        var session = StartPair(gwen, bo);
        var home = session.Game!.Home!;
        var writes = 0;
        home.ShopFiles = new TownFiles(host.Files, () => home.Folder.Files, _ => null, (_, _) =>
        {
            writes++;
            throw new IOException("Disk full");
        });
        var received = new List<byte[]>();
        bo.Guest!.RosterReturned = received.Add;
        home.SaveGuild();
        Assert.Equal("Disk full", home.CheckpointError);
        gwen.Flow.Leave();
        Assert.Equal(FlowStage.Leaving, gwen.Stage);
        Assert.True(bo.PlayTurn(1));
        gwen.Turn();
        Assert.Equal(FlowStage.Over, gwen.Stage);
        Assert.Equal([MultiplayerWords.English["mp.notice.hostSave"]], gwen.Ended);
        Assert.Equal(session.Game.Seats[1].Town!.RosterBytes(), Assert.Single(received));
        home.SaveGuild();
        Assert.Equal(1, writes);
    }
}
