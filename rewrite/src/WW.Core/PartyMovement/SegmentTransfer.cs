using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Events;

namespace WW.Core.PartyMovement;

/// <summary>What the party's move into another segment reaches outside the party's records: the level's files, its load, the grid, the drawing and the input.</summary>
// new: the outside calls of NewSpokeSegment_ (d6spoke.c), each named by the original's call it stands for
public interface ISegmentTransferSeams
{
    /// <summary>The creatures as the level holds them: the old level's until <see cref="Load"/>, the new one's after (the members' records are kept across).</summary>
    CreatureTable Creatures { get; }

    /// <summary>The fight's view lets go of the steered member (its status 0).</summary>
    // orig: SetCombatCamera_ (thirdeye.c); called with gPCaop, 0 and 0
    void CombatViewOff(int steered);

    /// <summary>The member's fight target and the prop it holds on to are forgotten.</summary>
    // orig: _gPCCombatID, _gPCLatchProp (monster.c); both set to 0
    void ForgetTargets(int member);

    /// <summary>The member gets off the mount it rides.</summary>
    // orig: DismountRider_ (combat.c); called with the member, its mount, 1 and 1
    void Dismount(int member, int mount);

    /// <summary>The member's helmet data and its body's parts are freed (drawing).</summary>
    // orig: _nfree_ of the body's +0x94, GraphObj_Free_ (graphobj.c) of each of the model's parts (+0x5C)
    void FreeBodyParts(int member);

    /// <summary>The member's body leaves the object grid.</summary>
    // orig: RemOList_ (olist.c); with the body and the member's place
    void Unfile(int member);

    /// <summary>The member's body leaves the BSP leaf and the terrain tile it is filed in, each where it is filed in one.</summary>
    // orig: bsp_remove_object_ (bspobj.c), Tile_RemoveObject_ (terrain.c)
    void RemoveFromRegistry(int member);

    /// <summary>The interior the member's place is in, -1 none.</summary>
    // orig: InBSPArea_ (collisio.c); with the member's place
    int InteriorOf(int member);

    /// <summary>The origin of the interior in a BSP slot (<c>bspListBSP[n]</c> +0x118EC), null where the slot holds no BSP.</summary>
    // orig: _bspListBSP (bspfile.c); the BSP's origin vector at +0x118EC
    Vec3? Origin(int bsp);

    /// <summary>The loading message is shown and the drawing's timer thread started.</summary>
    // orig: MessageWindow_ (msgreq.c) of spokestr +0x7C, Card_SetTimerThread_ (cardctrl.c) with 1
    void ShowLoading();

    /// <summary>The members' journals are written to their files.</summary>
    // orig: FlushPCJournals_ (jentry.c)
    void FlushJournals();

    /// <summary>The level is written as its segment (<c>D6SEGnn.GAM</c>, nn the spoke) and the world data with it.</summary>
    // orig: SegWrite_Segment_, SaveWorldGameData_ (segwrite.c)
    void WriteLevel(int spoke);

    /// <summary>The level is put away.</summary>
    // orig: UnloadSpokeSegment_ (d6spoke.c)
    void Unload();

    /// <summary>The level of <paramref name="spoke"/> is loaded: from its segment where the party left it, else from its first segment.</summary>
    // orig: LoadSpokeSegment_ (d6spoke.c); gSpokeNumber is the new spoke before it is called
    void Load(int spoke);

    /// <summary>The member's body is filed in the grid at its place and its collision base set.</summary>
    // orig: AddOList_ (olist.c), GraphObj_CalcCollBase_ (graphobj.c)
    void File(int member);

    /// <summary>The member's model is dressed again (its own model slot, 128 + the member).</summary>
    // orig: SetPCCostume_ (monster.c); C# (MemberCostume)
    void Dress(int member, int modelSlot);

    /// <summary>A switch ring of the new level is set to a state without a hit.</summary>
    // orig: SetLinkSwitch_ (events.c) with -1 first; C# (LinkStates.SetSwitch)
    void SetSwitch(int sw, int state);

    /// <summary>The quests the members began set the new level's states.</summary>
    // orig: PCEntry_QuestInit_ (monster.c); C# (PartyQuestStates)
    void QuestStates();

    /// <summary>
    /// The pointer's target and its hold, the model selection and the highlight are cleared; the keys and the buttons let go, the remote camera reset, the
    /// loading message closed, the underwater look made to be found again, the timer thread stopped.
    /// </summary>
    // orig: _gTargetId, _gLastTargetId, _gLastTargetTimer, _g_NumModSel, _gObjectHiLite, _HiLiteFlag set to 0; ClearKeyStates_, ClearMouseButtons_,
    // orig: ResetRemoteCamera_ (thirdeye.c), FreeMsgReqWindow_, ClearMouseButtons_, _g_Underwater_LAST set to 255, Card_SetTimerThread_ with 2
    void ClearInput();
}

/// <summary>
/// The party moves into another segment of the game's world (an event's LOADSEGMENT): the members get off their mounts and leave the grid, their places made
/// relative to the interior they stand in; the old level is written and put away; the new one is loaded, the places made world places again from the
/// interior the party arrives in, the members filed and dressed; then a switch ring of the new level is set and the members' quests set its states. The
/// members' records stay as they were: no party set-up runs and no number is drawn here (the new level's load draws its own).
/// </summary>
// orig: NewSpokeSegment_ (d6spoke.c); as the original behaves; tests: WW.FunctionTests SegmentAdapters
// C: the network game's parts (NetMsg_SEGLOAD_, the waits on SegHoldStatus, a client that writes no segment and files no member) are not here: single play
public static class SegmentTransfer
{
    /// <summary>The spoke whose interiors stand 256 units above their places in the segment's file.</summary>
    public const int RaisedSpoke = 8;

    private const int Members = 6, OwnModelSlot = 0x80, NoSwitch = -1;
    private static readonly Vec3 Raise = new(0f, 256f, 0f);

    /// <summary>Moves the party from level <paramref name="spoke"/> into the segment <paramref name="request"/> asks for.</summary>
    /// <param name="seams">The level's files, load, grid and drawing.</param>
    /// <param name="spoke">The level the party is in (<c>gSpokeNumber</c>).</param>
    /// <param name="steered">The member the player steers (<c>gPCaop</c>).</param>
    /// <param name="request">The five words of LOADSEGMENT (<c>gSegLoadSeg</c> to <c>gSegLoadBounds</c>).</param>
    /// <param name="rules">The rules the game plays with (Classic when none is given): switch Q6 sets the party down beside the isle's flooded lever room.</param>
    /// <returns>The words as the move leaves them: the segment and the bounds kept, the BSP 0, the switch -1, the status 0.</returns>
    // orig: NewSpokeSegment_ (d6spoke.c); as the original behaves
    public static SegmentRequest Run(ISegmentTransferSeams seams, int spoke, int steered, SegmentRequest request, RuleSets.GameRules? rules = null)
    {
        var dry = DrySpot(rules ?? RuleSets.GameRules.Classic, spoke, request);
        seams.CombatViewOff(steered);
        for (var m = 0; m < Members; m++)
        {
            seams.ForgetTargets(m);
            if (seams.Creatures[m].InUse != 0)
            {
                Leave(seams, m, spoke);
            }
        }
        seams.ShowLoading();
        seams.FlushJournals();
        seams.WriteLevel(spoke);
        seams.Unload();
        seams.Load(request.Segment);
        for (var m = 0; m < Members; m++)
        {
            if (seams.Creatures[m].InUse != 0)
            {
                Arrive(seams, m, request.Segment, request.Bsp, dry);
            }
        }
        if (request.Switch != NoSwitch)
        {
            seams.SetSwitch(request.Switch, request.Status);
        }
        seams.QuestStates();
        seams.ClearInput();
        return request with { Bsp = 0, Switch = NoSwitch, Status = 0 };
    }

    // a member leaves the old level: off its mount, its parts freed, out of the grid, its place made relative to the interior it stands in (spoke 8's 256 lower)
    private static void Leave(ISegmentTransferSeams seams, int m, int spoke)
    {
        if (seams.Creatures[m].Riding is var mount and not -1)
        {
            seams.Dismount(m, mount);
        }
        seams.FreeBodyParts(m);
        seams.Unfile(m);
        seams.RemoveFromRegistry(m);
        var c = seams.Creatures[m];
        var area = seams.InteriorOf(m);
        if (area == -1)
        {
            return;
        }
        // C: the original reads the origin through the slot without a test; a party standing in an interior whose slot is empty does not occur
        var origin = seams.Origin(area) ?? throw new InvalidOperationException($"the party stands in interior {area}, which holds no BSP");
        c.Position = VectorMath.Delta(origin, c.Position);
        if (spoke == RaisedSpoke)
        {
            c.Position = VectorMath.Delta(Raise, c.Position);
        }
    }

    // a member arrives: its place made a world place from the interior the party arrives in (where one is named; spoke 8's 256 higher), or the dry spot
    // switch Q6 gives; filed, dressed
    private static void Arrive(ISegmentTransferSeams seams, int m, int spoke, int bsp, Vec3? dry)
    {
        var c = seams.Creatures[m];
        if (bsp != -1)
        {
            if (seams.Origin(bsp) is { } origin)
            {
                c.Position = VectorMath.Sum(c.Position, origin);
            }
            if (spoke == RaisedSpoke)
            {
                c.Position = VectorMath.Sum(c.Position, Raise);
            }
        }
        if (dry is { } spot)
        {
            c.Position = spot;
        }
        seams.File(m);
        seams.Dress(m, OwnModelSlot + m);
    }

    // the isle's shrine (level 11) and its lever W4's way back: trigger T10's LOADSEGMENT asks segment 10, interior 1 (SHRINEA), ring 7
    private const int ShrineSpoke = 11, LeverRoomSpoke = 10, LeverRoomInterior = 1, LeverRoomRing = 7;

    // the floor of the dry room below level 10's flooded lever room (bound area 32), beside the pool under the way up into it: where a party standing at
    // the arrival's place drops to (runs of the made save q6-lever: no water, no fall; the room's Royal Mummies are the level's own)
    private static readonly Vec3 BelowTheLeverRoom = new(216160f, -33759.5f, 37644f);

    // BUG: with switch Q6 on (Fixed) the party coming back from the isle's shrine by its lever is set down in the dry room below the flooded lever room: the
    // original keeps its place inside the shrine, which in level 10 is the flooded room B32, and the party drowns standing (fix4b's runs q6lever, q6swim)
    private static Vec3? DrySpot(RuleSets.GameRules rules, int spoke, SegmentRequest request) =>
        rules.IsOn(RuleSets.RuleSwitches.ShrineLeverArrivesDry) && spoke == ShrineSpoke
            && request is { Segment: LeverRoomSpoke, Bsp: LeverRoomInterior, Switch: LeverRoomRing } ? BelowTheLeverRoom : null;
}
