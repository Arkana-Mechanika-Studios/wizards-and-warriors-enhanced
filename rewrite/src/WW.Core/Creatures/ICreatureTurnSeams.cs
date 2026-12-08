using WW.Core.Walking;

namespace WW.Core.Creatures;

/// <summary>What one creature's turn reads besides the table: the frame's facts.</summary>
/// <param name="Walk">The frame facts the walking reads.</param>
/// <param name="GameMs">Game time that passes this frame (<c>gRampUpSubtract</c>): the fight's clock, an input of the turn.</param>
/// <param name="PhaseMultiplier">The speed of game time (<c>UserPhaseMult</c>).</param>
/// <param name="CreaturesStopped">The time-stop spell holds every creature (<c>gStopMonsters</c>).</param>
/// <param name="NpcStopMs">How long the party's stop spell still holds NPCs (<c>gNpcStopTime</c>).</param>
/// <param name="ViewDistance">The view distance in units of 1,024 (<c>gViewDist</c>).</param>
/// <param name="MultiPlayer"><c>gMultiPlayer</c>.</param>
/// <param name="Controller"><c>gController</c>.</param>
/// <param name="NpcsStopped">The creatures the party's stop spell holds (20 slots, -1 empty).</param>
/// <param name="BannerLeader">Each marching row's leader (<c>gBannerLeader</c>).</param>
/// <param name="SwimRollEnabled"><c>g_SwimRot_ENABLE</c>.</param>
/// <param name="SwimRoll">Each party member's swimming roll (<c>PCSwimRot</c>).</param>
// orig: MonsterUpdateMON_ (monster.c)
// orig: _gRampUpSubtract, _UserPhaseMult, _gStopMonsters, _gNpcStopTime
// orig: _gViewDist, _gMultiPlayer, _gController, _g_SwimRot_ENABLE, _PCSwimRot
// the globals it reads
public readonly record struct TurnFrame(WalkFrame Walk, int GameMs, float PhaseMultiplier, bool CreaturesStopped, int NpcStopMs, int ViewDistance, bool MultiPlayer, bool Controller, IReadOnlyList<short> NpcsStopped, IReadOnlyList<int> BannerLeader, bool SwimRollEnabled, IReadOnlyList<float> SwimRoll)
{
    /// <summary>This machine runs the rules.</summary>
    public bool Authority => !MultiPlayer || Controller;
}

/// <summary>The part of <see cref="ICreatureTurnSeams"/> the composition answers outside the ported C# (the water, the walk, the sight, the network, the animation frames, the NPCs); <c>FightTurnSeams</c> passes these calls on.</summary>
// new: the creature turn's seams the fight's C# does not answer (stateful-chain.md)
public interface ICreatureWorldSeams
{
    /// <summary>The water flags of the creature that moves; true when its head's bit changed.</summary>
    // orig: GetPhysicsFlags_ (monster.c); C# (WaterSense)
    bool SensePhysics(int sub);

    /// <summary>The walking part of the frame: null when the type never walks.</summary>
    // orig: MonsterUpdateMON_ (monster.c); to its world_move_; C# (CreatureWalker)
    WalkMove? Walk(int mon, int sub, bool headChanged);

    /// <summary>Whether the view between two creatures is free.</summary>
    // orig: BSPTargetOK_ (monster.c); C# (TargetSearch.Visible)
    bool CanSee(int mon, int target);

    /// <summary>The move: what stopped it and the object it hit.</summary>
    // orig: world_move_ (wcoll.c); C# (WorldMover.Move)
    (int WallHit, int HitObject) Move(WalkMove move);

    /// <summary>The creature's state is told to the network.</summary>
    // orig: NetMsg_PMAN_ (network.c) seam
    void NetState(int mon);

    /// <summary>The creature's afflictions are told to the network.</summary>
    // orig: NetMsg_AFFLI_ (network.c) seam
    void NetAfflictions(int mon);

    /// <summary>The creature's fade is told to the network.</summary>
    // orig: NetMsg_MONFADE_ (network.c) seam
    void NetFade(int mon);

    /// <summary>The push list is told to the network.</summary>
    // orig: NetMsg_PUSHPACK_ (network.c) seam
    void NetPush();

    /// <summary>The dying animation's sequence.</summary>
    // orig: Anim_DeadDown_ (asets.c) seam
    int DyingAnimation(int mon);

    /// <summary>Which eye polygons show.</summary>
    // orig: TwiddleEyes_ (monster.c) seam: presentation draws the polygons; which frame shows is the C#'s, CreatureTurn.ShowEyes
    void Eyes(int mon, int frame);

    /// <summary>The creature's shadow texture is set again.</summary>
    // orig: SetMonsterShadow_ (monster.c) seam: drawing
    void Shadow(int mon);

    /// <summary>A slot leaves play: the attack queue, the object lists, the network.</summary>
    // orig: MonsterVanishRemove_ (monster.c) seam: the lists it touches are not ported
    void VanishRemove(int mon);

    /// <summary>Bubbles rise from its mouth.</summary>
    // orig: NetMsg_EFX_ (network.c) seam: presentation
    void Bubbles(int mon);

    /// <summary>The pushed objects' outside effects.</summary>
    // orig: CheckPushyExtObjects_ (objext.c) seam
    void PushedObjects();

    /// <summary>The riders of a mount follow it.</summary>
    // orig: SetMonsterMount_ (monster.c) seam: the riders' seating (MountSeating)
    void MountFollows(int mon, int mount);

    /// <summary>A path was given up: the network is told.</summary>
    // orig: NetMsg_DSTACK_ (network.c) seam
    void PathDropped(int mon);

    /// <summary>Whether an NPC sees the party's banner leader.</summary>
    // orig: CheckNPCSight_ (monster.c) seam
    bool NpcSees(int mon, int leader);

    /// <summary>An NPC greets the party.</summary>
    // orig: NPCGreet_ (npc.c) seam: the dialogue
    void NpcGreets(int mon, int leader);

    /// <summary>A flier comes down before it attacks.</summary>
    // orig: EndFly_ (monster.c) seam: the landing animation
    void Land(int mon);
}

/// <summary>The chains a creature's turn calls and the code it does not own: the fight, the animation frames, spells, sound, the network.</summary>
// new: the boundary of the creature's turn (stateful-chain.md, fifteenth round); each call stands where the original makes it
public interface ICreatureTurnSeams : ICreatureWorldSeams
{
    /// <summary>An enchantment that ran out comes off: its effect on the creature's scores.</summary>
    // orig: RemoveEnchant_ (enchants.c) seam: the effects of the spell
    void RemoveEnchant(int mon, int index);

    /// <summary>The animation's ticks: the attack's frames, the action's end.</summary>
    // orig: MonsterAnimate_ (monster.c); C# (CreatureAnimation.Animate, through FightTurnSeams)
    void Animate(int mon, int ticks);

    /// <summary>Poison and crushing, one tick of each if due.</summary>
    // orig: MonsterUpdateMON_ (monster.c); C# (TurnDamage.Timed, through FightTurnSeams)
    void TimedDamage(int mon, in TurnFrame frame);

    /// <summary>The creature breathes at the surface: its air comes back.</summary>
    // orig: RefreshAirSupply_ (pccreate.c) seam
    void RefreshAir(int mon);

    /// <summary>A long breath spent under water in a fight costs air.</summary>
    // orig: UseAirSupply_ (pccreate.c) seam
    void UseAir(int mon, int amount);

    /// <summary>The creature drowns a little.</summary>
    // orig: BreathUnderwater_ (monster.c); its DamageDice_ and DamageMonster_ calls; C# (TurnDamage.Drown, through FightTurnSeams)
    void Drown(int mon);

    /// <summary>The spell table's row of an item's spell (<c>ItemSpell_</c>).</summary>
    // new: the one service in place of the per-caller ItemSpell_ seam
    Items.IItemSpellIndex ItemSpells { get; }

    /// <summary>Whether the summoning spell is allowed here; the spell, or -1.</summary>
    // orig: TestForSummoning_ (combat.c) seam
    int TestForSummoning(int mon, int spell);

    /// <summary>A spell of the creature's own list.</summary>
    // orig: MonsterAISpell_ (combat.c) seam
    int ChooseSpell(int mon);

    /// <summary>The best weapon for the range.</summary>
    // orig: MONEquipWeaponInRange_ (combat.c) seam: the fight
    void EquipWeapon(int mon, int target);

    /// <summary>The blow begins.</summary>
    // orig: OpFight_ (combat.c); C# (FightRules.StartBlow, through FightTurnSeams)
    void Fight(int mon, int target);

    /// <summary>The spell begins.</summary>
    // orig: OpSpell_ (combat.c) seam: the fight
    void CastSpell(int mon, int target);

    /// <summary>The theft begins.</summary>
    // orig: OpSteal_ (combat.c) seam: the fight
    void Steal(int mon, int target);
}
