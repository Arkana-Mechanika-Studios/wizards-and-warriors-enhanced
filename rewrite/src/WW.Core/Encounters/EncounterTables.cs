namespace WW.Core.Encounters;

/// <summary>The group that may follow an encounter of a type: the percent added to the chance, the type that comes, and the other type that comes half the time (0 none).</summary>
/// <param name="Percent">The template's word +0x148; 0: none ever comes.</param>
/// <param name="Kind">The template's word +0x14A.</param>
/// <param name="OtherKind">The template's word +0x14C; when set, a draw of 2 picks it half the time.</param>
// orig: GenerateEncounter_ (genenc.c); the template words it reads after each group
public readonly record struct EncounterCompanions(short Percent, short Kind, short OtherKind);

/// <summary>Where a level's land encounter table applies: a whole level or interior, or a box in it.</summary>
/// <param name="Spoke">The level.</param>
/// <param name="Area">The interior's place in the level's BSP list, -1 for the open land (or, without a box, for any).</param>
/// <param name="Table">The row of <see cref="EncounterTables.Land"/>.</param>
/// <param name="HasBox">Only inside the box: from <paramref name="Min"/> (inclusive) to <paramref name="Max"/> (exclusive), in tiles, inside an interior from its origin.</param>
/// <param name="Min">The box's low corner, in tiles.</param>
/// <param name="Max">The box's high corner, in tiles.</param>
// orig: _EncTabArea (genenc.c); 40 bytes an entry, the list ends with a spoke of -1
public readonly record struct EncounterArea(int Spoke, int Area, int Table, bool HasBox, Vec3 Min, Vec3 Max);

/// <summary>The random encounters' tables of the game's image: the land tables (six rows of three tiers of types), the water types by level, and where each land table applies.</summary>
/// <param name="Land">By table (0 to 27), row (0 to 5) and tier (0 to 2): a type, 0 none.</param>
/// <param name="Water">By level, row (0 to 3) and column (0 to 2): a type met in water, 0 none.</param>
/// <param name="Areas">The land tables' areas, in the image's order (the list's end mark left out).</param>
// orig: _EncTable, _EncWater, _EncTabArea (genenc.c); read by WW.Content's EncounterTablesReader
public sealed record EncounterTables(short[,,] Land, short[,,] Water, IReadOnlyList<EncounterArea> Areas)
{
    /// <summary>The fauna's types by level (rows) and column (0 to 8): columns 0 to 3 by day, 4 and 5 by night, 6 to 8 in water; 0 none, 250 a type met only half the time.</summary>
    // orig: _gFaunaTable (genenc.c)
    public int[,] Fauna { get; init; } = new int[0, FaunaColumns];

    /// <summary>The fauna table's columns.</summary>
    public const int FaunaColumns = 9;

    /// <summary>No tables: no encounter has a type (a level without them, or a test).</summary>
    public static EncounterTables None { get; } = new(new short[28, 6, 3], new short[0, 4, 3], []);
}
