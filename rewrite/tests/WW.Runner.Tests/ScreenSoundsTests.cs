using WW.Core.Screens;
using WW.Core.Sound;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>The interface sounds of the town's buildings, played over the creation tour's roster: the welcome on entering, a ball's click.</summary>
public sealed class ScreenSoundsTests
{
    /// <summary>Entering the shipyard asks for its welcome (673); a click on one of its balls asks for the click (23).</summary>
    [Fact]
    public void TheShipyardWelcomesAndItsBallClicks()
    {
        if (BuildingTests.Open() is not { } town)
        {
            return;
        }
        town.Sounds.Take();
        town.OpenBuilding(GameStage.Shipyard);
        Assert.Equal([InterfaceSounds.Shipyard], town.Sounds.Take().Select(c => c.Sound));
        var frame = BuildingTests.Quiet(town, BuildingTests.Turn(town));
        town.Sounds.Take();
        BuildingTests.Press(town, frame, "Ball", 1);
        Assert.Contains(InterfaceSounds.Click, town.Sounds.Take().Select(c => c.Sound));
    }
}
