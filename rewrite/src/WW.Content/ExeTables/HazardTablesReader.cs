using WW.Core.Events;

namespace WW.Content.ExeTables;

/// <summary>Reader of the pools' and fires' tables, compiled into the EXE: what a magic pool or fire does to a member standing in it, and how often.</summary>
// orig: _PoolData, _FireData (events.c); read by InPool_ and InFire_ (events.c); tests: HazardTablesReaderTests
public static class HazardTablesReader
{
    /// <summary>How many entries each table has (640 bytes of 20-byte entries).</summary>
    public const int EntryCount = 32;

    private const uint Pools = 0x5DAA3C, Fires = 0x5DACBC;
    private const int EntryBytes = 20;

    /// <summary>The pools' kinds, by the number MAGICPOOL names.</summary>
    public static HazardKind[] ReadPools(ExeImage exe) => Read(exe, Pools);

    /// <summary>The fires' kinds, by the number MAGICFIRE names.</summary>
    public static HazardKind[] ReadFires(ExeImage exe) => Read(exe, Fires);

    // an entry: three dwords (dice or poison), the kind as a word, two bytes not read by the code, the period
    private static HazardKind[] Read(ExeImage exe, uint table)
    {
        var r = exe.ReaderAt(table, EntryCount * EntryBytes);
        var kinds = new HazardKind[EntryCount];
        for (var i = 0; i < kinds.Length; i++)
        {
            var a = r.ReadInt32();
            var b = r.ReadInt32();
            var c = r.ReadInt32();
            var kind = r.ReadInt16();
            r.ReadInt16();
            kinds[i] = new HazardKind(a, b, c, kind, r.ReadInt32());
        }
        return kinds;
    }
}
