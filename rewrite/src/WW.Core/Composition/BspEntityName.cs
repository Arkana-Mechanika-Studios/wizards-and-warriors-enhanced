namespace WW.Core.Composition;

/// <summary>One row of the game's table of named BSP entities: the doors and levers the pointer names.</summary>
/// <param name="Spoke">The level it belongs to (<c>gSpokeNumber</c>).</param>
/// <param name="Packed">The entity's key: its BSP number times 100,000 plus its number in that BSP.</param>
/// <param name="Name">The name the pointer shows.</param>
// orig: bspEntityName (bentname.c)
// 29 rows of 48 bytes: the spoke, the key, then 40 bytes of name
public sealed record BspEntityName(int Spoke, int Packed, string Name)
{
    /// <summary>The key of a pointer target that is a BSP entity (bit 31 set): its BSP in bits 16 to 23 and the entity in the low word.</summary>
    // orig: DrawTargetName_ (d6spoke.c)
    // the BSP number is (target & 0xFF0000) >> 16, times 100,000, plus the low word
    public static int KeyOf(uint target) => ((int)((target & 0xFF0000) >> 16) * 100000) + (int)(target & 0xFFFF);

    /// <summary>The name of an entity in a level, empty where the table has none.</summary>
    // orig: GetBspEntityName_ (bentname.c)
    public static string Of(IReadOnlyList<BspEntityName> table, int spoke, int packed) => table.FirstOrDefault(r => r.Spoke == spoke && r.Packed == packed)?.Name ?? "";
}
