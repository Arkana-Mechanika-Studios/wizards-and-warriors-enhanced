using WW.Host.Common.Languages;
using WW.Runner.Menus;

namespace WW.Host.Common.Tests;

/// <summary>
/// The list of which texts each version added (<see cref="TextHistory"/>, <c>text-history.txt</c>): every text of ours is in a version (a new key fails
/// here until it is put under the version being made), every key listed is a text, each text added since 1.2.0 has its translator's note (where it shows,
/// its arguments), the multiplayer screens' game strings are 1.2.0's, and a pack's version picks the texts new to it.
/// </summary>
// new: v18a
public sealed class TextHistoryTests
{
    // every text of ours: the tooltips' names, our own words and the joined lines (LanguageTools.English without the game's)
    private static List<string> OurKeys() =>
        [.. TooltipKeys.English().Concat(OwnTexts.English()).Concat(JoinedLines.English()).Select(t => t.Key).Distinct()];

    [Fact]
    public void EveryTextOfOursIsInAVersionAndEveryKeyListedIsAText()
    {
        var listed = TextHistory.Versions.SelectMany(v => v.Keys).ToList();
        Assert.Equal(listed.Count, listed.Distinct(StringComparer.Ordinal).Count());
        var ours = OurKeys();
        var missing = ours.Except(listed, StringComparer.Ordinal).ToList();
        Assert.True(missing.Count == 0, "texts of ours in no version of text-history.txt (put them under the version being made):\n" + string.Join("\n", missing));
        var gone = listed.Where(k => k.StartsWith(MenuTexts.PackPrefix, StringComparison.Ordinal)).Except(ours, StringComparer.Ordinal).ToList();
        Assert.True(gone.Count == 0, "keys in text-history.txt that are no text of ours:\n" + string.Join("\n", gone));
        Assert.All(listed.Where(k => !k.StartsWith(MenuTexts.PackPrefix, StringComparison.Ordinal)), k => Assert.Matches("^str:[0-9]+$", k));
        Assert.Equal(["1.1", "1.2.0"], TextHistory.Versions.Select(v => v.Version).Take(2));
    }

    [Fact]
    public void EachTextAddedSince120SaysWhereItShows()
    {
        // a tooltip's key says itself where it shows (its screen and its button: v19c's ww:tooltip/Request/Left#1, the warning's left OK)
        var added = TextHistory.Versions.Skip(1).SelectMany(v => v.Keys)
            .Where(k => k.StartsWith(MenuTexts.PackPrefix, StringComparison.Ordinal) && !k.StartsWith("ww:tooltip/", StringComparison.Ordinal)).ToList();
        Assert.Contains("ww:mp.wizard.next", added);
        Assert.Contains("ww:settings.row.subtitles.name", added);
        Assert.All(added, k => Assert.False(string.IsNullOrWhiteSpace(LanguageTools.Note(k)), $"{k} has no note (MenuTexts.NoteTable)"));
        // a note that names arguments names each of the text's
        foreach (var key in added)
        {
            var english = MenuTexts.EnglishTable[key[MenuTexts.PackPrefix.Length..]];
            for (var i = 0; english.Contains($"{{{i}}}", StringComparison.Ordinal); i++)
            {
                Assert.Contains($"$arg{i}", LanguageTools.Note(key)!, StringComparison.Ordinal);
            }
        }
        // the template's comment carries it after the key
        Assert.Contains("ww:mp.world.left · the message window", OwnTexts.Ftl(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheMultiplayerScreensGameStringsAreNewIn120()
    {
        var shown = TextHistory.Versions.Single(v => v.Version == "1.2.0").Keys;
        Assert.All(MultiplayerWords.GameIds.Where(id => id is >= 5000 and < 7000), id => Assert.Contains($"str:{id}", shown));
        Assert.Equal("1.2.0", TextHistory.AddedIn("str:6083"));
        Assert.Null(TextHistory.AddedIn("str:4022"));          // the options book's "Easy" was shown before
        Assert.Equal("1.1", TextHistory.AddedIn("ww:menus.main.quit"));
    }

    [Fact]
    public void APacksVersionPicksTheTextsNewToIt()
    {
        var since11 = TextHistory.NewSince("1.1");
        Assert.Contains(("ww:mp.room.chat", "1.2.0"), since11);
        Assert.DoesNotContain(since11, k => k.Key == "ww:menus.main.quit");
        Assert.Equal(since11, TextHistory.NewSince("1.1.2"));
        Assert.Equal(since11, TextHistory.NewSince(null));          // no "base": the first version with packs
        Assert.Equal(since11, TextHistory.NewSince("not a version"));
        Assert.Empty(TextHistory.NewSince("1.2.0"));
        Assert.Empty(TextHistory.NewSince("1.2.0-rc1+abc"));
        Assert.Equal("1.1", TextHistory.MadeFor(null));
        Assert.Equal("1.1.2", TextHistory.MadeFor("1.1.2"));
        Assert.True(TextHistory.IsNewer("1.2.0", "1.1"));
        Assert.False(TextHistory.IsNewer("1.1", "1.1.2"));
        // a pack made by a build before 1.2.0's release has seen 1.2.0's texts, and its own check takes it as no newer than the build
        Assert.Equal("1.2.0", TextHistory.BaseFor("1.1.2"));
        Assert.Equal("1.3.1", TextHistory.BaseFor("1.3.1"));
        Assert.False(WW.Host.Common.Packs.PackManifest.Newer(TextHistory.BaseFor("1.1.2"), "1.2"));
    }
}
