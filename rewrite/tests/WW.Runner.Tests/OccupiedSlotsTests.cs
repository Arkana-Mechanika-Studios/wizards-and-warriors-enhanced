using WW.Content.Saves;
using WW.Core.Events;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>The level's occupied slots (<c>WOccupied</c>) are read from the save's segment, cleared where a picked-up object stood, and written back.</summary>
public sealed class OccupiedSlotsTests
{
    [Fact]
    public void TheOccupiedSlotsAreReadFreedAndWrittenBack()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var save = SaveGameReader.Parse(File.ReadAllBytes(path));
        var world = new WalkGame(LevelLoader.Load(save, new FolderGameFiles(game))).World;
        var (slots, first) = world.Items!.Occupied!.Value;
        var saved = save.Segment!.Events!.Occupied;
        for (var i = 0; i < EventDeedState.SlotsPerSpoke; i++)
        {
            Assert.Equal(BitConverter.ToInt32(saved.ToArray(), i * sizeof(int)), slots[first + i]);
        }
        slots[first + 3] = 777;
        slots[first + 9] = 778;
        var written = LevelArchive.Segment(world, save.Segment!).Events!.Occupied;
        Assert.Equal(777, BitConverter.ToInt32(written.ToArray(), 3 * sizeof(int)));
        world.Items.FreeOccupied(777);
        Assert.Equal(0, slots[first + 3]);
        Assert.Equal(778, slots[first + 9]);
    }
}
