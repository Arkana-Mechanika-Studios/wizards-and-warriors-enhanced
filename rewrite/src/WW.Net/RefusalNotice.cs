using WW.Runner.Menus;

namespace WW.Net;

/// <summary>
/// A refusal as the player's notice says it: 5046 "Network Error ~ NAME Unable To Join" and the reason in the player's words; rule mods too many for the
/// request box's four lines named fewer and counted (<see cref="SessionNotice.RuleModsReason"/>); the whole reason is given too, for the log (v18h).
/// </summary>
// new: no original counterpart (the original's one refusal, a full party, said 5046 alone)
public static class RefusalNotice
{
    /// <summary>The notice's lines for <paramref name="player"/> refused for <paramref name="why"/>, and the whole reason (every rule mod named).</summary>
    public static (IReadOnlyList<string> Lines, string Whole) Of(MultiplayerWords words, string player, Refusal why, SessionRules? host, SessionRules own)
    {
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(own);
        var lines = words.Lines(5046, player);
        var (shown, whole) = why switch
        {
            Refusal.RuleMods => SessionNotice.RuleModsReason(words, lines, host?.RuleMods ?? [], own.RuleMods),
            Refusal.Protocol => Same(words["mp.refused.protocol"]),
            Refusal.Build => Same(words.Of("mp.refused.build", host?.Build ?? "?", own.Build)),
            Refusal.Rules => Same(words.Of("mp.refused.rules", host?.Rules ?? "?", own.Rules)),
            Refusal.Full => Same(words["mp.refused.full"]),
            Refusal.Password => Same(words["mp.refused.password"]),
            Refusal.Banned => Same(words["mp.refused.banned"]),
            Refusal.Campaign => Same(words["mp.campaign.refused"]),
            Refusal.Roster => Same(words["mp.notice.badRoster"]),
            _ => Same(""),
        };
        return ([.. lines, shown], whole);
    }

    private static (string Shown, string Whole) Same(string reason) => (reason, reason);
}
