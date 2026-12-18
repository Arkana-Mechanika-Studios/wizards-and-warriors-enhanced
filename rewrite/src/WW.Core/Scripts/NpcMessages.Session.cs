using WW.Core.Characters;

namespace WW.Core.Scripts;

// new: a session's talk kept with its talker (D48 of the project's design notes, v19b). No original counterpart: the original's NpcMsgTerminate_
// resumed a line for the member it was said to on that member's machine, else for that machine's first member linked to the NPC, and the controller took
// the first machine to finish the line, so a listener's machine could take the talk from its talker (the next lines and the question then went to the
// listener). Single play's members are all this machine's: nothing changes there.
public sealed partial class NpcMessages
{
    // Each listener has a copy. Cancel the continuation before a replacement can inherit the talker's slot.
    internal void ForgetMember(int member)
    {
        var speakers = Queue.Where(m => m.Member == member && m.Npc != Nobody).Select(m => m.Npc).Distinct().ToArray();
        foreach (var speaker in speakers)
        {
            Purge(speaker, member);
        }
        // Purge leaves the current line for the dialog window to finish. It may still be waiting
        // behind another message, in which case StartDialog must not lock a new reply.
        if (Speaking && Queue.Count > 0 && Queue[0] is { } current && current.Npc != Nobody && current.Member == member)
        {
            current.Answers = 0;
            current.Member = Nobody;
        }
    }

    // the member the line was said to keeps the talk: it is in the party and linked to the speaker
    private bool TalkerStays(Physics.Creature speaker, int member) =>
        member is >= 0 and < Party.Size && npc.PartyOrder.Contains(member) && speaker.NpcGreeted[member] != 0;
}
