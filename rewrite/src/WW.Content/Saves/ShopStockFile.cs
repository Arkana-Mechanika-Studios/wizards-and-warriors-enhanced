using System.Buffers.Binary;
using WW.Core.Items;

namespace WW.Content.Saves;

/// <summary>
/// A shop's stock file (the shipyard's <c>D6YARDnn.DAT</c>): the list's 256 entries of 8 bytes ({i16 kind, i16 pad, i32 count}) and the
/// checksum of those 2,048 bytes, 2,052 bytes in all.
/// </summary>
// orig: LoadYardInventory_, SaveYardInventory_ (townyard.c); CheckSum_ (checksum.c, as the original behaves)
// tests: ShopStockFileTests; WW.FunctionTests Screens6Adapters (CheckSum_)
public static class ShopStockFile
{
    /// <summary>A list's bytes, and the file's length.</summary>
    public const int ListBytes = ShopList.Entries * EntryBytes, Length = ListBytes + sizeof(uint);

    private const int EntryBytes = 8;

    /// <summary>The file of a list.</summary>
    public static byte[] Write(ShopList list)
    {
        var bytes = new byte[Length];
        for (var e = 0; e < ShopList.Entries; e++)
        {
            var at = bytes.AsSpan(EntryBytes * e);
            BinaryPrimitives.WriteInt16LittleEndian(at, list.Ids[e]);
            BinaryPrimitives.WriteInt16LittleEndian(at[2..], list.Pads[e]);
            BinaryPrimitives.WriteInt32LittleEndian(at[4..], list.Counts[e]);
        }
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(ListBytes), CheckSum(bytes.AsSpan(0, ListBytes)));
        return bytes;
    }

    /// <summary>A file read into a list (its kinds, pads and counts; the identification is the caller's).</summary>
    /// <exception cref="InvalidDataException">The file is short, or its checksum is not its list's (the original's D6Err_).</exception>
    public static void Read(ReadOnlySpan<byte> file, ShopList list, string name)
    {
        if (file.Length < Length)
        {
            throw new InvalidDataException($"TOWNYARD: Error reading file {name}");
        }
        if (CheckSum(file[..ListBytes]) != BinaryPrimitives.ReadUInt32LittleEndian(file[ListBytes..]))
        {
            throw new InvalidDataException($"TOWNYARD: Checksum Error in file {name}");
        }
        for (var e = 0; e < ShopList.Entries; e++)
        {
            var at = file[(EntryBytes * e)..];
            list.Ids[e] = BinaryPrimitives.ReadInt16LittleEndian(at);
            list.Pads[e] = BinaryPrimitives.ReadInt16LittleEndian(at[2..]);
            list.Counts[e] = BinaryPrimitives.ReadInt32LittleEndian(at[4..]);
        }
    }

    /// <summary>
    /// The original's checksum of a block: its length, plus the last one to three bytes, then each 32-bit word added, the sum shifted left after an even
    /// word and right after an odd one, and inverted.
    /// </summary>
    // orig: CheckSum_ (checksum.c); the original
    public static uint CheckSum(ReadOnlySpan<byte> data)
    {
        var size = (uint)data.Length;
        var words = size >> 2;
        var rest = size & 3;
        var sum = size + words + rest;
        for (var i = 1u; i <= rest; i++)
        {
            sum += data[(int)(size - i)];
        }
        for (var i = 0u; i < words; i++)
        {
            sum += BinaryPrimitives.ReadUInt32LittleEndian(data[(int)(4 * i)..]);
            sum = (i & 1) != 0 ? sum >> 1 : sum << 1;
            sum = ~sum;
        }
        return sum;
    }
}
