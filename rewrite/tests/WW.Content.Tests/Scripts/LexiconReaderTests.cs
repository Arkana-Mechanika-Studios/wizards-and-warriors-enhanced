using System.Runtime.CompilerServices;
using WW.Content.Scripts;

namespace WW.Content.Tests.Scripts;

/// <summary>
/// The lexicon read as the original's loader keeps it: every keyword of the real file decodes and finds itself whatever its case, and a built slot reads
/// back. No game text is written in the tests; the real-file test reports "NOT RUN" without a game.
/// </summary>
// new: content tests for LexiconReader (orig: LoadLexiKeys_, FindKey_, KeyType_, npc.c)
public sealed class LexiconReaderTests
{
    private static byte[]? Game(string name, [CallerMemberName] string test = "")
    {
        var files = GameFiles.Find(name, test: test);
        return files.Count == 0 ? null : File.ReadAllBytes(files[0]);
    }

    [Fact]
    public void EveryKeywordOfTheGameFindsItself()
    {
        if (Game(DialoguePak.NpcFile) is not { } file)
        {
            return;
        }
        var slots = DialoguePak.Slots(file, DialoguePak.NpcSlots, DialoguePak.NpcFile);
        var lexicon = LexiconReader.Read(slots[0], DialoguePak.NpcFile);
        Assert.True(lexicon.Count > 0);
        for (var i = 0; i < lexicon.Count; i++)
        {
            var key = lexicon.Key(i);
            Assert.NotEmpty(key);
            // the first keyword of a spelling is the one found (a later twin is shadowed, as in the original's search)
            var found = lexicon.Find(key);
            Assert.InRange(found, 0, i);
            Assert.Equal(found, lexicon.Find(Array.ConvertAll(key, c => c is >= (byte)'a' and <= (byte)'z' ? (byte)(c - 0x20) : c)));
        }
    }

    [Fact]
    public void ABuiltSlotReadsBack()
    {
        // two keys: "ab" of type 3 at offset 14, "C" of type 0 at offset 17
        byte[] slot = [2, 0, 0, 0, 14, 0, 0, 0, 3, 17, 0, 0, 0, 0, (byte)'a', (byte)'b', 0, (byte)'C', 0];
        var lexicon = LexiconReader.Read(slot, "built");
        Assert.Equal(2, lexicon.Count);
        Assert.Equal(3, lexicon.Type(0));
        Assert.Equal(0, lexicon.Find("AB"u8));
        Assert.Equal(1, lexicon.Find("c"u8));
        Assert.Equal(-1, lexicon.Find("abc"u8));
        Assert.Equal(0, LexiconReader.Read([], "empty").Count);
    }
}
