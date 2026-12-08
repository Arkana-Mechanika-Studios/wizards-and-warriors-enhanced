using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Fight;

/// <summary>
/// The fight's seams with the C# answering the callees it ports (the weapon choice, the character sheet's derived values, a kill's bookkeeping, the
/// spells' effects on a victim, being revealed); every other call goes on to the seams it wraps. The game's composition uses it; the recording's test keeps
/// the plain seams until the hook brackets these functions (fight.md).
/// </summary>
// new: the composition of the C# with the fight's seams (fight.md), each call where the original makes it
public sealed class PortedFightSeams(IFightWorldSeams inner, Func<FightDeeds> deedsOf) : IFightSeams
{
    private FightDeeds Deeds => deedsOf();

    /// <inheritdoc/>
    public IAnimationSets Animations => inner.Animations;

    /// <inheritdoc/>
    public void SceneAnimationTold(WorldObject o, short sequence) => inner.SceneAnimationTold(o, sequence);

    /// <inheritdoc/>
    public int CreatureSound(int mon, int kind) => inner.CreatureSound(mon, kind);

    /// <inheritdoc/>
    public void Sound(int sound, int mon) => inner.Sound(sound, mon);

    /// <inheritdoc/>
    public ICombatLog Log => inner.Log;

    /// <inheritdoc/>
    // orig: EvaluateWeaponInSlot_ (combat.c); C# (WeaponChoice.MemberWeapon)
    public int MemberWeaponUnfit(int member, int target, int slot) => Deeds.Weapons.MemberWeapon(member, target, slot);

    /// <inheritdoc/>
    // orig: EquipWeaponInRange_ (combat.c); C# (WeaponChoice.ReadyMember)
    public void MemberReadyWeapons(int member, int target) => Deeds.Weapons.ReadyMember(member, target);

    /// <inheritdoc/>
    // orig: MONEvaluateWeaponInSlot_ (combat.c); C# (WeaponChoice.CreatureWeapon)
    public int CreatureWeaponUnfit(int mon, int target, int item) => Deeds.Weapons.CreatureWeapon(mon, target, item);

    /// <inheritdoc/>
    // orig: MONEquipWeaponInRange_ (combat.c); C# (WeaponChoice.ReadyCreature)
    public void CreatureReadyWeapons(int mon, int target) => Deeds.Weapons.ReadyCreature(mon, target);

    /// <inheritdoc/>
    public ITraitQueries Traits => Deeds.Sheet;

    /// <inheritdoc/>
    // orig: SetNPCAct_ (npc.c); C# (KillBookkeeping.NpcReacts)
    public void NpcReacts(int npc, int by, int act, int argument) => Deeds.Bookkeeping.NpcReacts(npc, by, act, argument);

    /// <inheritdoc/>
    // orig: ClassExpLevel_ (pccreate.c); C# (CharacterSheet.ClassLevel)
    public int ClassLevel(int member, int cls) => CharacterSheet.ClassLevel(Deeds.Party[member]!, cls);

    /// <inheritdoc/>
    // orig: CombatWeaponRange_ (trange.c); C# (WeaponChoice.Reaches)
    public bool WeaponReaches(int attacker, int defender, int weapon) => Deeds.Weapons.Reaches(attacker, defender, weapon);

    /// <inheritdoc/>
    // orig: EncumberClass_ (pcinvent.c); C# (CharacterSheet.Encumbrance)
    public int Encumbrance(int member) => CharacterSheet.Encumbrance(Deeds.Party[member]!);

    /// <inheritdoc/>
    // orig: RevealFromShadow_ (combat.c); C# (Deeds.Reveal)
    public void RevealFromShadow(int mon, int by) => Deeds.Theft.Reveal(mon, by);

    /// <inheritdoc/>
    public void BreakItem(int member, int slot) => inner.BreakItem(member, slot);

    /// <inheritdoc/>
    public void StateTold(int mon) => inner.StateTold(mon);

    /// <inheritdoc/>
    public void SkillTold(int member, int skill) => inner.SkillTold(member, skill);

    /// <inheritdoc/>
    public void Splatter(int member, int amount) => inner.Splatter(member, amount);

    /// <inheritdoc/>
    public void CombatEffect(int attacker, int victim, int effect, int argument) => inner.CombatEffect(attacker, victim, effect, argument);

    /// <inheritdoc/>
    // orig: DismountRider_ (combat.c); C# (KillBookkeeping.Dismount)
    public void Dismount(int rider, int mount, int a, int b) => Deeds.Bookkeeping.Dismount(rider, mount, a != 0, b != 0);

    /// <inheritdoc/>
    public void LatchTold(int member) => inner.LatchTold(member);

    /// <inheritdoc/>
    public void ScoreTold(int member) => inner.ScoreTold(member);

    /// <inheritdoc/>
    // orig: QuestKillTest_ (combat.c); C# (KillBookkeeping.QuestKill)
    public void QuestKill(int victim) => Deeds.Bookkeeping.QuestKill(victim);

    /// <inheritdoc/>
    // orig: EPowerKillTest_ (combat.c); C# (SpellRules.PowerKill)
    public void PowerKill(int killer, int victim) => Deeds.Spells.PowerKill(killer, victim);

    /// <inheritdoc/>
    public void DropTreasure(int treasure, int mon) => inner.DropTreasure(treasure, mon);

    /// <inheritdoc/>
    // orig: NpcLeaveAll_ (npc.c); C# (KillBookkeeping.NpcLeavesAll)
    public void NpcLeavesAll(int mon) => Deeds.Bookkeeping.NpcLeavesAll(mon);

    /// <inheritdoc/>
    public IGround Ground => inner.Ground;

    /// <inheritdoc/>
    public void MemberWoundSound(int member, int hurt) => inner.MemberWoundSound(member, hurt);

    /// <inheritdoc/>
    public int PlayerIndex(int player) => inner.PlayerIndex(player);

    /// <inheritdoc/>
    // orig: HealMonster_ (combat.c); C# (SpellRules.Heal; the fight calls it with show 0)
    public void Heal(int mon, int amount) => Deeds.Spells.Heal(mon, amount, false);

    /// <inheritdoc/>
    // orig: MonsterDisable_ (combat.c); C# (SpellRules.Disable)
    public void Disable(int mon, int ms) => Deeds.Spells.Disable(mon, ms);

    /// <inheritdoc/>
    // orig: StoneMonster_ (combat.c); C# (SpellRules.Petrify)
    public bool Petrify(int mon, int by, int how) => Deeds.Spells.Petrify(mon, by, how != 0);

    /// <inheritdoc/>
    // orig: ManaDrain_ (combat.c); C# (SpellRules.DrainMana)
    public void DrainMana(int mon, int percent) => Deeds.Spells.DrainMana(mon, percent);

    /// <inheritdoc/>
    // orig: SlayMonster_ (combat.c); C# (SpellRules.Slay; the line the fight tests is the first buffer's)
    public (SlayLine First, SlayLine Second) Slay(int mon, int by, int how) => Deeds.Spells.Slay(mon, by, how != 0);

    /// <inheritdoc/>
    public void RegrowItem(int mon) => inner.RegrowItem(mon);
}

/// <summary>The attack queue's deeds with the C# answering a spell's hit, a theft and a smash; every other deed goes on to the effects it wraps.</summary>
// new: the composition of the C# with the queue's effects (fight.md)
public sealed class PortedQueueDeeds(IAttackQueueEffectSeams inner, Func<FightDeeds> deedsOf) : IAttackQueueDeeds
{
    private FightDeeds Deeds => deedsOf();

    /// <inheritdoc/>
    public void AttachItem(int mon, int item, int part) => inner.AttachItem(mon, item, part);

    /// <inheritdoc/>
    public void Sound(int sound, int mon) => inner.Sound(sound, mon);

    /// <inheritdoc/>
    // orig: SpellCollide_ (combat.c); C# (SpellCollide.Hit)
    public void SpellHits(int spell, int caster, int target, int at) => Deeds.SpellHits(spell, caster, target, at);

    /// <inheritdoc/>
    public bool LandBlow(int attacker, int defender, int mode) => inner.LandBlow(attacker, defender, mode);

    /// <inheritdoc/>
    public void ShowMessage() => inner.ShowMessage();

    /// <inheritdoc/>
    // orig: ExecSteal_ (combat.c); C# (Deeds.Steal)
    public void Steal(int thief, int victim) => Deeds.Theft.Steal(thief, victim);

    /// <inheritdoc/>
    // orig: ExecSmash_ (combat.c); C# (UseDeeds.Smash)
    public void Smash(int attacker, int victim) => Deeds.Use.Smash(attacker, victim);

    /// <inheritdoc/>
    public void DropFromHand(int mon, int part) => inner.DropFromHand(mon, part);

    /// <inheritdoc/>
    public void ReleaseMissile(int mon, int part, in MissileEvent missile) => inner.ReleaseMissile(mon, part, in missile);

    /// <inheritdoc/>
    public void MissileReleased(int mon) => inner.MissileReleased(mon);

    /// <inheritdoc/>
    // orig: DepletePCCharges_ (atqlist.c); C# (ChargeRules.SpendMember) when the deeds have the charges; ebx (the weapon) is not read by the callee
    public void DepleteMemberCharges(int member, int slot, int weapon, int item)
    {
        if (Deeds.Charges is { } charges)
        {
            charges.SpendMember(member, slot, item);
        }
        else
        {
            inner.DepleteMemberCharges(member, slot, weapon, item);
        }
    }

    /// <inheritdoc/>
    // orig: DepleteMONCharges_ (atqlist.c); C# (ChargeRules.SpendCreature) when the deeds have the charges
    public void DepleteCreatureCharges(int mon, int item)
    {
        if (Deeds.Charges is { } charges)
        {
            charges.SpendCreature(mon, item);
        }
        else
        {
            inner.DepleteCreatureCharges(mon, item);
        }
    }

    /// <inheritdoc/>
    // orig: Missile_Launch_ (missile.c); C# (MissileLauncher) when the deeds have the missiles
    public void LaunchMissile(int mon, in MissileEvent missile, WorldObject? held)
    {
        if (Deeds.Launcher is { } launcher)
        {
            launcher.Launch(mon, missile, held);
        }
        else
        {
            inner.LaunchMissile(mon, in missile, held);
        }
    }

    /// <inheritdoc/>
    public bool HasAttach(int mon, int attach) => inner.HasAttach(mon, attach);

    /// <inheritdoc/>
    public void StartEffect(in EffectEvent effect, int attach) => inner.StartEffect(in effect, attach);
}
