using System.Buffers.Binary;
using WW.Core.RuleSets;

namespace WW.Content.Saves;

/// <summary>
/// The extras record's formats 1 to 3, which 1.0 wrote and this version still reads (<see cref="ExtrasRecord"/> writes format 4). Little-endian:
/// <c>WWEXTRA\0</c> (8), u16 format (2), u16 length of what follows (the check included), the 15 roster slots' waiting picks (a byte each), then per roster slot
/// u8 the number of spare training rounds and each round's u32 word (format 2 on), u8 the number of socket marks, each u16 key kind and u8 flags, then (format 3)
/// u8 the number of mods and each mod's mark (<see cref="ModMark"/>), then a CRC-32 of all the bytes before it.
/// </summary>
// new: not in the original; the record of release 1.0
public static class ExtrasRecordFormats
{
    private const ushort FirstFormat = 1, RoundsFormat = 2, ModsFormat = 3;
    private const int LengthAt = 10, PicksAt = 12, CheckBytes = 4, MarkBytes = 3;

    /// <summary>A record of format 1, 2 or 3 read; null when its bytes are not one (a wrong format, length or check, a part running past the end).</summary>
    public static ExtrasRead? Parse(ReadOnlySpan<byte> record, ushort format)
    {
        if (format is not (FirstFormat or RoundsFormat or ModsFormat) || record.Length < PicksAt)
        {
            return null;
        }
        var length = PicksAt + BinaryPrimitives.ReadUInt16LittleEndian(record[LengthAt..]);
        if (length > record.Length || length < PicksAt + GameExtras.RosterSlots + 1 + CheckBytes
            || RulesRecord.Crc32(record[..(length - CheckBytes)]) != BinaryPrimitives.ReadUInt32LittleEndian(record[(length - CheckBytes)..]))
        {
            return null;
        }
        var body = record[..(length - CheckBytes)];
        var extras = new GameExtras();
        var at = PicksAt + GameExtras.RosterSlots;
        if (format >= RoundsFormat && !ExtrasSections.ReadRounds(body, ref at, extras))
        {
            return null;
        }
        var marksEnd = at < body.Length ? at + 1 + (body[at] * MarkBytes) : int.MaxValue;
        var mods = new List<ModMark>();
        if (marksEnd > body.Length || !ExtrasSections.ReadMarks(body[at..marksEnd], extras)
            || (format < ModsFormat ? marksEnd != body.Length : !ModMark.ReadAll(body[marksEnd..], mods)))
        {
            return null;
        }
        record.Slice(PicksAt, GameExtras.RosterSlots).CopyTo(extras.WaitingPicks);
        return new ExtrasRead(extras, mods, null);
    }
}
