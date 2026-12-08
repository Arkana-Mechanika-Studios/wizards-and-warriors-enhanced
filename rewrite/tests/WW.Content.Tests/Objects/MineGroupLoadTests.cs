using WW.Content.ExeTables;
using WW.Content.Objects;

namespace WW.Content.Tests.Objects;

/// <summary>
/// The mine groups: the table the EXE holds, and level 5's lists grouping their ore piles by
/// byte 32 with each group's items taking the slots after its building's objects.
/// </summary>
// new: tests of MineGroupTableReader and LevelObjectLoad's mine groups over the player's files; replaces nothing in the original
public sealed class MineGroupLoadTests
{
    private static MineGroupTable? Table()
    {
        var exe = GameFiles.Find("deep6.exe");
        return exe.Count == 0 ? null : GameExeTables.Read(File.ReadAllBytes(exe[0])).MineGroups;
    }

    /// <summary>The table read from the image is the original's: groups 0, 3 and 12 to 15 empty, group 7 three items, group 8 four ore of one kind.</summary>
    [Fact]
    public void TheTableIsTheOriginals()
    {
        if (Table() is not { } table)
        {
            return;
        }
        (short, short)[] Group(int g) => [.. table.Items[g].TakeWhile(p => p.Kind != 0 && p.Count != 0)];
        Assert.Empty(Group(0));
        Assert.Equal([(162, 1)], Group(1));
        Assert.Equal([(163, 1), (164, 1)], Group(2));
        Assert.Empty(Group(3));
        Assert.Equal([(160, 2)], Group(4));
        Assert.Equal([(161, 3), (163, 1), (164, 2)], Group(7));
        Assert.Equal([(162, 4), (163, 2), (164, 1)], Group(8));
        Assert.Equal([(158, 1), (161, 1)], Group(11));
        Assert.All(Enumerable.Range(12, 4), g => Assert.Empty(Group(g)));
    }

    /// <summary>
    /// Level 5's buildings: every prop whose byte 32 is 1 to 15 is in its group, the last first; a group's items are as many as its table asks or its props
    /// allow; their slots follow their building's objects and the next building's objects follow them; another level makes no group.
    /// </summary>
    [Fact]
    public void TheMinesListsGroupTheirPiles()
    {
        if (Table() is not { } table)
        {
            return;
        }
        var folder = GameFiles.Directory!;
        var placements = GameExeTables.Read(File.ReadAllBytes(GameFiles.Find("deep6.exe")[0])).DungeonPlacements;
        ObjectList? List(string name) => File.Exists(Path.Combine(folder, name)) ? ObjectListReader.Parse(File.ReadAllBytes(Path.Combine(folder, name))) : null;
        var buildings = placements.Where(p => p.Spoke == LevelObjectLoad.MineLevel)
            .Select((p, i) => (i + 1, List(LevelObjectLoad.ListFile(p.BspName)), p.WorldOrigin)).ToList();
        var lists = LevelObjectLoad.Load(null, buildings, 0, LevelObjectLoad.MineLevel, table);
        Assert.NotEmpty(lists.MineGroups);
        var bySlot = lists.Entries.Where(e => e.Kind == ObjectKind.Prop).ToDictionary(e => e.Slot);
        foreach (var g in lists.MineGroups)
        {
            Assert.All(g.PropSlots, s => Assert.Equal(g.Group, bySlot[s].Parameter));
            Assert.Equal(g.PropSlots.OrderByDescending(s => s), g.PropSlots);
            var asked = table.Items[g.Group].TakeWhile(p => p.Kind != 0 && p.Count != 0).Sum(p => p.Count);
            Assert.Equal(Math.Min(asked, g.PropSlots.Count), g.Items.Count);
        }
        var objects = lists.Entries.Count(e => e.Kind != ObjectKind.Monster);
        var items = lists.MineGroups.Sum(g => g.Items.Count);
        Assert.Equal(objects + items, lists.ObjectCount);
        var all = lists.Entries.Where(e => e.Kind != ObjectKind.Monster).Select(e => e.Slot).Concat(lists.MineGroups.SelectMany(g => g.Items.Select(i => i.Slot))).Order();
        Assert.Equal(Enumerable.Range(0, objects + items), all);
        var other = LevelObjectLoad.Load(null, buildings, 0, LevelObjectLoad.MineLevel - 1, table);
        Assert.Empty(other.MineGroups);
    }
}
