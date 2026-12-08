using WW.Core.Composition;

namespace WW.Core.Tests;

/// <summary>A theft is shown on the steal mode's panel for 5 seconds: the steered member's panel is cleared at the start and at the end; any other mode drops it.</summary>
// orig: ProcMsgGIVEITEMTOPC_ (network.c), MovementLoop_ (d6spoke.c); the panel is DrawReadyData_
public class StolenDisplayTests
{
    [Fact]
    public void ATheftShowsForFiveSecondsInTheStealMode()
    {
        var controls = new PartyControls();
        controls.Modes[1] = PartyControls.StealMode;
        controls.ShowStolen(1, 3, 77, steered: 1);

        Assert.Equal((3, 77, 5000, 1), (controls.StealSlot[1], controls.StealData[1], controls.StealTime[1], controls.PanelClear));

        controls.PanelClear = 0;
        controls.TickStolen(1, 4990);
        Assert.Equal((10, 0), (controls.StealTime[1], controls.PanelClear));
        controls.TickStolen(1, 45);
        Assert.Equal((0, 1), (controls.StealTime[1], controls.PanelClear));
    }

    [Fact]
    public void AnotherMembersTheftDoesNotClearThePanelAndAnotherModeDropsIt()
    {
        var controls = new PartyControls();
        controls.ShowStolen(2, 0, 120, steered: 1);

        Assert.Equal((5000, 0), (controls.StealTime[2], controls.PanelClear));

        controls.Modes[1] = PartyControls.FightMode;
        controls.ShowStolen(1, 4, 9, steered: 1);
        controls.TickStolen(1, 45);
        Assert.Equal(0, controls.StealTime[1]);
    }
}
