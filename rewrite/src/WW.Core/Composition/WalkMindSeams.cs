using WW.Core.Scripts;

namespace WW.Core.Composition;

/// <summary>The mind read's lines, to the walk's dialog window.</summary>
// new: IMindReadSeams for the walk
public sealed class WalkMindSeams(Func<WalkMessages?> messages) : IMindReadSeams
{
    /// <inheritdoc/>
    // orig: PCMindMsg_ (npc.c)
    // the NPC's name in colour 8, then the thought in the combatstr 155 format, as a line of the dialog window
    public void Thought(int caster, int npc, byte[] text) =>
        messages()?.Send([messages()!.Say.Thought(npc, System.Text.Encoding.Latin1.GetString(text, 0, WW.Core.Text.DialogLines.CLength(text, 0)))]);

    /// <inheritdoc/>
    // orig: NpcMindRead_ (npc.c); combatstr 193 (The spell fails!)
    public void NoThought() => messages()?.Send([messages()!.Say.NoThought()]);
}
