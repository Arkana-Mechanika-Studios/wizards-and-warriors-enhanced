using WW.Core.Physics;
using WW.Core.World;
using Xunit;

namespace WW.Core.Tests;

public sealed class MonsterTextureTests
{
    [Fact]
    public void EachGraphKeepsItsOwnPhaseAndTheTimerAdvancesAtMostOneFrame()
    {
        var animations = new MonsterTextures();
        var first = new WorldObject();
        var second = new WorldObject();
        var random = new GameRandom(7);
        animations.Register(8, first, [1, 5], random);
        animations.Register(9, second, [4], random);
        var seed = random.Seed;
        first.TexturePhases[1] = 4;
        second.TexturePhases[0] = 1;
        animations.Tick(0);
        Assert.Equal(new short[] { 0, 0 }, first.TexturePhases);
        Assert.Equal(2, second.TexturePhases[0]);
        animations.Remove(first);
        Assert.Equal(1, animations.Count);
        Assert.Same(second, animations.Entry(0).Body);
        animations.Tick(61);
        Assert.Equal(2, second.TexturePhases[0]);
        animations.Tick(1);
        animations.Tick(1000);
        Assert.Equal(0, second.TexturePhases[0]);
        Assert.Equal(new short[] { 0, 0 }, first.TexturePhases);
        Assert.Equal(seed, random.Seed);
    }
}
