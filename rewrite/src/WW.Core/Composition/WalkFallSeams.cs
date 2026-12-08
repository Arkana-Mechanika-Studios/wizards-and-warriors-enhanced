using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.PartyMovement;

namespace WW.Core.Composition;

/// <summary>The walk's answers to a fall's damage (<see cref="FallDamage"/>): the dice, the member's trait and skill, and the damage are the C#'s; the lines are the game's.</summary>
// new: the composition of IFallSeams over the walk
public sealed class WalkFallSeams(Damage damage, CharacterSheet sheet, Func<int, PartyMember> members, int spoke, WalkMessages? messages = null) : IFallSeams
{
    /// <inheritdoc/>
    public int SpokeNumber => spoke;

    /// <inheritdoc/>
    // orig: DamageDice_ (combat.c); C# (Damage.Roll)
    public int Dice(int count, int sides, int bonus) => damage.Roll(new Dice(count, sides, bonus));

    /// <inheritdoc/>
    public ITraitQueries Traits => sheet;

    /// <inheritdoc/>
    // orig: SkillLevel_ (pcskill.c); C# (PartyMember.SkillLevel)
    public int SkillLevel(int member, int skill) => members(member).SkillLevel((Skill)skill);

    /// <inheritdoc/>
    // orig: DamageMonster_ (combat.c); C# (Damage.Hurt), with no attacker, sound or kind
    public bool Hurt(int member, int amount) => damage.Hurt(member, amount, -1, -1, -1) != 0;

    /// <inheritdoc/>
    // orig: FallDamage_ (combat.c): combatstr 9 with the member's name and the amount, CombatMessage_; then the line
    // DamageMonster_ wrote in the caller's buffer (a death's), CombatMessage_ again
    public void Told(int member, int amount)
    {
        if (messages is null)
        {
            return;
        }
        messages.Send(damage.MadeLine ? [messages.Say.Fall(member, amount), messages.Text.DamageLine(member)] : [messages.Say.Fall(member, amount)]);
    }
}
