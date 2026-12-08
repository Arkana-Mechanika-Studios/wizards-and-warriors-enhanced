using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Sound;
using WW.Core.SpellAnimation;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to the spells' accumulation: the dice, focus, damage, afflictions, poison, stone, the vampire's heal, the NPC's reaction
/// and the target are the fight's C#, an explosion is the effects'. The lines go to the dialog window; the sound is a labelled stand-in.
/// </summary>
// new: the composition of ISpellAccumulationSeams over the walk's fight; each call cites the C# it reaches
public sealed class WalkAccumulationSeams(ObjectWorld world, Fight.Fight fight, Func<FightDeeds> deeds, CreatureDecisions decisions, Func<WalkEffects> effects, WorldSounds worldSounds, WalkMessages? messages, CreatureTable table)
    : ISpellAccumulationSeams
{
    // the line the last helper wrote (the original's line buffer the helper fills and SendLine sends)
    private string[] _line = [];

    // the spells' helpers take their place as a creature's collision base (as PortedSpellEffects reads it)
    private Vec3 Place(int at) => world.CreatureObjects[at].CollisionBase;

    // the fight's deeds are built with the spells' helpers in the walk
    private SpellEffects Helpers => deeds().Effects;

    /// <inheritdoc/>
    // orig: DiceRoll_ (deep6.c); C# (Damage.Roll)
    public int Roll(Dice dice) => fight.Damage.Roll(dice);

    /// <inheritdoc/>
    // orig: FatigueDice_ (combat.c); C# (Damage.Tire)
    public Dice Tire(int member, Dice dice) => fight.Damage.Tire(member, dice);

    /// <inheritdoc/>
    // orig: FocusValue_ (combat.c); C# (SpellRules.Focus)
    public int Focus(int mon, int value) => deeds().Spells.Focus(mon, value);

    /// <inheritdoc/>
    // orig: SpellDamage_ (combat.c); C# (SpellEffects.Strike)
    public void SpellDamage(int target, int amount, int caster, int at, int reach, int fullReach, int sound, int resistance) =>
        Helpers.Strike(target, amount, caster, Place(at), reach, fullReach, sound, resistance);

    /// <inheritdoc/>
    // orig: SpellAffli_ (combat.c); C# (SpellEffects.Affliction)
    public void SpellAffliction(int target, int affliction, int ms, int caster, int at, int reach, int fullReach, int resistance) =>
        Helpers.Affliction(target, affliction, ms, caster, Place(at), reach, fullReach, resistance);

    /// <inheritdoc/>
    // orig: SpellPoison_ (combat.c); C# (SpellEffects.Poison)
    public void Poison(int target, int caster, int strength, int resistance) => Helpers.Poison(target, caster, strength, resistance);

    /// <inheritdoc/>
    // orig: StoneMonster_ (combat.c); C# (SpellRules.Petrify), how as PortedFightSeams passes it; its line is combatstr[139] (stone) or [11] (resisted)
    public bool Petrify(int target, int by, int how)
    {
        var wrote = deeds().Spells.Petrify(target, by, how != 0);
        if (wrote && messages is not null)
        {
            var stoned = table[target].DeathState == DeathStates.Stone ? 1 : 0;
            _line = [.. messages.Text.Fight(new FightReport(FightLine.Effect, target, by, 0, 0, StoneEffect, stoned))];
        }
        return wrote;
    }

    private const int StoneEffect = 8;

    /// <inheritdoc/>
    // orig: HealMonster_ (combat.c) with _gVampireHealFlag set around it; C# (SpellRules.Heal, FightFlags.VampireHeal); its line is
    // combatstr[4] or [5] with the creature's name and the hit points healed
    public bool VampireHeal(int mon, int amount)
    {
        fight.Flags.VampireHeal = true;
        var spells = deeds().Spells;
        var line = spells.Heal(mon, amount, false);
        fight.Flags.VampireHeal = false;
        if (line != HealLine.None && messages is not null)
        {
            _line = [.. messages.Text.Spell(new SpellReport(SpellLineKind.Heal, (int)line, mon, spells.Healed))];
        }
        return line != HealLine.None;
    }

    /// <inheritdoc/>
    // orig: NetMsg_COMBMSG_ (network.c); the helper's line (Petrify's or VampireHeal's) to the dialog window
    public void SendLine() => messages?.Send(_line);

    /// <inheritdoc/>
    // orig: CheckSpellAccum_ (combat.c); combatstr[8] with MyName_ of the target, sent by NetMsg_COMBMSG_
    public void NothingLine(int target) => messages?.Send(messages.Text.Spell(new SpellReport(SpellLineKind.Text, NothingText, target, 0)));

    private const int NothingText = 8;

    /// <inheritdoc/>
    // orig: SetNPCAct_ (npc.c); C# (KillBookkeeping.NpcReacts)
    public void NpcReacts(int npc, int by, int act, int argument) => deeds().Bookkeeping.NpcReacts(npc, by, act, argument);

    /// <inheritdoc/>
    // orig: Monster_SetTarget_ (monster.c); C# (CreatureDecisions.SetTarget)
    public void SetTarget(int mon, int target, int flag) => decisions.SetTarget(mon, target, flag);

    /// <inheritdoc/>
    // orig: SpellEff_CreateExplosion_ (spelleff.c); C# (EffectMaking.Explosion)
    public void Explosion(int kind, Vec3 at) => effects().Making.Explosion(kind, at);

    /// <inheritdoc/>
    // orig: NetMsg_SFX_Ex_ (network.c); the beast's blasts: sound 14, type 4, at the blast
    public void Sound(int sound, int kind, Vec3 at) => worldSounds.Play(sound, (SoundPlace)kind, -1, at);
}
