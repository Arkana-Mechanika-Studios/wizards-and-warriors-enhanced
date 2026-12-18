using WW.Core.Screens;
using static WW.Runner.Menus.MultiplayerWords;

namespace WW.Runner.Menus;

/// <summary>
/// The multiplayer's waits and warnings as a screen: the lines of one of the original's texts (split at its <c>~</c>, as its requests show them) in the game's
/// request box, and for a warning its OK button. "...Waiting... For Controller" (5033) while a player's first frame is on its way, "Connecting..." (6086), the
/// game room's errors (6055, 6056, 6057), "The Host Has Left The Game" (6058), a refusal (5046 with its reason). Drawn in <see cref="MultiplayerLook.NoticeSet"/>.
/// </summary>
// orig: D6Warn_, MessageWindow_ (the original's request boxes over a screen; the multiplayer's texts with ~ in them were shown by them)
// new: the places are in the classic skin's request box (NEWMSG.BMP at 168,203, its inset MSGINSERT.BMP at 184,218, as its Request screen draws them)
public static class SessionNotice
{
    // the inset's text area (MSGINSERT.BMP's 272 x 69 at 184,218), its lines' height, the most lines and their width in characters; the OK button under it
    private const int Left = 188, Right = 451, InsetTop = 219, InsetHeight = 67, Step = 16, MostLines = 4, Width = 44, OkLeft = 303, OkTop = 297, OkSize = 33;

    /// <summary>A warning: its lines and the button that closes it.</summary>
    public static ScreenLayout Over(IReadOnlyList<string> lines, MultiplayerWords words) =>
        new([.. Lines(lines), Button(MenuCommand.Ok, 0, OkLeft, OkTop, OkLeft + OkSize, OkTop + OkSize, words["mp.notice.ok"])]);

    /// <summary>An identity change requires a separate host decision.</summary>
    public static ScreenLayout Confirmation(IReadOnlyList<string> lines, MultiplayerWords words) =>
        new([.. Lines(lines),
            Button(MenuCommand.Back, 0, 198, 297, 302, 328, words["mp.key.deny"]),
            Button(MenuCommand.ApproveKey, 0, 337, 297, 441, 328, words["mp.key.allow"])]);

    /// <summary>Which approval button the host pressed, or None outside both buttons.</summary>
    public static MenuCommand PickConfirmation(IReadOnlyList<string> lines, MultiplayerWords words, int x, int y) =>
        MenuScreens.Pick(Confirmation(lines, words), x, y).Command;

    /// <summary>The host's approval request, drawn in the same box used for session warnings.</summary>
    public static WW.HostApi.ScreenFrame Confirm(MenuFrames frames, IReadOnlyList<string> lines, MultiplayerWords words) =>
        frames.Frame(Confirmation(lines, words), MultiplayerLook.NoticeSet);

    /// <summary>A wait: its lines only.</summary>
    public static ScreenLayout Wait(IReadOnlyList<string> lines) => new([.. Lines(lines)]);

    /// <summary>The warning <paramref name="lines"/> with its OK, as a frame (the screen tour's, v18a).</summary>
    public static WW.HostApi.ScreenFrame Over(MenuFrames frames, IReadOnlyList<string> lines, MultiplayerWords words) =>
        frames.Frame(Over(lines, words), MultiplayerLook.NoticeSet);

    /// <summary>A wait drawn as one of our menus' frames, in the request box.</summary>
    public static WW.HostApi.ScreenFrame Wait(MenuFrames frames, IReadOnlyList<string> lines) => frames.Frame(Wait(lines), MultiplayerLook.NoticeSet);

    /// <summary>Whether <paramref name="lines"/>, each long one wrapped, fit the request box's lines (past them the rest is cut).</summary>
    public static bool Fits(IReadOnlyList<string> lines) => lines.Sum(l => Wrap(l, Width).Count) <= MostLines;

    /// <summary>
    /// A rule mods refusal's reason ("the host plays the rule mods [...], this program [...]", <c>mp.refused.ruleMods</c>) after the notice's
    /// <paramref name="lines"/>: the lists of rule mods' lines (id, version, hash) named fewer, the longer list first, the rest counted ("pouches 1.0, 9 more";
    /// none named: "11 mods") until the notice fits; and the whole reason, every mod named, for the log (v18h).
    /// </summary>
    // new: no original counterpart (the original's one refusal, a full party, said 5046 alone)
    public static (string Shown, string Whole) RuleModsReason(MultiplayerWords words, IReadOnlyList<string> lines, IReadOnlyList<string> host,
        IReadOnlyList<string> own)
    {
        ArgumentNullException.ThrowIfNull(words);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(own);
        string Reason(int hosts, int owns) => words.Of("mp.refused.ruleMods", Marks(words, host, hosts), Marks(words, own, owns));
        var whole = Reason(host.Count, own.Count);
        var (named, shown) = ((Hosts: host.Count, Owns: own.Count), whole);
        while (named.Hosts + named.Owns > 0 && !Fits([.. lines, shown]))
        {
            named = named.Hosts >= named.Owns ? (named.Hosts - 1, named.Owns) : (named.Hosts, named.Owns - 1);
            shown = Reason(named.Hosts, named.Owns);
        }
        return (shown, whole);
    }

    // rule mods' lines without their hashes, at most that many named and the rest counted, or "none"
    private static string Marks(MultiplayerWords words, IReadOnlyList<string> mods, int named)
    {
        var count = mods.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var names = mods.Take(named).Select(l => l.LastIndexOf(' ') is var at and > 0 ? l[..at] : l);
        return mods.Count == 0 ? words["mp.room.none"] : named <= 0 ? words.Of("mp.refused.mods", count)
            : string.Join(", ", mods.Count > named
                ? names.Append(words.Of("mp.refused.more", (mods.Count - named).ToString(System.Globalization.CultureInfo.InvariantCulture))) : names);
    }

    // the lines (each long one wrapped), centred in the inset's height; past the most lines the rest is cut
    private static IEnumerable<ScreenElement> Lines(IReadOnlyList<string> lines)
    {
        var wrapped = lines.SelectMany(l => Wrap(l, Width)).Take(MostLines).ToList();
        var top = InsetTop + ((InsetHeight - (wrapped.Count * Step)) / 2);
        return wrapped.Select((line, i) => Text(Left, top + (i * Step), Right, top + (i * Step) + Step - 1, line, MultiplayerLook.Help));
    }
}
