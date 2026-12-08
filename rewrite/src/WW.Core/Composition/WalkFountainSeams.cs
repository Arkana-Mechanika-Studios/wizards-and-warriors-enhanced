using WW.Core.Characters;
using WW.Core.Events;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to a fountain's effect (<see cref="FountainRules"/>): each callee is answered by its C# (the dice, the members' traits, the afflictions,
/// the poison, the hold, the arrows' fall, the line). Single play tells no one of the member's record.
/// </summary>
// new: the composition of IFountainSeams over the walk
// orig: FountainEffect_ (fountain.c); its callees, where the walk answers them
public sealed class WalkFountainSeams(WalkWorld walk, Creatures.CreatureDecisions decisions) : IFountainSeams
{
    /// <inheritdoc/>
    // orig: DamageDice_ (combat.c); C# (Damage.Roll)
    public int Dice(int count, int sides, int bonus) => walk.Fight.Damage.Roll(new Fight.Dice(count, sides, bonus));

    /// <inheritdoc/>
    public ITraitQueries Traits => walk.Deeds.Sheet;

    /// <inheritdoc/>
    // orig: SetAffli_ (combat.c); C# (CreatureDecisions.SetAffliction)
    public void SetAffliction(int mon, int kind, int value) => decisions.SetAffliction(mon, kind, value);

    /// <inheritdoc/>
    // orig: PoisonMonster_ (combat.c); C# (SpecialAttacks.Poison)
    public bool Poison(int mon, int by, int power, int time) => walk.Fight.Specials.Poison(mon, by, power, time);

    /// <inheritdoc/>
    // orig: SetAffliAcc_ (combat.c); C# (SpellAccumulation.AddAffliction)
    public void AddAffliction(int mon, int kind, int amount) => walk.Effects.Accumulation.AddAffliction(mon, kind, amount);

    /// <inheritdoc/>
    // orig: MonsterDisable_ (combat.c); C# (SpellRules.Disable)
    public void Disable(int mon, int milliseconds) => walk.Deeds.Spells.Disable(mon, milliseconds);

    /// <inheritdoc/>
    /// <remarks>Single play tells no one; the panels are drawn from the records.</remarks>
    public void TellMember(int member)
    {
    }

    /// <inheritdoc/>
    // orig: DropArrowAttachments_ (treasure.c); C# (WorldItems.DropArrows)
    public void DropArrows(int mon) => walk.Items.World.DropArrows(mon);

    /// <inheritdoc/>
    // orig: CombatMessage_ (combat.c); the line to the dialog window (its colour and time: the window's)
    public void Message(int member, int line) => walk.Messages?.Spoke(member, line);
}
