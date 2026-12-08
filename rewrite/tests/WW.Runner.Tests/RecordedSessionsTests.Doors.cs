namespace WW.Runner.Tests;

/// <summary>
/// The session recorded for a door's turning leaf pushing the party: the walk into a double door of two turning
/// leaves as it opens, the push (<c>rotpush_r_</c>) and the crush damage; it replays whole from its fixture.
/// </summary>
public sealed partial class RecordedSessionsTests
{
    // the twenty-fourth session (no user: the project's study files replayed by the original from the fixture leaf-game01, its save in the Toads'
    // gatehouse on level 0 made by the project's study files from crypt-game00): four and a half short turns right, the gate's door ahead; forward held:
    // the party walks along the room's south-east wall into bound area 6, trigger 17 turns BSP 4's leaves 0 and 1 into the party (MoveEntity_,
    // rotpush_r_: "Drago takes 4 crush damage!"), and the party presses on against them
    private const string LeafSession = "session24-leaf-20261202", LeafFixture = "leaf-game01";
    private const int LeafFrames = 651, LeafDumps = 15;

    /// <summary>The twenty-fourth measure: a turning leaf pushing and crushing the party replays whole.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsALeafPushingTheParty() => AssertWhole(LeafSession, LeafFixture, LeafFrames, LeafDumps);
}
