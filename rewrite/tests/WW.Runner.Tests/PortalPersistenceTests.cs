using WW.Content.Saves;
using WW.Core;
using WW.Core.Fight;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>The portals and calls home survive the world data and a save: written over a world file they read back, and a start that carries them puts them on the spells' world.</summary>
public sealed class PortalPersistenceTests
{
    private static PortalState Sample() => new(
        [.. Enumerable.Range(0, SpellWorld.PortalLevels).Select(i => i % 3 == 0 ? 1 : 0)],
        [.. Enumerable.Range(0, SpellWorld.PortalLevels).Select(i => new Vec3(i, i * 2, i * 3))],
        [1, 0, 1, 0, 0, 1],
        [.. Enumerable.Range(0, 6).Select(i => new Vec3(100 + i, 200 + i, 300 + i))]);

    [Fact]
    public void ThePortalsGoThroughTheWorldDataAndBack()
    {
        var world = WorldData.New();
        Assert.Equal(WorldData.Bytes, world.Length);
        var sample = Sample();
        WorldData.Write(world, 0, 5, null, null, sample);
        var read = WorldData.Portals(world);
        Assert.Equal(sample.Flag, read.Flag);
        Assert.Equal(sample.Base, read.Base);
        Assert.Equal(sample.HomeReturn, read.HomeReturn);
        Assert.Equal(sample.Home, read.Home);
        // written without portals, the world data keeps them
        WorldData.Write(world, 0, 6, null, null);
        Assert.Equal(sample.Base, WorldData.Portals(world).Base);
    }

    [Fact]
    public void AStartWithPortalsPutsThemOnTheSpellsWorld()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var save = SaveGameReader.Parse(File.ReadAllBytes(path));
        var start = LevelLoader.Load(save with { Portals = Sample() }, new FolderGameFiles(game));
        var walk = new WalkGame(start);
        var portals = walk.World.Portals;
        Assert.Equal(Sample().Base, portals.Base);
        Assert.Equal(Sample().Flag, portals.Flag);
        Assert.Equal(Sample().Home, portals.Home);
        Assert.Equal(Sample().HomeReturn, portals.HomeReturn);
        // the walk's save carries them
        Assert.Equal(Sample().Base, WalkSave.Of(walk.World, 0, save, null, "", "").Portals!.Base);
    }
}
