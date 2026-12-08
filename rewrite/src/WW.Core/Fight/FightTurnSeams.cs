using WW.Core.Creatures;
using WW.Core.Walking;

namespace WW.Core.Fight;

/// <summary>
/// The turns' seams with the fight wired in: a creature's and a party member's turn call the C# fight where the original calls it (the animation's ticks, the blow, the
/// bite, damage, the timed damage and drowning); every other call goes on to the seams it wraps.
/// </summary>
// new: the turns with the fight (fight-history.md "Wiring"), each call where the original makes it; the fight is asked for at each call, as the decisions that take these seams make it first
public sealed class FightTurnSeams(IMemberWorldSeams inner, Func<Fight> fightOf, Func<FightDeeds> deedsOf) : IMemberTurnSeams
{
    private Fight Wired => fightOf();
    // the deeds and spells: the C#, which every composition gives (the game's and the recording's test)
    private FightDeeds Deeds => deedsOf();
    private const int NoAttacker = -1, NoKind = -1;

    /// <inheritdoc/>
    // orig: MonsterAnimate_ (monster.c); C# (CreatureAnimation.Animate)
    public void Animate(int mon, int ticks) => Wired.Animation.Animate(mon, ticks);

    /// <inheritdoc/>
    // orig: OpFight_ (combat.c); C# (FightRules.StartBlow)
    public void Fight(int mon, int target) => Wired.Rules.StartBlow(mon, target);

    /// <inheritdoc/>
    // orig: OpBite_ (combat.c); C# (FightRules.StartBite)
    public void Bite(int member, int target) => Wired.Rules.StartBite(member, target);

    /// <inheritdoc/>
    // orig: DamageMonster_ (combat.c); the party member's turn calls it with no attacker and no kind; C# (Damage.Hurt)
    public void Hurt(int member, int amount, int sound) => Wired.Damage.Hurt(member, amount, NoAttacker, sound, NoKind);

    /// <inheritdoc/>
    // orig: MonsterUpdateMON_ (monster.c); C# (TurnDamage.Timed)
    public void TimedDamage(int mon, in TurnFrame frame) => Wired.TurnHarm.Timed(mon, frame.GameMs, frame.Walk.CrushTick, frame.PhaseMultiplier);

    /// <inheritdoc/>
    // orig: BreathUnderwater_ (monster.c); its DamageDice_ and DamageMonster_ calls; C# (TurnDamage.Drown)
    public void Drown(int mon) => Wired.TurnHarm.Drown(mon);

    // the rest goes on to the seams this wraps

    /// <inheritdoc/>
    public bool SensePhysics(int sub) => inner.SensePhysics(sub);

    /// <inheritdoc/>
    public WalkMove? Walk(int mon, int sub, bool headChanged) => inner.Walk(mon, sub, headChanged);

    /// <inheritdoc/>
    public bool CanSee(int mon, int target) => inner.CanSee(mon, target);

    /// <inheritdoc/>
    public (int WallHit, int HitObject) Move(WalkMove move) => inner.Move(move);

    /// <inheritdoc/>
    public void RemoveEnchant(int mon, int index)
    {
        Deeds.Enchantments.Remove(mon, index);
    }

    /// <inheritdoc/>
    public void NetState(int mon) => inner.NetState(mon);

    /// <inheritdoc/>
    public void NetAfflictions(int mon) => inner.NetAfflictions(mon);

    /// <inheritdoc/>
    public void NetFade(int mon) => inner.NetFade(mon);

    /// <inheritdoc/>
    public void NetPush() => inner.NetPush();

    /// <inheritdoc/>
    public int DyingAnimation(int mon) => inner.DyingAnimation(mon);

    /// <inheritdoc/>
    public void Eyes(int mon, int frame) => inner.Eyes(mon, frame);

    /// <inheritdoc/>
    public void Shadow(int mon) => inner.Shadow(mon);

    /// <inheritdoc/>
    public void VanishRemove(int mon) => inner.VanishRemove(mon);

    /// <inheritdoc/>
    // orig: RefreshAirSupply_ (pccreate.c); C# (AirSupply.Refresh)
    public void RefreshAir(int mon) => Deeds.Air.Refresh(mon);

    /// <inheritdoc/>
    // orig: UseAirSupply_ (pccreate.c); C# (AirSupply.Use)
    public void UseAir(int mon, int amount) => Deeds.Air.Use(mon, amount);

    /// <inheritdoc/>
    public void Bubbles(int mon) => inner.Bubbles(mon);

    /// <inheritdoc/>
    public void PushedObjects() => inner.PushedObjects();

    /// <inheritdoc/>
    public void MountFollows(int mon, int mount) => inner.MountFollows(mon, mount);

    /// <inheritdoc/>
    public void PathDropped(int mon) => inner.PathDropped(mon);

    /// <inheritdoc/>
    public bool NpcSees(int mon, int leader) => inner.NpcSees(mon, leader);

    /// <inheritdoc/>
    public void NpcGreets(int mon, int leader) => inner.NpcGreets(mon, leader);

    /// <inheritdoc/>
    public Items.IItemSpellIndex ItemSpells => Deeds.Spells;

    /// <inheritdoc/>
    // orig: TestForSummoning_ (combat.c); C# (SpellRules.TestForSummoning)
    public int TestForSummoning(int mon, int spell) => Deeds.Spells.TestForSummoning(mon, spell);

    /// <inheritdoc/>
    // orig: MonsterAISpell_ (combat.c); C# (SpellCasting.ChooseSpell)
    public int ChooseSpell(int mon) => Deeds.Casting.ChooseSpell(mon);

    /// <inheritdoc/>
    // orig: MONEquipWeaponInRange_ (combat.c); C# (WeaponChoice.ReadyCreature); the turn does not read its answer
    public void EquipWeapon(int mon, int target) => Deeds.Weapons.ReadyCreature(mon, target);

    /// <inheritdoc/>
    public void Land(int mon) => inner.Land(mon);

    /// <inheritdoc/>
    // orig: OpSpell_ (combat.c); C# (SpellCasting.StartSpell)
    public void CastSpell(int mon, int target) => Deeds.Casting.StartSpell(mon, target);

    /// <inheritdoc/>
    // orig: OpSteal_ (combat.c); C# (Deeds.StartTheft)
    public void Steal(int mon, int target) => Deeds.Theft.StartTheft(mon, target);

    /// <inheritdoc/>
    // orig: PCReQuiver_ (combat.c); C# (WeaponChoice.ReQuiver)
    public void ReQuiver(int member) => Deeds.Weapons.ReQuiver(member);

    /// <inheritdoc/>
    public void CharacterUpkeep(int member) => inner.CharacterUpkeep(member);

    /// <inheritdoc/>
    public void LatchTold(int member) => inner.LatchTold(member);

    /// <inheritdoc/>
    public bool March(int member) => inner.March(member);

    /// <inheritdoc/>
    public void ExecuteOrders(int member) => inner.ExecuteOrders(member);

    /// <inheritdoc/>
    public void FollowOrders(int member) => inner.FollowOrders(member);

    /// <inheritdoc/>
    public WalkMove? WalkOrdered(int member, int sub, bool headChanged) => inner.WalkOrdered(member, sub, headChanged);

    /// <inheritdoc/>
    public int PlayerIndex(int member) => inner.PlayerIndex(member);

    /// <inheritdoc/>
    public bool ActionInvalid(int member) => inner.ActionInvalid(member);

    /// <inheritdoc/>
    // orig: OpUse_ (combat.c); C# (UseDeeds.Use)
    public void Use(int member, int target) => Deeds.Use.Use(member, target);

    /// <inheritdoc/>
    // orig: OpHide_ (combat.c); C# (Deeds.Hide)
    public void Hide(int member) => Deeds.Theft.Hide(member);

    /// <inheritdoc/>
    // orig: OpSpecOp_ (combat.c); C# (UseDeeds.SpecialDeed)
    public void SpecialDeed(int member, int target, int argument) => Deeds.Use.SpecialDeed(member, target, argument);

    /// <inheritdoc/>
    public void DeedTold(int member, DeedAck ack) => inner.DeedTold(member, ack);

    /// <inheritdoc/>
    public void ReadyIdle(int member) => inner.ReadyIdle(member);

    /// <inheritdoc/>
    public void OrdersCleared(int member) => inner.OrdersCleared(member);

    /// <inheritdoc/>
    public void DragProp(int member, int prop) => inner.DragProp(member, prop);

    /// <inheritdoc/>
    public void NpcsNotice(int member) => inner.NpcsNotice(member);

    /// <inheritdoc/>
    public void HoldTrigger(int member) => inner.HoldTrigger(member);

    /// <inheritdoc/>
    public int MoveOrdered(WalkMove move) => inner.MoveOrdered(move);
}
