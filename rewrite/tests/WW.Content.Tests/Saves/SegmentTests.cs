using WW.TestSupport;
using WW.Content.Saves;
using WW.Content.Scenes;

namespace WW.Content.Tests.Saves;

/// <summary>The level segment in the fixture save: its creatures against the first world frame of the recording made from that save (a scene file, not the oracle's stream).</summary>
public sealed class SegmentTests
{
    private const int FirstMonsterSlot = 6;
    private const int BuriedFlag = 0x400000;
    private const float StepTolerance = 64f, HeightTolerance = 256f;

    private static LevelSegment? Segment()
    {
        var path = TestSettings.SaveFile(GameFiles.Directory);
        if (path is null || !File.Exists(path))
        {
            GameFiles.ReportNotRun(nameof(SegmentTests), "the fixture save");
            return null;
        }
        return SaveGameReader.Parse(File.ReadAllBytes(path)).Segment;
    }

    [Fact]
    public void TheBlockReadsToItsEnd()
    {
        if (Segment() is not { } segment)
        {
            return;
        }
        Assert.Equal(111, segment.CreatureCount);
        Assert.Equal(99, segment.Creatures.Count);
        Assert.Equal(15, segment.HoldTriggers.Count);
        Assert.Equal(2715, segment.FirstObject);
        Assert.Equal(3060, segment.ObjectCount);
        Assert.Equal(345, segment.Objects.Count);
        Assert.All(segment.Objects, o => Assert.True(o.Index >= segment.FirstObject && o.Index < segment.ObjectCount));
        Assert.All(segment.Creatures, c => Assert.InRange(c.Slot, FirstMonsterSlot, segment.CreatureCount - 1));
        Assert.Equal(51, segment.Npcs.Count);
        Assert.All(segment.Npcs, n => Assert.Contains(segment.Creatures, c => c.Slot == n.Creature));
        // every creature named by a hold trigger is one held under ground
        Assert.All(segment.HoldTriggers, h => Assert.NotEqual(0, segment.Creatures.Single(c => c.Slot == h.Creature).AiFlags & BuriedFlag));
    }

    /// <summary>Every creature of the block stands in the recording's first frame at the same place, in the same slot; the slots the block leaves out are not in the recording.</summary>
    [Fact]
    public void TheCreaturesStandWhereTheRecordingShowsThem()
    {
        var scenePath = GameFiles.SceneFile();
        if (Segment() is not { } segment || string.IsNullOrEmpty(scenePath) || !File.Exists(scenePath))
        {
            GameFiles.ReportNotRun(nameof(TheCreaturesStandWhereTheRecordingShowsThem), "the fixture save and the recorded scene (WW_SCENE_FILE)");
            return;
        }
        var first = SceneFileReader.Parse(File.ReadAllBytes(scenePath)).Frames[0];
        var recorded = first.Objects.Where(o => o.Key is >= FirstMonsterSlot and < 0x10000).ToDictionary(o => o.Key);
        Assert.Equal(segment.Creatures.Count, recorded.Count);
        var exact = 0;
        foreach (var creature in segment.Creatures)
        {
            var seen = recorded[creature.Slot];
            Assert.Equal(creature.Visible != 0, seen.Visible);
            // the object is the creature's own place, plus the offset of one held under ground; a few have taken a step by the first frame, and the animation lifts some
            var offsetY = (creature.AiFlags & BuriedFlag) != 0 ? creature.Offset.Y : 0f;
            Assert.InRange(seen.Position[0], creature.Position.X - StepTolerance, creature.Position.X + StepTolerance);
            Assert.InRange(seen.Position[1], creature.Position.Y + offsetY - HeightTolerance, creature.Position.Y + offsetY + HeightTolerance);
            Assert.InRange(seen.Position[2], creature.Position.Z - StepTolerance, creature.Position.Z + StepTolerance);
            exact += seen.Position[0] == creature.Position.X && seen.Position[2] == creature.Position.Z ? 1 : 0;
        }
        Assert.True(exact >= segment.Creatures.Count * 9 / 10, $"only {exact} of {segment.Creatures.Count} are exactly in place");
    }
}
