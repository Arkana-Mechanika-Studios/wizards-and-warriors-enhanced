using WW.TestSupport;
using WW.Content.Saves;

namespace WW.Content.Tests.Saves;

/// <summary>
/// The active NPCs' script half in the fixture save (<c>SegRead_NPCData_</c>'s reads that the segment reader skipped before): the active list's slots
/// in order, each NPC's number matching its creature's, the handlers its script registered, its flags, purse, stock, and the waits and acts it left.
/// </summary>
public sealed class SegmentNpcScriptTests
{
    private const int Traveler = 18, TravelerNumber = 1, TalkHandler = 9, Mekdawa = 17;

    private static LevelSegment? Segment()
    {
        var path = TestSettings.SaveFile(GameFiles.Directory);
        if (path is null || !File.Exists(path))
        {
            GameFiles.ReportNotRun(nameof(SegmentNpcScriptTests), "the fixture save");
            return null;
        }
        return SaveGameReader.Parse(File.ReadAllBytes(path)).Segment;
    }

    [Fact]
    public void TheNpcsScriptHalfIsRead()
    {
        if (Segment() is not { } segment)
        {
            return;
        }
        Assert.Equal(Enumerable.Range(0, segment.Npcs.Count), segment.Npcs.Select(n => n.ActiveSlot));
        Assert.All(segment.Npcs, n =>
        {
            Assert.Equal(8, n.Stock.Count);
            Assert.Equal(8, n.Prices.Count);
            Assert.Equal(32, n.Flags.Count);
            Assert.Equal(16, n.Handlers.Count);
            Assert.InRange(n.Waits.Count, 0, 16);
            Assert.InRange(n.Acts.Count, 0, 16);
            Assert.InRange(n.RunState, 0, 2);
            Assert.Equal(30, n.IdleSeconds);
        });
        var traveler = segment.Npcs.Single(n => n.Creature == Traveler);
        Assert.Equal(TravelerNumber, traveler.Number);
        Assert.Equal(500, traveler.Purse);
        Assert.Equal(441, traveler.Handlers[TalkHandler]);
        Assert.Equal(10240, traveler.ByeRange);
        Assert.Equal([775, 576, 743, 743, 8, 0, 0, 0], traveler.Stock);
        var mekdawa = segment.Npcs.Single(n => n.Creature == Mekdawa);
        Assert.Single(mekdawa.Waits);
        Assert.Equal(1, mekdawa.Trade);
    }
}
