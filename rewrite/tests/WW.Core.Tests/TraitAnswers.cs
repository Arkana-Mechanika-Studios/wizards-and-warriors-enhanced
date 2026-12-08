using WW.Core.Characters;

namespace WW.Core.Tests;

/// <summary>An <see cref="ITraitQueries"/> that answers with the given functions; a question without one is not the caller's and fails.</summary>
// new: lets a hand-written seam class keep its own answers for HasTrait_ and OKHasTrait_
internal sealed class TraitAnswers(Func<int, int, bool>? hasTrait = null, Func<int, int, bool>? traitUsable = null) : ITraitQueries
{
    public bool HasTrait(int mon, int trait) => (hasTrait ?? throw new NotSupportedException("harness: HasTrait_ is not this caller's"))(mon, trait);

    public bool TraitUsable(int mon, int trait) => (traitUsable ?? throw new NotSupportedException("harness: OKHasTrait_ is not this caller's"))(mon, trait);
}
