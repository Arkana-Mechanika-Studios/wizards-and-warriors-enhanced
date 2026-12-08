using WW.Content.Saves;
using WW.Core.Encounters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The segment's lists reach the walk's world (SegRead_EventData_ after InitGenEnc_ and InitWorldItemList_): the dropped items' list and its purge's place,
/// the summons' slots, times and turns; and the level archive writes them back as the world holds them.
/// </summary>
public sealed class SegmentSlotsTests
{
    [Fact]
    public void TheSegmentsListsReachTheWorldAndGoBack()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var save = SaveGameReader.Parse(File.ReadAllBytes(path));
        var events = save.Segment!.Events!;
        var world = new WalkGame(LevelLoader.Load(save, new FolderGameFiles(game))).World;

        var (index, list) = events.WorldItemList();
        Assert.Equal(index, world.Items.World.PurgeIndex);
        Assert.Equal(list, world.Items.World.List);
        Assert.Equal(WorldItems.ListSize, list.Length);
        Assert.Equal(events.Slots.Conjured, world.Conjured.Creature);
        Assert.Equal(events.Slots.ConjureTime, world.Conjured.Time);
        Assert.Equal(events.Slots.ConjureTurn, world.Conjured.Turn);
        Assert.Same(world.Fight.Flags.Conjured, world.Conjured.Creature);

        // the world's own values are what the archive writes
        world.Items.World.PurgeIndex = 7;
        world.Items.World.List[3] = 42;
        world.Conjured.Time[1] = 120000;
        var written = LevelArchive.Segment(world, save.Segment!).Events!;
        var (writtenIndex, writtenList) = written.WorldItemList();
        Assert.Equal(7, writtenIndex);
        Assert.Equal(world.Items.World.List, writtenList);
        Assert.Equal(120000, written.Slots.ConjureTime[1]);
        Assert.Equal(events.Slots.ConjureIndex, written.Slots.ConjureIndex);
        Assert.Equal(ConjureState.Slots, written.Slots.Conjured.Count);
        Assert.Equal(FightFlags.ConjuredCount, ConjureState.Slots);
        Assert.Equal(EncounterState.Slots, written.Slots.Encounters.Count);
    }

    /// <summary>The save's fountain timers (ReadFountainTimers_) reach the walk's fountains, and a save of the walk writes the world's (WriteFountainTimers_).</summary>
    [Fact]
    public void TheSavesFountainTimersReachTheWorldAndGoBack()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var bytes = File.ReadAllBytes(path);
        var save = SaveGameReader.Parse(bytes);
        var world = new WalkGame(LevelLoader.Load(save, new FolderGameFiles(game))).World;
        Assert.Equal(17 * 6, save.FountainTimers.Count);
        Assert.Equal(17, world.Fountains.Count);
        Assert.Equal(save.FountainTimers, world.Fountains.SelectMany(f => f.Timer));

        world.Fountains[2].Timer[4] = 9;
        var again = SaveGameReader.Parse(SaveGameWriter.Write(bytes, WalkSave.Of(world, save.Steered, save, save.Segment, "x", "y")));
        Assert.Equal(9, again.FountainTimers[2 * 6 + 4]);
        Assert.Equal(save.FountainTimers.Count, again.FountainTimers.Count);
    }
}
