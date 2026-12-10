using WW.Core.Collision;

namespace WW.Content.ExeTables;

/// <summary>
/// The tables that exist only inside the player's <c>deep6.exe</c>, read here: spells, the model name tables,
/// the collision hull sizes and the dungeon placement list. Plain immutable data; every address stays inside the readers.
/// </summary>
/// <param name="Spells">All 105 spell rows in table order (not id order).</param>
/// <param name="Models">The tables that turn model numbers into file names.</param>
/// <param name="ClipHulls">Collision hull sizes and move padding.</param>
/// <param name="DungeonPlacements">Where each dungeon level sits in its spoke (spokes 1, 2, 4..10, 12).</param>
// orig: gSpellData (spells.c), MonMDLData (mdldata.c), cliphull_size (bsp_phys.c), LoadSpokeSegment_ (d6spoke.c)
// the original uses these as memory of its own image
public sealed record GameExeTables(
    IReadOnlyList<SpellRecord> Spells,
    ModelNameTables Models,
    ClipHullSizes ClipHulls,
    IReadOnlyList<DungeonPlacement> DungeonPlacements)
{
    /// <summary>
    /// Reads every table from the bytes of <c>deep6.exe</c>. Throws <see cref="ContentFormatException"/> for any file other
    /// than the supported GOG build or a copy of it edited only in its data (see <see cref="ExeImage.Refusal"/>).
    /// </summary>
    public static GameExeTables Read(ReadOnlyMemory<byte> exeFile)
    {
        var exe = ExeImage.Open(exeFile);
        return new GameExeTables(
            SpellTableReader.Read(exe),
            ModelNameTablesReader.Read(exe),
            ClipHullSizesReader.Read(exe),
            DungeonPlacementReader.Read(exe))
        {
            MineGroups = MineGroupTableReader.Read(exe),
        };
    }

    /// <summary>The mine groups' items (level 5's ore piles); none when the tables were made without the image.</summary>
    public MineGroupTable MineGroups { get; init; } = MineGroupTable.None;
}
