using WW.Core.Physics;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// A creature's light as the original gives it: a new object is fully lit (GraphObj_Create_: 31) and a creature
/// comes down from there by at most two each time it is filed on a tile (Terrain_SetAmbient_). The original's scene tap of a new game shows the Traveler
/// (slot 18, INQUISITOR.MDL) at light 29 where he stands; ours was 2 (from 0).
/// </summary>
// new: tests of WorldObject.Light's start and the walk's creatures' light; replaces nothing in the original
public sealed class CreatureLightTests
{
    private const int Traveler = 18;

    [Fact]
    public void ANewObjectIsFullyLit() => Assert.Equal(31, new WorldObject().Light);

    /// <summary>On the user's save the Traveler stands at light 29, one step down from 31, and a step to the next tile takes him two lower.</summary>
    [Fact]
    public void TheTravelerStandsAtTwentyNine()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [242021f, 4000f, 73730f, 512f]));
        Assert.Equal(29, game.World.World.CreatureObjects[Traveler].Light);
        uint n = 0;
        for (var i = 0; i < 40; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        }
        var body = game.World.World.CreatureObjects[Traveler];
        Assert.Equal(71, body.TileZ);                // he walks toward the party, a tile north
        Assert.Equal(27, body.Light);
    }
}
