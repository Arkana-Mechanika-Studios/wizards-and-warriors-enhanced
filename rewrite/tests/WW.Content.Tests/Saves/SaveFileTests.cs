using WW.Content.Saves;

namespace WW.Content.Tests.Saves;

/// <summary>
/// A saved game as the blocks <c>SaveCurrentGame_</c> writes (<see cref="SaveFile"/>) and its archive as <c>SaveArchive_</c> packs it
/// (<see cref="GameArchive"/>). Every save of the fixtures (the original's, made in other folders and other games, and the product's tour save) parsed into
/// blocks and written again gives back its bytes, its archive and its adventure archive packed again too: the layout is the original's whole.
/// </summary>
public sealed class SaveFileTests
{
    private static readonly string[] Fixtures = ["save100-game00.sav", "lastparty-game00.sav", "solobegin-game02.sav", "treeend-game03.sav", "product-tour-game00.sav"];

    private static IEnumerable<(string Name, byte[] Bytes)> Saves()
    {
        if (GameFiles.Directory is not { } game)
        {
            yield break;
        }
        foreach (var name in Fixtures)
        {
            var path = Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", name));
            if (File.Exists(path))
            {
                yield return (name, File.ReadAllBytes(path));
            }
        }
    }

    [Fact]
    public void EverySaveWrittenAgainFromItsBlocksIsTheSameFile()
    {
        var saves = Saves().ToList();
        if (saves.Count == 0)
        {
            GameFiles.ReportNotRun(nameof(EverySaveWrittenAgainFromItsBlocksIsTheSameFile), "the fixture saves");
            return;
        }
        foreach (var (name, bytes) in saves)
        {
            var file = SaveFile.Parse(bytes);
            Assert.True(bytes.AsSpan().SequenceEqual(file.Bytes()), $"{name}: the blocks written again differ");
            Assert.NotNull(file.Archive);
            Assert.True(file.Archive.AsSpan().SequenceEqual(GameArchive.Parse(file.Archive).Bytes()), $"{name}: the archive packed again differs");
            if (file.AdventureArchive is { } adventure)
            {
                Assert.True(adventure.AsSpan().SequenceEqual(GameArchive.Parse(adventure).Bytes()), $"{name}: the adventure's archive packed again differs");
            }
            Assert.Equal(file.MemberTexts.Count, SaveSlotReader.Read(bytes)!.Members.Count);
        }
    }

    [Fact]
    public void AnArchiveKeepsEachFileByName()
    {
        var archive = new GameArchive { Warship = 1, UniqueBits = 0x40 };
        archive.Set(GameArchive.WorldFile, [1, 2, 3]);
        archive.Set(GameArchive.SegmentFile(3), [4, 5]);
        archive.Set(GameArchive.JournalFile(0), [6]);
        archive.Set(GameArchive.RosterFile, [7, 8]);
        archive.Set(GameArchive.ShopFiles[21], [9]);
        var again = GameArchive.Parse(archive.Bytes());
        Assert.Equal((1, 0x40), (again.Warship, again.UniqueBits));
        Assert.Equal([1, 2, 3], again.File(GameArchive.WorldFile));
        Assert.Equal([4, 5], again.File("D6SEG03.GAM"));
        Assert.Null(again.File(GameArchive.SegmentFile(0)));
        Assert.Equal([6], again.File("JOURNAL.000"));
        Assert.Equal([7, 8], again.Roster);
        Assert.Equal([9], again.File("D6TVRN00.DAT"));
        Assert.Equal(GameArchive.NoAutomap, again.Automap);
        Assert.Equal(archive.Bytes(), again.Bytes());
    }
}
