using System.Text;
using WW.Core.Screens;
using WW.Core.Text;

namespace WW.Runner.Screens;

/// <summary>
/// The building's dialog window as the frame's texts: each line said is broken as the original breaks it, and the newest four lines are placed at the window's
/// rows, the newest at the bottom. A guildmaster's line carries its name in the speaker's colour, ": ", then the text in the window's colour; the colour bytes
/// count in the width as the original's font measure counts them.
/// </summary>
// orig: GMResponseMsg_ (guild.c), DialogFormatMsg_ (dialog.c), DisplayDialogText_ (dialog.c)
// the line is colour 7, the guildmaster's name and a colon, colour 1, the text; it is broken at the window's width (408) in font 12 (C# DialogLines,
// FontMetrics); the newest four are shown, bottom up
public static class TownDialogLines
{
    // the window's text column and its last row (the world's dialog window's places), a row's height
    private const int Left = 116, Right = 528, Bottom = 428, Height = 14;
    private const char SpeakerColour = '\u0007', TextColour = '\u0001';

    /// <summary>The skin's value of the window's top pulled up over the view (to the 289th row) while the skull is held.</summary>
    // orig: ShopScrollDialog_ (townsmit.c)
    // orig: Deep6GarethTown_ (townhub.c)
    // SetDialogWindow_(1) while the button is held (the tall window, its ten lines), SetDialogWindow_(0) on release; the hub's guide and the buildings
    // drag through it alike
    public const string Expanded = "dialog.expanded";

    /// <summary>The picture of <see cref="Expanded"/>: the top of the tall window.</summary>
    public static readonly IReadOnlyList<Walk.PanelPicture> Top = [new Walk.PanelPicture("back", 0)];

    /// <summary>The window's lines of <paramref name="building"/>, broken with the dialog font (null: a line is not broken).</summary>
    public static List<ScreenElement> Of(TownBuilding building, FontMetrics? font) => Of(building.Talk, building.Dialog, font, 0);

    /// <summary>The window's lines of a guildmaster's <paramref name="talk"/> from the skull's place, as elements of <paramref name="command"/>.</summary>
    public static List<ScreenElement> Of(BuildingTalk talk, DialogDrag dialog, FontMetrics? font, int command) => Of(talk.Name, talk.Lines, dialog, font, command);

    /// <summary>The window's lines of what <paramref name="name"/>'s talk said (<paramref name="said"/>, in order), as elements of <paramref name="command"/>.</summary>
    public static List<ScreenElement> Of(string name, IEnumerable<string> said, DialogDrag dialog, FontMetrics? font, int command)
    {
        var ring = Ring(name, said, font);
        var shown = Enumerable.Range(dialog.FirstLine, dialog.Rows).Select(ring.Text).TakeWhile(t => t.Length > 0).Reverse().ToList();
        var texts = new List<ScreenElement>();
        for (var line = 0; line < shown.Count; line++)
        {
            var top = Bottom - Height * (shown.Count - 1 - line);
            texts.Add(new ScreenElement(command, line, new ScreenArea(Left, top, Right, top + Height), ScreenElementKind.Text, shown[line]));
        }
        return texts;
    }

    /// <summary>
    /// The messages the window's lines come from (and those before them, to fill the rows an HD window frees), oldest first, the colour codes left out:
    /// what an HD window breaks afresh at its own widths (DialogMessages). Drawing only.
    /// </summary>
    // new: DialogLines.Messages over the same ring as Of
    public static IReadOnlyList<string> Messages(BuildingTalk talk, DialogDrag dialog, FontMetrics? font) => Messages(talk.Name, talk.Lines, dialog, font);

    /// <summary><see cref="Messages(BuildingTalk, DialogDrag, FontMetrics?)"/> of what <paramref name="name"/>'s talk said.</summary>
    public static IReadOnlyList<string> Messages(string name, IEnumerable<string> said, DialogDrag dialog, FontMetrics? font) =>
        [.. Ring(name, said, font).Messages(dialog.FirstLine, 2 * dialog.Rows).Select(m => string.Concat(m.Select(p => p.Text)))];

    // every line said (lines), broken into the ring as the original breaks it: a guildmaster's name in the speaker's colour, the text in the window's
    private static DialogLines Ring(string name, IEnumerable<string> lines, FontMetrics? font)
    {
        var ring = new DialogLines((text, start, width) => font?.StrMax(StringTable.CString(text, 0), start, width) ?? DialogLines.CLength(text, start));
        var prefix = name + ": ";
        foreach (var line in lines)
        {
            var said = line.StartsWith(prefix, StringComparison.Ordinal) ? $"{SpeakerColour}{prefix}{TextColour}{line[prefix.Length..]}" : line;
            var bytes = Encoding.Latin1.GetBytes(said + "\0");
            for (var at = 0; (at = ring.Format(bytes, at)) != 0;)
            {
            }
        }
        return ring;
    }
}
