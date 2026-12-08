using WW.Core.Creatures;
using WW.Core.Items;

namespace WW.Core.Composition;

/// <summary>The quest states' searches over the walk's items and creatures.</summary>
// new: the walk's answer to IQuestSeams
public sealed class WalkQuestSeams(WorldItems items, CreatureTable creatures) : IQuestSeams
{
    /// <inheritdoc/>
    public bool ItemExists(int kind) => items.Exists(kind);

    /// <inheritdoc/>
    public bool MonsterExists(int kind) => CreatureExit.Exists(creatures, kind);
}
