using WW.Core.Physics;

namespace WW.Content.ExeTables;

/// <summary>Reader of the outdoor water's wave tables: seven entries by kind of water, compiled into the EXE.</summary>
// orig: _gWaterTables (terrain.c); read by Terrain_IsUnderwater_ (terrain.c); tests: TerrainCollisionTests
public static class WaterTableReader
{
    /// <summary>How many kinds of water the tables have; a higher kind uses the first shared table.</summary>
    public const int TableCount = 7;

    private const uint Tables = 0x5E8F1C;
    private const int EntryBytes = 16;

    /// <summary>The wave tables, by kind of water.</summary>
    public static WaveTable[] Read(ExeImage exe)
    {
        var r = exe.ReaderAt(Tables, TableCount * EntryBytes);
        var tables = new WaveTable[TableCount];
        for (var i = 0; i < tables.Length; i++)
        {
            tables[i] = new WaveTable(r.ReadInt32(), r.ReadInt32(), r.ReadSingle(), r.ReadSingle());
        }
        return tables;
    }
}
