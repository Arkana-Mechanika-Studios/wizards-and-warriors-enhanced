using WW.Core.Creatures;

namespace WW.Core.Scripts;

/// <summary>What reading an NPC's mind calls out to: the line it gives.</summary>
// orig: NpcMindRead_ (npc.c); its callees
public interface IMindReadSeams
{
    /// <summary>One of the NPC's thoughts is told to the caster: its string, as the record keeps it.</summary>
    // orig: PCMindMsg_ (npc.c) seam: the line (the NPC's name, the combatstr format at +0x26C, then DisplayLocalMsg_)
    void Thought(int caster, int npc, byte[] text);

    /// <summary>The NPC has no thoughts: the line that says so.</summary>
    // orig: CombatMessage_ (combat.c) seam (eax 0, the combatstr string at +0x304, 1,000 ms, colour 15)
    void NoThought();
}

/// <summary>A spell reads an NPC's mind: one of the strings of its record's third block (+0xB8), picked by a draw, is told; an NPC with none says nothing is there.</summary>
// orig: NpcMindRead_ (npc.c); as the original behaves (eax the caster, edx the target)
public sealed class MindReading(CreatureTable table, GameRandom random, IMindReadSeams seams)
{
    /// <summary>Caster <paramref name="caster"/> reads the mind of creature <paramref name="target"/>, if it is in use and an NPC.</summary>
    // C: the count is the block's first dword, the draw Random_(count), the string at the block plus the offset after it
    public void Read(int caster, int target)
    {
        var c = table[target];
        if (c.InUse == 0 || c.Mind is not { } mind)
        {
            return;
        }
        var thoughts = mind.Script.Keywords;
        if (thoughts.Count > 0)
        {
            seams.Thought(caster, target, thoughts[random.Next(thoughts.Count)]);
            return;
        }
        seams.NoThought();
    }
}
