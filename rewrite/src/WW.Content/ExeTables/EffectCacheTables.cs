namespace WW.Content.ExeTables;

/// <summary>
/// The effect cache's files by item (<c>efxgfx/*.ant</c>): the animated texture sets the spells' effects play, which the cache loads on first use. An item's
/// name is the string its case of <c>FXC_GetFilename_</c>'s switch copies; an item with no case (the switch's default) has none.
/// </summary>
// orig: FXC_GetFilename_ (efxcache.c); as the original behaves: its jump table of 0x5E cases, each "mov esi, imm32" (after "mov ecx, n" for the
// longer names) then a copy; the original runs that code over its own image, here the table and the immediates are read
public static class EffectCacheTables
{
    /// <summary>The number of items (the switch's cases, 0 to 0x5D).</summary>
    public const int Items = 0x5E;

    private const uint JumpTable = 0x5A2F28;
    private const byte MovEsi = 0xBE, MovEcx = 0xB9;
    private const int MovEcxLength = 5, MostNameLength = 64;

    /// <summary>Each item's file name (relative to the game folder), or empty where the item has none.</summary>
    public static IReadOnlyList<string> FileNames(ExeImage exe)
    {
        var names = new string[Items];
        for (var item = 0; item < Items; item++)
        {
            var target = exe.ReaderAt(JumpTable + (uint)(4 * item), 4).ReadUInt32();
            var code = exe.Bytes(target, 2 * MovEcxLength + 1);
            var at = code[0] == MovEcx ? MovEcxLength : 0;
            names[item] = code[at] == MovEsi ? Text(exe, BitConverter.ToUInt32(code[(at + 1)..(at + 5)])) : "";
        }
        return names;
    }

    // new: a zero-ended string of the image
    private static string Text(ExeImage exe, uint address)
    {
        var bytes = exe.Bytes(address, MostNameLength);
        var end = bytes.IndexOf((byte)0);
        return System.Text.Encoding.Latin1.GetString(end < 0 ? bytes : bytes[..end]);
    }
}
