using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.World;

namespace WW.Core.Composition;

// new: WalkWorld's magic fountains: the start's table copied, a member's drink at one it reached, and the fountains' minute in the party's rest
public sealed partial class WalkWorld
{
    /// <summary>The party's rest clock (<c>gRestTime</c>, <c>gRestMinute</c>, <c>manaAccum</c>): 0 at the start.</summary>
    // orig: _gRestTime, _gRestMinute (d6spoke.c), _manaAccum (d6glob.c)
    public RestState Rest { get; } = new();

    /// <summary>The six members’ current torch lights.</summary>
    public TorchLights Torches { get; }

    private PartyRest StartRest(StartingGame start, Party party)
    {
        // the party's game minute (RestUp_), over the NPCs' memory bits and the members' sheets
        var restSeams = RestSeams = new WalkRestSeams(() => Fight.Damage, Inventory, Torches, () => ItemUse, () => Simulation.Clock.Seconds) { Messages = Messages };
        var rest = new PartyRest(_roster, party, Deeds.Sheet, Npcs.Npc.MindBits, _random, Rest, Motion.PanelDirty, restSeams);
        MakeFountains(start, _decisions, restSeams);
        return rest;
    }

    private const byte FountainPropFlag = 0x80;

    /// <summary>The magic fountains (<c>gFountain</c>): the start's, copied, so their timers are this world's.</summary>
    public IReadOnlyList<Fountain> Fountains { get; private set; } = [];

    /// <summary>A member's drink at a fountain and the fountains' minute.</summary>
    public FountainDrinking? FountainDrink { get; private set; }

    // the fountains over the walk: the effect's rules (FountainRules, WalkFountainSeams), the drink found by the object's tag and its prop's flag, the minute in
    // the party's rest (RestUp_ calls FountainUpdate_)
    private void MakeFountains(StartingGame start, CreatureDecisions decisions, WalkRestSeams rest)
    {
        Fountains = [.. start.Fountains.Select(StartCopy.Deep)];
        var rules = new FountainRules(_roster, Inventory.Members, Fountains, Motion.PanelDirty, _random, new WalkFountainSeams(this, decisions));
        var drink = FountainDrink = new FountainDrinking(_roster, Fountains, rules, id => (uint)(Events?.World.Ids.TagOrNone(id) ?? 0),
            tag => start.Props.TryGetValue(new ObjectRef(tag).Index, out var p) && (p.Kind2 & FountainPropFlag) != 0);
        rest.FountainMinute = () => drink.Minute(!_net.MultiPlayer || _net.Controller);
    }

    // a member's drink asked by its order (ProcMsgFOUNTAIN_ in single play): the panel drawn again, the drink, then its acknowledgement's panel clear
    // orig: NetMsg_FOUNTAIN_, ProcMsgFOUNTAIN_, ProcMsgFOUNTAINACK_ (network.c); the creature's fields the messages carry come back unchanged
    private void DrinkAtFountain(int member, uint target)
    {
        Motion.PanelDirty[member] = true;
        FountainDrink?.Drink(member, target);
        Controls.PanelClear = 1;
    }
}
