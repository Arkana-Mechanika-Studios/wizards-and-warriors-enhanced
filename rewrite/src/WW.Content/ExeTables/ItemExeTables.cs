using WW.Core.Items;

namespace WW.Content.ExeTables;

/// <summary>The item rules' tables inside deep6.exe: the icon sizes of the pack's grid, and the spells' places in the spell table.</summary>
// orig: _icondata (d6glob.c), _gSpellData (d6glob.c); the original reads both as memory of its own image
public static class ItemExeTables
{
    /// <summary>The rows of the icon table.</summary>
    public const int Icons = 246;

    private const uint IconTable = 0x5D1840, DragIconTable = 0x5D1FF0;

    /// <summary>The drag icons of the table.</summary>
    public const int DragIcons = 38;
    private const int IconRow = 8, WidthAt = 4, HeightAt = 5;

    /// <summary>The icon sizes, by icon.</summary>
    public static IReadOnlyList<IconSize> IconSizes(ExeImage exe)
    {
        var bytes = exe.Bytes(IconTable, Icons * IconRow);
        var sizes = new IconSize[Icons];
        for (var i = 0; i < Icons; i++)
        {
            sizes[i] = new IconSize(bytes[i * IconRow + WidthAt], bytes[i * IconRow + HeightAt]);
        }
        return sizes;
    }

    /// <summary>
    /// The icons' file names, by icon (<c>i_lsword</c> ...): the picture is <c>itemicon/NAME.bmp</c> (48 x 43, the ready item and the held item) and
    /// <c>I99Icon/NAME.bmp</c> (the pack's and the worn slots' picture, 27 pixels a cell). Each row's first dword points at the name in the EXE's data.
    /// </summary>
    // orig: LoadItemIcons_ (deep6.c)
    // orig: LoadInv99Icon_ (pcinvent.c)
    // LoadItemIcons_ loads "itemicon/%s.bmp" of icondata[i].name for the 246 rows; LoadInv99Icon_ "I99Icon/%s.bmp"
    public static IReadOnlyList<string> IconNames(ExeImage exe)
    {
        const int Longest = 32;
        var rows = exe.Bytes(IconTable, Icons * IconRow);
        var names = new string[Icons];
        for (var i = 0; i < Icons; i++)
        {
            var at = BitConverter.ToUInt32(rows.Slice(i * IconRow, 4));
            var text = exe.Bytes(at, Longest);
            var end = text.IndexOf((byte)0);
            names[i] = System.Text.Encoding.ASCII.GetString(end < 0 ? text : text[..end]);
        }
        return names;
    }

    /// <summary>The drag icons' file names, by number (<c>I_chest</c> ...): the picture is <c>dragicon/NAME.bmp</c>; the table is pointers to the names.</summary>
    // orig: dragiconname (deep6.c); LoadItemIcons_ loads "dragicon/%s.bmp" of the 38 names
    public static IReadOnlyList<string> DragIconNames(ExeImage exe)
    {
        const int Longest = 32;
        var pointers = exe.Bytes(DragIconTable, DragIcons * sizeof(uint));
        var names = new string[DragIcons];
        for (var i = 0; i < DragIcons; i++)
        {
            var text = exe.Bytes(BitConverter.ToUInt32(pointers.Slice(i * sizeof(uint), sizeof(uint))), Longest);
            var end = text.IndexOf((byte)0);
            names[i] = System.Text.Encoding.ASCII.GetString(end < 0 ? text : text[..end]);
        }
        return names;
    }

    /// <summary>The spells' places, in table order (the item rules look a spell up by its id, as ItemSpell_ does).</summary>
    public static IReadOnlyList<SpellPlace> SpellPlaces(IReadOnlyList<SpellRecord> spells) =>
        spells.Select(s => new SpellPlace(s.Id, (sbyte)s.School, s.Level, s.Slot, s.ManaCost, s.NeedsTarget)).ToArray();
}
