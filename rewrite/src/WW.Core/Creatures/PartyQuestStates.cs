using WW.Core.Characters;
using WW.Core.Events;

namespace WW.Core.Creatures;

/// <summary>Which of the two searches a quest's world state waits on.</summary>
// new: the three ways a quest state waits on the world
public enum QuestSearch
{
    /// <summary>No search: the member's quest byte alone sets the state.</summary>
    None,

    /// <summary>The state is set only when no item of the kind exists (<c>WorldItemExists_</c>).</summary>
    Item,

    /// <summary>The state is set only when no creature of the kind exists (<c>WorldMonsterExists_</c>).</summary>
    Monster,
}

/// <summary>What setting the quest states asks of the world's items and creatures.</summary>
// new: the boundary of PartyQuestStates; each member names the original's call it stands for
public interface IQuestSeams
{
    /// <summary>Whether an item of a kind exists in the party's packs or among the level's objects.</summary>
    // orig: WorldItemExists_ (monster.c): C# (WorldItems.Exists)
    bool ItemExists(int kind);

    /// <summary>Whether a creature of a kind is in play.</summary>
    // orig: WorldMonsterExists_ (monster.c): C# (CreatureExit.Exists)
    bool MonsterExists(int kind);
}

/// <summary>
/// The world states the quests of the members in play begin: a member whose quest byte is 1 (begun) sets the level's state that tells its quest's creature or item is
/// to be kept, unless the creature or item is already gone from the world.
/// </summary>
// orig: PCEntry_QuestInit_ (monster.c); as the original behaves (the jump table of the spoke number); tests: WW.FunctionTests Logic1AdaptersB
public sealed class PartyQuestStates(CreatureTable table, IReadOnlyList<PartyMember?> party, WorldStates states, IQuestSeams seams)
{
    private const byte Begun = 1;

    // a quest byte of the member, what to look for, the kind searched, the world state set: by spoke (the spokes with none are left out)
    private static readonly IReadOnlyDictionary<int, (int Flag, QuestSearch Search, int Kind, int State)[]> Rules = new Dictionary<int, (int, QuestSearch, int, int)[]>
    {
        [0] = [(0x01, QuestSearch.Item, 0xF6, 0x19), (0x3C, QuestSearch.Monster, 0x161, 0x32), (0x3D, QuestSearch.Monster, 0x162, 0x33), (0x3E, QuestSearch.Monster, 0x163, 0x34)],
        [1] = [(0x1C, QuestSearch.Item, 0xFC, 0x64), (0x49, QuestSearch.Item, 0x353, 0x65)],
        [2] = [(0x02, QuestSearch.Item, 0xF7, 0x3E)],
        [3] = [(0x04, QuestSearch.Monster, 0x113, 0x28), (0x0B, QuestSearch.None, 0, 0x27), (0x0F, QuestSearch.None, 0, 0x2E), (0x3F, QuestSearch.Monster, 0x164, 0x3C)],
        [4] = [(0x40, QuestSearch.Monster, 0x165, 0x69)],
        [7] = [(0x43, QuestSearch.Monster, 0x166, 0x1E)],
        [8] = [(0x47, QuestSearch.Monster, 0x169, 0x64)],
        [10] = [(0x44, QuestSearch.Monster, 0x167, 0x50)],
        [11] = [(0x46, QuestSearch.Monster, 0x168, 0x33), (0x48, QuestSearch.Monster, 0x16A, 0x34)],
    };

    /// <summary>Sets the states for each member of the party in play, in the party's order; a network game's follower sets none.</summary>
    /// <param name="members">The party's slots (<c>gPartyI</c>, <c>gPartyN</c> of them).</param>
    /// <param name="multiPlayer"><c>gMultiPlayer</c>.</param>
    /// <param name="controller"><c>gController</c>.</param>
    // orig: PCEntry_QuestInit_ (monster.c); as the original behaves
    public void Set(IReadOnlyList<int> members, bool multiPlayer, bool controller)
    {
        if (multiPlayer && !controller || !Rules.TryGetValue(states.Spoke, out var rules))
        {
            return;
        }
        foreach (var m in members.Where(m => table[m].InUse != 0))
        {
            foreach (var (flag, search, kind, state) in rules)
            {
                if (party[m]!.QuestFlags[flag] == Begun && Gone(search, kind))
                {
                    states[state] = 1;
                }
            }
        }
    }

    private bool Gone(QuestSearch search, int kind) => search switch
    {
        QuestSearch.Item => !seams.ItemExists(kind),
        QuestSearch.Monster => !seams.MonsterExists(kind),
        _ => true,
    };
}
