namespace WW.Core.Composition;

/// <summary>A member's own line in the dialog window, and a session's chat to the other players.</summary>
// new: WalkNpcTalk's said lines, apart (the file's size)
public sealed partial class WalkNpcTalk
{
    /// <summary>
    /// A multiplayer session's chat: a member's line said with no NPC to hear it goes to every other player's dialog window (the original's network chat,
    /// sent to everyone: the target -1); null in single play.
    /// </summary>
    // new: the network's half of PCChatMsg_ on one host (WalkWorld.StartSession sets it)
    public Action<int, byte[]>? ChatToOthers { get; set; }

    /// <summary>
    /// A member's own line goes to the dialog window: "name: " in the member's colour (10) with its words' first letters capitals, the text in colour 1,
    /// "..." unless the text ends in a full stop, a question mark or an exclamation mark. Returns the line.
    /// </summary>
    // orig: PCLocalMsg_ (npc.c); as the original behaves: SetDialogStringColor_ 10, MyName_, ": ", SetDialogStringColor_ 1, UpperCaseName_ of that, the text,
    // then DisplayLocalMsg_(line, -1, member, 0, 0, -1, 0, 0)
    public byte[] MemberSpeaks(int member, byte[] text)
    {
        var prefix = new List<byte> { NameColour };
        prefix.AddRange(System.Text.Encoding.Latin1.GetBytes(_name(member)));
        prefix.AddRange(": "u8.ToArray());
        prefix.Add(TextColour);
        var named = prefix.ToArray();
        Capitalise(named);
        byte[] line = [.. named, .. text];
        if (line.Length > 0 && line[^1] is not ((byte)'.' or (byte)'?' or (byte)'!'))
        {
            line = [.. line, .. "..."u8];
        }
        Local.Display(line, NoNpc, member, 0, 0, -1, 0, 0);
        return line;
    }

    private const byte NameColour = 10, TextColour = 1;
}
