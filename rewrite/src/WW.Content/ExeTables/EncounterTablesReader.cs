using WW.Core;
using WW.Core.Encounters;

namespace WW.Content.ExeTables;

/// <summary>Reader of the random encounters' tables compiled into the EXE: the land tables, the water types by level, and the land tables' areas.</summary>
// orig: _EncTable, _EncWater, _EncTabArea (genenc.c)
// orig: GenerateEncounter_, FindEncTable_ (genenc.c); read these tables
public static class EncounterTablesReader
{
    private const uint LandTables = 0x5EA67C, WaterTypes = 0x5E9B64, Areas = 0x5E9F24, FaunaTable = 0x5E9CE4;
    private const int FaunaLevels = 16;
    private const int LandCount = 28, LandRows = 6, Tiers = 3, WaterRows = 4, WaterColumns = 3;
    // the water types of 16 levels run to the fauna table; a higher level reads on through it to the areas, as the original's index does: 40 levels of 24 bytes
    // are read, the higher ones as the bytes they are
    private const int WaterLevels = 40;
    private const int AreaBytes = 40, MostAreas = 64, EndOfList = -1;

    /// <summary>The three tables.</summary>
    /// <exception cref="ContentFormatException">The area list has no end mark within <see cref="MostAreas"/> entries.</exception>
    public static EncounterTables Read(ExeImage exe)
    {
        var land = new short[LandCount, LandRows, Tiers];
        var r = exe.ReaderAt(LandTables, LandCount * LandRows * Tiers * 2);
        for (var t = 0; t < LandCount; t++)
        {
            for (var row = 0; row < LandRows; row++)
            {
                for (var tier = 0; tier < Tiers; tier++)
                {
                    land[t, row, tier] = r.ReadInt16();
                }
            }
        }
        var water = new short[WaterLevels, WaterRows, WaterColumns];
        r = exe.ReaderAt(WaterTypes, WaterLevels * WaterRows * WaterColumns * 2);
        for (var level = 0; level < WaterLevels; level++)
        {
            for (var row = 0; row < WaterRows; row++)
            {
                for (var col = 0; col < WaterColumns; col++)
                {
                    water[level, row, col] = r.ReadInt16();
                }
            }
        }
        return new EncounterTables(land, water, ReadAreas(exe)) { Fauna = ReadFauna(exe) };
    }

    // the fauna table: nine ints a level, read for the 16 levels that run to the areas (a level past the 13 the game has reads on, as the original's index does)
    private static int[,] ReadFauna(ExeImage exe)
    {
        var fauna = new int[FaunaLevels, EncounterTables.FaunaColumns];
        var r = exe.ReaderAt(FaunaTable, FaunaLevels * EncounterTables.FaunaColumns * 4);
        for (var level = 0; level < FaunaLevels; level++)
        {
            for (var col = 0; col < EncounterTables.FaunaColumns; col++)
            {
                fauna[level, col] = r.ReadInt32();
            }
        }
        return fauna;
    }

    // the entries up to the one whose spoke is -1: spoke, area, table, has-box (ints), then the box's low and high corners (floats)
    private static List<EncounterArea> ReadAreas(ExeImage exe)
    {
        var areas = new List<EncounterArea>();
        var r = exe.ReaderAt(Areas, MostAreas * AreaBytes);
        for (var i = 0; i < MostAreas; i++)
        {
            var spoke = r.ReadInt32();
            var area = r.ReadInt32();
            var table = r.ReadInt32();
            var hasBox = r.ReadInt32();
            var min = new Vec3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var max = new Vec3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            if (spoke == EndOfList)
            {
                return areas;
            }
            areas.Add(new EncounterArea(spoke, area, table, hasBox != 0, min, max));
        }
        throw new ContentFormatException($"the encounter areas at 0x{Areas:X} have no end mark within {MostAreas} entries");
    }
}
