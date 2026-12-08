using System.Buffers.Binary;
using System.Text;
using WW.Content.Records;

namespace WW.Content.Tests.Records;

/// <summary>
/// Test-side serialiser for one fixed-size record. Decoded fields are written at their offsets and remembered; bytes no field
/// covers (editor leftovers, run-time scratch, unknown fields) are then copied from the record's opaque blob. If the decoded
/// fields reproduce the original bytes, the reader lost nothing and invented nothing.
/// </summary>
// new: replaces nothing in the original; test support for the reader round trips
internal sealed class FieldWriter
{
    private readonly byte[] _bytes;
    private readonly bool[] _covered;

    /// <summary>Starts an all-zero record of <paramref name="size"/> bytes.</summary>
    public FieldWriter(int size)
    {
        _bytes = new byte[size];
        _covered = new bool[size];
    }

    /// <summary>Writes one byte.</summary>
    public FieldWriter U8(int offset, int value) => Put(offset, 1, span => span[0] = (byte)value);

    /// <summary>Writes a 16-bit integer.</summary>
    public FieldWriter I16(int offset, int value) => Put(offset, 2, span => BinaryPrimitives.WriteInt16LittleEndian(span, (short)value));

    /// <summary>Writes an unsigned 16-bit integer.</summary>
    public FieldWriter U16(int offset, int value) => Put(offset, 2, span => BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)value));

    /// <summary>Writes a 32-bit integer.</summary>
    public FieldWriter I32(int offset, int value) => Put(offset, 4, span => BinaryPrimitives.WriteInt32LittleEndian(span, value));

    /// <summary>Writes an unsigned 32-bit integer.</summary>
    public FieldWriter U32(int offset, uint value) => Put(offset, 4, span => BinaryPrimitives.WriteUInt32LittleEndian(span, value));

    /// <summary>Writes a 32-bit float.</summary>
    public FieldWriter F32(int offset, float value) => Put(offset, 4, span => BinaryPrimitives.WriteSingleLittleEndian(span, value));

    /// <summary>Writes a dice triple (three 32-bit integers).</summary>
    public FieldWriter Dice(int offset, DiceRoll dice) => I32(offset, dice.Count).I32(offset + 4, dice.Sides).I32(offset + 8, dice.Bonus);

    /// <summary>Writes a string and its terminator; the rest of the field (stale bytes) is left to the opaque blob.</summary>
    public FieldWriter Text(int offset, int fieldSize, string text)
    {
        Assert.True(text.Length < fieldSize, $"text '{text}' does not fit {fieldSize} bytes");
        return Put(offset, text.Length + 1, span =>
        {
            Encoding.ASCII.GetBytes(text, span);
            span[text.Length] = 0;
        });
    }

    /// <summary>Finishes the record: uncovered bytes come from <paramref name="blob"/>.</summary>
    public byte[] Finish(ReadOnlyMemory<byte> blob)
    {
        Assert.Equal(_bytes.Length, blob.Length);
        for (var i = 0; i < _bytes.Length; i++)
        {
            if (!_covered[i])
            {
                _bytes[i] = blob.Span[i];
            }
        }
        return _bytes;
    }

    private FieldWriter Put(int offset, int length, Action<Span<byte>> write)
    {
        Assert.InRange(offset, 0, _bytes.Length - length);
        for (var i = offset; i < offset + length; i++)
        {
            Assert.False(_covered[i], $"two fields overlap at offset {i}");
            _covered[i] = true;
        }
        write(_bytes.AsSpan(offset, length));
        return this;
    }

    /// <summary>Header plus serialised records, the way a table file is laid out (an empty table keeps just its header).</summary>
    public static byte[] File<T>(RecordTable<T> table, Func<T, byte[]> write) =>
        table.Header.ToArray().Concat(table.Records.SelectMany(write)).ToArray();
}
