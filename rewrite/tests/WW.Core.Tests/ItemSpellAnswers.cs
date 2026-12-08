using WW.Core.Items;

namespace WW.Core.Tests;

/// <summary>An <see cref="IItemSpellIndex"/> that answers with the given function: a hand-written seam class keeps its own answer for ItemSpell_.</summary>
// new: lets a hand-written seam class keep its own answers for ItemSpell_
internal sealed class ItemSpellAnswers(Func<int, int> itemSpell) : IItemSpellIndex
{
    public int ItemSpell(int id) => itemSpell(id);
}
