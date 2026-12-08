namespace WW.Runner.Tests;

/// <summary>
/// The session recorded for a ship: the Ship O' The Sea boarded by a click on its wheel, sailed a short way and left
/// by a second click on the wheel; it replays whole from its fixture.
/// </summary>
public sealed partial class RecordedSessionsTests
{
    // the twenty-fifth session (no user: the project's study files replayed by the original from the fixture ship-game01, its save on level 11 in
    // the water beside the ship made by the project's study files from save100-game00): forward, the party climbs onto the bow's gunwale; the view
    // tilted down and eight short turns left, the wheel (item model 140 on attach point 8) in view; a click on it: ProcessAction_'s ship part,
    // PCOrdersMOUNT_, the walk to the seat (attach point 24) and OpMount_ ("On my way...", "Aye-Aye, Captain!"); the view up, forward and a turn: the
    // ship sails; a click on the wheel again: OpMount_'s DismountRider_ ("Going ashore..."); forward in the water
    private const string ShipSession = "session25-ship-20261202", ShipFixture = "ship-game01";
    private const int ShipFrames = 799, ShipDumps = 17;

    /// <summary>The twenty-fifth measure: a ship boarded by its wheel, sailed and left replays whole.</summary>
    [Fact]
    public void TheProductHoldsAShipBoardedSailedAndLeft() => AssertWhole(ShipSession, ShipFixture, ShipFrames, ShipDumps);
}
