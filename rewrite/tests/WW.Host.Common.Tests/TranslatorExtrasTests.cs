using WW.Host.Common.Languages;
using WW.Host.Common.Ui;
using WW.Localization;

namespace WW.Host.Common.Tests;

/// <summary>
/// What 1.2.0 gives a translator besides texts: the subtitle timing template (its cues from a track's loudness, written as SubRip
/// with empty cues that the reader keeps for the Workshop and drops for the game), and the list of the game's pictures with words the program shows.
/// </summary>
// new: v18a; tests SubtitleTemplate.Cues, Subtitles.Write and Read's keepEmpty, WordedPictures
public sealed class TranslatorExtrasTests
{
    // a made-up track's loudness: 70 dB where a phrase is spoken (from, to in ms), silence elsewhere, `length` ms long
    private static List<double> Track(int length, params (int From, int To)[] phrases) =>
        [.. Enumerable.Range(0, length / SubtitleTemplate.WindowMs).Select(w => phrases.Any(p => w * SubtitleTemplate.WindowMs >= p.From && w * SubtitleTemplate.WindowMs < p.To) ? 70.0 : 0.0)];

    [Fact]
    public void TheTemplatesCuesFollowTheSpokenPhrases()
    {
        // two phrases 300 ms apart join in one cue; a phrase 2 s later is its own; a 100 ms click is dropped; a pause of 100 ms inside a phrase is no break
        var cues = SubtitleTemplate.Cues(Track(20_000, (1000, 2000), (2300, 3500), (5500, 6000), (6100, 7000), (9000, 9100)));
        Assert.Equal([(1000, 3700), (5500, 7200)], cues);
        // a long phrase in equal parts of at most 7 s; a cue lasts a second at least and never runs into the next
        var long14 = SubtitleTemplate.Cues(Track(20_000, (0, 14_000)));
        Assert.Equal([(0, 7000), (7000, 14_200)], long14);
        Assert.Equal([(0, 1000), (1100, 2100)], SubtitleTemplate.Cues(Track(5000, (0, 350), (1100, 1450))));
        Assert.Empty(SubtitleTemplate.Cues([]));
    }

    [Fact]
    public void ATemplatesEmptyCuesAreKeptForTheWorkshopAndShowNothingInTheGame()
    {
        var text = Subtitles.Write([(1000, 2500, []), (3000, 4000, ["Слово", "  "])]);
        Assert.Equal("1\n00:00:01,000 --> 00:00:02,500\n\n2\n00:00:03,000 --> 00:00:04,000\nСлово\n\n", text);
        var edited = Subtitles.Read("intro", "subtitles/intro.srt", text, keepEmpty: true);
        Assert.Equal(2, edited.Cues.Count);
        Assert.Empty(edited.Cues[0].Lines);
        Assert.Empty(edited.Findings);
        var game = Subtitles.Read("intro", "subtitles/intro.srt", text);
        Assert.Equal(["Слово"], Assert.Single(game.Cues).Lines);
        Assert.Contains(game.Findings, f => f.Text.Contains("no text", StringComparison.Ordinal));
        Assert.Equal(text, Subtitles.Write(edited.Cues.Select(c => (c.StartMs, c.EndMs, c.Lines))));
    }

    [Fact]
    public void ThePicturesWithWordsAreTheOnesTheClassicLookLoads()
    {
        var loaded = Skin.Classic.Pictures.Values.Select(p => p.File.Replace('\\', '/')).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.All(WordedPictures.All, p => Assert.Contains(p.File, loaded));
        Assert.Equal(WordedPictures.All.Count, WordedPictures.All.Select(p => p.Name).Distinct().Count());
        Assert.Equal("textures/mpc.png", WordedPictures.All.Single(p => p.File == "MPC.BMP").PackFile);
        Assert.Equal(["MPC.BMP", "NOTREADY.BMP"], WordedPictures.NewSince("1.1").Select(p => p.File));
        Assert.Empty(WordedPictures.NewSince("1.2.0"));
        Assert.All(WordedPictures.All, p => Assert.Contains(p.Since, TextHistory.Versions.Select(v => v.Version)));
    }
}
