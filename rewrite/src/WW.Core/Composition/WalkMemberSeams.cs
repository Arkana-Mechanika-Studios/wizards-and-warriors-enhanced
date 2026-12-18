using WW.Core.Fight;
using WW.Core.Creatures;
using WW.Core.Items;
using WW.Core.PartyMovement;
using WW.Core.Walking;

namespace WW.Core.Composition;

/// <summary>
/// A party member's turn seams in the visible walk (the walk runs the real <see cref="PartyMemberTurn"/>): the marching order, the orders and the order walk
/// are the C# that exists; the turn's creature half is <see cref="WalkCreatureSeams"/>'s; the character sheet, the deeds the fight does not own yet, the NPCs and the
/// network are stand-ins. The fight's calls are answered by <see cref="Fight.FightTurnSeams"/>, which wraps this.
/// </summary>
// new: the walk's answers to IMemberWorldSeams
public sealed class WalkMemberSeams(WalkCreatureSeams creature, PartyMotion motion, Func<int, bool> march, Func<WalkClicks?> clicks, Action<int> holdTrigger, IAnimationSets animations,
    Func<MemberUpkeep> upkeep, Frame.Simulation simulation) : IMemberWorldSeams
{
    private const int SinglePlayer = 0;

    // ---- the member's own ----

    /// <inheritdoc/>
    // orig: MonsterUpdatePC_ (monster.c); C# (MemberUpkeep.Run: SetVampireBoon_, FletchArrows_, CheckNoEquip_)
    public void CharacterUpkeep(int member) => upkeep().Run(member, simulation.Clock.Hhmm, simulation.FletchTick, simulation.Clock.SecondsElapsed);

    /// <inheritdoc/>
    // orig: NetMsg_PCLATCH_ (network.c); C# (PropLatch.LetGo, through LatchLetGo)
    public void LatchTold(int member) => LatchLetGo?.Invoke(member);

    /// <summary>A member lets go of what it drags (PropLatch.LetGo, set by the world); null: nothing is let go.</summary>
    public Action<int>? LatchLetGo { get; set; }

    /// <inheritdoc/>
    // orig: MonsterUpdatePC_ (monster.c); its marching block; C# (MarchingOrder.March)
    public bool March(int member) => march(member);

    /// <inheritdoc/>
    /// <remarks>Where the save has no events (no clicks), no order is ever given.</remarks>
    // orig: ExecutePCOrders_ (pcorders.c); C# (PartyOrders.Execute)
    public void ExecuteOrders(int member) => clicks()?.ExecuteOrders(member);

    /// <inheritdoc/>
    // orig: FollowPCOrders_ (pcorders.c); C# (PartyOrders.Follow)
    public void FollowOrders(int member) => clicks()?.FollowOrders(member);

    /// <inheritdoc/>
    /// <remarks>
    /// The ported order walk: a member that leads its own row and is not steered paths to its target (<c>MonsterAIPathToTarget_</c>)
    /// or its order's place. A fight click gives no order and the queued blow is struck before this walk in the same turn, so in the original, as here, the player
    /// walks the steered member into reach. The physics argument is the turn's: 1 when the walker's head went under
    /// or came up this frame (it starts the walk's animation again, the swimming one or the one on foot).
    /// </remarks>
    // orig: MonsterUpdatePC_ (monster.c); to its world_move_; C# (CreatureWalker.UpdateOrdered)
    public WalkMove? WalkOrdered(int member, int sub, bool headChanged)
    {
        var look = motion.ReadyLook[member];
        var move = creature.Walker!.UpdateOrdered(member, sub, creature.Frame.Walk, headChanged ? 1 : 0, ref look);
        motion.ReadyLook[member] = look;
        return move;
    }

    /// <inheritdoc/>
    // orig: world_move_ (wcoll.c); C# (WorldMover.Move)
    public int MoveOrdered(WalkMove move) => creature.Move(move).WallHit;

    /// <inheritdoc/>
    /// <remarks>Single play: the only player; a session: the place of the member's player (<see cref="SessionPlayers"/>).</remarks>
    public int PlayerIndex(int member) => Players?.IndexOfMember(member) ?? SinglePlayer;

    /// <summary>A multiplayer session's players, set when the session starts; null in single play.</summary>
    public SessionPlayers? Players { get; set; }

    /// <inheritdoc/>
    // orig: InvalidAction_ (monster.c); C# (MemberUpkeep.Invalid)
    public bool ActionInvalid(int member) => upkeep().Invalid(member) != 0;

    /// <inheritdoc/>
    /// <remarks>Single play: the acknowledgement copies back what the fight already holds; a use's also gives the fight mode back for an item used up.</remarks>
    // orig: NetMsg_USEACK_ (network.c); C# (ItemRequests.UseTold, through UseTold)
    public void DeedTold(int member, DeedAck ack)
    {
        if (ack == DeedAck.Use)
        {
            UseTold?.Invoke(member);
        }
    }

    /// <summary>A use acknowledged (ItemRequests.UseTold, set by the world); null: nothing is done.</summary>
    public Action<int>? UseTold { get; set; }

    /// <inheritdoc/>
    /// <remarks>The member leaves its ready stance for its idle (asked 0), from its first frame, nothing queued after it.</remarks>
    // orig: MonsterUpdatePC_ (monster.c);: IntrMonsterAnimSet_ of Anim_Ready_ asked 0, with -1, -1, -1; C# (AnimationSets)
    public void ReadyIdle(int member) => animations.PlayAnimation(member, animations.ReadyAnimation(member, IdleAsked), NothingAfter, NothingAfter, NothingAfter);

    private const int IdleAsked = 0, NothingAfter = -1;

    /// <inheritdoc/>
    /// <remarks>Single play: only the network is told.</remarks>
    public void OrdersCleared(int member)
    {
    }

    /// <summary>What a member holds dragged along (LatchDragging.Drag, set by the world); null: nothing is dragged.</summary>
    public Action<int, int>? Drag { get; set; }

    /// <inheritdoc/>
    // orig: DragLatchedProp_ (monster.c); C# (LatchDragging.Drag), through Drag
    public void DragProp(int member, int prop) => Drag?.Invoke(member, prop);

    /// <summary>The NPCs' greetings when a member moved (WalkNpcTalk.MemberMoved), null none.</summary>
    public Action<int>? NpcsNoticing { get; set; }

    /// <inheritdoc/>
    // orig: NpcRadiusMove_ (monster.c); C# (NpcReach.Greetings, through WalkNpcTalk.MemberMoved)
    public void NpcsNotice(int member) => NpcsNoticing?.Invoke(member);

    /// <inheritdoc/>
    // orig: CheckHoldTrigger_ (monster.c); C# (HoldTriggers, through WalkEvents.MemberMoved)
    public void HoldTrigger(int member) => holdTrigger(member);

    // ---- the turn's creature half: the walk's creature seams ----

    /// <inheritdoc/>
    public bool SensePhysics(int sub) => creature.SensePhysics(sub);

    /// <inheritdoc/>
    public WalkMove? Walk(int mon, int sub, bool headChanged) => creature.Walk(mon, sub, headChanged);

    /// <inheritdoc/>
    public bool CanSee(int mon, int target) => creature.CanSee(mon, target);

    /// <inheritdoc/>
    public (int WallHit, int HitObject) Move(WalkMove move) => creature.Move(move);

    /// <inheritdoc/>
    public void NetState(int mon) => creature.NetState(mon);

    /// <inheritdoc/>
    public void NetAfflictions(int mon) => creature.NetAfflictions(mon);

    /// <inheritdoc/>
    public void NetFade(int mon) => creature.NetFade(mon);

    /// <inheritdoc/>
    public void NetPush() => creature.NetPush();

    /// <inheritdoc/>
    public int DyingAnimation(int mon) => creature.DyingAnimation(mon);

    /// <inheritdoc/>
    public void Eyes(int mon, int frame) => creature.Eyes(mon, frame);

    /// <inheritdoc/>
    public void Shadow(int mon) => creature.Shadow(mon);

    /// <inheritdoc/>
    public void VanishRemove(int mon) => creature.VanishRemove(mon);

    /// <inheritdoc/>
    public void Bubbles(int mon) => creature.Bubbles(mon);

    /// <inheritdoc/>
    public void PushedObjects() => creature.PushedObjects();

    /// <inheritdoc/>
    public void MountFollows(int mon, int mount) => creature.MountFollows(mon, mount);

    /// <inheritdoc/>
    public void PathDropped(int mon) => creature.PathDropped(mon);

    /// <inheritdoc/>
    public bool NpcSees(int mon, int leader) => creature.NpcSees(mon, leader);

    /// <inheritdoc/>
    public void NpcGreets(int mon, int leader) => creature.NpcGreets(mon, leader);

    /// <inheritdoc/>
    public void Land(int mon) => creature.Land(mon);
}
