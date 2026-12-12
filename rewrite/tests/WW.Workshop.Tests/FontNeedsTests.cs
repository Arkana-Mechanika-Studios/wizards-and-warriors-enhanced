using WW.Host.Common;
using WW.Host.Common.Languages.PixelFonts;
using WW.Runner.Assets;
using WW.TestSupport;
using WW.Workshop.Text;

namespace WW.Workshop.Tests;

/// <summary>
/// The Workshop's font pack: which languages are offered "Build a matching font" (accented Latin), the sentence Greek, Cyrillic, Chinese, Japanese and Korean
/// get (drawn in HD), a build without the game's
/// fonts saying so, and a build from the player's game folder (when the tests have one) writing the pack's pixel fonts and charts and naming the capability
/// in a pack.json that lists its capabilities.
/// </summary>
// new: tests of WW.Workshop.Text.FontNeeds (the 1.1 pixel fonts)
public sealed class FontNeedsTests : IDisposable
{
    private readonly Packs _packs = new();

    public void Dispose() => _packs.Dispose();

    [Fact]
    public void ALanguageWithLettersPastEnglishIsOfferedAFont()
    {
        Assert.Contains('ß', FontNeeds.LackedByTheGame("de-AT"));
        Assert.Contains('ł', FontNeeds.LackedByTheGame("pl"));
        Assert.Equal("", FontNeeds.LackedByTheGame("ru"));                    // Greek and Cyrillic are drawn in HD: no font offered
        Assert.Equal("", FontNeeds.LackedByTheGame("el"));
        Assert.Equal("", FontNeeds.LackedByTheGame("en"));
        Assert.Equal("", FontNeeds.LackedByTheGame("ja"));
    }

    [Fact]
    public void GreekCyrillicChineseJapaneseAndKoreanGetASentenceAndNoFont()
    {
        var folder = _packs.Make("ko");
        Assert.Equal(PixelFontPack.CjkRefusal, FontNeeds.Build(new Packs.NoGame(), folder, "ko"));
        Assert.False(FontNeeds.HasPixelFonts(folder));
        var russian = _packs.Make("ru");
        Assert.Equal(PixelFontPack.HdScriptsRefusal, FontNeeds.Build(new Packs.NoGame(), russian, "ru"));
        Assert.False(FontNeeds.HasPixelFonts(russian));
    }

    [Fact]
    public void WithoutTheGamesFontsNothingIsBuilt()
    {
        var folder = _packs.Make("fr");
        Assert.StartsWith("No game fonts", FontNeeds.Build(new Packs.NoGame(), folder, "fr"), StringComparison.Ordinal);
        Assert.False(FontNeeds.HasPixelFonts(folder));
        Assert.Empty(FontNeeds.Charts(folder));
    }

    [Fact]
    public void ABuildWritesThePacksPixelFontsAndCharts()
    {
        if (TestSettings.GameFolder() is not { } game || !File.Exists(Path.Combine(game, "D6FNT57.FNT")))
        {
            TestSettings.NotRun("NOT RUN: the Workshop's font build needs WW_GAME_DIR (the game's D6FNT fonts)");
            return;
        }
        var folder = _packs.Make("pl");
        File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "language": "pl", "name": "Test pl", "capabilities": ["text"] }""" + "\n");
        var said = FontNeeds.Build(new DirectoryGameFiles(game), folder, "pl");
        Assert.StartsWith("Built ", said, StringComparison.Ordinal);
        Assert.True(FontNeeds.HasPixelFonts(folder));
        Assert.Equal(PixelFontPack.Faces().Count, Directory.GetFiles(Path.Combine(folder, "pixel-fonts"), "*.json").Length);
        Assert.Contains(FontNeeds.Charts(folder), c => Path.GetFileName(c) == "D6FNT57-latin.png");
        Assert.Contains("\"pixel-fonts\"", File.ReadAllText(Path.Combine(folder, "pack.json")), StringComparison.Ordinal);
    }
}
