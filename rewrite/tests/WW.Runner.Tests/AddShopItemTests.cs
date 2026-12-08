using WW.Core.Items;
using WW.Core.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>A guild script's ADDSHOPITEM (<c>GMExecuteCode_</c> case 50): a listed kind gains one, a new kind takes the first free entry with count 1.</summary>
public sealed class AddShopItemTests
{
    [Fact]
    public void AListedKindGainsOneAndANewKindTakesTheFirstFreeEntry()
    {
        var town = BuildingTests.Open();
        if (town is null)
        {
            return;
        }
        town.OpenBuilding(GameStage.TownHall);
        var talk = town.Building!.Talk;
        var list = town.Stock.List[1];
        list.Clear();
        list.Ids[0] = 7;
        list.Counts[0] = 3;
        list.Ids[1] = -1;

        talk.AddShopItem(1, 7);
        talk.AddShopItem(1, 9);
        talk.AddShopItem(1, 9);
        talk.AddShopItem(4, 9);

        Assert.Equal(4, list.Counts[0]);
        Assert.Equal((short)9, list.Ids[1]);
        Assert.Equal(2, list.Counts[1]);
        Assert.Equal((short)0, list.Ids[2]);
    }
}
