namespace WW.Core.PartyMovement;

/// <summary>The party-wide movement state the steering and the marching order keep from frame to frame, by member slot (0 to 5).</summary>
// orig: _PCCamRotation (d6glob.c), _gPCAOPDeltaMove (network.c), _gPCOrders (pcorders.c)
// orig: _gPartyU (d6glob.c), _gMoveAccum (d6spoke.c), _gScreamFlag (monster.c), _gAutoJumpClock (d6glob.c)
// orig: _gPCCombatID (d6spoke.c), _gBannerLeader (d6spoke.c), _PCFollow (d6glob.c)
// orig: _g_CC_players (thirdeye.c), _gActionLock (d6glob.c), _PCActionQ (monster.c)
public sealed class PartyMotion
{
    /// <summary>Members in the party's records.</summary>
    public const int Members = 6;
    /// <summary>Words in one member's camera control record.</summary>
    public const int CameraControlWords = 17;

    /// <summary><c>PCCamRotation</c>: each member's view pitch, heading and roll; the pitch is kept within 290 steps.</summary>
    public Vec3[] CameraRotation { get; } = new Vec3[Members];
    /// <summary><c>gPCAOPDeltaMove</c>: what each member's last steered move achieved.</summary>
    public Vec3[] DeltaMove { get; } = new Vec3[Members];
    /// <summary><c>gPCOrders</c> type: each member's order, 0 none.</summary>
    public short[] OrderType { get; } = new short[Members];
    /// <summary><c>gPCOrders</c> spoke: the member has said it is on its way.</summary>
    public byte[] OrderSpoke { get; } = new byte[Members];
    /// <summary><c>gPCOrders</c> target (+4): the order's object tag (0x20000000 a creature, 0x40000000 an item, 0x08000000 a prop; the slot in the low word).</summary>
    public uint[] OrderTarget { get; } = new uint[Members];
    /// <summary><c>gPCOrders</c> dest (+8): the place the order aims at.</summary>
    public Vec3[] OrderPlace { get; } = new Vec3[Members];
    /// <summary><c>gPCOrders</c> item (+3): the pack slot a give order hands over.</summary>
    public byte[] OrderItem { get; } = new byte[Members];
    /// <summary>The key kind selected for a strategic switch order. Zero uses the ordinary readied item.</summary>
    public short[] SwitchKey { get; } = new short[Members];
    /// <summary><c>gPartyU</c>: the member's panel is to be drawn again.</summary>
    public bool[] PanelDirty { get; } = new bool[Members];
    /// <summary><c>gPCCombatID</c>.</summary>
    public int[] CombatId { get; } = new int[Members];
    /// <summary><c>g_CC_players</c>: each member's camera control record (17 words).</summary>
    public int[][] CameraControl { get; } = [.. Enumerable.Range(0, Members).Select(_ => new int[CameraControlWords])];
    /// <summary><c>gBannerLeader</c>: the leader of each marching row.</summary>
    public int[] BannerLeader { get; } = new int[Members];
    /// <summary><c>PCFollow</c>: the member each member follows (its row's leader, or itself); set as the party enters a level.</summary>
    public int[] Follow { get; } = new int[Members];
    /// <summary><c>gPCLatchProp</c>: the prop each member drags, 0 none (read only).</summary>
    public int[] LatchedProp { get; } = new int[Members];
    /// <summary><c>gPCSpellLight</c>: game time left on a member's light spell.</summary>
    public int[] SpellLight { get; } = new int[Members];
    /// <summary><c>gPCSpellBrite</c>: the light spell's brightness, cleared when it runs out.</summary>
    public int[] SpellBrite { get; } = new int[Members];
    /// <summary><c>gPCSpiritEye</c>: game time left on a member's spirit eye.</summary>
    public int[] SpiritEye { get; } = new int[Members];
    /// <summary><c>gPCReadyWait</c>: milliseconds until a member at its ready stance looks round.</summary>
    public int[] ReadyWait { get; } = new int[Members];
    /// <summary><c>gPCReadyLook</c>: milliseconds until a member standing at an order's end looks round.</summary>
    public int[] ReadyLook { get; } = new int[Members];
    /// <summary><c>gActionLock</c>: the interface is locked while a deed or a request of the member's is under way (set by the sender, cleared by the acknowledgement).</summary>
    public int[] ActionLock { get; } = new int[Members];
    /// <summary><c>PCActionQ</c>: each member's queued deed.</summary>
    public QueuedDeed[] ActionQueue { get; } = [.. Enumerable.Repeat(new QueuedDeed(-1, -1, -1, 0), Members)];
    /// <summary><c>gMoveAccum</c>: the distance walked towards the next random encounter roll.</summary>
    public float MoveAccum;
    /// <summary><c>gScreamFlag</c>: a falling member screams on landing far enough.</summary>
    public int ScreamFlag;
    /// <summary><c>gAutoJumpClock</c>: the fight ramp's jump clock.</summary>
    public int AutoJumpClock;

    /// <summary>A member's order is dropped (the caller tells the network).</summary>
    // orig: ClearPCOrders_ (pcorders.c); as the original behaves, the path for one member; tests: WorldMoveOracleTests
    public void ClearOrder(int member)
    {
        OrderType[member] = 0;
        SwitchKey[member] = 0;
        OrderSpoke[member] = 0;
    }

    /// <summary>
    /// A member's queued deed is dropped (every member of <paramref name="party"/> for -1): its order, its lock, the deed and its target. As the steering passes in a
    /// turn-based fight, an order given to a member before its turn ends here, so the member waits for a new one.
    /// </summary>
    // orig: ClearActionQ_ (d6spoke.c); as the original behaves, its paths for one member and for -1 (every member the local player owns: single play owns all)
    // C: ClearPCOrders_ first (its NetMsg_PCORDERS_: single play's network has none); the deed's argument (+4) is kept; -2 and below clear tables multiplayer reads only
    public void ClearActions(int member, IReadOnlyList<int> party, Creatures.CreatureTable creatures)
    {
        foreach (var m in member == EveryMember ? party : member >= 0 ? [member] : [])
        {
            ClearOrder(m);
            ActionLock[m] = 0;
            ActionQueue[m] = ActionQueue[m] with { Action = NoDeed, Target = NoDeed, Flags = 0 };
            creatures[m].Target = NoDeed;
            creatures[m].TargetFlag = 0;
        }
    }

    /// <summary>Takes every field of <paramref name="other"/>: the party's globals go on across a load that does not set them (a segment change).</summary>
    // new: the original keeps these tables in memory across LoadSpokeSegment_; a world built again copies them
    public void CopyFrom(PartyMotion other)
    {
        other.CameraRotation.CopyTo(CameraRotation, 0);
        other.DeltaMove.CopyTo(DeltaMove, 0);
        other.OrderType.CopyTo(OrderType, 0);
        other.OrderSpoke.CopyTo(OrderSpoke, 0);
        other.OrderTarget.CopyTo(OrderTarget, 0);
        other.OrderPlace.CopyTo(OrderPlace, 0);
        other.OrderItem.CopyTo(OrderItem, 0);
        other.SwitchKey.CopyTo(SwitchKey, 0);
        other.PanelDirty.CopyTo(PanelDirty, 0);
        other.CombatId.CopyTo(CombatId, 0);
        for (var m = 0; m < Members; m++)
        {
            other.CameraControl[m].CopyTo(CameraControl[m], 0);
        }
        other.BannerLeader.CopyTo(BannerLeader, 0);
        other.Follow.CopyTo(Follow, 0);
        other.LatchedProp.CopyTo(LatchedProp, 0);
        other.SpellLight.CopyTo(SpellLight, 0);
        other.SpellBrite.CopyTo(SpellBrite, 0);
        other.SpiritEye.CopyTo(SpiritEye, 0);
        other.ReadyWait.CopyTo(ReadyWait, 0);
        other.ReadyLook.CopyTo(ReadyLook, 0);
        other.ActionLock.CopyTo(ActionLock, 0);
        other.ActionQueue.CopyTo(ActionQueue, 0);
        (MoveAccum, ScreamFlag, AutoJumpClock) = (other.MoveAccum, other.ScreamFlag, other.AutoJumpClock);
    }

    /// <summary>ClearActionQ_'s every member.</summary>
    public const int EveryMember = -1;
    private const short NoDeed = -1;
}

/// <summary>A deed the interface has queued for a member.</summary>
/// <param name="Action">What to do, -1 none (+0).</param>
/// <param name="Target">At whom, -1 none (+2).</param>
/// <param name="Argument">The spell or the item (+4).</param>
/// <param name="Flags">Bit 0: the deed is kept after it is begun (+6).</param>
// orig: _PCActionQ (monster.c); as the original behaves; tests: WorldMoveOracleTests
public readonly record struct QueuedDeed(short Action, short Target, short Argument, byte Flags);

/// <summary>What one frame's steering reads besides the keys and the member's own state.</summary>
/// <param name="Clock">The frame's time.</param>
/// <param name="Ramping"><c>gMonstersRamping</c>: the fight ramp runs (movement is budgeted).</param>
/// <param name="EncounterDistance"><c>gGenEncDistance</c>: the walk between random encounter rolls.</param>
/// <param name="Spoke"><c>gSpokeNumber</c>: the level kind; 0, 3 and 11 let a creature's jump stop its run.</param>
/// <param name="PhaseMultiplier"><c>UserPhaseMult</c>: the speed of game time.</param>
/// <param name="Run"><c>player_run</c>: the run key.</param>
/// <param name="ViewOwnCamera"><c>gPCCamFlag</c>: the view follows a member's own camera.</param>
/// <param name="Steered"><c>gPCaop</c>: the member the player steers.</param>
// orig: _gMonstersRamping (d6glob.c), _gGenEncDistance (genenc.c), _UserPhaseMult (d6glob.c)
// read once per frame; tests: WorldMoveOracleTests
public readonly record struct PartyFrame(FrameClock Clock, bool Ramping, int EncounterDistance, int Spoke, float PhaseMultiplier, bool Run, bool ViewOwnCamera, int Steered);
