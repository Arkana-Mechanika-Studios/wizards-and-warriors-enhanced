using WW.Core;
using WW.Core.Particles;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The particles' sprites (<see cref="ParticleSprites"/>) on the user's save: an emitter's particles are its pictures' frames as glows at their places, at their
/// opacity; a burst's particles are its type's picture as glows, twice their size wide. Every check reads the C# state.
/// </summary>
// new: the check of the particles' sprites (no rule function behind them)
public sealed class ParticleSpriteTests
{
    private const float SpiderX = 91970f, SpiderZ = 35391f;
    private const int LightSparks = 0x13, LightSparksSet = 0x58, SparkBurst = 30, FrameMs = 33;

    private static WalkGame AtTheSpider(WalkStart start) => new(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + 3000f, 512f]));

    /// <summary>The light's sparks (emitter type 0x13, set 0x58): after a few steps each live particle gives a glow sprite of set 0x58 at its place, twice its size wide.</summary>
    [Fact]
    public void AnEmittersParticlesAreGlowSpritesOfItsPicture()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var effects = AtTheSpider(start).World.Effects;
        var at = new Vec3(SpiderX, 2200f, SpiderZ);
        Assert.NotEqual(0, effects.Emitters.Create(LightSparks, at, new Vec3(0f, 1f, 0f), LightSparksSet, -1, -1, 1f, 0));
        for (var i = 0; i < 10; i++)
        {
            effects.Emitters.Process(FrameMs / 1000f);
        }
        var live = effects.Emitters.Emitters.Where(e => (e.Flags & EmitterFlags.Used) != 0).SelectMany(e => Chain(e.First, effects.Emitters.Pool)).ToArray();
        Assert.NotEmpty(live);
        var sprites = new List<SceneSprite>();
        ParticleSprites.AddTo(sprites, effects);
        var ours = sprites.Where(s => s.Item == LightSparksSet).ToArray();
        Assert.Equal(live.Length, ours.Length);
        Assert.All(ours.Zip(live), pair =>
        {
            var (s, p) = pair;
            Assert.Equal(SceneSpriteBlend.IndexWeighted, s.Blend);
            Assert.Equal(new SceneVec3(p.Position.X, p.Position.Y, p.Position.Z), s.Position);
            Assert.Equal(p.Size * 2f, s.Width);
            Assert.Equal(Math.Clamp(p.Opacity / 255f, 0f, 1f), s.Alpha);
        });
    }

    /// <summary>A spark ball's burst (type 30): its particles give glow sprites of its type's picture, twice their size wide, at their frame modulo the set's.</summary>
    [Fact]
    public void ABurstsParticlesAreGlowSpritesOfItsTypesPicture()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var effects = AtTheSpider(start).World.Effects;
        var at = new Vec3(SpiderX, 2200f, SpiderZ);
        Assert.True(effects.Bursts.Create(SparkBurst, at, at, 0f, BurstFlags.Bouncing, -1, -1, -1, -1) >= 0);
        for (var i = 0; i < 5; i++)
        {
            effects.Bursts.Run(FrameMs);
        }
        var type = effects.Bursts.Types[SparkBurst];
        Assert.True(type.Picture >= 0);
        var frames = effects.Seams.FrameCount(type.Picture);
        var b = effects.Bursts.All.First(x => x.Used && x.Type == SparkBurst);
        var particles = new List<BurstParticle>();
        for (var p = b.First; p != -1; p = effects.Bursts.Particles[p].Next)
        {
            particles.Add(effects.Bursts.Particles[p]);
        }
        Assert.NotEmpty(particles);
        var sprites = new List<SceneSprite>();
        ParticleSprites.AddTo(sprites, effects);
        var ours = sprites.Where(s => s.Item == type.Picture).ToArray();
        Assert.Equal(particles.Count, ours.Length);
        Assert.All(ours.Zip(particles), pair =>
        {
            var (s, p) = pair;
            Assert.Equal((SceneSpriteBlend.IndexWeighted, p.Size * 2f, p.Frame % frames), (s.Blend, s.Width, s.Frame));
        });
    }

    private static IEnumerable<Particle> Chain(int first, ParticlePool pool)
    {
        for (var p = first; p != -1; p = pool.Items[p].Next)
        {
            yield return pool.Items[p];
        }
    }
}
