using WW.Core.Walking;

namespace WW.Core.Creatures;

/// <summary>What a party member's turn reads besides the table and the party's own state: the frame's facts and who runs this member.</summary>
/// <param name="Turn">The frame's facts a creature's turn reads.</param>
/// <param name="OwnedHere">The member belongs to the player at this machine.</param>
/// <param name="ReadyMode">Each member's ready mode (<c>gPCReadyMode</c>).</param>
/// <param name="PlayerAop">Each player's steered member (<c>gPlayerPCAop</c>).</param>
// orig: MonsterUpdatePC_ (monster.c); the globals it reads; _gLocalPlayer, _gPCReadyMode, _gPlayerPCAop
public readonly record struct MemberFrame(TurnFrame Turn, bool OwnedHere, IReadOnlyList<int> ReadyMode, IReadOnlyList<int> PlayerAop);

/// <summary>The network's acknowledgement of a deed from the action queue.</summary>
// orig: NetMsg_FIGHTACK_, NetMsg_SPELLACK_, NetMsg_USEACK_, NetMsg_STEALACK_ (network.c); the four MonsterUpdatePC_ calls
public enum DeedAck
{
    /// <summary><c>NetMsg_FIGHTACK_</c>: a blow, a bite, hiding, a special deed or nothing.</summary>
    Fight,
    /// <summary><c>NetMsg_SPELLACK_</c>.</summary>
    Spell,
    /// <summary><c>NetMsg_USEACK_</c>.</summary>
    Use,
    /// <summary><c>NetMsg_STEALACK_</c>.</summary>
    Steal,
}

/// <summary>The part of <see cref="IMemberTurnSeams"/> the composition answers outside the ported C# (the character sheet, the orders, the network, the props, the NPCs); <c>FightTurnSeams</c> passes these calls on.</summary>
// new: the party member turn's seams the fight's C# does not answer (stateful-chain.md)
public interface IMemberWorldSeams : ICreatureWorldSeams
{
    /// <summary>The vampire's boon, fletching and the clock of a member wearing nothing.</summary>
    // orig: MonsterUpdatePC_ (monster.c); seam: HasTrait_, SetVampireBoon_, FletchArrows_, CheckNoEquip_; the character sheet
    void CharacterUpkeep(int member);

    /// <summary>The member lets go of a prop it drags: the network is told.</summary>
    // orig: NetMsg_PCLATCH_ (network.c) seam
    void LatchTold(int member);

    /// <summary>The member's marching order; true when it became a copy of its row's leader.</summary>
    // orig: MonsterUpdatePC_ (monster.c); its marching-order block; C# (MarchingOrder.March)
    bool March(int member);

    /// <summary>The member's standing order.</summary>
    // orig: ExecutePCOrders_ (pcorders.c); C# (PartyOrders.Execute)
    void ExecuteOrders(int member);

    /// <summary>The member keeps to its order: where it walks.</summary>
    // orig: FollowPCOrders_ (pcorders.c); C# (PartyOrders.Follow)
    void FollowOrders(int member);

    /// <summary>The order walk, told whether the walker's head went under or came up this frame; null when the recording has none to run (a built state).</summary>
    // orig: MonsterUpdatePC_ (monster.c); to its world_move_; C# (CreatureWalker.UpdateOrdered)
    WalkMove? WalkOrdered(int member, int sub, bool headChanged);

    /// <summary>Which player owns the member: an index into the players' steered members, or -1.</summary>
    // orig: PlayerIndex_ (deep6.c) seam: the players' table
    int PlayerIndex(int member);

    /// <summary>Whether the queued deed can no longer be done (its target or spell has gone).</summary>
    // orig: InvalidAction_ (monster.c) seam: it reads the inventory and the spell table
    bool ActionInvalid(int member);

    /// <summary>A deed is told to the network.</summary>
    // orig: NetMsg_FIGHTACK_, NetMsg_SPELLACK_, NetMsg_USEACK_, NetMsg_STEALACK_ (network.c) seams
    void DeedTold(int member, DeedAck ack);

    /// <summary>A member standing ready plays its idle animation.</summary>
    // orig: MonsterUpdatePC_ (monster.c); Anim_Ready_ (asets.c), IntrMonsterAnimSet_ (monster.c) seam: the animation
    void ReadyIdle(int member);

    /// <summary>A queued deed was begun or dropped: the order is cleared and the network told.</summary>
    // orig: ClearPCOrders_ (pcorders.c); its NetMsg_PCORDERS_, seam (no effect in single play)
    void OrdersCleared(int member);

    /// <summary>The prop the member drags comes along.</summary>
    // orig: DragLatchedProp_ (monster.c) seam
    void DragProp(int member, int prop);

    /// <summary>NPCs near the member notice it.</summary>
    // orig: NpcRadiusMove_ (monster.c) seam
    void NpcsNotice(int member);

    /// <summary>A hold trigger under the member fires.</summary>
    // orig: CheckHoldTrigger_ (monster.c) seam
    void HoldTrigger(int member);

    /// <summary>The move of the order walk: what stopped it.</summary>
    // orig: world_move_ (wcoll.c); C# (WorldMover.Move)
    int MoveOrdered(WalkMove move);
}

/// <summary>The chains a party member's turn calls and the code it does not own, beyond those it shares with a creature's turn: the character sheet, the fight, the props, the NPCs' reach.</summary>
// new: the boundary of the party member's turn (stateful-chain.md, sixteenth round); each call stands where the original makes it
public interface IMemberTurnSeams : ICreatureTurnSeams, IMemberWorldSeams
{
    /// <summary>Puts the quiver right for the weapon in hand.</summary>
    // orig: PCReQuiver_ (combat.c) seam: the character sheet
    void ReQuiver(int member);

    /// <summary>Damage from poison or crushing; the fight's code decides what it does.</summary>
    // orig: DamageMonster_ (combat.c); C# (Damage.Hurt, through FightTurnSeams)
    void Hurt(int member, int amount, int sound);

    /// <summary>The member takes an item in hand and uses it.</summary>
    // orig: OpUse_ (combat.c) seam: the fight
    void Use(int member, int target);

    /// <summary>The member bites.</summary>
    // orig: OpBite_ (combat.c); C# (FightRules.StartBite, through FightTurnSeams)
    void Bite(int member, int target);

    /// <summary>The member hides.</summary>
    // orig: OpHide_ (combat.c) seam: the fight
    void Hide(int member);

    /// <summary>A special deed of the action queue.</summary>
    // orig: OpSpecOp_ (combat.c) seam: the fight
    void SpecialDeed(int member, int target, int argument);
}
