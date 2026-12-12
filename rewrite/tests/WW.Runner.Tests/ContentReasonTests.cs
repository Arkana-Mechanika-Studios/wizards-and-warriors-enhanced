using System.Security.Cryptography;
using WW.Content;
using WW.Content.ExeTables;
using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.Runner.Menus;

namespace WW.Runner.Tests;

/// <summary>
/// The reasons the content layer names (<see cref="TextReason"/>: a save's record that cannot be read, a refused deep6.exe) put in words by
/// <see cref="MenuTexts"/>: in English byte for byte the sentences 1.1 said before they were keys, and in a translation's words, the parts nested in them too.
/// </summary>
// new: tests of MenuTexts.Say over WW.Content's reasons; replaces nothing in the original
public sealed class ContentReasonTests
{
    private const string Lost = "what the game record kept (the pouches' contents, waiting skill picks, spare training rounds) is lost.";

    /// <summary>The notices of a save's records read in English as they did when WW.Content wrote them.</summary>
    [Fact]
    public void TheRecordsNoticesAreTheSameEnglish()
    {
        var english = MenuTexts.English;
        Assert.Equal("The rules record of this save could not be read (format 3, this version reads 2): the game plays Classic.",
            english.Say(new SavedRules(GameRules.Classic, new TextReason("notice.record.format", "3", "2")).Notice!));
        Assert.Equal("The rules record of this save could not be read (preset 7, which this version does not know): the game plays Classic.",
            english.Say(new SavedRules(GameRules.Classic, new TextReason("notice.record.preset", "7")).Notice!));
        Assert.Equal("The game record of this save could not be read (its check does not match: the file is damaged): the game plays Classic, without mods; " + Lost,
            english.Say(new SavedRules(GameRules.Classic, null) { GameRecordProblem = new("notice.record.check") }.Notice!));
        Assert.Equal("The rules record of this save could not be read (no record's marker; and its game record: format 5, this version reads 1 to 4): the game "
            + "plays Classic, without mods; " + Lost,
            english.Say(new SavedRules(GameRules.Classic, new TextReason("notice.record.noMarker")) { GameRecordProblem = new("notice.record.formats", "5", "4") }.Notice!));
        foreach (var (key, text) in new[]
        {
            ("notice.record.length", "its length is not a record's"), ("notice.record.bytes", "its bytes are not a record's: the file is damaged"),
            ("notice.record.sections", "its sections are not a record's: the file is damaged"),
        })
        {
            Assert.Equal(text, english.Say(new TextReason(key)));
        }
    }

    /// <summary>A damaged rules record read from its bytes is said with a key the table has.</summary>
    [Fact]
    public void EveryReasonARecordGivesHasItsWords()
    {
        var record = RulesRecord.Write(RulePreset.Fixed);
        for (var at = 0; at < record.Length; at++)
        {
            var damaged = (byte[])record.Clone();
            damaged[at] ^= 0x41;
            var notice = RulesRecord.Read(damaged).Notice!;
            Assert.True(MenuTexts.English.Has(notice.Key) && MenuTexts.English.Has(((TextReason)notice.Args[0]).Key), notice.ToString());
        }
    }

    /// <summary>A refused deep6.exe reads in English as it did when WW.Content wrote it, the mod's program with how the mod is played now.</summary>
    [Fact]
    public void TheExeRefusalIsTheSameEnglish()
    {
        var empty = Convert.ToHexStringLower(SHA256.HashData([]));
        Assert.Equal($"deep6.exe: its size (0 bytes, the GOG build's {ExeImage.SupportedLength}) differs from the GOG build's. Only the GOG build, or a copy of it with "
            + $"only its text and data edited, is supported (SHA-256 {empty}; the GOG build's {ExeImage.SupportedSha256}).", MenuTexts.English.Say(ExeImage.Refusal([])!));
        var parts = new Dictionary<string, string>
        {
            ["headers"] = "the PE headers", ["code"] = "the code (BEGTEXT)", ["imports"] = "the import table (.idata)",
            ["relocations"] = "the relocations (.reloc)", ["resources"] = "the resources (.rsrc)", ["debug"] = "the debug information",
        };
        foreach (var (part, english) in parts)
        {
            Assert.Equal($"deep6.exe: {english} differs from the GOG build's. Only the GOG build, or a copy of it with only its text and data edited, is supported "
                + "(SHA-256 a; the GOG build's b). This is the program of Ludmeister's mod v1.1, which this version plays as a mod pack: put the GOG build's "
                + "deep6.exe back in the game folder and convert your copy of the mod with --convert-ludmeister (SETTINGS.md).",
                MenuTexts.English.Say(new TextReason("notice.exe.refusedLudmeister", "deep6.exe", new TextReason("notice.exe.part." + part), "a", "b")));
        }
        var thrown = new ContentFormatException(ExeImage.Refusal([])!);
        Assert.Equal(MenuTexts.English.Say(ExeImage.Refusal([])!), MenuTexts.English.Why(thrown));
        Assert.Equal("a fault", MenuTexts.English.Why(new ContentFormatException("a fault")));
    }

    /// <summary>A translation's words say a reason, the part nested in it in its words too; a part it leaves out keeps its English.</summary>
    [Fact]
    public void ATranslationSaysTheReasonAndItsParts()
    {
        var texts = MenuTexts.English.Over(new Dictionary<string, string>
        {
            ["notice.rulesUnread"] = "Запись правил не прочитана ({0}): игра идёт по классическим правилам.",
            ["notice.record.check"] = "файл повреждён",
        });
        Assert.Equal("Запись правил не прочитана (файл повреждён): игра идёт по классическим правилам.",
            texts.Say(new TextReason("notice.rulesUnread", new TextReason("notice.record.check"))));
        Assert.Equal("Запись правил не прочитана (no record's marker): игра идёт по классическим правилам.",
            texts.Say(new TextReason("notice.rulesUnread", new TextReason("notice.record.noMarker"))));
    }
}
