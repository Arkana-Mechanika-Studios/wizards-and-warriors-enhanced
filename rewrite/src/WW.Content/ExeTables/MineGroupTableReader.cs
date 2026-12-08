namespace WW.Content.ExeTables;

/// <summary>
/// The mine groups' table compiled into the EXE: for each of the 16 groups, up to six items with their counts, which the load of level 5 places on the
/// group's props (an item or a count of 0 ends a group's list).
/// </summary>
/// <param name="Items">Each group's six (kind, count) pairs, group 0 first.</param>
// orig: _mineGrup (minegrup.c); read by MakeMineGrup_
public sealed record MineGroupTable(IReadOnlyList<IReadOnlyList<(short Kind, short Count)>> Items)
{
    /// <summary>The groups (<c>MINE_GRUPS</c>): a byte 32 from 1 to 15 names one.</summary>
    public const int Count = 16;

    /// <summary>The pairs a group holds (<c>MINE_ITEMS</c>).</summary>
    public const int ItemsPerGroup = 6;

    /// <summary>No group places anything (a level other than 5 never reads the table).</summary>
    public static MineGroupTable None { get; } = new([.. Enumerable.Range(0, Count).Select(_ => (IReadOnlyList<(short, short)>)[])]);
}

/// <summary>Reader of the mine groups' table.</summary>
// orig: _mineGrup (minegrup.c); 16 groups of 6 pairs of words (item, count)
public static class MineGroupTableReader
{
    private const uint Table = 0x5ED1D4;

    /// <summary>The table as the image holds it.</summary>
    public static MineGroupTable Read(ExeImage exe)
    {
        var r = exe.ReaderAt(Table, MineGroupTable.Count * MineGroupTable.ItemsPerGroup * 4);
        var groups = new List<IReadOnlyList<(short, short)>>();
        for (var g = 0; g < MineGroupTable.Count; g++)
        {
            var items = new List<(short, short)>();
            for (var k = 0; k < MineGroupTable.ItemsPerGroup; k++)
            {
                items.Add((r.ReadInt16(), r.ReadInt16()));
            }
            groups.Add(items);
        }
        return new MineGroupTable(groups);
    }
}
