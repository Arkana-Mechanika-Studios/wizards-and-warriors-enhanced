using WW.Content.Saves;
using WW.Content.Journal;

namespace WW.Runner.Walk;

/// <summary>The journal files kept in the game's working files (<c>JOURNAL.nnn</c> of the folder the save's archive packs).</summary>
// orig: JournalFileName_ (jentry.c); "JOURNAL.%03d" in the game's folder, which SaveArchive_ packs
internal sealed class FolderJournals(Func<WorkingFiles> folder) : IJournalStore
{
    /// <inheritdoc/>
    public byte[]? Read(int slot) => folder().Files.File(JournalFile.FileName(slot));

    /// <inheritdoc/>
    public void Write(int slot, byte[] bytes) => folder().Files.Set(JournalFile.FileName(slot), bytes);
}
