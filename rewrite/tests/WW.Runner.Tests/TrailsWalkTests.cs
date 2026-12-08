using WW.Core;
using WW.Core.Missiles;
using WW.Core.Particles;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The particle trails in the walk, on the user's save beside the village's spider: a trail started by the effect key flies along the facing it was told
/// with, homes on the creature, lands its spell there once and is freed when its last set has aged out. Each function of the trails is function-tested against
/// the original (fq_cs_specs_effects1.py); these tests check the composition: the facing, the camera of the moment, the frame's two steps.
/// </summary>
// new: the walk's check of the particle trails
public sealed class TrailsWalkTests
{
    private const int SpellTrail = 5, AnySpellRow = 0, Frames = 4000;
    private const float SpiderX = 91970f, SpiderZ = 35391f, TowardsTheSpider = 512f, Near = 3000f, Above = 4096f;

    private static WalkGame ByTheSpider(WalkStart start) => new(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + Near, TowardsTheSpider]));

    /// <summary>A spell's trail (kind 5) leaves the member, flies to the nearest creature, lands its spell once, and is freed.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ASpellsTrailFliesLandsItsSpellAndIsFreed()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var effects = game.World.Effects;
        var landed = effects.Seams.Landed;
        var slot = game.World.StartEffectAtNearest(SpellTrail, AnySpellRow);
        Assert.InRange(slot, 0, ParticleTrails.Count - 1);
        var trail = effects.Trails.All[slot];
        Assert.True(trail.InUse);
        var from = trail.Head;
        var moved = false;
        uint n = 0;
        for (var i = 0; i < Frames && trail.InUse; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
            moved |= trail.Head != from;
        }
        Assert.False(trail.InUse, "the trail was freed once its sets aged out");
        Assert.True(moved, "the head flew");
        Assert.Equal(landed + 1, effects.Seams.Landed);
        Assert.Equal(-1, trail.Spell);
    }

    /// <summary>
    /// The walk's start of a trail is the trail's own start given the facing from the two ends and the view's camera: its first set's points and the game's random
    /// numbers after it are those of a trail started alone with the same seed.
    /// </summary>
    [Fact]
    public void ATrailsStartIsTheTrailsOwnByTheViewsCamera()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var effects = game.World.Effects;
        var random = game.World.Random;
        var seed = random.Seed;
        // high over the party, flying away from it: the first step meets no model (the sweep would draw for a member it met)
        var here = game.World.Creatures[0].Position with { Y = game.World.Creatures[0].Position.Y + Above };
        var to = here with { Z = here.Z + Near };
        var slot = effects.Making.Make(SpellTrail, here, to, 0, -1, -1, 0, facing: MissileGeometry.Facing(here, to));
        Assert.InRange(slot, 0, ParticleTrails.Count - 1);
        var after = random.Seed;
        var alone = new GameRandom(seed);
        var trails = new ParticleTrails(game.World.Creatures, [], alone, effects.Seams);
        var expected = trails.Start(SpellTrail, here, MissileGeometry.Facing(here, to), to, 0, -1, -1, 0, game.World.Camera);
        Assert.Equal(alone.Seed, after);
        var (mine, theirs) = (effects.Trails.All[slot], trails.All[expected]);
        Assert.Equal(theirs.Head, mine.Head);
        Assert.Equal(theirs.Sets[0].Points.Take(theirs.PointCount), mine.Sets[0].Points.Take(mine.PointCount));
        Assert.NotEqual(seed, random.Seed);
    }
}
