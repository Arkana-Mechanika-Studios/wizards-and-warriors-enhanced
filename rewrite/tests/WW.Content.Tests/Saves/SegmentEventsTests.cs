using WW.TestSupport;
using WW.Content.Saves;
using WW.Content.Triggers;

namespace WW.Content.Tests.Saves;

/// <summary>The event blocks of the fixture save's level segment, against the level's own tables in the game copy.</summary>
public sealed class SegmentEventsTests
{
    private const int WorldStateBytes = 4096, ObjectTagWords = 5360, BspSlots = 16, TriggerDataWords = 32, Parameters = 30;

    private static SaveGame? Save()
    {
        var path = TestSettings.SaveFile(GameFiles.Directory);
        if (path is null || !File.Exists(path))
        {
            GameFiles.ReportNotRun(nameof(SegmentEventsTests), "the fixture save");
            return null;
        }
        return SaveGameReader.Parse(File.ReadAllBytes(path));
    }

    /// <summary>Every block has one record per record of the level's table, in order, and the trigger data's parameters are the table's.</summary>
    [Fact]
    public void TheBlocksMatchTheLevelsTables()
    {
        if (Save() is not { Segment.Events: { } events } save || GameFiles.Directory is not { } game)
        {
            return;
        }
        var spoke = save.Spoke;
        var triggers = TriggerTable.Parse(File.ReadAllBytes(Path.Combine(game, $"D6Trig{spoke:00}.dat")));
        var bounds = BoundAreaTable.Parse(File.ReadAllBytes(Path.Combine(game, $"D6Boun{spoke:00}.dat")));
        var specials = SpecialTable.Parse(File.ReadAllBytes(Path.Combine(game, $"D6Spec{spoke:00}.dat")));
        var switches = SwitchTable.Parse(File.ReadAllBytes(Path.Combine(game, $"D6Swit{spoke:00}.dat")));
        var traps = TrapTable.Parse(File.ReadAllBytes(Path.Combine(game, $"D6Trap{spoke:00}.dat")));

        Assert.Equal(Enumerable.Range(1, triggers.Records.Count), events.Triggers.Select(t => t.Trigger));
        Assert.Equal(Enumerable.Range(1, bounds.Records.Count), events.BoundAreas.Select(b => b.Area));
        Assert.Equal(Enumerable.Range(1, specials.Records.Count), events.Specials.Select(s => s.Special));
        Assert.Equal(Enumerable.Range(1, switches.Records.Count), events.Switches.Select(s => s.Switch));
        Assert.Equal(Enumerable.Range(0, traps.Records.Count), events.Traps.Select(t => t.Trap));   // gTrap[] is 0-based (InitSpokeTraps_), the other tables 1-based
        for (var i = 0; i < events.Triggers.Count; i++)
        {
            var saved = events.Triggers[i];
            var file = triggers.Records[i];
            Assert.Equal(TriggerDataWords, saved.Data.Count);
            Assert.Equal(file.State, saved.State);
            Assert.Equal(file.Parameters, saved.Data.Take(Parameters));
        }
        Assert.All(events.BoundAreas.Zip(bounds.Records), p => Assert.Equal(p.Second.State, p.First.State));
        Assert.All(events.Switches.Zip(switches.Records), p => Assert.Equal(p.Second.Target, p.First.Target));
    }

    /// <summary>What the save itself says: no event is queued, every moved entity names a BSP slot, and the tables the event code reads are whole.</summary>
    [Fact]
    public void TheSavesOwnState()
    {
        if (Save() is not { Segment: { Events: { } events } segment } save)
        {
            return;
        }
        Assert.Equal(-1, events.QueueHead);
        Assert.Equal(-1, events.QueueTail);
        Assert.Empty(events.Queue);
        Assert.Equal(40, events.Entities.Count);
        Assert.All(events.Entities, e => Assert.InRange(e.Bsp, 0, BspSlots - 1));
        Assert.Empty(events.SwitchProps);
        Assert.Empty(events.TrapProps);
        Assert.Equal(64, events.Occupied.Count);
        Assert.Equal(ObjectTagWords, segment.ObjectTags.Count);
        Assert.Equal(BspSlots, segment.BspObjectFirst.Count);
        Assert.Equal(WorldStateBytes, save.WorldStates.Count);
        // trigger 45 (a message from bound area 35's state 31) has fired and disarmed itself; its state is set in the world states
        var t45 = events.Triggers[44];
        Assert.Equal(0, t45.Armed);
        Assert.Equal(1, t45.LastSeen);
        Assert.Equal(1, save.WorldStates[256 * save.Spoke + t45.State]);
    }
}
