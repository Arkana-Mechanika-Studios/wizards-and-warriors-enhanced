namespace WW.Core.Composition;

// new: WalkWorld's members' own lines: a numbered line of the member's talk file into the dialog window
public sealed partial class WalkWorld
{
    // a creature's name as the lines write it
    // orig: MyName_ (combat.c); C# (WalkMessages' text)
    private string MyName(int creature) => Messages?.Text.MyName(creature) ?? "";

    /// <summary>
    /// A member says line <paramref name="line"/> of its talk file (pctalk/TALKPAK.nnn by its record's word at +0x1A); with a <paramref name="text"/>, the
    /// line's first '$' becomes it (none: it is added at the end). The line goes to the dialog window as the member's (text only: no sound).
    /// </summary>
    // orig: NetMsg_PCTALK_, ProcMsgPCTALK_ (network.c); single play calls PCTalkX_ with a text, PCTalk_ without
    // orig: PCTalk_, PCTalkX_, GetPCTalkMsg_ (pctalk.c); then PCLocalMsg_'s C# (WalkNpcTalk.MemberSpeaks)
    // C: a line missing from the file stops the original (D6Err_ "PCTalkMsg# NOT FOUND"); here nothing is said
    public void MemberTalk(int member, int line, string text = "")
    {
        if (Inventory.Members[member] is not { } pc || _start.Texts?.TalkPaks.GetValueOrDefault(pc.Race) is not { } pak || pak.IndexOf(line) < 0)
        {
            return;
        }
        var said = pak.Message(line);
        if (text.Length > 0)
        {
            var dollar = said.IndexOf('$');
            said = dollar < 0 ? said + text : said[..dollar] + text + said[(dollar + 1)..];
        }
        Npcs.MemberSpeaks(member, System.Text.Encoding.Latin1.GetBytes(said));
    }
}
