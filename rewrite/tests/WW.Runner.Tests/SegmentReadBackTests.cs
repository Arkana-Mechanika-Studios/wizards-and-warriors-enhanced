using WW.Content.Saves;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// What <c>SegRead_MonsterData_</c> and <c>SegRead_NPCMSGQueue_</c> read back over the level's load and <c>SegWrite_*</c> writes again: each creature's height (+0x5C)
/// and the NPCs' message ids.
/// </summary>
public sealed class SegmentReadBackTests
{
    [Fact]
    public void ALoadedLevelTakesTheSegmentsHeightsAndMessageIdsAndWritesThemBack()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var start = LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(game));
        var segment = start.Save!.Segment!;
        var world = new WalkGame(start).World;
        // the height read over the model's, before any frame
        Assert.All(segment.Creatures, c => Assert.Equal(c.Height, world.Creatures[c.Slot].Height));
        var ids = segment.MessageIds!;
        Assert.Equal(ids.Last, world.Npcs.Local.LastId);
        Assert.Equal(ids.Ids, world.Npcs.Messages.Ids);
        Assert.Equal(ids.Npcs, world.Npcs.Messages.IdNpcs);
        // written again as the world holds them
        var written = LevelArchive.Segment(world, segment);
        Assert.Equal(segment.Creatures.Select(c => (c.Slot, c.Height)), written.Creatures.Select(c => (c.Slot, c.Height)));
        Assert.Equal(ids.Last, written.MessageIds!.Last);
        Assert.Equal(ids.Ids, written.MessageIds.Ids);
        Assert.Equal(ids.Npcs, written.MessageIds.Npcs);
    }

    /// <summary>
    /// The original's save with the Traveler's question waiting: the load takes the queue and its tables'
    /// places, and the segment written at once is the original's byte for byte, the message's text with the byte after its zero as read.
    /// </summary>
    [Fact]
    public void ALoadedLevelTakesTheWaitingMessageAndWritesItBackAsRead()
    {
        if (WalkGameTests.GameFolder() is not { } game || PlaythroughRecordingTests.Recording(PlaythroughRecordingTests.NpcSaveFolder) is not { } recording)
        {
            return;
        }
        var start = LevelLoader.LoadSave(File.ReadAllBytes(Path.Combine(recording, "saved", "game00.sav")), new FolderGameFiles(game));
        var segment = start.Save!.Segment!;
        var world = new WalkGame(start).World;
        var queue = world.Npcs.Messages.Queue;
        Assert.Equal(segment.MessageIds!.Queued, queue.Count);
        Assert.Contains("Traveler", System.Text.Encoding.Latin1.GetString(queue[0].Text!), StringComparison.Ordinal);
        var written = LevelArchive.Segment(world, segment);
        Assert.Equal(1, written.MessageIds!.Queued);
        // the queue's block (header word 24): the ids, the count, the one message's length, text and seven tables
        var (a, b) = (SegmentWriter.Write(segment), SegmentWriter.Write(written));
        var at = BitConverter.ToInt32(a, 24 * sizeof(int));
        var block = sizeof(int) + 2048 + 2 * sizeof(int) + BitConverter.ToInt32(a, at + sizeof(int) + 2048 + sizeof(int)) + 7 * 516;
        Assert.Equal(a.AsSpan(at, block).ToArray(), b.AsSpan(at, block).ToArray());
    }
}
