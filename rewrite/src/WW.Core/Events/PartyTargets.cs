using WW.Core.Creatures;

namespace WW.Core.Events;

/// <summary>What the target choice reads of the party besides the creature table.</summary>
// new: names the globals FindATarget_ reads outside gMonster: gPartyI, gPartyN, the character records' life state, gMarchOrder
public interface IPartyRoster
{
    /// <summary>The party's creature slots in order (<c>gPartyI</c>, <c>gPartyN</c>).</summary>
    IReadOnlyList<int> Slots { get; }

    /// <summary>A member's life state (its character record's word +412): 0 able.</summary>
    int LifeState(int slot);

    /// <summary>A member's place in the march order (<c>gMarchOrder</c>): the further back, the less often it is picked.</summary>
    // orig: _gMarchOrder (d6glob.c)
    int MarchOrder(int slot);
}

/// <summary>Picks a member of the party for a creature to go for: an able one at random, re-rolled while a draw against its place in the march order is above 1.</summary>
// orig: FindATarget_ (genenc.c); as the original behaves; tests: EventAdapters (function tests)
public sealed class PartyTargets(CreatureTable creatures, IPartyRoster party, GameRandom random)
{
    /// <summary>A member, or <paramref name="fallback"/> when none is in use and able.</summary>
    public int FindATarget(int fallback)
    {
        Span<int> able = stackalloc int[6];
        var n = 0;
        foreach (var slot in party.Slots)
        {
            if (creatures[slot].InUse != 0 && party.LifeState(slot) == 0 && !creatures.Shield.Covers(slot))
            {
                able[n++] = slot;
            }
        }
        if (n == 0)
        {
            return fallback;
        }
        int pick;
        do
        {
            pick = able[random.Next(n)];
        }
        while (random.Next(party.MarchOrder(pick)) > 1);
        return pick;
    }
}
