using WW.Core;
using WW.Core.Particles;
using WW.Core.Physics;
using WW.Core.SpellAnimation;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The particles in the walk: the bursts and the bubbles share the C run time's generator, the emitters draw the game's. Each piece's draws are function-tested
/// against the original (fq_cs_specs_particles1*.py); these tests check the composition: one generator, in the frame's order.
/// </summary>
public sealed class ParticlesWalkTests
{
    private const float SpiderX = 91970f, SpiderZ = 35391f, TowardsTheSpider = 512f, Near = 3000f;
    private const int Ring = 51, FireType = 20, Frames = 30;

    private static WalkGame ByTheSpider(WalkStart start) => new(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + Near, TowardsTheSpider]));

    /// <summary>
    /// The twisted master's ring (effect 51) starts two bursts, whose particles draw the C run time's numbers frame by frame; bubbles made after them draw on
    /// from where the particles left the generator, as in the original (where they were one generator too): the same set as a bubble maker given a generator
    /// at that state.
    /// </summary>
    [Fact]
    public void BubblesMadeAfterABurstDrawOnFromTheParticlesNumbers()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var effects = game.World.Effects;
        var crt = effects.Pool.Crt;
        var before = crt.Seed;
        var at = game.World.Creatures[0].Position;
        Assert.Equal(-1, effects.Making.Make(Ring, at, at, -1, -1, -1, 0));
        Assert.Equal(2, effects.Bursts.All.Count(b => b.Used));
        uint n = 0;
        for (var i = 0; i < Frames; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        }
        Assert.NotEqual(before, crt.Seed);
        var afterParticles = crt.Seed;
        var made = effects.Bubbles.Create(at);
        var generator = new FreshGenerator(effects.Pool, afterParticles);
        var table = new EffectTable();
        var expected = new BubbleEffects(table, generator).Create(at);
        Assert.True(made >= 0 && expected >= 0, "both sets were made");
        var (mine, theirs) = (effects.Table.Bubbles[made], table.Bubbles[expected]);
        Assert.Equal(theirs.Alive, mine.Alive);
        Assert.Equal(theirs.Size, mine.Size);
        Assert.Equal(theirs.Life, mine.Life);
        Assert.Equal(generator.Seed, crt.Seed);
    }

    /// <summary>An emitter's start draws the second generator once (its first spawn's phase), as the oracle build forks it off the game's; its spawns then
    /// draw more each frame; the game's generator is not drawn by the start.</summary>
    [Fact]
    public void AnEmittersStartAndSpawnsDrawTheSecondGenerator()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var (random, forked) = (game.World.Random, game.World.Sounds.Forked);
        var (seed, forkedSeed) = (random.Seed, forked.Seed);
        var at = game.World.Creatures[0].Position;
        var id = game.World.Effects.Seams.Emit(new EmitterStart(FireType), at);
        Assert.NotEqual(0, id);
        var once = new GameRandom(forkedSeed);
        once.Next(X87.Chop(EmitterType.All[FireType].Interval * 1000.0));
        Assert.Equal(once.Seed, forked.Seed);
        Assert.Equal(seed, random.Seed);
        uint n = 0;
        for (var i = 0; i < Frames; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        }
        Assert.True(game.World.Effects.Emitters.Find(id) is { Count: > 0 }, "the emitter spawned");
    }

    // the walk's level answers with a C run time generator of its own, started at a given state
    private sealed class FreshGenerator(IEffectPoolSeams level, uint seed) : IEffectPoolSeams
    {
        private readonly CrtRandom _crt = new(seed);

        public uint Seed => _crt.Seed;

        public ILevelAreas Areas => level.Areas;

        public int CrtRandom() => _crt.Next();

        public void AirHit(Vec3 from, ref Vec3 to) => level.AirHit(from, ref to);

        public bool WaterTile(Vec3 at, out float surface) => level.WaterTile(at, out surface);
    }
}
