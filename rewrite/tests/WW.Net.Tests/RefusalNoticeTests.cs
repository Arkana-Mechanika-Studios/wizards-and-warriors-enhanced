using WW.Runner.Menus;

namespace WW.Net.Tests;

/// <summary>
/// v18h: a refusal's notice fits the request box's four lines whatever the rule mods: too many (or too long) to name, the longer list names fewer and counts
/// the rest, down to a count alone; the whole reason, every mod named, is given for the log. No game file is read.
/// </summary>
// new: no original counterpart
public sealed class RefusalNoticeTests
{
    private static readonly MultiplayerWords Words = MultiplayerWords.English;

    // rule mods' lines (id, version, hash) with names of the given length
    private static string[] Mods(int count, int length) =>
        [.. Enumerable.Range(1, count).Select(i => $"{new string((char)('a' + (i % 26)), length - 3)}-{i:00} 1.{i} 00ff{i:x2}")];

    private static SessionRules Rules(string[] mods) => new("1.2.0", "Fixed", mods);

    [Fact]
    public void ManyLongRuleModsAreCountedAndTheLogNamesThemAll()
    {
        var host = Mods(12, 40);
        var (lines, whole) = RefusalNotice.Of(Words, "Gwen", Refusal.RuleMods, Rules(host), Rules(["pouches 1.0 0a1b"]));
        Assert.True(SessionNotice.Fits(lines), string.Join(" | ", lines));
        Assert.Equal([.. Words.Lines(5046, "Gwen"), Words.Of("mp.refused.ruleMods", Words.Of("mp.refused.mods", "12"), "pouches 1.0")], lines);
        Assert.All(host, m => Assert.Contains(m[..m.LastIndexOf(' ')], whole, StringComparison.Ordinal));
        Assert.Contains("pouches 1.0", whole, StringComparison.Ordinal);
    }

    [Fact]
    public void ShortNamesAreNamedAsFarAsTheBoxHoldsAndTheRestCounted()
    {
        var host = Mods(9, 8);
        var (lines, whole) = RefusalNotice.Of(Words, "Gwen", Refusal.RuleMods, Rules(host), Rules([]));
        Assert.True(SessionNotice.Fits(lines), string.Join(" | ", lines));
        var reason = lines[^1];
        var named = host.Count(m => reason.Contains(m[..m.LastIndexOf(' ')], StringComparison.Ordinal));
        Assert.InRange(named, 1, host.Length - 1);
        Assert.Contains(Words.Of("mp.refused.more", (host.Length - named).ToString(System.Globalization.CultureInfo.InvariantCulture)), reason, StringComparison.Ordinal);
        Assert.Equal(Words.Of("mp.refused.ruleMods", string.Join(", ", host.Select(m => m[..m.LastIndexOf(' ')])), Words["mp.room.none"]), whole);
    }

    [Fact]
    public void AReasonThatFitsIsShownWhole()
    {
        var (lines, whole) = RefusalNotice.Of(Words, "Gwen", Refusal.RuleMods, Rules(["pouches 1.0 0a1b"]), Rules([]));
        Assert.Equal([.. Words.Lines(5046, "Gwen"), whole], lines);
        Assert.Equal(Words.Of("mp.refused.ruleMods", "pouches 1.0", Words["mp.room.none"]), whole);
        Assert.Equal([.. Words.Lines(5046, "Gwen"), Words["mp.refused.full"]], RefusalNotice.Of(Words, "Gwen", Refusal.Full, null, Rules(Mods(30, 40))).Lines);
    }
}
