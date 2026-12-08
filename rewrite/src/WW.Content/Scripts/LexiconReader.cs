using System.Buffers.Binary;
using WW.Core.Scripts;

namespace WW.Content.Scripts;

/// <summary>Reader of the lexicon, the first slot of <c>NPCDATA.PAK</c>: the keywords a member can say to any NPC.</summary>
// orig: LoadLexiKeys_ (npc.c); the slot is read whole into keyBuff; FindKey_ and KeyType_ (npc.c) give its layout:
// a count, then 5 bytes a key (the text's offset from the slot's start, a type byte), then the zero-terminated texts; tests: LexiconReaderTests
public static class LexiconReader
{
    private const int HeaderBytes = 4, EntryBytes = 5;

    /// <summary>The lexicon of a directory's first slot; an empty slot is an empty lexicon.</summary>
    public static Lexicon Read(byte[] slot, string name)
    {
        if (slot.Length == 0)
        {
            return Lexicon.Empty;
        }
        var r = new ByteReader(slot, name);
        var count = r.ReadInt32();
        if (count < 0 || HeaderBytes + (long)EntryBytes * count > slot.Length)
        {
            throw r.Fail($"keyword count {count} does not fit the slot");
        }
        var keys = new byte[count][];
        var types = new byte[count];
        for (var i = 0; i < count; i++)
        {
            var entry = HeaderBytes + EntryBytes * i;
            var at = BinaryPrimitives.ReadInt32LittleEndian(slot.AsSpan(entry));
            var end = at < 0 || at >= slot.Length ? -1 : Array.IndexOf(slot, (byte)0, at);
            if (end < 0)
            {
                throw r.Fail($"keyword {i} at {at} has no end inside the slot");
            }
            keys[i] = slot[at..end];
            types[i] = slot[entry + 4];
        }
        return new Lexicon(keys, types);
    }
}
