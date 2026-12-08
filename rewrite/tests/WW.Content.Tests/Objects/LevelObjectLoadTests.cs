using WW.Content.ExeTables;
using WW.Content.Objects;
using WW.Content.Saves;
using WW.Core;

namespace WW.Content.Tests.Objects;

/// <summary>
/// The object lists of a level never visited loaded as <c>LoadSpokeSegment_</c> loads them (LevelObjectLoad): every level of the game, and the crypt's tables
/// against the segment the original wrote of the crypt it built fresh (the fifth recorded session).
/// </summary>
// new: tests of LevelObjectLoad over the player's files; replaces nothing in the original
public sealed class LevelObjectLoadTests
{
    private const int CryptLevel = 1, MostTerrainObjects = 0x1400, MostCreatures = 200;

    // every level's lists as the load reads them: a dungeon's buildings from slot 1 (slot 0 is the null BSP), an outdoor level's terrain list then its buildings
    private static IEnumerable<(int Spoke, LevelObjects Lists, int Records)> EveryLevel()
    {
        var exe = GameFiles.Find("deep6.exe");
        if (exe.Count == 0)
        {
            yield break;
        }
        var folder = GameFiles.Directory!;
        ObjectList? List(string name) => File.Exists(Path.Combine(folder, name)) ? ObjectListReader.Parse(File.ReadAllBytes(Path.Combine(folder, name))) : null;
        var placements = GameExeTables.Read(File.ReadAllBytes(exe[0])).DungeonPlacements;
        foreach (var spoke in placements.Select(p => p.Spoke).Distinct())
        {
            var buildings = placements.Where(p => p.Spoke == spoke).Select((p, i) => (i + 1, List(LevelObjectLoad.ListFile(p.BspName)), p.WorldOrigin)).ToList();
            yield return (spoke, LevelObjectLoad.Load(null, buildings, 0, spoke, MineGroupTable.None), buildings.Sum(b => b.Item2?.Records.Count(Makes) ?? 0));
        }
        foreach (var spoke in new[] { 3, 11 })
        {
            if (List($"spoke{spoke:00}.tol") is { } terrain)
            {
                var buildings = WW.Content.Terrain.LevelInteriorsReader.Placements(terrain).Select((p, i) => (i, List(LevelObjectLoad.ListFile(p.Name)), p.Origin)).ToList();
                yield return (spoke, LevelObjectLoad.Load(terrain, buildings, 0, spoke, MineGroupTable.None), terrain.Records.Count(Makes) + buildings.Sum(b => b.Item2?.Records.Count(Makes) ?? 0));
            }
        }
    }

    private static bool Makes(ObjectRecord r) => r.Kind is ObjectKind.Prop or ObjectKind.Item or ObjectKind.Monster;

    /// <summary>
    /// Every level: one entry for each prop, item and monster record; their object numbers distinct and tagged with their kind and slot; the terrain slots and
    /// the creature slots (from 6) handed out in order, inside the original's limits; each list's first number after the one before.
    /// </summary>
    [Fact]
    public void EveryLevelsListsLoadInOrder()
    {
        var levels = EveryLevel().ToList();
        if (GameFiles.Directory is null)
        {
            return;
        }
        Assert.True(levels.Count >= 12, $"{levels.Count} levels");
        foreach (var (spoke, lists, records) in levels)
        {
            Assert.Equal(records, lists.Entries.Count);
            Assert.Equal(lists.Entries.Count, lists.Entries.Select(e => e.Number).Distinct().Count());
            var objects = lists.Entries.Where(e => e.Kind != ObjectKind.Monster).Select(e => e.Slot).ToList();
            var creatures = lists.Entries.Where(e => e.Kind == ObjectKind.Monster).Select(e => e.Slot).ToList();
            Assert.Equal(Enumerable.Range(0, objects.Count), objects);
            Assert.Equal(Enumerable.Range(LevelObjectLoad.FirstCreatureSlot, creatures.Count), creatures);
            Assert.True(lists.ObjectCount < MostTerrainObjects && lists.CreatureCount < MostCreatures, $"level {spoke}");
            foreach (var e in lists.Entries)
            {
                var kind = e.Kind switch { ObjectKind.Item => 0x40000000, ObjectKind.Prop => 0x08000000, _ => 0x20000000 };
                Assert.Equal(kind + e.Slot, lists.ObjectTags[e.Number]);
            }
            Assert.Equal(lists.ObjectTags.Count(t => t != 0), lists.Entries.Count);
        }
    }

    /// <summary>
    /// The crypt (level 1: CRYPTA in slot 1, CRYPTB in slot 2) loaded from its lists gives the tables the original wrote when the party left the crypt it had
    /// built fresh: every object number's tag, each list's first number, the terrain objects' count, each object's slot, kind and record.
    /// </summary>
    [Fact]
    public void TheCryptsListsGiveTheOriginalsTables()
    {
        var written = GameFiles.Directory is { } game ? Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", "session5-firstvisit-20261126", "written-D6SEG01.GAM")) : "";
        var exe = GameFiles.Find("deep6.exe");
        if (exe.Count == 0 || !File.Exists(written))
        {
            return;
        }
        var folder = GameFiles.Directory!;
        var placements = GameExeTables.Read(File.ReadAllBytes(exe[0])).DungeonPlacements.Where(p => p.Spoke == CryptLevel).ToList();
        var buildings = placements.Select((p, i) => (i + 1, (ObjectList?)ObjectListReader.Parse(File.ReadAllBytes(Path.Combine(folder, LevelObjectLoad.ListFile(p.BspName)))), p.WorldOrigin)).ToList();
        var lists = LevelObjectLoad.Load(null, buildings, 0, CryptLevel, MineGroupTable.None);
        var original = SegmentReader.Parse(File.ReadAllBytes(written));
        Assert.Equal(original.ObjectTags, lists.ObjectTags);
        Assert.Equal(original.BspObjectFirst, lists.BspObjectFirst);
        Assert.Equal(original.ObjectCount, lists.ObjectCount);
        var fresh = FreshSegment.Of(CryptLevel, lists, 0, []);
        Assert.Equal(original.Objects.Select(o => (o.Index, o.RecordId, o.IsProp, o.Angles)), fresh.Objects.Select(o => (o.Index, o.RecordId, o.IsProp, o.Angles)));
    }
}
