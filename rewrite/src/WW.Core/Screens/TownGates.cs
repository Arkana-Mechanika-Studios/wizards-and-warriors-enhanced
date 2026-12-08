namespace WW.Core.Screens;

/// <summary>Where a party enters a level: the entry's place in whole world units and the way it faces (a quarter turn is 256).</summary>
/// <param name="X">East.</param>
/// <param name="Y">Up.</param>
/// <param name="Z">North.</param>
/// <param name="Direction">The facing.</param>
// orig: GetEntryPosition_ (d6spoke.c); Entry_X, Entry_Y, Entry_Z and Entry_Dir
public readonly record struct EntryPlace(int X, int Y, int Z, int Direction);

/// <summary>Where a town's gate leads: the level and its entry, and each entry's place. Compiled into the original as code, kept here as its two tables.</summary>
// orig: SetSpokeEntry_ (deep6.c), GetEntryPosition_ (d6spoke.c)
// as the original behaves; tests: fq_cs_specs_screen1 (function tests), TownHubTests
public static class TownGates
{
    private const int Valeia = 0, IshadNha = 1, Brimloch = 2;
    private const int Facing = 0x100;

    /// <summary>The level and entry the party goes to when it leaves <paramref name="town"/> by <paramref name="gate"/>; a town outside 0 to 2 leaves both as they are.</summary>
    /// <param name="town">The town.</param>
    /// <param name="gate">The gate the hub's click named (the entry number as the hub left it).</param>
    /// <param name="spoke">The level number before.</param>
    // orig: SetSpokeEntry_ (deep6.c)
    public static (int Spoke, int Entry) Leads(int town, int gate, int spoke) => town switch
    {
        Valeia => (0, gate),
        IshadNha => gate != 0 ? (3, 1) : (0, 2),
        Brimloch => gate != 0 ? (11, 1) : (3, gate),
        _ => (spoke, gate),
    };

    /// <summary>The place of an entry of a level; a level or entry the table does not have keeps <paramref name="before"/>.</summary>
    // orig: GetEntryPosition_ (d6spoke.c); the switch by gSpokeNumber and, for levels 0 and 3, by gSpokeEntryNum
    public static EntryPlace Place(int spoke, int entry, EntryPlace before) => (spoke, entry) switch
    {
        (0, 0) => new(0x35200, 0, 0x14600, Facing),
        (0, 1) => new(0x2D600, 0, 0x12200, 3 * Facing),
        (0, 2) => new(0x2A00, 0x1C00, 0x44C00, Facing),
        (1, _) => new(0x46E00, 0x820, 0x25300, Facing),
        (2, _) => new(0x54600, 0x1428, 0x4B200, 3 * Facing),
        (3, 0) => new(0x1F12, 0xC00, 0x45600, Facing),
        (3, 1) => new(0x45600, 0x442, 0x2A00, 3 * Facing),
        (4, _) => new(0x1BA00, 0x400, 0x1B000, 0),
        (5, _) => new(0x20000, -0xB00, 0x1F400, Facing),
        (6, _) => new(0x34B00, -0x3B00, 0x23B00, 0),
        (7, _) => new(0x2C200, -0x800, 0x1CA00, 0),
        (8, _) => new(0x1AC00, 0x400, 0x25A00, 0),
        (9, _) => new(0x33A00, -0x900, 0x24000, 0),
        (10, _) => new(0x36C00, -0x1400, 0x33400, 2 * Facing),
        (11, _) => new(0x5D800, 0x400, 0x6400, 3 * Facing),
        (12, _) => new(0x29A00, -0x1500, 0x22200, 0),
        _ => before,
    };
}
