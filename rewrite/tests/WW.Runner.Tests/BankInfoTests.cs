using WW.Core.Screens;
using WW.Core.Text;
using WW.Runner.Screens;
using Xunit;
using static WW.Runner.Tests.BuildingTests;

namespace WW.Runner.Tests;

/// <summary>The hall and shipyard show the current member, the actual bag amount and the party's ship flag.</summary>
public sealed class BankInfoTests
{
    [Fact]
    public void TheBankChangesItsLinesAsBagsMoveBetweenPackAndAccount()
    {
        if (Open() is not { } town)
        {
            return;
        }
        var member = town.Party.Records[town.Party.Steered]!;
        var name = member.NameText;
        var gold = member.Gold;
        town.OpenBuilding(GameStage.TownHall);
        var frame = Quiet(town, Turn(town));
        Assert.Equal(Line(town, 8624, town.Building!.Talk.Name), Hover(town, BuildingCommand.Ball, 0));
        frame = Press(town, frame, "Ball", 1);
        Assert.Equal(Line(town, 8511, name, member.HallGold), Hover(town, BuildingCommand.Ball, 1));
        frame = Press(town, frame, "Ball", 0);
        Assert.Equal(Line(town, 8506, name, gold), Default(town));
        Assert.Equal(Line(town, 8504, gold), Hover(town, BuildingCommand.Item, 0));
        frame = Press(town, frame, "Item", 0);
        Assert.Equal(Line(town, 8505, name), Default(town));
        frame = Press(town, frame, "Ball", 3);
        frame = Press(town, frame, "Ball", 1);
        Assert.Equal(Line(town, 8508, name, 0), Default(town));
        Assert.Equal(Line(town, 8504, gold), Hover(town, BuildingCommand.Item, 0));
        Press(town, frame, "Item", 0);
        Assert.Equal(Line(town, 8507, name), Default(town));
    }

    [Fact]
    public void BuyingTheShipChangesTheOffer()
    {
        if (Open() is not { } town)
        {
            return;
        }
        SetGold(town.Party.Records[town.Party.Steered]!, 12000);
        town.OpenBuilding(GameStage.Shipyard);
        var frame = Quiet(town, Turn(town));
        Assert.Equal(Line(town, 8605, 10000), Hover(town, BuildingCommand.Ball, 1));
        Press(town, frame, "Ball", 1);
        Assert.Equal(town.Strings.Text(8628), Hover(town, BuildingCommand.Ball, 1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HoldingTheSkullReadsBackThroughTheBuildingDialogue(bool bankWork)
    {
        if (Open() is not { } town)
        {
            return;
        }
        town.OpenBuilding(GameStage.TownHall);
        var frame = Quiet(town, Turn(town));
        if (bankWork)
        {
            frame = Press(town, frame, "Ball", 1);
            frame = Press(town, frame, "Ball", 0);
        }
        var b = town.Building!;
        b.Talk.Lines.AddRange(Enumerable.Range(0, 60).Select(i => $"Line {i}"));
        var area = b.Layout.Elements.Single(e => e.Command == (int)BuildingCommand.DialogSkull).Area;
        b.Turn(new(area.Left, area.Top, ScreenButtons.LeftPressed | ScreenButtons.LeftHeld), 45);
        b.Turn(new(area.Left, area.Top - 50, ScreenButtons.LeftHeld), 45);
        Assert.Equal((50, 47, 10), (b.Dialog.Pixels, b.Dialog.FirstLine, b.Dialog.Rows));
        Assert.Equal("Line 12", TownDialogLines.Of(b, null)[^1].Text);
        Assert.Empty(b.Layout.Fields);
        b.Turn(default, 45);
        Assert.Equal("Line 59", TownDialogLines.Of(b, null)[^1].Text);
        Assert.NotEmpty(b.Layout.Fields);
    }

    /// <summary>
    /// On entering a building the info bar stays empty while the pointer rests on nothing (the dialog window drawn whole paints over the loop's one default
    /// line: town 2's capture d1_dojo); once the pointer has been on a ball, resting on nothing shows "%s Has %d Gold" (8614) (Tools 2, renderer.md).
    /// </summary>
    [Fact]
    public void TheInfoBarIsEmptyOnEnteringUntilABallWasPointedAt()
    {
        if (Open() is not { } town)
        {
            return;
        }
        var member = town.Party.Records[town.Party.Steered]!;
        town.OpenBuilding(GameStage.TownHall);
        Quiet(town, Turn(town));
        Assert.Equal("", Default(town));
        var area = town.Building!.Layout.Elements.First(e => e.Command == (int)BuildingCommand.Ball).Area;
        Turn(town, (short)area.Left, (short)area.Top);
        Turn(town);
        Assert.Equal(Line(town, 8614, member.NameText, member.Gold), Default(town));
    }

    private static string Default(TownGame town) => TownInfoLines.Of(town, town.Building!).Text("infobar");

    private static string Hover(TownGame town, BuildingCommand command, int slot)
    {
        var building = town.Building!;
        var area = building.Layout.Elements.First(e => e.Command == (int)command && e.Argument == slot).Area;
        return TownInfoLines.Of(town, building).Text($"{command}@{area.Left},{area.Top}.hover");
    }

    private static string Line(TownGame town, int id, params object[] args) => CFormat.Sprintf(town.Strings.Text(id), args);
}
