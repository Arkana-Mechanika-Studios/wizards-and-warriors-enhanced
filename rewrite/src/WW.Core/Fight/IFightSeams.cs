using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Fight;

/// <summary>What a fight's report says: the kinds of line the fight's log shows. The text is presentation's; the fight's rules say which and with what.</summary>
// new: the reports of OpFight_ (combat.c) and its kin, in place of their sprintf_ and NetMsg_COMBMSG_ calls
public enum FightLine
{
    /// <summary>A bow with nothing to shoot.</summary>
    NoAmmunition,
    /// <summary>An attack begins: a blow, a throw, a shot.</summary>
    Attack,
    /// <summary>An affliction (9 or 12) spoils the attack.</summary>
    Spoiled,
    /// <summary>A creature died, or cheated death.</summary>
    Death,
    /// <summary>A weapon's special effect took: <see cref="FightReport.Verb"/> names it (the kind, or the chill's line).</summary>
    Effect,
    /// <summary>Poison takes <see cref="FightReport.Special"/> hit points (a creature's turn).</summary>
    Poisoned,
    /// <summary>Poison killed the creature.</summary>
    PoisonKilled,
    /// <summary>Being crushed did <see cref="FightReport.Special"/> damage.</summary>
    Crushed,
    /// <summary>A party member drowns a little.</summary>
    Drowning,
}

/// <summary>One line of the fight's log and what it names.</summary>
/// <param name="Line">Which line.</param>
/// <param name="Mon">Who acts.</param>
/// <param name="Target">At whom, or -1.</param>
/// <param name="Item">The item named, or 0.</param>
/// <param name="Slot">The item's inventory slot.</param>
/// <param name="Verb">The random wording chosen (the original's draw), or -1.</param>
/// <param name="Special">The attack is a special blow, or the spoiling affliction's number.</param>
// new: the arguments of the original's sprintf_ calls that are rules (who, what, the random verb)
public readonly record struct FightReport(FightLine Line, int Mon, int Target, int Item, int Slot, int Verb, int Special);

/// <summary>The part of <see cref="IFightSeams"/> the composition answers outside the ported C# (the animation sets, sound, the network, the log, the item and the ground); <see cref="PortedFightSeams"/> passes these calls on.</summary>
// new: the fight's seams the C# does not answer (fight.md)
public interface IFightWorldSeams
{
    /// <summary>The animation sets: every sequence the fight chooses and plays.</summary>
    // new: the one service in place of the per-caller asets.c seams
    IAnimationSets Animations { get; }

    /// <summary>A scene object's animation is told to the network.</summary>
    // orig: NetMsg_OBJANIM_ (network.c) seam
    void SceneAnimationTold(WorldObject o, short sequence);

    /// <summary>A sound of the creature's voice, 0 none.</summary>
    // orig: GetMonSound_ (combat.c) seam: sound
    int CreatureSound(int mon, int kind);

    /// <summary>A sound starts at the creature.</summary>
    // orig: NetMsg_SFX_Ex_ (network.c) seam: sound
    void Sound(int sound, int mon);

    /// <summary>The fight's log (<c>NetMsg_COMBMSG_</c>): where the lines go.</summary>
    // new: the one service in place of the per-caller NetMsg_COMBMSG_ seams
    ICombatLog Log { get; }

    /// <summary>A member's item is worn out and goes.</summary>
    // orig: NetMsg_ZEROINVITEM_ (network.c) seam: the inventory
    void BreakItem(int member, int slot);

    /// <summary>The creature's state is told to the network.</summary>
    // orig: NetMsg_PMAN_ (network.c) seam
    void StateTold(int mon);

    /// <summary>A member's skill points are told to the network.</summary>
    // orig: NetMsg_TALENT_ (network.c) seam
    void SkillTold(int member, int skill);

    /// <summary>Blood on a party member's screen.</summary>
    // orig: AddSplatter_ (d6pc.c) seam: presentation
    void Splatter(int member, int amount);

    /// <summary>The hit's visual.</summary>
    // orig: CombatEffect_ (combat.c) seam: presentation
    void CombatEffect(int attacker, int victim, int effect, int argument);

    /// <summary>The killer's latched prop is told to the network.</summary>
    // orig: NetMsg_PCLATCH_ (network.c) seam
    void LatchTold(int member);

    /// <summary>A remote member's score is told to the network.</summary>
    // orig: NetMsg_PCGAMEREG_ (network.c) seam
    void ScoreTold(int member);

    /// <summary>A dead creature's treasure falls.</summary>
    // orig: AddMonTreasure_ (treasure.c) seam: treasure
    void DropTreasure(int treasure, int mon);

    /// <summary>The level's ground (<c>D6_AdjustBase_</c>).</summary>
    // new: the one service in place of the per-caller D6_AdjustBase_ seam
    IGround Ground { get; }

    /// <summary>A party member's wound or death sound.</summary>
    // orig: PlayPCWoundSFX_ (combat.c) seam: sound
    void MemberWoundSound(int member, int hurt);

    /// <summary>The index of a player, or -1.</summary>
    // orig: PlayerIndex_ (deep6.c) seam: the players' table
    int PlayerIndex(int player);

    /// <summary>The item a creature threw grows back in its hand.</summary>
    // orig: RegrowAttachItem_ (monster.c) seam: the item's object
    void RegrowItem(int mon);
}

/// <summary>
/// What the fight's rules call and do not own: the animation set's choice of sequence, sound, messages, the network, the weapon choice and the character sheet's
/// derived values. Each call stands where the original makes it (fight.md).
/// </summary>
// new: the boundary of the fight's rules (fight.md)
public interface IFightSeams : IFightWorldSeams
{
    /// <summary>Whether the member's weapon in a slot cannot be used on the target (not 0: it cannot).</summary>
    // orig: EvaluateWeaponInSlot_ (combat.c) seam: the weapon choice
    int MemberWeaponUnfit(int member, int target, int slot);

    /// <summary>The member readies the weapons that reach the target.</summary>
    // orig: EquipWeaponInRange_ (combat.c) seam: the weapon choice
    void MemberReadyWeapons(int member, int target);

    /// <summary>Whether the creature's weapon cannot be used on the target (not 0: it cannot).</summary>
    // orig: MONEvaluateWeaponInSlot_ (combat.c) seam: the weapon choice
    int CreatureWeaponUnfit(int mon, int target, int item);

    /// <summary>The creature readies the weapon that reaches the target.</summary>
    // orig: MONEquipWeaponInRange_ (combat.c) seam: the weapon choice
    void CreatureReadyWeapons(int mon, int target);

    /// <summary>The character sheet's trait tests (<c>HasTrait_</c>, <c>OKHasTrait_</c>).</summary>
    // new: the one service in place of the per-caller HasTrait_ and OKHasTrait_ seams
    Characters.ITraitQueries Traits { get; }

    /// <summary>An NPC reacts to the creature that struck it.</summary>
    // orig: SetNPCAct_ (npc.c) seam: the NPC's dialogue state
    void NpcReacts(int npc, int by, int act, int argument);

    /// <summary>A member's level in a class.</summary>
    // orig: ClassExpLevel_ (pccreate.c) seam: the character sheet
    int ClassLevel(int member, int cls);

    /// <summary>Whether the weapon reaches from the attacker to the defender.</summary>
    // orig: CombatWeaponRange_ (trange.c) seam: the weapon's reach
    bool WeaponReaches(int attacker, int defender, int weapon);

    /// <summary>How encumbered a member is, as a penalty.</summary>
    // orig: EncumberClass_ (pcinvent.c) seam: the character sheet
    int Encumbrance(int member);

    /// <summary>A hidden creature is revealed by the one it fights.</summary>
    // orig: RevealFromShadow_ (combat.c) seam: hiding
    void RevealFromShadow(int mon, int by);

    /// <summary>A dead rider leaves its mount.</summary>
    // orig: DismountRider_ (combat.c) seam: riding
    void Dismount(int rider, int mount, int a, int b);

    /// <summary>A kill's quests are seen to.</summary>
    // orig: QuestKillTest_ (combat.c) seam: quests and scripts
    void QuestKill(int victim);

    /// <summary>A kill's power heal.</summary>
    // orig: EPowerKillTest_ (combat.c) seam: spells
    void PowerKill(int killer, int victim);

    /// <summary>A dead NPC leaves the party.</summary>
    // orig: NpcLeaveAll_ (npc.c) seam: NPCs
    void NpcLeavesAll(int mon);

    /// <summary>The creature heals.</summary>
    // orig: HealMonster_ (combat.c) seam: spells
    void Heal(int mon, int amount);

    /// <summary>The creature cannot act for a while.</summary>
    // orig: MonsterDisable_ (combat.c) seam: afflictions
    void Disable(int mon, int ms);

    /// <summary>The creature is turned to stone; true when it wrote its line.</summary>
    // orig: StoneMonster_ (combat.c) seam: spells
    bool Petrify(int mon, int by, int how);

    /// <summary>The creature's mana is drained.</summary>
    // orig: ManaDrain_ (combat.c) seam: spells
    void DrainMana(int mon, int percent);

    /// <summary>The creature may be slain outright; the lines it wrote in its two buffers (the first none: it wrote no line).</summary>
    // orig: SlayMonster_ (combat.c) seam: spells
    (SlayLine First, SlayLine Second) Slay(int mon, int by, int how);
}
