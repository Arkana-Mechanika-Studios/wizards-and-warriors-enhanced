using WW.Core.Physics;

namespace WW.Core.Walking;

/// <summary>What one frame of walking reads besides the creatures: the frame's clocks and whose order is active.</summary>
/// <param name="FrameMs">The frame's milliseconds (<c>g_frameMS</c>).</param>
/// <param name="UpdateFrequency">The step's divisor (<c>gUPDFreq</c>).</param>
/// <param name="FrameSeconds">The frame's seconds (<c>g_sysframetime</c>).</param>
/// <param name="CrushTick">The half-second tick the take-off rolls wait for (<c>gCrushFlag</c>).</param>
/// <param name="HereIsAuthority">Not a network game, or this machine controls it: <c>!gMultiPlayer || gController</c>.</param>
/// <param name="Spoke">The level kind (<c>gSpokeNumber</c>): the wall blocks are collected on the open spokes only.</param>
/// <param name="SteeredMember">The member the player steers (<c>gPCaop</c>).</param>
/// <param name="SteeredHasOrder">That member has an order (<c>gPCOrders[gPCaop].type != 0</c>).</param>
/// <param name="Ramping">The fight ramp is on (<c>gMonstersRamping</c>).</param>
// orig: _g_frameMS, _gUPDFreq, _g_sysframetime, _gCrushFlag, _gMultiPlayer
// orig: _gController, _gSpokeNumber, _gPCaop, _gMonstersRamping
// read once per call
public readonly record struct WalkFrame(int FrameMs, int UpdateFrequency, float FrameSeconds, bool CrushTick, bool HereIsAuthority, int Spoke, int SteeredMember, bool SteeredHasOrder, bool Ramping);

/// <summary>The move the walking asks of the world when it is done.</summary>
/// <param name="Object">The creature that moves.</param>
/// <param name="OldPosition">Where it stood when the frame's walk began.</param>
/// <param name="Radius">The collision radius: 128 in the air, 768 on the ground.</param>
/// <param name="Mode">1 for a creature with AI flag 0x10, else 3.</param>
// orig: world_move_ (wcoll.c); the argument MonsterUpdateMON_ (monster.c) fills before its call
public readonly record struct WalkMove(WorldObject Object, Vec3 OldPosition, float Radius, byte Mode);

/// <summary>Which animation the walk starts.</summary>
// new: the arguments of IntrMonsterAnimSet_ (monster.c) that the walk computes with Anim_Walk_, Anim_Run_ and the take-off and landing animations
public enum WalkAnimation
{
    /// <summary>The walk.</summary>
    Walk,
    /// <summary>The run.</summary>
    Run,
    /// <summary>The take-off into flight.</summary>
    TakeOff,
    /// <summary>The landing out of flight.</summary>
    Landing,
}

/// <summary>What the walking asks of the world and of code it does not own.</summary>
// new: the boundary of the walking AI; the decisions, the queries not yet in C#, the animation and the sound are seams
public interface IWalkSeams
{
    /// <summary>Which interior holds a point, or -1 outdoors.</summary>
    // orig: InBSPArea_ (collisio.c); C#
    int AreaAt(Vec3 point);

    /// <summary>The level's ground (<c>D6_AdjustBase_</c>).</summary>
    // new: the one service in place of the per-caller D6_AdjustBase_ seam
    IGround Ground { get; }

    /// <summary>Whether the line in an interior's hull sees through.</summary>
    // orig: bsp_cansee_ (nav_sys.c); C#: BspArea.CanSee, reached here through the level
    bool CanSeeThrough(int area, Vec3 from, Vec3 to);

    /// <summary>Whether the line between two points in an interior, clipped to it, is open.</summary>
    // orig: dh_cansee_ (drawhull.c); C#: InteriorSight.CanSeeOpen, reached here through the level
    bool CanSeeOpen(int area, Vec3 from, Vec3 to);

    /// <summary>The end of a line, cut to the interior's bounds.</summary>
    // orig: ClipBSPBound_ (collide.c); C#: InteriorSight.ClipToBounds, reached here through the level
    Vec3 ClipToBounds(int area, Vec3 from, Vec3 to);

    /// <summary>The nav point of the leaf holding a world point, 0 if none.</summary>
    // orig: FindCurrentNavPt_ (nav_sys.c) seam: the interior's BSP tree
    int NavPointAt(int area, Vec3 point);

    /// <summary>Whether a world point is open in the interior: World2BspTrans_ then ValidBSPPoint_.</summary>
    // orig: World2BspTrans_ (bspfile.c), ValidBSPPoint_ (collisio.c); C# 11 and 13
    bool IsOpen(int area, Vec3 point);

    /// <summary>The camera's collision flags along a line: bits 4 and 8 are terrain or wall in the way.</summary>
    // orig: CameraHit_ (collide.c) seam: the camera's collision
    int StraightLineFlags(Vec3 from, Vec3 to);

    /// <summary>Whether a point is in water (a creature standing there); the result of <c>WaterStatus_</c>.</summary>
    // orig: WaterStatus_ (genenc.c) seam
    bool IsWater(Vec3 point, int creature);

    /// <summary>How many of the map's interiors are buildings of the outdoor map; a line into one is first cut to its rectangle.</summary>
    // orig: BSPTargetOK_ (monster.c); gTerrain +0x24
    int MapBuildings { get; }

    /// <summary>The animation the walk starts.</summary>
    // orig: IntrMonsterAnimSet_ (monster.c) seam: presentation; its state words come back with it
    void Animate(int creature, WalkAnimation animation);

    /// <summary>The ready animation after a walk stops; its state words come back with it.</summary>
    // orig: Monster_StopWalk_ (monster.c); its Anim_Ready_ and IntrMonsterAnimSet_ calls, one seam
    void ReadyAnimation(int creature);

    /// <summary>Whether the animation sequence has played out.</summary>
    // orig: Anim_ISReady_ (asets.c) seam
    bool AnimationDone(short sequence);

    /// <summary>A creature's sound, through the sound code.</summary>
    // orig: PlayMonSound_ (combat.c) seam: its pick (GetMonSound_) and the sound
    void Sound(int creature, int kind);

    /// <summary>Turns the creature towards a heading at its own rate; less than 0 while it is still turning.</summary>
    // orig: MonsterRotate_ (monster.c) seam: the AI turn
    int Turn(int creature, int heading);

    /// <summary>Turns the creature towards its target; less than 0 while it is still turning.</summary>
    // orig: FaceMyTarget_ (monster.c) seam: its turn is the AI turn
    int FaceTarget(int creature, int target);

    /// <summary>A path was abandoned: the network is told.</summary>
    // orig: NetMsg_DSTACK_ (network.c) seam
    void PathDropped(int creature);

    /// <summary>A member's step outran its budget in the fight ramp: the jump clock advances.</summary>
    // orig: MaxMoveJumpClock_ (d6spoke.c) seam here: it is in C# in the steering; the ramp's rule
    void AdvanceJumpClock(int member);

    /// <summary>An idle ordered member's ready look: the look-around animation, with the time till the next one.</summary>
    // orig: MonsterUpdatePC_ (monster.c); IntrMonsterAnimSet_ with Anim_Ready_ (asets.c) seam
    void LookAround(int member);
}
