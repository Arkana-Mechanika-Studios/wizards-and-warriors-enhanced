using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>
/// The fight's rules put together: the queue, the blow's start and landing, damage, the special attacks and the animation's ticks, each answering the others' steps.
/// What the fight does not own is the seams' (<see cref="IFightSeams"/>) and the effects a fired queue entry starts (<see cref="IAttackQueueDeeds"/> but the blow).
/// </summary>
// new: the composition of the fight's ported functions (fight.md); each step stands where the original calls it
public sealed class Fight : IFightSteps, IDamageSteps, IAttackQueueDeeds
{
    private readonly IAttackQueueDeeds _effects;

    /// <summary>
    /// Builds the fight over the creatures, the party and the item kinds; the kill bytes are part of <paramref name="worldStates"/> when it is given (the world
    /// states' 4,096 bytes, which the quest kills write), else of an array of their own.
    /// </summary>
    public Fight(CreatureTable table, ObjectWorld world, Party party, PartyMotion motion, IReadOnlyList<ItemKind> items, FightSounds sounds, CreatureDecisions decisions,
        GameRandom random, IFightSeams seams, IAttackQueueDeeds effects, byte[]? worldStates = null)
    {
        _effects = effects;
        ShareMemberRecords(table, party);
        Flags = new FightFlags(worldStates);
        Book = new KillBook(motion);
        Queue = new AttackQueue(table, world);
        Rules = new FightRules(table, party, items, Queue, random, seams);
        Landing = new BlowLanding(table, world, party, motion, items, sounds, Flags, decisions, random, seams, this);
        Damage = new Damage(table, party, Queue, Rules, Landing, decisions, Flags, Book, random, seams, this);
        Specials = new SpecialAttacks(table, party, items, Landing, decisions, Flags, random, seams);
        Animation = new CreatureAnimation(table, world, party, Rules, seams);
        TurnHarm = new TurnDamage(table, party, Damage, decisions, random, seams);
    }

    /// <summary>
    /// Makes each party creature's sheet afflictions its record's own words (<see cref="Creature.ShareMemberRecord"/>): the afflictions the fight writes on a
    /// member and the mana its spells spend are one state, as in the original's memory (pc +0x1A0 to +0x1E3). The game builds the fight after the party's
    /// records and before the save's afflictions are restored into them, so nothing is lost.
    /// </summary>
    // new: the original has one record per member, the C# a creature and a record that must share these words
    private static void ShareMemberRecords(CreatureTable table, Party party)
    {
        for (var slot = 0; slot < Party.Size; slot++)
        {
            if (party[slot] is { } record)
            {
                table[slot].ShareMemberRecord(record);
            }
        }
    }

    /// <summary>The fight's flags.</summary>
    public FightFlags Flags { get; }
    /// <summary>The party's counters a kill feeds.</summary>
    public KillBook Book { get; }
    /// <summary>The attack queue.</summary>
    public AttackQueue Queue { get; }
    /// <summary>The start of a deed and the waits.</summary>
    public FightRules Rules { get; }
    /// <summary>The blow and the missile landing.</summary>
    public BlowLanding Landing { get; }
    /// <summary>Damage and death.</summary>
    public Damage Damage { get; }
    /// <summary>The special attacks and resistance.</summary>
    public SpecialAttacks Specials { get; }
    /// <summary>The animation's ticks.</summary>
    public CreatureAnimation Animation { get; }
    /// <summary>The damage a creature's own turn deals it.</summary>
    public TurnDamage TurnHarm { get; }

    // the steps the fight's functions call of each other

    /// <inheritdoc/>
    bool IFightSteps.Hurt(int victim, int amount, int attacker, int sound, int kind) => Damage.Hurt(victim, amount, attacker, sound, kind) != 0;

    /// <inheritdoc/>
    void IFightSteps.SpecialAttacks(int victim, int attacker, int weapon, int extra) => Specials.Strike(victim, attacker, weapon, extra != 0);

    /// <inheritdoc/>
    bool IFightSteps.HurtWroteLine() => Damage.MadeLine;

    /// <inheritdoc/>
    int IDamageSteps.Hurt(int victim, int amount, int attacker, int sound, int kind) => Damage.Hurt(victim, amount, attacker, sound, kind);

    /// <inheritdoc/>
    void IDamageSteps.SuckBlood(int attacker, int victim, int amount) => Damage.SuckBlood(attacker, victim, amount);

    /// <inheritdoc/>
    void IDamageSteps.ShareExperience(int victim, int killer) => Damage.ShareExperience(victim, killer);

    // a fired queue entry: the blow is the fight's own, every other deed is an effect's

    /// <inheritdoc/>
    public bool LandBlow(int attacker, int defender, int mode) => Landing.Land(attacker, defender, mode);

    /// <inheritdoc/>
    public void AttachItem(int mon, int item, int part) => _effects.AttachItem(mon, item, part);

    /// <inheritdoc/>
    public void Sound(int sound, int mon) => _effects.Sound(sound, mon);

    /// <inheritdoc/>
    public void SpellHits(int spell, int caster, int target, int at) => _effects.SpellHits(spell, caster, target, at);

    /// <inheritdoc/>
    public void ShowMessage() => _effects.ShowMessage();

    /// <inheritdoc/>
    public void Steal(int thief, int victim) => _effects.Steal(thief, victim);

    /// <inheritdoc/>
    public void Smash(int attacker, int victim) => _effects.Smash(attacker, victim);

    /// <inheritdoc/>
    public void DropFromHand(int mon, int part) => _effects.DropFromHand(mon, part);

    /// <inheritdoc/>
    public void ReleaseMissile(int mon, int part, in MissileEvent missile) => _effects.ReleaseMissile(mon, part, missile);

    /// <inheritdoc/>
    public void MissileReleased(int mon) => _effects.MissileReleased(mon);

    /// <inheritdoc/>
    public void DepleteMemberCharges(int member, int slot, int weapon, int item) => _effects.DepleteMemberCharges(member, slot, weapon, item);

    /// <inheritdoc/>
    public void DepleteCreatureCharges(int mon, int item) => _effects.DepleteCreatureCharges(mon, item);

    /// <inheritdoc/>
    public void LaunchMissile(int mon, in MissileEvent missile, WorldObject? held) => _effects.LaunchMissile(mon, missile, held);

    /// <inheritdoc/>
    public bool HasAttach(int mon, int attach) => _effects.HasAttach(mon, attach);

    /// <inheritdoc/>
    public void StartEffect(in EffectEvent effect, int attach) => _effects.StartEffect(effect, attach);

    /// <summary>One update of the queue: the entries whose animation has reached its frame fire.</summary>
    // orig: ATQCheck_ (atqlist.c); its call from the frame, with the blow answered by the fight
    public void CheckQueue() => Queue.Check(this);
}
