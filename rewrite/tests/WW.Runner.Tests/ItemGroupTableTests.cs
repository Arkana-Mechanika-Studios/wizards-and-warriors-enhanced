using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>An item's object made while the walk runs gets GraphObj_Create_'s group table (group 0 shown), as the level's own items do: a model with groups no longer draws them all.</summary>
// new: test of WalkItemObjects.MakeObject and StartingGame.ItemPolygonGroups
public sealed class ItemGroupTableTests
{
    [Fact]
    public void AMadeItemObjectShowsOnlyItsFirstGroup()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var start = LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(game));
        var world = new WalkGame(start).World;
        // the first item model with groups (a book, a heart: the models whose objects showed every group)
        var model = Enumerable.Range(0, 2000).FirstOrDefault(m => start.Game.ItemPolygonGroups(m) > 1, -1);
        Assert.True(model >= 0, "no item model with groups");
        var body = world.ItemObjects.MakeObject(model);
        Assert.Equal(start.Game.ItemPolygonGroups(model), body.PolygonGroups.Length);
        Assert.Equal(1, body.PolygonGroups[0]);
        Assert.All(body.PolygonGroups.Skip(1), g => Assert.Equal(0, g));
    }
}
