using WW.Core.Characters;

namespace WW.Core.Composition;

/// <summary>No member has a trait: the answer of the trade seams before the character sheet is set.</summary>
// new: the null object of the trade seams' trait queries until the walk sets the character sheet (WalkWorld's composition does at once)
public sealed class NoTraits : ITraitQueries
{
    /// <summary>The one instance.</summary>
    public static NoTraits Instance { get; } = new();

    private NoTraits()
    {
    }

    /// <inheritdoc/>
    public bool HasTrait(int mon, int trait) => false;

    /// <inheritdoc/>
    public bool TraitUsable(int mon, int trait) => false;
}
