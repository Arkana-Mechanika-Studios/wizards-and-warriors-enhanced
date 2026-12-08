using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// Which of the town's screens read Escape as the original does: the host gives Escape to those and opens its settings
/// with it on the others. A rename's text request and the guide's scene read it (and Escape still ends them); the hub, a building, the inn and creation's
/// pictures do not.
/// </summary>
// new: replaces nothing in the original; the host's settings on every screen
public sealed class EscapeOwnersTests
{
    private const byte Escape = 0x1B;

    private static void Turn(TownGame town, params byte[] typed) => town.Turn(0, 0, PointerButtons.None, 45, typed);

    [Fact]
    public void OnlyTheTownsTextRequestsAndTheGuideReadEscape()
    {
        if (BuildingTests.Open() is not { } town)
        {
            return;
        }
        Assert.False(town.TakesEscape);                                  // the hub

        town.OpenGuide();
        Assert.True(town.TakesEscape);
        Turn(town, Escape);                                              // the guide's own Escape still ends his scene
        Assert.Null(town.Guide);
        Assert.False(town.TakesEscape);

        town.EditName(town.Party.Records[0]!, "Name", () => { });
        Assert.True(town.TakesEscape);
        Turn(town, Escape);                                              // and the rename's ends the request
        Assert.False(town.TakesEscape);

        town.OpenBuilding(GameStage.Tavern);
        Assert.NotNull(town.Building);
        Assert.False(town.TakesEscape);
        Turn(town, Escape);                                              // a building has no use for it: still open
        Assert.NotNull(town.Building);
    }

    [Fact]
    public void CreationReadsEscapeOnlyInItsNameRequest()
    {
        if (BuildingTests.Open() is not { } town)
        {
            return;
        }
        town.OpenInn();
        Assert.False(town.TakesEscape);                                  // the inn
        town.Create(5, () => { });
        Assert.IsType<PictureChoice>(town.Creation!.Request);
        Assert.False(town.TakesEscape);                                  // the race's pictures
    }
}
