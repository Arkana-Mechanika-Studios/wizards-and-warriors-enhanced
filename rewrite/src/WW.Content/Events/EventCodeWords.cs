namespace WW.Content.Events;

/// <summary>The raw words the event machine reads: EVENTS.COD as 16-bit words, and a trigger record's two run-time words after its parameters.</summary>
// orig: EventLoadCode_ (events.c): the whole file into evcode; LoadTriggerData_ (events.c): the 184-byte record whole
public static class EventCodeWords
{
    private const int TriggerQueueWords = 0xB0;

    /// <summary>The code as 16-bit words, low byte first (an odd last byte is the low half of a last word).</summary>
    public static ushort[] Read(ReadOnlyMemory<byte> file)
    {
        var r = new ByteReader(file, "EVENTS.COD");
        var words = new ushort[(file.Length + 1) / 2];
        for (var i = 0; i < file.Length / 2; i++)
        {
            words[i] = r.ReadUInt16();
        }
        if (file.Length % 2 != 0)
        {
            words[^1] = r.ReadByte();
        }
        return words;
    }

    /// <summary>The two words a trigger record keeps after its 30 parameters (+0xB0), which queued instructions use.</summary>
    public static (int A, int B) TriggerQueue(ReadOnlyMemory<byte> record)
    {
        var r = new ByteReader(record, "trigger record");
        r.Seek(TriggerQueueWords);
        return (r.ReadInt32(), r.ReadInt32());
    }
}
