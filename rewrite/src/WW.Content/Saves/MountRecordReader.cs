using WW.Core.PartyMovement;

namespace WW.Content.Saves;

/// <summary>Reads and writes a mount's record (<c>gPCMount</c>, 18 bytes) as a save or a segment holds it after its mount's creature.</summary>
// orig: RestoreCurrentGame_, SegRead_MonsterData_ (segwrite.c); the 0x12 bytes read into _gPCMount (pcmounts.c)
// orig: SaveCurrentGame_, SegWrite_MonsterData_ (segwrite.c); their fwrite of the 0x12 bytes of _gPCMount[mount]
// PCMOUNT: the mount +0, its seats +2, three bytes +3 to +5, six riders +6
public static class MountRecordReader
{
    /// <summary>The record's size.</summary>
    public const int Bytes = 18;

    private const int Riders = 6, RidersAt = 6;

    /// <summary>The record of <paramref name="bytes"/>.</summary>
    public static MountRecord Parse(ReadOnlySpan<byte> bytes)
    {
        var r = new MountRecord { Monster = BitConverter.ToInt16(bytes), Seats = bytes[2], Byte3 = bytes[3], FollowTurns = bytes[4], Byte5 = bytes[5] };
        for (var k = 0; k < Riders; k++)
        {
            r.Riders[k] = BitConverter.ToInt16(bytes[(RidersAt + 2 * k)..]);
        }
        return r;
    }

    /// <summary>The 18 bytes of <paramref name="r"/>, as <see cref="Parse"/> reads them.</summary>
    public static byte[] ToBytes(MountRecord r)
    {
        var bytes = new byte[Bytes];
        BitConverter.TryWriteBytes(bytes, r.Monster);
        (bytes[2], bytes[3], bytes[4], bytes[5]) = (r.Seats, r.Byte3, r.FollowTurns, r.Byte5);
        for (var k = 0; k < Riders; k++)
        {
            BitConverter.TryWriteBytes(bytes.AsSpan(RidersAt + 2 * k), r.Riders[k]);
        }
        return bytes;
    }
}
