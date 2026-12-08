namespace WW.Runner.Screens;

/// <summary>
/// The dialog colours, and the speakers' names' colours as values (<c>speaker:NAME</c> -> RRGGBB): the original writes a speaker's name in a colour of
/// its own (a control byte before it) and the text after ": " in colour 1. The world's window lines carry their own colours (WalkOverlay.LineParts); a
/// skin colours a text's "NAME: " by these values where it has none (a building's talk, the talk's input line). Drawing only.
/// </summary>
// orig: SetDialogStringColor_ (dialog.c), Font_CreateDialogColorPals_ (font.c)
// the colours dialogcolor 7 (a guildmaster, GMResponseMsg_) and 10 (a party member, GMPCReplyMsg_)
public static class DialogSpeakers
{
    /// <summary>The values' prefix; the name follows it.</summary>
    public const string Prefix = "speaker:";

    /// <summary>The colours (dialogcolor 7 and 10 as RGB).</summary>
    public const string Keeper = "C29E48", Member = "6C9EC2";

    /// <summary>The dialog colours 1 to 13 as RGB (index 0 unused): the font palettes' rows the window's colour codes choose.</summary>
    // orig: _dialogcolor (font.c), Font_CreateDialogColorPals_ (font.c): colour c is dialogcolor[3c .. 3c + 2]
    public static IReadOnlyList<string> Colours { get; } =
        ["CDD3D4", "E0FCFF", "B59E63", "D83320", "2E7ACC", "45C732", "C7CC2D", "C29E48", "35C3BC", "CC2B81", "6C9EC2", "9A7B63", "959898", "515151"];

    /// <summary>Adds the speakers: the party's members and a building's keeper.</summary>
    public static void Add(IDictionary<string, string> texts, IEnumerable<string> members, string? keeper = null)
    {
        foreach (var name in members.Where(n => n.Length > 0))
        {
            texts[Prefix + name] = Member;
        }
        if (keeper is { Length: > 0 })
        {
            texts[Prefix + keeper] = Keeper;
        }
    }
}
