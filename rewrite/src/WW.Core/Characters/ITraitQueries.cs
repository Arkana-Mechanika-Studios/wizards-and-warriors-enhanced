namespace WW.Core.Characters;

/// <summary>
/// The character sheet's trait tests: one service for every rule that asks whether a member has a trait; a rule's seam interface hands it out as its
/// <c>Traits</c>. The walk's is <see cref="CharacterSheet"/>.
/// </summary>
// new: one face of HasTrait_ and OKHasTrait_ (pcskill.c), in place of the per-caller seams that forwarded to them
public interface ITraitQueries
{
    /// <summary>Whether the creature in a slot is a member in play with the trait, whatever its state.</summary>
    // orig: HasTrait_ (pcskill.c)
    bool HasTrait(int mon, int trait);

    /// <summary>Whether the creature in a slot is a member in play, not dying or dead, with the trait.</summary>
    // orig: OKHasTrait_ (pcskill.c)
    bool TraitUsable(int mon, int trait);
}
