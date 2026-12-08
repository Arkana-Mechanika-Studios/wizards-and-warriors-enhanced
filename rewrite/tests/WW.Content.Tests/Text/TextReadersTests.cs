using System.Runtime.CompilerServices;
using WW.Content.Text;
using WW.Core.Text;

namespace WW.Content.Tests.Text;

/// <summary>
/// The game's text files read: every string of D6STRING.DAT is found by the original's own search (StringAddress_'s, which starts at the last entry), the 241
/// combat strings exist, every TEXTPAK.000 message is found by its binary search, and the dialog font has a width for each of its glyphs. No game text is
/// written in the tests; real-file tests report "NOT RUN" without a game.
/// </summary>
// new: content tests for TextReaders (orig: LoadStrings_, d6string.c; OpenTextMessages_, textmsg.c; Font_Load_, font.c)
public sealed class TextReadersTests
{
    private static byte[]? Game(string name, [CallerMemberName] string test = "")
    {
        var files = GameFiles.Find(name, test: test);
        return files.Count == 0 ? null : File.ReadAllBytes(files[0]);
    }

    [Fact]
    public void EveryStringIsFoundByTheOriginalsSearch()
    {
        if (Game(TextReaders.StringFile) is not { } file)
        {
            return;
        }
        var table = TextReaders.ReadStrings(file);
        Assert.True(table.Count > 1000);
        for (var k = 0; k < StringTable.CombatCount; k++)
        {
            Assert.NotNull(table.Combat(k));
        }
        Assert.Throws<KeyNotFoundException>(() => table.Address(999));
        Assert.Throws<KeyNotFoundException>(() => table.Address(int.MaxValue));
    }

    [Fact]
    public void TheSearchAgreesWithALinearOneOnEveryEntry()
    {
        if (Game(TextReaders.StringFile) is not { } file)
        {
            return;
        }
        var count = BitConverter.ToInt32(file, 0);
        var table = TextReaders.ReadStrings(file);
        for (var i = 0; i < count; i++)
        {
            var id = BitConverter.ToInt32(file, 4 + 8 * i);
            Assert.Equal(BitConverter.ToInt32(file, 8 + 8 * i), table.Address(id));
        }
    }

    [Fact]
    public void EveryMessageIsFound()
    {
        if (Game(TextReaders.MessageFile) is not { } file)
        {
            return;
        }
        var pak = TextReaders.ReadMessages(file);
        for (var i = 0; i < pak.Heads.Count; i++)
        {
            Assert.Equal(i * TextPak.HeadSize, pak.IndexOf(pak.Heads[i].Number));
            Assert.True(pak.Message(pak.Heads[i].Number).Length < pak.Heads[i].Size);
        }
        Assert.Equal(-1, pak.IndexOf(-5));
    }

    [Fact]
    public void TheDialogFontMeasuresText()
    {
        if (Game(TextReaders.DialogFontFile) is not { } file)
        {
            return;
        }
        var font = TextReaders.ReadFont(file, TextReaders.DialogFontFile);
        Assert.True(font.Width('W') > 0);
        Assert.True(font.Height > 0);
        var text = new string('m', 200);
        var n = font.StrMax(text, 0, 408);
        Assert.InRange(n, 1, 199);
        Assert.True(font.StrWidth(text[..n]) <= 408);
        Assert.True(font.StrWidth(text[..(n + 1)]) > 408);
    }

    [Fact]
    public void ShortFilesAreRefused()
    {
        Assert.Throws<ContentFormatException>(() => TextReaders.ReadStrings(new byte[] { 5, 0, 0, 0 }));
        Assert.Throws<ContentFormatException>(() => TextReaders.ReadMessages(new byte[] { 2, 0, 0, 0, 1 }));
        Assert.Throws<ContentFormatException>(() => TextReaders.ReadFont(new byte[4], "x.fnt"));
    }
}
