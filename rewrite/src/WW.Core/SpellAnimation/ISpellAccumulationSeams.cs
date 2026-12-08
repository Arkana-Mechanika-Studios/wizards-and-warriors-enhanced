using WW.Core.Fight;

namespace WW.Core.SpellAnimation;

/// <summary>
/// What the spells' accumulation calls and does not own: the fight's dice, tiredness and focus, the spell helpers it ends in, the fight's lines, the NPCs'
/// reaction and the explosions and sounds of the death blasts. Each call stands where the original makes it, with the arguments it passes.
/// </summary>
// new: the boundary of CheckSpellAccum_ and its kin (combat.c)
public interface ISpellAccumulationSeams
{
    /// <summary>A roll of the dice.</summary>
    // orig: DiceRoll_ (deep6.c); C# (Damage.Roll), a seam here
    int Roll(Dice dice);

    /// <summary>A tired party member's dice weaken.</summary>
    // orig: FatigueDice_ (combat.c); C# (Damage.Tire), a seam here
    Dice Tire(int member, Dice dice);

    /// <summary>The caster's focus raises a value.</summary>
    // orig: FocusValue_ (combat.c); C# (SpellRules.Focus), a seam here
    int Focus(int mon, int value);

    /// <summary>The built-up damage lands on its target (from the target's own place).</summary>
    // orig: SpellDamage_ (combat.c); C# (SpellEffects), a seam here
    void SpellDamage(int target, int amount, int caster, int at, int reach, int fullReach, int sound, int resistance);

    /// <summary>An affliction lands for so many milliseconds.</summary>
    // orig: SpellAffli_ (combat.c); C# (SpellEffects), a seam here
    void SpellAffliction(int target, int affliction, int ms, int caster, int at, int reach, int fullReach, int resistance);

    /// <summary>The target is poisoned.</summary>
    // orig: SpellPoison_ (combat.c); C# (SpellEffects), a seam here
    void Poison(int target, int caster, int strength, int resistance);

    /// <summary>The target is turned to stone; true when a line was written.</summary>
    // orig: StoneMonster_ (combat.c); C# (SpellRules.Petrify), a seam here
    bool Petrify(int target, int by, int how);

    /// <summary>The vampire's drain heals it (<c>gVampireHealFlag</c> set around the call); true when a line was written.</summary>
    // orig: HealMonster_ (combat.c), _gVampireHealFlag; C# (SpellRules.Heal), a seam here
    bool VampireHeal(int mon, int amount);

    /// <summary>The line the last helper wrote goes to the fight's log.</summary>
    // orig: NetMsg_COMBMSG_ (network.c) seam: the fight's text
    void SendLine();

    /// <summary>The line that the spell came to nothing on the target goes to the fight's log.</summary>
    // orig: CheckSpellAccum_ (combat.c); its MyName_, sprintf_ and NetMsg_COMBMSG_ calls, seams: the fight's text
    void NothingLine(int target);

    /// <summary>An NPC reacts to the one who cast on it.</summary>
    // orig: SetNPCAct_ (npc.c); C# (KillBookkeeping.NpcReacts), a seam here
    void NpcReacts(int npc, int by, int act, int argument);

    /// <summary>A creature takes a target.</summary>
    // orig: Monster_SetTarget_ (monster.c); C# (CreatureDecisions.SetTarget), a seam here
    void SetTarget(int mon, int target, int flag);

    /// <summary>An explosion of a kind at a place.</summary>
    // orig: SpellEff_CreateExplosion_ (spelleff.c); C# (EffectMaking.Explosion), a seam here
    void Explosion(int kind, Vec3 at);

    /// <summary>A sound is played at a place of the world (and told to the network).</summary>
    /// <param name="sound">The sound's number.</param>
    /// <param name="kind">The sound's type (<c>NetMsg_SFX_Ex_</c>'s second argument: 4, a point).</param>
    /// <param name="at">The point.</param>
    // orig: NetMsg_SFX_Ex_ (network.c)
    void Sound(int sound, int kind, Vec3 at);
}
