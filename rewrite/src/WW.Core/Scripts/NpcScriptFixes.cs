namespace WW.Core.Scripts;

/// <summary>The NPC scripts' fixes of switches (patched copies of D6NPC scripts' code; the game's files are not changed).</summary>
// new: a script patch of switch 8.4; tests: NpcScriptFixesTests
public static class NpcScriptFixes
{
    // Medkawa (NPC 67): the ends of his three approach talks (0x0196, 0x01A8, 0x01C5) jump back to his walk among nav points 229, 241 and 224 (0x0062);
    // with switch 8.4 on they jump to his END (0x038A) instead, so he stands while the party is near. His "all gone" handler (0x0375, ONACT 11) still starts
    // the walk again when the party leaves; the flight after the evil name (0x02BC) is kept
    private const int Medkawa = 67;
    private static ReadOnlySpan<int> MedkawaTalkEnds => [0x0196, 0x01A8, 0x01C5];
    private const short MedkawaWalk = 0x0062;
    private const byte MedkawaEnd = 0x8A, MedkawaEndHigh = 0x03;
    private const byte JumpOp = 7;

    // BUG: switch 8.4 (Fixed): after his talk Medkawa walks off at once, while his lines are still being said, and goes on walking for ever (register 8.4)
    /// <summary>The script an NPC runs under <paramref name="rules"/>: the file's, or a patched copy of it.</summary>
    public static DialogueScript For(int npc, DialogueScript script, RuleSets.GameRules rules)
    {
        if (npc != Medkawa || !rules.IsOn(RuleSets.RuleSwitches.MedkawaStaysAfterTalk))
        {
            return script;
        }
        var code = (byte[])script.Code.Clone();
        foreach (var at in MedkawaTalkEnds)
        {
            if (!JumpsTo(code, at, MedkawaWalk))
            {
                return script;
            }
            (code[at + 1], code[at + 2]) = (MedkawaEnd, MedkawaEndHigh);       // the jump's target word, 0x038A little-endian
        }
        return script with { Code = code };
    }

    // a JUMP at a place to a target (the shipped script's bytes; another script is left as it is)
    private static bool JumpsTo(byte[] code, int at, short target)
    {
        if (at + 3 > code.Length || code[at] != JumpOp)
        {
            return false;
        }
        var cursor = new ScriptCursor { Code = code, Pc = at + 1 };
        return cursor.Word() == target;
    }
}
