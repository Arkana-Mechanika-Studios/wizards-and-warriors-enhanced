using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Composition;

/// <summary>
/// The fight's seams as the walk hands them to the fight, passed on unchanged, noting which blow is under way: the attacker, the defender and the weapon of the last
/// reach test. The blow's message (<see cref="BlowLanding.Message"/>) carries the same three, and the walk's message line needs them (ExecFight_'s lines name the
/// attacker or the defender).
/// </summary>
// new: a plain pass-through of IFightSeams' 47 members that notes the blow's creatures
// orig: ExecFight_ (combat.c); it calls CombatWeaponRange_ before any of its lines
public sealed class WalkBlowWitness(IFightSeams inner, Action<int, int, int> blowStarts) : IFightSeams
{
    /// <inheritdoc/>
    public IAnimationSets Animations => inner.Animations;

    /// <summary>The last blow's attacker, defender and weapon kind, or null before the first.</summary>
    public (int Attacker, int Defender, int Weapon)? Blow { get; private set; }

    /// <inheritdoc/>
    public void SceneAnimationTold(WorldObject o, short sequence) => inner.SceneAnimationTold(o, sequence);

    /// <inheritdoc/>
    public int CreatureSound(int mon, int kind) => inner.CreatureSound(mon, kind);

    /// <inheritdoc/>
    public void Sound(int sound, int mon) => inner.Sound(sound, mon);

    /// <inheritdoc/>
    public ICombatLog Log => inner.Log;

    /// <inheritdoc/>
    public int MemberWeaponUnfit(int member, int target, int slot) => inner.MemberWeaponUnfit(member, target, slot);

    /// <inheritdoc/>
    public void MemberReadyWeapons(int member, int target) => inner.MemberReadyWeapons(member, target);

    /// <inheritdoc/>
    public int CreatureWeaponUnfit(int mon, int target, int item) => inner.CreatureWeaponUnfit(mon, target, item);

    /// <inheritdoc/>
    public void CreatureReadyWeapons(int mon, int target) => inner.CreatureReadyWeapons(mon, target);

    /// <inheritdoc/>
    public ITraitQueries Traits => inner.Traits;

    /// <inheritdoc/>
    public void NpcReacts(int npc, int by, int act, int argument) => inner.NpcReacts(npc, by, act, argument);

    /// <inheritdoc/>
    public int ClassLevel(int member, int cls) => inner.ClassLevel(member, cls);

    /// <inheritdoc/>
    /// <remarks>Notes the blow under way: ExecFight_'s reach test is the first seam call of every blow that has a line (BlowLanding.Land).</remarks>
    public bool WeaponReaches(int attacker, int defender, int weapon)
    {
        Blow = (attacker, defender, weapon);
        blowStarts(attacker, defender, weapon);
        return inner.WeaponReaches(attacker, defender, weapon);
    }

    /// <inheritdoc/>
    public int Encumbrance(int member) => inner.Encumbrance(member);

    /// <inheritdoc/>
    public void RevealFromShadow(int mon, int by) => inner.RevealFromShadow(mon, by);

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
    public void Dismount(int rider, int mount, int a, int b) => inner.Dismount(rider, mount, a, b);

    /// <inheritdoc/>
    public void LatchTold(int member) => inner.LatchTold(member);

    /// <inheritdoc/>
    public void ScoreTold(int member) => inner.ScoreTold(member);

    /// <inheritdoc/>
    public void QuestKill(int victim) => inner.QuestKill(victim);

    /// <inheritdoc/>
    public void PowerKill(int killer, int victim) => inner.PowerKill(killer, victim);

    /// <inheritdoc/>
    public void DropTreasure(int treasure, int mon) => inner.DropTreasure(treasure, mon);

    /// <inheritdoc/>
    public void NpcLeavesAll(int mon) => inner.NpcLeavesAll(mon);

    /// <inheritdoc/>
    public IGround Ground => inner.Ground;

    /// <inheritdoc/>
    public void MemberWoundSound(int member, int hurt) => inner.MemberWoundSound(member, hurt);

    /// <inheritdoc/>
    public int PlayerIndex(int player) => inner.PlayerIndex(player);

    /// <inheritdoc/>
    public void Heal(int mon, int amount) => inner.Heal(mon, amount);

    /// <inheritdoc/>
    public void Disable(int mon, int ms) => inner.Disable(mon, ms);

    /// <inheritdoc/>
    public bool Petrify(int mon, int by, int how) => inner.Petrify(mon, by, how);

    /// <inheritdoc/>
    public void DrainMana(int mon, int percent) => inner.DrainMana(mon, percent);

    /// <inheritdoc/>
    public (SlayLine First, SlayLine Second) Slay(int mon, int by, int how) => inner.Slay(mon, by, how);

    /// <inheritdoc/>
    public void RegrowItem(int mon) => inner.RegrowItem(mon);
}
