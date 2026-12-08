using WW.Core.Walking;

namespace WW.Core.Creatures;

/// <summary>Each party member's place in its marching row: how many living, able members of the same row come before it in the party's order.</summary>
// orig: GetPartyMarchOrder_, PCMarchOrder_ (monster.c); _gMarchOrder; as the original behaves; tests: WW.FunctionTests AiAdaptersC
public sealed class MarchOrder(CreatureTable creatures, TargetFacts facts)
{
    /// <summary>Every member's place is worked out again, into <see cref="TargetFacts.MarchingPlace"/> (by creature slot; 0 for a slot not in the party).</summary>
    /// <param name="party">The party's members in order (<c>gPartyI</c>, <c>gPartyN</c>).</param>
    // orig: GetPartyMarchOrder_ (monster.c); as the original behaves: the table cleared, then each member in order
    public void Update(IReadOnlyList<int> party)
    {
        Array.Clear(facts.MarchingPlace);
        foreach (var member in party)
        {
            facts.MarchingPlace[member] = PlaceOf(member, party);
        }
    }

    /// <summary>The number of members before this one in the party's order who are in play, alive and in its row (<c>Group</c>).</summary>
    // orig: PCMarchOrder_ (monster.c); as the original behaves
    public int PlaceOf(int member, IReadOnlyList<int> party)
    {
        var row = creatures[member].Group;
        var place = 0;
        foreach (var other in party)
        {
            if (other == member)
            {
                break;
            }
            var c = creatures[other];
            if (c.InUse != 0 && c.DeathState == 0 && c.Group == row)
            {
                place++;
            }
        }
        return place;
    }
}
