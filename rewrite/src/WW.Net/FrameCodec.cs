using System.Buffers.Binary;
using System.IO.Compression;

namespace WW.Net;

/// <summary>
/// A frame on the wire: each section as a change from the frame the player last confirmed (its baseline), the whole compressed with Brotli (quality 4,
/// window 22: R0's fast setting). A section the same as the baseline's costs a byte; the scene's objects are as the original behaves by their id (R0 found a turn's far
/// objects re-sorted by distance: as the original behaves by place they all differ) and a changed one is sent as its bytes XOR its baseline's; an array of one struct
/// of the same length sends its changed records; another section of the same length its bytes XOR the baseline's; anything else whole. Without a baseline
/// every section is whole (a key frame).
/// </summary>
// new: no original counterpart; the design note's section 11 (R0's measures) asked for the objects keyed by id and the plasmas only when changed
public static class FrameCodec
{
    // new: no original counterpart; how a section changed
    private enum Change : byte
    {
        Same = 0,
        Whole = 1,
        Records = 2,
        Xor = 3,
        ById = 4,
    }

    private const int Quality = 4, Window = 22;

    /// <summary>The frame's bytes against <paramref name="baseline"/> (null: a key frame), compressed.</summary>
    public static byte[] Encode(NetFrame frame, NetFrame? baseline)
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream))
        {
            for (var s = 0; s < NetFrame.SectionCount; s++)
            {
                Section(w, frame.Bytes(s), baseline?.Bytes(s), NetFrame.RecordSize(s), s is (int)NetFrame.Section.Objects or (int)NetFrame.Section.FarObjects);
            }
        }
        var raw = stream.ToArray();
        var packed = new byte[4 + BrotliEncoder.GetMaxCompressedLength(raw.Length)];
        BinaryPrimitives.WriteInt32LittleEndian(packed, raw.Length);
        if (!BrotliEncoder.TryCompress(raw, packed.AsSpan(4), out var written, Quality, Window))
        {
            throw new InvalidOperationException("a frame did not compress");
        }
        return packed[..(4 + written)];
    }

    /// <summary>The frame <see cref="Encode"/> wrote against the same <paramref name="baseline"/>.</summary>
    /// <exception cref="InvalidDataException">The bytes are not a frame (or not against this baseline).</exception>
    public static NetFrame Decode(ReadOnlySpan<byte> bytes, NetFrame? baseline)
    {
        var raw = new byte[BinaryPrimitives.ReadInt32LittleEndian(bytes)];
        if (!BrotliDecoder.TryDecompress(bytes[4..], raw, out var written) || written != raw.Length)
        {
            throw new InvalidDataException("a frame's bytes do not decompress");
        }
        using var r = new BinaryReader(new MemoryStream(raw));
        var sections = new byte[NetFrame.SectionCount][];
        for (var s = 0; s < NetFrame.SectionCount; s++)
        {
            sections[s] = Section(r, baseline?.Bytes(s), NetFrame.RecordSize(s));
        }
        return new NetFrame(sections);
    }

    private static void Section(BinaryWriter w, byte[] now, byte[]? then, int record, bool byId)
    {
        if (then is not null && now.AsSpan().SequenceEqual(then))
        {
            w.Write((byte)Change.Same);
        }
        else if (then is not null && byId && now.Length % record == 0 && then.Length % record == 0)
        {
            w.Write((byte)Change.ById);
            ById(w, now, then, record);
        }
        else if (then is not null && then.Length == now.Length && record > 0)
        {
            w.Write((byte)Change.Records);
            Records(w, now, then, record);
        }
        else if (then is not null && then.Length == now.Length)
        {
            w.Write((byte)Change.Xor);
            Xor(w, now, then);
        }
        else
        {
            w.Write((byte)Change.Whole);
            w.Write7BitEncodedInt(now.Length);
            w.Write(now);
        }
    }

    private static byte[] Section(BinaryReader r, byte[]? then, int record)
    {
        var change = (Change)r.ReadByte();
        if (change != Change.Whole && then is null)
        {
            throw new InvalidDataException("a frame's change has no baseline");
        }
        switch (change)
        {
            case Change.Same:
                return then!;
            case Change.Whole:
                return r.ReadBytes(r.Read7BitEncodedInt());
            case Change.ById:
                return ById(r, then!, record);
            case Change.Records:
                return Records(r, then!, record);
            case Change.Xor:
                return Xor(r, then!);
            default:
                throw new InvalidDataException($"a frame's section has the change {change}");
        }
    }

    // each record of now: 0 and its bytes when no record of the baseline has its id, else its baseline record's place plus one, a byte (0 the same, 1
    // changed) and, changed, its bytes XOR the baseline's (an id is a record's first four bytes)
    private static void ById(BinaryWriter w, byte[] now, byte[] then, int record)
    {
        var places = new Dictionary<int, int>();
        for (var at = 0; at < then.Length; at += record)
        {
            places.TryAdd(BinaryPrimitives.ReadInt32LittleEndian(then.AsSpan(at)), at / record);
        }
        w.Write7BitEncodedInt(now.Length / record);
        for (var at = 0; at < now.Length; at += record)
        {
            var mine = now.AsSpan(at, record);
            if (!places.TryGetValue(BinaryPrimitives.ReadInt32LittleEndian(mine), out var place))
            {
                w.Write7BitEncodedInt(0);
                w.Write(mine);
                continue;
            }
            w.Write7BitEncodedInt(place + 1);
            var before = then.AsSpan(place * record, record);
            if (mine.SequenceEqual(before))
            {
                w.Write((byte)0);
                continue;
            }
            w.Write((byte)1);
            for (var i = 0; i < record; i++)
            {
                w.Write((byte)(mine[i] ^ before[i]));
            }
        }
    }

    private static byte[] ById(BinaryReader r, byte[] then, int record)
    {
        var count = r.Read7BitEncodedInt();
        var now = new byte[count * record];
        for (var n = 0; n < count; n++)
        {
            var mine = now.AsSpan(n * record, record);
            var place = r.Read7BitEncodedInt();
            if (place == 0)
            {
                r.ReadBytes(record).CopyTo(mine);
                continue;
            }
            var before = then.AsSpan((place - 1) * record, record);
            before.CopyTo(mine);
            if (r.ReadByte() == 1)
            {
                for (var i = 0; i < record; i++)
                {
                    mine[i] ^= r.ReadByte();
                }
            }
        }
        return now;
    }

    // a bit per record (set: changed), then the changed records whole
    private static void Records(BinaryWriter w, byte[] now, byte[] then, int record)
    {
        var count = now.Length / record;
        var mask = new byte[(count + 7) / 8];
        for (var n = 0; n < count; n++)
        {
            if (!now.AsSpan(n * record, record).SequenceEqual(then.AsSpan(n * record, record)))
            {
                mask[n / 8] |= (byte)(1 << (n % 8));
            }
        }
        w.Write(mask);
        for (var n = 0; n < count; n++)
        {
            if ((mask[n / 8] & (1 << (n % 8))) != 0)
            {
                w.Write(now, n * record, record);
            }
        }
    }

    private static byte[] Records(BinaryReader r, byte[] then, int record)
    {
        var now = (byte[])then.Clone();
        var count = now.Length / record;
        var mask = r.ReadBytes((count + 7) / 8);
        for (var n = 0; n < count; n++)
        {
            if ((mask[n / 8] & (1 << (n % 8))) != 0)
            {
                r.ReadBytes(record).CopyTo(now, n * record);
            }
        }
        return now;
    }

    private static void Xor(BinaryWriter w, byte[] now, byte[] then)
    {
        for (var i = 0; i < now.Length; i++)
        {
            w.Write((byte)(now[i] ^ then[i]));
        }
    }

    private static byte[] Xor(BinaryReader r, byte[] then)
    {
        var now = r.ReadBytes(then.Length);
        for (var i = 0; i < now.Length; i++)
        {
            now[i] ^= then[i];
        }
        return now;
    }
}
