using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>A loaded save's generator: the loader fixes seed 1 for the replays; the product asks for the clock's seed (MenuHost).</summary>
public sealed class LoadSeedTests
{
    [Trait("Speed", "Slow")]
    [Fact]
    public void ALoadedSavesSeedIsFixedUnlessTheProductAsksForTheClock()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var bytes = File.ReadAllBytes(path);
        var files = new FolderGameFiles(game);
        // the seed is what the load's draws leave (World.RandomSeed): the same start gives the same, another start another
        uint After(uint? seed) => new WalkGame(LevelLoader.LoadSave(bytes, files, seed)).World.RandomSeed;
        var fixedSeed = After(null);
        Assert.Equal(fixedSeed, After(1));
        const uint seed = 2160660705u;
        Assert.Equal(After(seed), After(seed));
        Assert.NotEqual(fixedSeed, After(seed + 12345));
    }

    /// <summary>
    /// A world built from another (a load, a segment change, the town's way back) runs no InitAtmos_ draws of its own and goes on with the C run time's
    /// generator of the world before: <c>rand_</c> is one generator for the process, which the game never seeds again.
    /// </summary>
    [Fact]
    public void AWorldBuiltAgainGoesOnWithTheCRunTimesGenerator()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var start = LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(game));
        var before = new WalkGame(start).World;
        Assert.NotEqual(1u, before.EffectPool.Crt.Seed);                 // the program's start drew the stars and the flakes
        for (var i = 0; i < 5; i++)
        {
            before.EffectPool.CrtRandom();                               // a bubble's or a plasma spot's draws
        }
        var after = new WalkGame(start with { Game = start.Game with { FollowsAnotherWorld = true } }).World;
        Assert.Equal(1u, after.EffectPool.Crt.Seed);                     // no InitAtmos_ draws again
        after.KeepAcrossTheLoad(before);
        Assert.Equal(before.EffectPool.Crt.Seed, after.EffectPool.Crt.Seed);
    }
}
