using System.Buffers.Binary;
using System.Text;

namespace WW.Content.Saves;

/// <summary>
/// A member's journal file (<c>JOURNAL.nnn</c>, nnn its roster slot): a header of 1,540 bytes (the stream's write position, then for each of the 192 keys,
/// 0 to 159 an NPC and 160 to 191 a guild master, the stream offsets of its first and last record, -1 none), then the record stream in blocks of 1 KB.
/// A record (never across a block): the next record's offset (0 the last), the number of a string of the NPC's or guild master's table, a zero-ended text.
/// </summary>
// orig: OpenPCJournal_, LoadJournalBufferBlock_, JournalPage_ (jentry.c); as the original behaves
// the talk's new entries are written by WW.Content.Journal (PCJournalEntry_, MakeNPCJournalEntry_, MakeGMJournalEntry_) into the working files this reads
// tests: JournalFileTests
public sealed class JournalFile
{
    /// <summary>The keys: 160 NPCs, then 32 guild masters.</summary>
    public const int Keys = 192;

    /// <summary>The header's bytes.</summary>
    public const int HeaderBytes = 4 + Keys * 8;

    private const int RecordHead = 6;
    private readonly byte[] _stream;
    private readonly int[] _first = new int[Keys];

    private JournalFile(byte[] stream) => _stream = stream;

    /// <summary>The journal file of a roster slot.</summary>
    // orig: JournalFileName_ (jentry.c); "JOURNAL.%03d"
    public static string FileName(int slot) => $"JOURNAL.{slot:000}";

    /// <summary>Reads a journal file.</summary>
    /// <exception cref="ContentFormatException">The file is shorter than its header.</exception>
    public static JournalFile Parse(byte[] bytes)
    {
        if (bytes.Length < HeaderBytes)
        {
            throw new ContentFormatException($"journal: {bytes.Length} bytes, shorter than its header of {HeaderBytes}");
        }
        var journal = new JournalFile(bytes[HeaderBytes..]);
        for (var key = 0; key < Keys; key++)
        {
            journal._first[key] = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4 + 8 * key));
        }
        return journal;
    }

    /// <summary>The key has records.</summary>
    public bool Has(int key) => key is >= 0 and < Keys && _first[key] != -1;

    /// <summary>A key's records in their chain's order: each its string's number and its text (empty for most); the chain stops at a record outside the file.</summary>
    // orig: JournalPage_ (jentry.c); the chain from first[key] through each record's next, 0 the end; at most 256 paragraphs are kept (the caller's)
    public IReadOnlyList<(int Message, string Text)> Records(int key)
    {
        var records = new List<(int Message, string Text)>();
        if (!Has(key))
        {
            return records;
        }
        var at = _first[key];
        for (var guard = 0; guard < _stream.Length && at >= 0 && at + RecordHead < _stream.Length; guard++)
        {
            var next = BinaryPrimitives.ReadInt32LittleEndian(_stream.AsSpan(at));
            var message = BinaryPrimitives.ReadInt16LittleEndian(_stream.AsSpan(at + 4));
            var end = Array.IndexOf(_stream, (byte)0, at + RecordHead);
            records.Add((message, Encoding.Latin1.GetString(_stream, at + RecordHead, (end < 0 ? _stream.Length : end) - at - RecordHead)));
            if (next == 0)
            {
                break;
            }
            at = next;
        }
        return records;
    }
}
