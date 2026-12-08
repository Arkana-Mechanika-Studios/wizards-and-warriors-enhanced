using WW.Content.Saves;

namespace WW.Content.Tests.Saves;

/// <summary>
/// The journal files of the fixture save's archive read as the original reads them: the first member's (JOURNAL.000) holds only Gareth's key (181, guild
/// master 21) with 27 records in their chain, the first with the heading "|Gareth's Dream" and string 1, the others strings 2 to 27 with no text; the other
/// members' journals are empty. Without the game folder the test does nothing.
/// </summary>
// new: tests JournalFile (orig: OpenPCJournal_, LoadJournalBufferBlock_, JournalPage_)
public sealed class JournalFileTests
{
    [Fact]
    public void TheFixturesJournalsReadAsTheOriginals()
    {
        if (GameFiles.Directory is not { } game || Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav")) is not { } path || !File.Exists(path))
        {
            return;
        }
        var archive = GameArchive.Parse(SaveFile.Parse(File.ReadAllBytes(path)).Archive!);
        var journal = JournalFile.Parse(archive.File(JournalFile.FileName(0))!);
        Assert.Equal([181], Enumerable.Range(0, JournalFile.Keys).Where(journal.Has));
        var records = journal.Records(181).ToList();
        Assert.Equal(27, records.Count);
        Assert.Equal((1, "|Gareth's Dream"), records[0]);
        Assert.Equal(Enumerable.Range(2, 26).Select(m => (m, "")), records.Skip(1));
        foreach (var slot in new[] { 1, 2, 4, 5, 6 })
        {
            Assert.DoesNotContain(Enumerable.Range(0, JournalFile.Keys), JournalFile.Parse(archive.File(JournalFile.FileName(slot))!).Has);
        }
    }
}
