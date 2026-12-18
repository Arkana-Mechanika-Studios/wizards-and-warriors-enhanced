using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Host.Common.Ui;

// A language pack's drawing beyond a text's words: a journal entry's paragraphs in the pack's words broken into the page's lines (the journal book lays its
// pages out of them, so the pages follow the translation: JournalBook.WrapWords), and the player's own words kept as typed. Without a pack nothing changes.
// orig: Journal_WrapNPCText_ (journal.c); its widths and fonts for the pack's words
internal sealed partial class SkinPainter
{
    // the screen whose parts are being painted (a request's typed line is told by it)
    private string _painting = "";

    // whether the screen being painted gives its texts as they are drawn (the multiplayer screens: SkinWriter.Text's asGiven)
    private bool _asGiven;

    // the multiplayer screens (our menus' frames of a picture set of their own, MultiplayerLook): every text is given in the pack's words already (the
    // game's lines translated before the screens cut them, ours by our keys) or is a player's (a session's or a player's name, a chat line): drawn as
    // given, never as the original behaves against the game's texts (v18a: "Bo's Game" read as the game's "%s's Game")
    private static bool GivesTexts(Shown shown) => shown.Name == nameof(HostApi.ScreenKind.Menu) && shown.Set != 0;

    // the party's names: kept as typed where a drawn line holds them (a language pack's)
    private void PlayerWords(IReadOnlyList<MemberPanel> members)
    {
        foreach (var member in members)
        {
            Language?.Overlay.PlayerWord(member.Name);
        }
    }

    // whether a value is what the player typed (drawn as typed); a member's name is kept as typed inside other lines too
    private bool Typed(string value, string text)
    {
        if (Languages.PlayerTexts.IsName(value))
        {
            Language?.Overlay.PlayerWord(text);
        }
        return Languages.PlayerTexts.IsTyped(value);
    }

    /// <summary>
    /// A journal paragraph (as the journal reads it) in the pack's words broken into the page's lines of <paramref name="width"/> pixels, the first in the
    /// heading's font where <paramref name="heading"/>: the journal book's words with a pack (JournalBook.Words).
    /// </summary>
    /// <remarks>
    /// Translated whole, then broken as the drawing measures the journal's lines (the skin's <c>journal.head.0</c> for a heading's first line, else
    /// <c>journal.text.0</c>), as the message window breaks a translated message; each line is marked as the pack's (drawn as it is, never looked up again).
    /// A skin without the journal's lines: the paragraph on one line.
    /// </remarks>
    public IReadOnlyList<string> Lines(string english, bool heading, int width)
    {
        var words = _writer.Shown(english);
        var (text, head) = _journalLabels ??= (Label(JournalValues.TextLine + "0"), Label(JournalValues.HeadLine + "0"));
        if (text is null || head is null)
        {
            return [words];
        }
        var top = _writer.Broken((heading ? head : text).Text, words, width).FirstOrDefault() ?? "";
        var more = words[Math.Min(words.Length, top.Length)..].TrimStart(' ');
        List<string> lines = [top, .. more.Length == 0 ? [] : _writer.Broken(text.Text, more, width)];
        foreach (var line in lines)
        {
            Language?.Overlay.Drawn(line);
        }
        return lines;
    }

    // the skin's labels of the journal page's lines (a text's, a heading's), found once
    private (LabelPart? Text, LabelPart? Head)? _journalLabels;

    // the skin's label of a value on any screen (the screen's own, or an element's)
    private LabelPart? Label(string value) => pictures.Skin.Screens.Values
        .SelectMany(s => s.Labels.Concat(s.Elements.SelectMany(e => e.Labels))).FirstOrDefault(l => l.Value == value);
}
