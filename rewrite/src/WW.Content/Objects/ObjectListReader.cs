using System.Text;
using WW.Core;

namespace WW.Content.Objects;

/// <summary>Reads the 64-byte-record object lists: <c>.bol</c> (dungeon levels), <c>.TOL</c>, <c>.FOL</c>, <c>.NAV</c> and <c>.LIT</c> (terrain spokes).</summary>
// orig: LoadTerrainObjects_ (scenload.c), LoadStaticObjects_ (scenload.c), LoadTerrainNavPnts_ (scenload.c)
// orig: LoadBspObjects_ (scenload.c)
public static class ObjectListReader
{
    private const int RecordSize = 64;
    private const int HeaderReservedBytes = RecordSize - 4;
    private const int NavLinkCount = 6;
    private const int NameBytes = 16;
    private const int MaxRecords = 1 << 20; // sanity bound only; the original stops at 5,360 world tags

    /// <summary>
    /// Parses a whole file: a header record (int32 record count including itself, 60 reserved bytes) followed by
    /// count - 1 records. The file size must be exactly count x 64.
    /// </summary>
    public static ObjectList Parse(ReadOnlyMemory<byte> file)
    {
        var reader = new ByteReader(file, "object list");
        var count = reader.ReadInt32();
        if (count < 1 || count > MaxRecords || file.Length != (long)count * RecordSize)
        {
            throw reader.Fail($"header count {count} does not match the size {file.Length}");
        }
        var header = reader.ReadBytes(HeaderReservedBytes);
        var records = new ObjectRecord[count - 1];
        for (var i = 0; i < records.Length; i++)
        {
            records[i] = ReadRecord(reader, i + 1);
        }
        return new ObjectList(records, header);
    }

    private static ObjectRecord ReadRecord(ByteReader reader, int tag)
    {
        var start = reader.Position;
        var code = reader.ReadByte();
        var kind = KindOf(code);
        if (kind is ObjectKind.Deleted or ObjectKind.Unrecognised)
        {
            // nothing in a deleted slot is meaningful (some keep stale digits); keep every byte
            return new ObjectRecord(tag, code, kind, "", 0, default, default, 0, 0, 0, 0, 0, "", [], reader.ReadBytes(RecordSize - 1));
        }

        var idText = Encoding.Latin1.GetString(reader.Take(3));
        var typeId = kind == ObjectKind.BspPlacement ? 0 : TypeIdOf(idText);
        var position = ReadVec3(reader);
        var rotation = ReadVec3(reader);
        var stale = reader.ReadUInt32();
        var parameter = reader.ReadByte();
        var extra33 = reader.ReadByte();
        var extra34 = reader.ReadByte();
        var extra35 = reader.ReadByte();

        // bytes 36..63: nav links, or a BSP name in the last 16, or nothing known
        var links = new ushort[kind == ObjectKind.NavPoint ? NavLinkCount : 0];
        for (var i = 0; i < links.Length; i++)
        {
            links[i] = reader.ReadUInt16();
        }
        var unparsedBefore = kind == ObjectKind.BspPlacement ? reader.ReadBytes(12) : [];
        var name = kind == ObjectKind.BspPlacement ? reader.ReadFixedString(NameBytes) : "";
        var rest = start + RecordSize - reader.Position;
        var unparsed = kind == ObjectKind.BspPlacement ? unparsedBefore : reader.ReadBytes(rest);
        return new ObjectRecord(tag, code, kind, idText, typeId, position, rotation, stale, parameter, extra33, extra34, extra35, name, links, unparsed);
    }

    private static ObjectKind KindOf(byte code) => code switch
    {
        0 or (byte)'0' => ObjectKind.Deleted,
        (byte)'P' => ObjectKind.Prop,
        (byte)'M' => ObjectKind.Monster,
        (byte)'I' => ObjectKind.Item,
        (byte)'B' => ObjectKind.BspPlacement,
        (byte)'F' => ObjectKind.Foliage,
        (byte)'N' => ObjectKind.NavPoint,
        (byte)'L' => ObjectKind.Light,
        _ => ObjectKind.Unrecognised,
    };

    /// <summary>The original's arithmetic on the three id bytes (no digit check, so a stray byte gives a stray number).</summary>
    private static int TypeIdOf(string idText) => 100 * (idText[0] - '0') + 10 * (idText[1] - '0') + (idText[2] - '0');

    private static Vec3 ReadVec3(ByteReader reader) => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
}
