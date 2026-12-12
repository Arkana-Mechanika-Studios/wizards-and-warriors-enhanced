using System.Buffers.Binary;
using WW.Core.RuleSets;
using WW.Core.Screens;

namespace WW.Content.Saves;

/// <summary>
/// The extras record's section of Call of Home's return trip (<see cref="GameExtras.HomeReturn"/>, Fixed 76): 15 bytes, little-endian: u8 the level, i32 x, i32 y,
/// i32 z of the place, u16 the facing (0 to 1023). Nothing to keep writes no section. Written in the shape of the record's sections (a writer giving the bytes or
/// none, a reader that is false when the bytes are not this layout), so the record's list takes it as one entry.
/// </summary>
// new: not in the original; the program's own game record (ExtrasRecord)
public static class HomeReturnSection
{
    private const int Bytes = 15, XAt = 1, YAt = 5, ZAt = 9, FacingAt = 13, Levels = 16, Facings = 0x400;

    /// <summary>The section's bytes for <paramref name="extras"/>, or null when no return trip is kept.</summary>
    public static byte[]? Write(GameExtras extras)
    {
        if (extras.HomeReturn is not { } trip)
        {
            return null;
        }
        var bytes = new byte[Bytes];
        bytes[0] = (byte)trip.Spoke;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(XAt), trip.Place.X);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(YAt), trip.Place.Y);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(ZAt), trip.Place.Z);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(FacingAt), (ushort)trip.Place.Direction);
        return bytes;
    }

    /// <summary>Reads the section into <paramref name="into"/>; false when the bytes are not its layout (15 bytes, a level below 16, a facing below 1024).</summary>
    public static bool Read(ReadOnlySpan<byte> bytes, GameExtras into)
    {
        if (bytes.Length != Bytes || bytes[0] >= Levels)
        {
            return false;
        }
        var facing = BinaryPrimitives.ReadUInt16LittleEndian(bytes[FacingAt..]);
        if (facing >= Facings)
        {
            return false;
        }
        into.HomeReturn = new HomeReturn(bytes[0], new EntryPlace(BinaryPrimitives.ReadInt32LittleEndian(bytes[XAt..]),
            BinaryPrimitives.ReadInt32LittleEndian(bytes[YAt..]), BinaryPrimitives.ReadInt32LittleEndian(bytes[ZAt..]), facing));
        return true;
    }
}
