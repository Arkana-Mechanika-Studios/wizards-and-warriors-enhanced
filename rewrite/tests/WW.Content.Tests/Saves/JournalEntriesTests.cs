using System.Text;
using WW.Content.Saves;
using WW.Content.Journal;

namespace WW.Content.Tests.Saves;

/// <summary>
/// The journal's entries written as the original writes them: Gareth's talk (the script's JOURNAL heading, then his lines 1 to 27) made on a member without
/// a journal gives the fixture save's JOURNAL.000 byte for byte; a cached line loses its speaker; a record that does not fit its block begins the next, the
/// full block written to the file, and the key's chain followed across blocks, linked in the buffer or in the file.
/// </summary>
// new: tests JournalEntries, JournalFiles (orig: PCJournalEntry_, MakeGMJournalEntry_, MakeNPCJournalEntry_, UpdatePCJournalLastEntry_, FlushPCJournal_)
public sealed class JournalEntriesTests
{
    private const int Gareth = 21, GarethKey = 160 + Gareth;

    [Fact]
    public void GarethsTalkWritesTheFixturesJournal()
    {
        if (GameFiles.Directory is not { } game || Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav")) is not { } path || !File.Exists(path))
        {
            return;
        }
        var archive = GameArchive.Parse(SaveFile.Parse(File.ReadAllBytes(path)).Archive!);
        var (store, files, entries) = Journals();
        files.OpenAll([(0, 0)]);
        Assert.Equal(JournalState.HeaderBytes, store.Files[0].Length);
        entries.Entry(0, 0, GarethKey, -1, Encoding.Latin1.GetBytes("Gareth's Dream"));
        for (var line = 1; line <= 27; line++)
        {
            entries.GuildmasterEntry(true, false, Gareth, 0, line, Encoding.Latin1.GetBytes($"\u0007Gareth: \u0001line {line}"), [0]);
        }
        files.FlushAll([0]);
        Assert.Equal(archive.File(JournalFile.FileName(0)), store.Files[0]);
    }

    [Fact]
    public void AnNpcsLineIsCachedWithoutItsSpeakerAndWrittenWithItsNumber()
    {
        var (store, files, entries) = Journals();
        files.OpenAll([(0, 3), (1, 4)]);
        entries.NpcEntry(true, 7, 0, -1, Encoding.Latin1.GetBytes("|Gwen:   Hello there"), () => [0, 1]);
        entries.NpcEntry(true, 7, 0, 12, null, () => [0, 1]);
        entries.NpcEntry(true, 7, 0, 13, null, () => [0]);
        files.FlushAll([0, 1]);
        Assert.Equal([(12, "|Hello there"), (13, "")], JournalFile.Parse(store.Files[3]).Records(7));
        Assert.Equal([(12, "|Hello there")], JournalFile.Parse(store.Files[4]).Records(7));
        Assert.Null(files.State.Keys.Find(0, 7)!.Text);
        // a creature without its NPC record writes nothing
        entries.NpcEntry(false, 8, 0, 1, null, () => [0]);
        Assert.Null(files.State.Keys.Find(0, 8));
    }

    [Fact]
    public void ARecordThatDoesNotFitBeginsTheNextBlockAndTheChainFollows()
    {
        var (store, files, entries) = Journals();
        files.OpenAll([(0, 0)]);
        var text = Encoding.Latin1.GetBytes(new string('x', 200));
        // key 5's records fill block 0; key 6's first record lies there too, its second in a later block: linked through the file
        entries.Entry(0, 0, 6, 1, null);
        for (var line = 0; line < 12; line++)
        {
            entries.Entry(0, 0, 5, -1, text);
            entries.Entry(0, 0, 5, line, null);
        }
        entries.Entry(0, 0, 6, 2, null);
        files.FlushAll([0]);
        var journal = JournalFile.Parse(store.Files[0]);
        Assert.Equal(Enumerable.Range(0, 12), journal.Records(5).Select(r => r.Message));
        Assert.All(journal.Records(5), r => Assert.Equal(201, r.Text.Length));
        Assert.Equal([1, 2], journal.Records(6).Select(r => r.Message));
        // twelve records of 208 bytes: four a block, three blocks, the write position in the third
        Assert.Equal(JournalState.HeaderBytes + 3 * JournalState.BlockBytes, store.Files[0].Length);
        Assert.Equal(2 * JournalState.BlockBytes + 4 * 208 + 7, files.State.Headers[0].WritePosition);
    }

    private static (MemoryJournals, JournalFiles, JournalEntries) Journals()
    {
        var store = new MemoryJournals();
        var files = new JournalFiles(new JournalState(), store);
        return (store, files, new JournalEntries(files.State, files));
    }

    private sealed class MemoryJournals : IJournalStore
    {
        public Dictionary<int, byte[]> Files { get; } = [];

        public byte[]? Read(int slot) => Files.GetValueOrDefault(slot);

        public void Write(int slot, byte[] bytes) => Files[slot] = bytes;
    }
}
