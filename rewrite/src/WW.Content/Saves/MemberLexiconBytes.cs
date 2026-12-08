using System.Buffers.Binary;
using WW.Core.Characters;

namespace WW.Content.Saves;

/// <summary>
/// A member's lexicon as the original's record holds it: the count of words at pc +0x21A8, the signed words from +0x21AC. The walk
/// reads them from the save; the replay and the save writer lay them over the saved records.
/// </summary>
// orig: _pc (d6glob.c); the record's lexicon (read by NpcMakeLexiconList_, written by LocalAddKeysToPC_ (npc.c))
public static class MemberLexiconBytes
{
    private const int CountAt = 0x21A8, WordsAt = 0x21AC;

    /// <summary>The record is long enough to hold the lexicon.</summary>
    public static bool Holds(int recordLength) => recordLength >= WordsAt + 2 * PartyMember.MostWords;

    /// <summary>Reads the words into the member (at most 720).</summary>
    public static void Read(ReadOnlySpan<byte> record, PartyMember member)
    {
        member.Words.Clear();
        var count = BinaryPrimitives.ReadInt32LittleEndian(record[CountAt..]);
        for (var i = 0; i < count && i < PartyMember.MostWords; i++)
        {
            member.Words.Add(BinaryPrimitives.ReadInt16LittleEndian(record[(WordsAt + 2 * i)..]));
        }
    }

    /// <summary>Writes the member's words over a record: the count, then the words; the slots after them are left as they were.</summary>
    public static void Write(PartyMember member, Span<byte> record)
    {
        BinaryPrimitives.WriteInt32LittleEndian(record[CountAt..], member.Words.Count);
        for (var i = 0; i < member.Words.Count && i < PartyMember.MostWords; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(record[(WordsAt + 2 * i)..], member.Words[i]);
        }
    }
}
