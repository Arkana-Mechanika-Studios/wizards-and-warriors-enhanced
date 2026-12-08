using System.Buffers.Binary;

namespace WW.Content.Journal;

/// <summary>Where the journal files are kept: a file's bytes by its roster slot (<c>JOURNAL.nnn</c>), null where there is none, and a file written whole.</summary>
// new: the working files' half of fopen_/fread_/fwrite_ on JOURNAL.%03d
// orig: JournalFileName_ (jentry.c)
public interface IJournalStore
{
    /// <summary>The file of the roster slot, or null.</summary>
    byte[]? Read(int slot);

    /// <summary>The file of the roster slot written whole.</summary>
    void Write(int slot, byte[] bytes);
}

/// <summary>
/// The journals' files as jentry.c opens, links and flushes them: a member's header and block read when its journal opens (a missing file made with an
/// empty header), a key's last record linked to its next in the member's block or in the file, the header and the block written back. The file's
/// reads and writes are those of the C library: a read past the end reads what is there, a write past the end makes the file longer.
/// </summary>
// orig: OpenPCJournal_, UpdatePCJournalLastEntry_, WritePCJournalBuffer_, FlushPCJournal_ (jentry.c)
// orig: GetPCJournal_, LoadPCJournals_, FlushPCJournals_, ClosePCJournals_ (jentry.c)
// orig: LoadLPCJournals_, CloseLPCJournals_ (jentry.c)
public sealed class JournalFiles(JournalState state, IJournalStore store) : IJournalLinks
{
    /// <summary>The journal state the files are read into.</summary>
    public JournalState State => state;

    /// <summary>
    /// The journals of the members open (each its member record and roster slot); the keys emptied, every other member's slot none. A member without a
    /// roster slot (below 0: a test's record) gets no journal.
    /// </summary>
    // orig: LoadPCJournals_ (the party's members of the local player), LoadLPCJournals_ (the town's local members) (jentry.c); as the original behaves
    public void OpenAll(IEnumerable<(int Member, int Slot)> members)
    {
        state.Keys.Reset();
        Array.Fill(state.Slots, -1);
        foreach (var (member, slot) in members.Where(m => m.Slot >= 0))
        {
            state.Slots[member] = slot;
            Open(member);
        }
    }

    /// <summary>
    /// A member's journal opened: its header and the block of its write position read from the file; with no file, a new one of the empty header alone,
    /// and the block emptied.
    /// </summary>
    // orig: OpenPCJournal_ (jentry.c); as the original behaves: "rb" then, missing, "wb" with the header only; a short file leaves what it does not hold
    public void Open(int member)
    {
        var header = state.Headers[member];
        if (store.Read(state.Slots[member]) is not { } file)
        {
            header.Clear();
            store.Write(state.Slots[member], header.Bytes());
            Array.Clear(state.Buffers[member]);
            return;
        }
        header.Read(file);
        ReadAt(file, BlockAt(header.WritePosition), state.Buffers[member]);
    }

    /// <summary>A member's journal opened for its roster slot when it is not open for it already (a member with another slot open is a fault).</summary>
    // orig: GetPCJournal_ (jentry.c); its D6Err_ "Journal Slot Overlap" stops the original
    public void Get(int member, int slot)
    {
        if (state.Slots[member] == slot)
        {
            return;
        }
        if (state.Slots[member] != -1)
        {
            throw new InvalidOperationException($"journal: member {member} has slot {state.Slots[member]} open, not {slot}");
        }
        state.Slots[member] = slot;
        Open(member);
    }

    /// <inheritdoc/>
    // orig: UpdatePCJournalLastEntry_ (jentry.c); as the original behaves: in the member's own block the buffer is changed, else the file's block is read
    // into the shared scratch, changed and written back ("r+b")
    public void LinkLast(int member, int key, int next)
    {
        var header = state.Headers[member];
        var last = header.Last[key];
        if (last == -1)
        {
            return;
        }
        if (last / JournalState.BlockBytes == header.WritePosition / JournalState.BlockBytes)
        {
            BinaryPrimitives.WriteInt32LittleEndian(state.Buffers[member].AsSpan(last % JournalState.BlockBytes), next);
            return;
        }
        var file = Existing(member);
        ReadAt(file, BlockAt(last), state.Scratch);
        BinaryPrimitives.WriteInt32LittleEndian(state.Scratch.AsSpan(last % JournalState.BlockBytes), next);
        store.Write(state.Slots[member], WrittenAt(file, BlockAt(last), state.Scratch));
    }

    /// <inheritdoc/>
    // orig: FlushPCJournal_, WritePCJournalBuffer_ (jentry.c); as the original behaves: the header at 0, the block at its place ("r+b")
    public void Flush(int member)
    {
        var header = state.Headers[member];
        var file = WrittenAt(Existing(member), 0, header.Bytes());
        store.Write(state.Slots[member], WrittenAt(file, BlockAt(header.WritePosition), state.Buffers[member]));
    }

    /// <summary>Every open journal of the members written back.</summary>
    // orig: FlushPCJournals_, FlushLPCJournals_ (jentry.c)
    public void FlushAll(IEnumerable<int> members)
    {
        foreach (var m in members.Where(Opened))
        {
            Flush(m);
        }
    }

    /// <summary>Every open journal of the members written back and closed; the keys dropped.</summary>
    // orig: ClosePCJournals_, CloseLPCJournals_ (jentry.c); as the original behaves (CleanJournalPage_ is the page's)
    public void CloseAll(IEnumerable<int> members)
    {
        foreach (var m in members.Where(Opened))
        {
            Flush(m);
            state.Slots[m] = -1;
        }
        state.Keys.Reset();
    }

    // the member's journal is open (the members the original passes always are)
    private bool Opened(int member) => state.Slots[member] != -1;

    // the file of an open journal; none is the original's D6Err_ (it stops the game)
    private byte[] Existing(int member) =>
        store.Read(state.Slots[member]) ?? throw new InvalidOperationException($"journal: no file JOURNAL.{state.Slots[member]:000} for member {member}");

    // a stream offset's block's place in the file: after the header, the block's start (C's division, toward 0)
    private static int BlockAt(int offset) => JournalState.HeaderBytes + offset / JournalState.BlockBytes * JournalState.BlockBytes;

    // fread_ at a place: the bytes the file holds there, the rest of the target left as it was
    private static void ReadAt(byte[] file, int at, byte[] into)
    {
        if (at < file.Length)
        {
            file.AsSpan(at, Math.Min(into.Length, file.Length - at)).CopyTo(into);
        }
    }

    // fwrite_ at a place: a copy of the file, made longer where it ends before (the gap zero), the bytes laid over
    private static byte[] WrittenAt(byte[] file, int at, byte[] bytes)
    {
        var written = new byte[Math.Max(file.Length, at + bytes.Length)];
        file.CopyTo(written, 0);
        bytes.CopyTo(written, at);
        return written;
    }
}

/// <summary>What a journal entry asks of the files: a key's last record linked to the next, and the member's journal written back.</summary>
// orig: UpdatePCJournalLastEntry_, FlushPCJournal_ (jentry.c) seams of PCJournalEntry_
public interface IJournalLinks
{
    /// <summary>The key's last record in the member's journal points to <paramref name="next"/>; nothing when the key has none.</summary>
    void LinkLast(int member, int key, int next);

    /// <summary>The member's header and block written to its file.</summary>
    void Flush(int member);
}
