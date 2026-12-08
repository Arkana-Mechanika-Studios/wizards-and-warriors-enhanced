using System.Buffers.Binary;
using WW.Core.Scripts;

namespace WW.Content.Saves;

/// <summary>The two little-endian words in GMINFO.DAT.</summary>
// orig: GMData_Read_, GMData_Write_ (deep6.c)
public static class GuildFile
{
    /// <summary>Read each available byte into the initially zero words.</summary>
    // orig: GMData_Read_ (deep6.c)
    public static void Read(ReadOnlySpan<byte> input, GuildFlags flags)
    {
        Span<byte> words = stackalloc byte[8];
        words.Clear();
        input[..int.Min(input.Length, words.Length)].CopyTo(words);
        flags.Warship = BinaryPrimitives.ReadInt32LittleEndian(words);
        flags.Unique = BinaryPrimitives.ReadUInt32LittleEndian(words[4..]);
    }

    /// <summary>Write the ship word, followed by the script flags.</summary>
    // orig: GMData_Write_ (deep6.c)
    public static byte[] Write(GuildFlags flags)
    {
        var words = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(words, flags.Warship);
        BinaryPrimitives.WriteUInt32LittleEndian(words.AsSpan(4), flags.Unique);
        return words;
    }
}
