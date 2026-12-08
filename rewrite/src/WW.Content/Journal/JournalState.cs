using System.Buffers.Binary;

namespace WW.Content.Journal;

/// <summary>
/// What jentry.c keeps between calls: for each member record (six) its open journal's header (the write position, each key's first and last record), the
/// block of the record stream it writes into and its file's roster slot; the shared block a page or a link reads into; the keys' cached texts.
/// </summary>
// orig: _gJournalHeader (6 x 1,540 bytes), _gJournalBuffer (6 x 1,024), _gJournalScratch (jentry.c)
// orig: _gJournalPCSlot, _gJournalNpcKey (jentry.c)
public sealed class JournalState
{
    /// <summary>The member records a journal can be open for.</summary>
    public const int Members = 6;

    /// <summary>The keys: 160 NPCs (their numbers), then 32 guild masters (160 + the number).</summary>
    public const int KeyCount = 192;

    /// <summary>A block of the record stream, and a header's bytes in the file.</summary>
    public const int BlockBytes = 1024, HeaderBytes = 4 + KeyCount * 8;

    /// <summary>The first key of the guild masters.</summary>
    public const int FirstGuildmaster = 160;

    /// <summary>Each member's open journal's header.</summary>
    public JournalHeader[] Headers { get; } = [.. Enumerable.Range(0, Members).Select(_ => new JournalHeader())];

    /// <summary>Each member's block of the stream being written (the block of its write position), kept as it is when the next block begins.</summary>
    public byte[][] Buffers { get; } = [.. Enumerable.Range(0, Members).Select(_ => new byte[BlockBytes])];

    /// <summary>The block read from a file to link a record outside the member's own block (shared, kept between reads).</summary>
    public byte[] Scratch { get; } = new byte[BlockBytes];

    /// <summary>Each member's journal's roster slot (its file <c>JOURNAL.nnn</c>), -1 none open.</summary>
    public int[] Slots { get; } = [.. Enumerable.Repeat(-1, Members)];

    /// <summary>The cached texts of the keys a talk is writing.</summary>
    public JournalKeys Keys { get; } = new();
}

/// <summary>A journal's header: the stream's write position, then for each key the stream offsets of its first and last record (-1 none).</summary>
// orig: _gJournalHeader (jentry.c); its 385 dwords as the file's first 1,540 bytes hold them
public sealed class JournalHeader
{
    /// <summary>Where the next record goes in the stream (header word 0).</summary>
    public int WritePosition { get; set; }

    /// <summary>Each key's first record, -1 none.</summary>
    public int[] First { get; } = new int[JournalState.KeyCount];

    /// <summary>Each key's last record, -1 none.</summary>
    public int[] Last { get; } = new int[JournalState.KeyCount];

    /// <summary>The header of a new journal: nothing written, no key with records.</summary>
    // orig: OpenPCJournal_ (jentry.c); a missing file's header
    public void Clear()
    {
        WritePosition = 0;
        Array.Fill(First, -1);
        Array.Fill(Last, -1);
    }

    /// <summary>The header's 1,540 bytes as the file holds them.</summary>
    public byte[] Bytes()
    {
        var b = new byte[JournalState.HeaderBytes];
        BinaryPrimitives.WriteInt32LittleEndian(b, WritePosition);
        for (var k = 0; k < JournalState.KeyCount; k++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(4 + 8 * k), First[k]);
            BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(8 + 8 * k), Last[k]);
        }
        return b;
    }

    /// <summary>The header read over from a file's first bytes: a short file changes only the words it holds whole or in part (<c>fread_</c>'s bytes).</summary>
    public void Read(ReadOnlySpan<byte> file)
    {
        var b = Bytes();
        file[..Math.Min(file.Length, b.Length)].CopyTo(b);
        WritePosition = BinaryPrimitives.ReadInt32LittleEndian(b);
        for (var k = 0; k < JournalState.KeyCount; k++)
        {
            First[k] = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(4 + 8 * k));
            Last[k] = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(8 + 8 * k));
        }
    }
}
