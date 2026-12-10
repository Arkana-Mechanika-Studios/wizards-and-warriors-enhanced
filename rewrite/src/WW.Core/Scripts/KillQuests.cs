using WW.Core.Characters;
using WW.Core.Events;

namespace WW.Core.Scripts;

/// <summary>
/// The guilds' kill quests: per quest creature kind, the member's quest flag (0 not taken, 1 begun, 2 its creature killed with the member there, 3 lost) and
/// the world state its death sets (spoke * 256 + n). With switch 8.5 on (Fixed) a quest whose creature is already dead is offered as if it lived, and a
/// member who holds it is paid as if it had been there at the kill.
/// </summary>
// orig: QuestKillTest_ (combat.c); its second switch, in the C's case order (the table KillBookkeeping reads)
// tests: KillQuestTests
public static class KillQuests
{
    private const byte Begun = 1, Killed = 2;

    /// <summary>The quest creatures: kind, the member's quest flag, the world state set at its death.</summary>
    public static IReadOnlyList<(short Kind, int Flag, int State)> All { get; } =
    [
        (134, 35, 3 * 256 + 200), (139, 43, 11 * 256 + 200), (149, 40, 3 * 256 + 201), (353, 60, 0 * 256 + 200), (354, 61, 0 * 256 + 201),
        (355, 62, 0 * 256 + 202), (356, 63, 3 * 256 + 202), (357, 64, 4 * 256 + 200), (23, 65, 2 * 256 + 200), (358, 67, 7 * 256 + 200),
        (282, 66, 3 * 256 + 203), (359, 68, 10 * 256 + 200), (145, 69, 11 * 256 + 201), (360, 70, 11 * 256 + 202), (361, 71, 8 * 256 + 200),
        (362, 72, 11 * 256 + 203),
    ];

    // the five quests whose guild tests the level's own mark of the creature's death, not the kill's state: a special of the level (D6SPECnn, "all objects
    // dead" on the creature's object) sets it, and a trigger watching it shows the death's text: q35 the Werewolf (level 3 S4, 3,42, text 3200), q40
    // Doshi-Gin (level 3 S3, 3,41, text 3100), q43 Bloodbeard (level 11 S1, 11,35, text 11190), q65 Xydusa (level 2 S2, 2,165, text 2110), q69 the Hydra
    // (level 11 S3, 11,53); the guilds 8, 10, 13, 9 and 15 read them (GMDATA: WState(3, 42) and so on)
    private static readonly IReadOnlyDictionary<int, int> DeathMarks = new Dictionary<int, int>
    {
        [35] = 3 * 256 + 42, [40] = 3 * 256 + 41, [43] = 11 * 256 + 35, [65] = 2 * 256 + 165, [69] = 11 * 256 + 53,
    };

    // the world states that say a quest's creature is dead: the kill's own, and the level's mark where its guild reads that
    private static IEnumerable<int> DeathStates(int flag, int state) => DeathMarks.TryGetValue(flag, out var mark) ? [state, mark] : [state];

    /// <summary>The quest of a creature kind, or null.</summary>
    public static (int Flag, int State)? OfKind(short kind) => All.FirstOrDefault(q => q.Kind == kind) is { Kind: > 0 } q ? (q.Flag, q.State) : null;

    // BUG: switch 8.5 (Fixed): a guild tests a kill quest's state (WSTATE) before it offers the quest, so a creature killed before the quest was taken made
    // the quest impossible (repro-1.md, the kill quests: GMs 1, 3, 4, 6, 8, 10, 13, 17, 18). While the member talked to has not taken the quest (flag 0) its
    // state reads 0, so the quest is offered; the catch-up below then pays it. Five guilds read the level's death mark instead (DeathMarks): the same holds
    /// <summary>The value a guild's script reads for world state <paramref name="index"/>, the member talked to holding <paramref name="flags"/>.</summary>
    public static int StateRead(int index, int value, byte[] flags, RuleSets.GameRules rules) =>
        value != 0 && rules.IsOn(RuleSets.RuleSwitches.KillQuestsPayLate) && All.Any(q => DeathStates(q.Flag, q.State).Contains(index) && flags[q.Flag] == 0) ? 0 : value;

    // BUG: switch 8.5 (Fixed): QuestKillTest_ moves only the flags of the members in the party at the kill from begun to killed; a member away kept 1, and
    // its guild then marked the quest lost (SETQFLAG 3) with no reward. A member who holds a quest whose creature is dead is moved to killed
    /// <summary>Each begun kill quest of <paramref name="member"/> whose creature is dead (its state set) counts as killed with the member there.</summary>
    public static void CatchUp(PartyMember member, WorldStates states, RuleSets.GameRules rules)
    {
        if (!rules.IsOn(RuleSets.RuleSwitches.KillQuestsPayLate))
        {
            return;
        }
        foreach (var (_, flag, state) in All)
        {
            if (member.QuestFlags[flag] == Begun && DeathStates(flag, state).Any(d => states.All[d] != 0))
            {
                member.QuestFlags[flag] = Killed;
            }
        }
    }
}
