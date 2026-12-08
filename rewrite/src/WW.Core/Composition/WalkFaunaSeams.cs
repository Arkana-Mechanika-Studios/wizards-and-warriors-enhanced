using WW.Core.Encounters;

namespace WW.Core.Composition;

/// <summary>The walk's answers to the fauna's step (<see cref="Fauna"/>): a creature's slot is cleared by the creatures' clearing (the spawn's seams are the encounters').</summary>
// new: the composition of IFaunaSeams over the walk
public sealed class WalkFaunaSeams(WW.Core.Creatures.CreatureClearing clearing) : IFaunaSeams
{
    /// <inheritdoc/>
    // orig: MonsterClear_ (monster.c); C# (CreatureClearing)
    public void Clear(int mon) => clearing.Clear(mon);
}
