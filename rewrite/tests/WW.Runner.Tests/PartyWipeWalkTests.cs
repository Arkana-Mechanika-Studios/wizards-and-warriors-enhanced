using WW.TestSupport;
using WW.Content.Saves;
using WW.HostApi;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// A party wiped out in the walk (<c>CheckPartyWipe_</c>): five seconds after the last member fell the warning shows over the world, and a click on it leaves
/// the level for the graveyard; a party with one member alive goes on.
/// </summary>
public sealed class PartyWipeWalkTests
{
    private const uint FrameMs = 100;

    [Fact]
    public void FiveSecondsAfterTheLastMemberFellTheWarningShows()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        foreach (var slot in game.World.World.Party)
        {
            game.World.Inventory.Members[slot]!.Petrified = 3;
        }
        uint n = 0;
        for (; n < 49; n++)
        {
            Assert.Equal(ScreenKind.None, game.Frame(Input(n)).Screen.Kind);
        }
        game.Frame(Input(n++));                         // the grave time has run out at the end of this frame
        Assert.True(game.World.Wipe.Over);
        Assert.Equal(ScreenKind.Request, game.Frame(Input(n++)).Screen.Kind);
    }

    [Fact]
    public void AMemberAliveKeepsThePartyInTheWorld()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        var party = game.World.World.Party;
        foreach (var slot in party.Skip(1))
        {
            game.World.Inventory.Members[slot]!.Petrified = 3;
        }
        for (uint n = 0; n < 60; n++)
        {
            game.Frame(Input(n));
        }
        Assert.False(game.World.Wipe.Over);
    }

    [Fact]
    public void PetrificationStartsTheWipeAndUnstoningStopsIt()
    {
        if (Start() is not { } start)
            return;
        var world = new WalkGame(start).World;
        foreach (var slot in world.World.Party)
        {
            var record = world.Inventory.Members[slot]!;
            for (var cast = 0; record.Petrified == 0 && cast < 100; cast++)
                world.Deeds.Spells.Petrify(slot, -1, false);
            Assert.Equal(1, record.Petrified);
        }
        Assert.False(world.CheckPartyWipe(4999));
        Assert.Equal(1, world.Wipe.GraveTime);
        var revived = world.Steered;
        world.Deeds.Lines!.Unstone(revived, -1);
        Assert.Equal(0, world.Inventory.Members[revived]!.Petrified);
        Assert.False(world.CheckPartyWipe(1));
        Assert.Equal(1, world.Wipe.GraveTime);
    }

    [Fact]
    public void LethalDamageAndResurrectionWriteThePartyRecord()
    {
        if (Start() is not { } start)
            return;
        var world = new WalkGame(start).World;
        var slot = world.Steered;
        world.Fight.Damage.Hurt(slot, world.Creatures[slot].HitPoints, -1, -1, -1);
        Assert.Equal(3, world.Inventory.Members[slot]!.Petrified);
        world.Deeds.Lines!.Resurrect(slot, 5);
        Assert.Equal(0, world.Inventory.Members[slot]!.Petrified);
        Assert.True(world.Creatures[slot].HitPoints > 0);
    }

    private static FrameInput Input(uint n) => new(n, FrameMs, 0, 320, 200, -1);

    private static WalkStart? Start()
    {
        var game = WalkGameTests.GameFolder();
        var path = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (game is null || !File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the party wipe's walk test needs WW_GAME_DIR and the fixture save");
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(path)), new FolderGameFiles(game));
    }
}
