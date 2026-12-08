namespace WW.Content.ExeTables;

/// <summary>Reader of the crate effects' table compiled into the EXE: for each effect a smashed prop names, the effect and the sound that play with it.</summary>
// orig: _gCrateEfx (events.c); read by ExecSmash_
public static class CrateEffectTableReader
{
    /// <summary>How many entries are read (the prop records name effects far below it).</summary>
    public const int Entries = 128;

    private const uint Table = 0x5D9330;

    /// <summary>The entries by effect number: two words each, the effect and then the sound.</summary>
    // as the original behaves: ExecSmash_ passes the word at +0 as EventSpell_'s effect and the word at +2 as its sound
    public static (short Effect, short Sound)[] Read(ExeImage exe)
    {
        var r = exe.ReaderAt(Table, Entries * 4);
        var entries = new (short, short)[Entries];
        for (var i = 0; i < Entries; i++)
        {
            entries[i] = (r.ReadInt16(), r.ReadInt16());
        }
        return entries;
    }
}
