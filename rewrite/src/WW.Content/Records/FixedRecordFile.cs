namespace WW.Content.Records;

/// <summary>
/// Splits a header-plus-records file into its records and hands each one to a decoder. Shared by every database and every
/// per-spoke table, so the size and count checks exist exactly once.
/// </summary>
// orig: LoadItems_ (deep6.c), LoadTriggerData_ (events.c); the original seeks to record * size for each, we slice the same way
internal static class FixedRecordFile
{
    /// <summary>
    /// Parses <paramref name="file"/> as <c>(count + 1) * recordSize</c> bytes (or just the 4-byte count when it is 0, as some
    /// spoke tables ship). <paramref name="decode"/> receives the 1-based record number and that record's bytes.
    /// </summary>
    internal static RecordTable<T> Parse<T>(ReadOnlyMemory<byte> file, int recordSize, string what, Func<int, ReadOnlyMemory<byte>, T> decode)
    {
        var reader = new ByteReader(file, what);
        if (file.Length < 4)
        {
            throw reader.Fail("shorter than the 4-byte record count");
        }
        var count = reader.ReadInt32();
        if (count < 0)
        {
            throw reader.Fail($"negative record count {count}");
        }
        if (count == 0 && file.Length == 4)
        {
            return new RecordTable<T>(file, []);
        }
        var expected = (long)(count + 1) * recordSize;
        if (file.Length != expected)
        {
            throw reader.Fail($"size {file.Length} does not match {count} records of {recordSize} bytes plus a header ({expected})");
        }
        var records = new T[count];
        for (var number = 1; number <= count; number++)
        {
            records[number - 1] = decode(number, file.Slice(number * recordSize, recordSize));
        }
        return new RecordTable<T>(file[..recordSize], records);
    }

    /// <summary>Reads <paramref name="count"/> consecutive signed 16-bit values.</summary>
    internal static short[] ReadInt16s(ByteReader reader, int count)
    {
        var values = new short[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = reader.ReadInt16();
        }
        return values;
    }

    /// <summary>Reads <paramref name="count"/> consecutive signed 32-bit values.</summary>
    internal static int[] ReadInt32s(ByteReader reader, int count)
    {
        var values = new int[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = reader.ReadInt32();
        }
        return values;
    }

    /// <summary>Reads a dice triple (count, sides, bonus) of three 32-bit integers.</summary>
    internal static DiceRoll ReadDice(ByteReader reader) => new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
}
