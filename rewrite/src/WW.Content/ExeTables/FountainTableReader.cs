using WW.Core.Events;

namespace WW.Content.ExeTables;

/// <summary>Reader of the magic fountains' table compiled into the EXE: the object each fountain is, its effects, power and rest, up to the -1 that ends it.</summary>
// orig: _gFountain (fountain.c); read by FountainDrink_, FountainEffect_, FountainUpdate_
// tests: FountainTableReaderTests
public static class FountainTableReader
{
    /// <summary>How many fountains the table holds at most (the EXE's has 17 and the -1 after them).</summary>
    public const int MostFountains = 32;

    private const uint Table = 0x5F0E38;
    private const int EntryBytes = 40, End = -1;

    /// <summary>The fountains, in the table's order (the index is the fountain's number); each one's timers as the EXE starts them.</summary>
    // an entry: the object's id, the effects' bits, a word not read, the power (+0xA), the rest (+0xC), six timers (+0x10)
    public static Fountain[] Read(ExeImage exe)
    {
        var r = exe.ReaderAt(Table, MostFountains * EntryBytes);
        var fountains = new List<Fountain>();
        for (var i = 0; i < MostFountains; i++)
        {
            var id = r.ReadInt32();
            if (id == End)
            {
                break;
            }
            var f = new Fountain { Object = id, EffectBits = r.ReadInt32() };
            r.ReadInt16();
            f.Power = r.ReadInt16();
            f.Rest = r.ReadInt32();
            for (var m = 0; m < f.Timer.Length; m++)
            {
                f.Timer[m] = r.ReadInt32();
            }
            fountains.Add(f);
        }
        return [.. fountains];
    }
}
