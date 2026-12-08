namespace WW.Core.Composition;

/// <summary>The game's texts for the walk's messages: the string table, the numbered messages, the dialog font's widths, and the names a line uses.</summary>
/// <param name="Strings">D6STRING.DAT.</param>
/// <param name="Messages">TEXTPAK.000.</param>
/// <param name="DialogFont">The dialog window's font's widths (D6FNT57.FNT).</param>
/// <param name="MemberNames">Each member's name by slot (the character record's name, pc +8).</param>
/// <param name="TemplateNames">A creature template's name by its record number (the template's first bytes, which <c>gMonster[n]</c> points at).</param>
/// <param name="KindNames">An item kind's name by kind (<c>Item[k]</c> +0; a natural weapon's attack phrase).</param>
/// <param name="KindUnknownNames">An item kind's name as a member sees an unknown one (<c>Item[k]</c> +0x16).</param>
// new: what the walk's message rules read, gathered at the start
// orig: LoadStrings_ (d6string.c), InitTextMessages_ (textmsg.c), LoadFonts_ (deep6.c)
public sealed record StartingTexts(Text.StringTable Strings, Text.TextPak Messages, Text.FontMetrics DialogFont, IReadOnlyList<string> MemberNames,
    IReadOnlyDictionary<int, string> TemplateNames, IReadOnlyList<string> KindNames, IReadOnlyList<string> KindUnknownNames)
{
    /// <summary>The panel's small font (<c>gFont[8]</c>, D6FNT47.FNT): the dialog window's answer lines are as wide as their text in it; null when not read.</summary>
    public Text.FontMetrics? PanelFont { get; init; }

    /// <summary>The spell book's school mask (SPELLMASK.BMP); null when not read.</summary>
    public Screens.IndexedPicture? SpellMask { get; init; }

    /// <summary>The bold panel font (<c>gFont[11]</c>, D6FNT53.FNT): the talk's keyword not yet picked is as wide as its text in it; null when not read.</summary>
    public Text.FontMetrics? NewWordFont { get; init; }

    /// <summary>The members' own lines (pctalk/TALKPAK.nnn) by the file's number, the record's word at +0x1A; empty where not read.</summary>
    // orig: LoadPCTalkMessages_ (pctalk.c); "pctalk/TALKPAK.%03d" of pc +0x1A, the TEXTPAK layout
    public IReadOnlyDictionary<int, Text.TextPak> TalkPaks { get; init; } = new Dictionary<int, Text.TextPak>();
}
