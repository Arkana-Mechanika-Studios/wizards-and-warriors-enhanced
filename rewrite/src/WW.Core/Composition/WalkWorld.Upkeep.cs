using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;

namespace WW.Core.Composition;

/// <summary>The walk's composition of the rules its seams ask for: the members' upkeep and the level rules.</summary>
// new: the composition of MemberUpkeep and Levels over the started world (WalkWorld's own file is at its size limit)
public sealed partial class WalkWorld
{
    private MemberUpkeep? _upkeep;

    /// <summary>The turns' seams: the C# fight over the members' and creatures' own.</summary>
    public FightTurnSeams TurnSeams { get; }

    /// <summary>The spell helpers' seams the spells' effects reach the walk through.</summary>
    public WalkSpellEffectSeams SpellSeams { get; private set; } = null!;

    /// <summary>The seams of the party's game minute.</summary>
    public WalkRestSeams RestSeams { get; private set; } = null!;

    /// <summary>The level rules' queries over the walk's creatures (spell levels, spells known, the level reached).</summary>
    public Levels Levels { get; }

    // the members' upkeep (the vampire's boon, fletching, the bare clock, a queued deed's target): the fight's sheet over the NPCs' reach seams; the boons the
    // save holds (RestoreCurrentGame_ reads gPCVampireBoon: the creature's scores already hold it)
    // orig: RestoreCurrentGame_ (segwrite.c)
    private MemberUpkeep UpkeepOf(StartingGame start, Party party)
    {
        var upkeep = new MemberUpkeep(_roster, party, Motion, Deeds.Sheet, Inventory.Kinds, start.Spells, Npcs.ReachSeams);
        foreach (var m in start.Members)
        {
            upkeep.VampireBoon[m.Slot] = m.VampireBoon;
        }
        return upkeep;
    }

    /// <summary>The boon a member's vampirism gives now (<c>gPCVampireBoon</c>): the upkeep's once it ran, else the start's.</summary>
    public int VampireBoon(int member) => _upkeep?.VampireBoon[member] ?? _start.Members.FirstOrDefault(m => m.Slot == member)?.VampireBoon ?? 0;

    // the level rules' queries (spell level, spells known, the level reached) over the walk's creatures
    private Levels LevelRulesOf(StartingGame start) => new(start.Characters, start.SpellPlaces, SpellIndex.Of(start.SpellPlaces), _roster, _random, new LevelQueries());
}
