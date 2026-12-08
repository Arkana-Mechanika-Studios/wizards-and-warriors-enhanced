using WW.Core.Items;

namespace WW.Core.Composition;

/// <summary>No item casts a spell (-1): the answer where a walk's seams have no spell table to ask.</summary>
// new: the default until the walk wires the real index (Deeds.Spells, set by WalkWorld); no spell (combat.c).
public sealed class NoItemSpells : IItemSpellIndex
{
    /// <summary>The one instance.</summary>
    public static NoItemSpells Instance { get; } = new();

    private NoItemSpells()
    {
    }

    /// <inheritdoc/>
    public int ItemSpell(int id) => -1;
}
