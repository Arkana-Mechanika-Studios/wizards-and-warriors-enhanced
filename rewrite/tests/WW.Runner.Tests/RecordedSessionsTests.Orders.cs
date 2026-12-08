namespace WW.Runner.Tests;

/// <summary>
/// The sessions recorded for the three member orders no earlier recording reached: a body dragged
/// (<c>PCOrdersLATCHBODY_</c>), an item given (<c>PCOrdersGIVE_</c>) and a fountain drunk at (<c>PCOrdersFOUNTAIN_</c>); each replays whole from its fixture.
/// </summary>
public sealed partial class RecordedSessionsTests
{
    // the twenty-third session: session 11's first 63
    // command lines (the katanas worn, real time, twelve blows: the Giant Tree Spider dies, death state 3), then the grab ball (ready mode 30) and a click
    // on the body: the member walks to it and grabs it (PCOrdersLATCHBODY_, "Moving the Giant Tree Spider..."), the party walks back dragging it, the fight
    // ball lets it go
    private const string LatchSession = "session23-latch-20261202", LatchFixture = "armed-game01";
    private const int LatchFrames = 1414, LatchDumps = 29;

    /// <summary>The twenty-third measure: a slain creature's body grabbed, dragged and let go replays whole.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsABodyDragged() => AssertWhole(LatchSession, LatchFixture, LatchFrames, LatchDumps);

    // the twenty-first session: the use ball (ball 3),
    // its repeat button 1 (every pack item: ready mode 31, the give), the scroll's next entry (the Bag Of Gold again, the pack's only item); Ctrl held and
    // a click on Mix's portrait (ProcessRosterAction_ within the give's 2,048): ProcessAction_ on his creature, PCOrdersGIVE_, the walk and the deed
    // ("Quickmix gives Bag Of Gold", "Mix gets 1200 Gold")
    private const string GiveSession = "session21-give-20261202";
    private const int GiveFrames = 572, GiveDumps = 13;

    /// <summary>The twenty-first measure: an item given to another member in the world replays whole.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsAnItemGiven() => AssertWhole(GiveSession, SmashFixture, GiveFrames, GiveDumps);

    // the twenty-second session (no user: the project's study files replayed by the original from the fixture fountain-game01, its save in the
    // crypt's room of its first fountain made by the project's study files from save100-game00): eight short turns right, the fountain in the south
    // wall ahead; a click on it: the member walks to it (PCOrdersFOUNTAIN_) and drinks (FountainDrink_, FountainEffect_: "Quickmix drinks and feels
    // refreshed!")
    private const string FountainSession = "session22-fountain-20261202", FountainFixture = "fountain-game01";
    private const int FountainFrames = 688, FountainDumps = 15;

    /// <summary>The twenty-second measure: a member's drink at a fountain replays whole.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsADrinkAtAFountain() => AssertWhole(FountainSession, FountainFixture, FountainFrames, FountainDumps);
}
